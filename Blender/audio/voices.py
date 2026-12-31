"""Makes the voice clips for talk.py. Run: python voices.py <work folder> <step>, steps: refs, speak, check, finish.

refs    seven made-up speakers, from the free Urdu voices of Piper (MIT) and Hindi voices of Kokoro (Apache), moved in pitch. No real person is copied.
speak   the lines, spoken with feeling by Chatterbox Multilingual (Resemble AI, MIT), on this computer. Needs the files of onnx-community/chatterbox-multilingual-ONNX in <work folder>/cb. Skips what is there already.
check   writes down what a speech recogniser (faster-whisper) hears, so that bad ones can be made again.
finish  cuts silence, evens out the loudness and writes Assets/NeonDash/Audio/Voice/<id>.wav. Never replaces a file it did not make itself.
"""
import sys, os, json, subprocess, time, hashlib
here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, here); import talk
work, step = os.path.abspath(sys.argv[1]), sys.argv[2]; out = os.path.join(here, '../../Assets/NeonDash/Audio/Voice'); ff = os.environ.get('FFMPEG', 'ffmpeg')
lines = [l for x in talk.talks for l in x['lines']]
P = lambda *a: os.path.join(work, *a)
# speaker: (voice, half tones, feeling)
CAST = dict(Hero=('fasih', 2.0, 0.85), Police=('hm_omega', -2.5, 1.0), ChaiWala=('hm_psi', 1.5, 0.9), FruitWala=('hm_omega', 1.5, 0.9), Rickshaw=('fasih', -1.5, 1.0), Uncle=('hm_psi', -3.0, 0.7), Aunty=('aegis_female', 0.0, 0.8))
UR = 'آج موسم بہت اچھا ہے۔ ارے بھائی، ذرا سنو تو سہی! میں ابھی بازار جا رہا ہوں، تم بھی چلو نا، مزہ آئے گا۔'
HI = 'आज मौसम बहुत अच्छा है। अरे भाई, ज़रा सुनो तो सही! मैं अभी बाज़ार जा रहा हूँ, तुम भी चलो ना, मज़ा आएगा।'

def refs():
    import wave, soundfile as sf
    from piper import PiperVoice
    from kokoro_onnx import Kokoro
    k = None
    for who, (v, up, *_ ) in CAST.items():
        raw = P(f'raw_{who}.wav')
        if v.startswith('h'):
            k = k or Kokoro(P('kokoro.onnx'), P('kvoices.bin')); a, sr = k.create(HI, voice=v, lang='hi'); sf.write(raw, a, sr)
        else:
            with wave.open(raw, 'wb') as w: PiperVoice.load(P(v + '.onnx')).synthesize_wav(UR, w)
        r = 2 ** (up / 12); sr = sf.info(raw).samplerate
        subprocess.run([ff, '-y', '-v', 'error', '-i', raw, '-af', f'asetrate={int(sr*r)},aresample=24000,atempo={1/r}', P(f'ref_{who}.wav')], check=True)

def session(name):
    import onnxruntime as ort
    o = ort.SessionOptions(); o.intra_op_num_threads = int(os.environ.get('THREADS', 5)); o.enable_cpu_mem_arena = False
    return ort.InferenceSession(P('cb', name + '.onnx'), o, providers=['CPUExecutionProvider'])

def speak():
    """In three passes, each with only its own part of the model loaded: this fits next to an open Unity. Stops after LIMIT seconds; run it again to go on."""
    import numpy as np, soundfile as sf
    from tokenizers import Tokenizer
    t0, limit = time.time(), float(os.environ.get('LIMIT', 1e9)); late = lambda: time.time() - t0 > limit
    os.makedirs(P('said'), exist_ok=True); os.makedirs(P('tokens'), exist_ok=True); seeds = json.load(open(P('seeds.json'))) if os.path.exists(P('seeds.json')) else {}
    enc = None
    for who in CAST:
        if os.path.exists(P(f'who_{who}.npz')): continue
        enc = enc or session('speech_encoder'); a, sr = sf.read(P(f'ref_{who}.wav'), dtype='float32'); assert sr == 24000
        c, p, x, f = enc.run(None, {'audio_values': a[None, :240000]}); np.savez(P(f'who_{who}.npz'), cond=c, prompt=p, x=x, feat=f); print('heard', who, flush=True)
    del enc
    todo = [l for l in lines if not os.path.exists(P('said', l['id'] + '.wav'))]
    if any(not os.path.exists(P('tokens', l['id'] + '.npy')) for l in todo):
        emb, lm, tok = session('embed_tokens'), session('language_model_q4'), Tokenizer.from_file(P('cb', 'tokenizer.json'))
        pasts = [i for i in lm.get_inputs() if i.name.startswith('past')]; kind = np.float16 if 'float16' in pasts[0].type else np.float32
        for l in todo:
            if os.path.exists(P('tokens', l['id'] + '.npy')): continue
            if late(): print('more to do', flush=True); return
            rng = np.random.default_rng(seeds.get(l['id'], 7)); w = np.load(P(f"who_{l['who']}.npz")); feel = np.array([CAST[l['who']][2]], np.float32)
            ids = np.array([tok.encode('[hi]' + l['hindi']).ids], np.int64); pos = np.where(ids >= 6561, 0, np.arange(ids.shape[1])[None] - 1).astype(np.int64)
            e = np.concatenate([w['cond'], emb.run(None, dict(input_ids=ids, position_ids=pos, exaggeration=feel))[0]], 1).astype(np.float32); past = {i.name: np.zeros((1, 16, 0, 64), kind) for i in pasts}; got = [6561]; n = e.shape[1]
            most = 40 + int(len(l['hindi']) * 3.2)
            for i in range(most):
                r = lm.run(None, dict(inputs_embeds=e, attention_mask=np.ones((1, n), np.int64), **past)); z = r[0][0, -1].astype(np.float64); past = {k.name: v for k, v in zip(pasts, r[1:])}
                u = np.unique(got); z[u] = np.where(z[u] < 0, z[u] * 1.35, z[u] / 1.35); p = np.exp((z - z.max()) / 0.7); p /= p.sum(); p[p < 0.06 * p.max()] = 0; p /= p.sum(); t = int(rng.choice(len(p), p=p))
                if t == 6562: break
                got.append(t); n += 1; e = emb.run(None, dict(input_ids=np.array([[t]], np.int64), position_ids=np.array([[i + 1]], np.int64), exaggeration=feel))[0].astype(np.float32)
            np.save(P('tokens', l['id'] + '.npy'), np.array(got[1:], np.int64)); print(l['id'], len(got), 'of', most, round(time.time() - t0), 's', flush=True)
        del emb, lm
    dec = session('conditional_decoder')
    for l in todo:
        if late(): print('more to do', flush=True); return
        w = np.load(P(f"who_{l['who']}.npz")); t = np.load(P('tokens', l['id'] + '.npy')); t = t[t < 6561]; keep = min(90, w['prompt'].shape[1])       # the first seconds of the sample are enough here, and much faster
        a = dec.run(None, dict(speech_tokens=np.concatenate([w['prompt'][:, :keep], t[None]], 1), speaker_embeddings=w['x'], speaker_features=w['feat'][:, :2 * keep]))[0].squeeze(); sf.write(P('said', l['id'] + '.wav'), a, 24000); print('voice', l['id'], round(time.time() - t0), 's', flush=True)

def check():
    from faster_whisper import WhisperModel
    import difflib, unicodedata, soundfile as sf
    m = WhisperModel('small', device='cpu', compute_type='int8', cpu_threads=4); res = json.load(open(P('heard.json'), encoding='utf-8')) if os.path.exists(P('heard.json')) else {}
    clean = lambda s: ''.join(c for c in unicodedata.normalize('NFKD', s) if unicodedata.category(c)[0] in 'LM' and c not in '\u093c\u0901\u0902')
    t0 = time.time()
    for l in lines:
        f = P('said', l['id'] + '.wav')
        if not os.path.exists(f): continue
        key = hashlib.md5(open(f, 'rb').read()).hexdigest()
        if res.get(l['id'], {}).get('key') == key: continue
        if time.time() - t0 > float(os.environ.get('LIMIT', 100)): print('more to do'); break
        s, _ = m.transcribe(f, language='hi', beam_size=2); h = ' '.join(x.text for x in s).strip()
        res[l['id']] = dict(key=key, heard=h, want=l['hindi'], like=round(difflib.SequenceMatcher(None, clean(l['hindi']), clean(h)).ratio(), 2), seconds=round(sf.info(f).duration, 2))
    json.dump(res, open(P('heard.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    for i, r in sorted(res.items(), key=lambda x: x[1]['like']): print(r['like'], r['seconds'], i, '|', r['want'], '|', r['heard'])

def finish():
    os.makedirs(out, exist_ok=True); note = os.path.join(here, 'voices_made.json'); made = json.load(open(note)) if os.path.exists(note) else {}
    for l in lines:
        f, to = P('said', l['id'] + '.wav'), os.path.join(out, l['id'] + '.wav')
        if not os.path.exists(f): print('missing', l['id']); continue
        if os.path.exists(to) and hashlib.md5(open(to, 'rb').read()).hexdigest() != made.get(l['id']): print('kept, a recording of your own:', l['id']); continue
        cut = 'silenceremove=start_periods=1:start_threshold=-42dB:start_silence=0.02'
        subprocess.run([ff, '-y', '-v', 'error', '-i', f, '-af', f'highpass=f=90,{cut},areverse,{cut},areverse,atempo=1.06,acompressor=threshold=-20dB:ratio=3:attack=5:release=80:makeup=2,loudnorm=I=-16:TP=-1.5:LRA=7,aresample=24000', '-ac', '1', '-c:a', 'pcm_s16le', '-bitexact', to], check=True)
        made[l['id']] = hashlib.md5(open(to, 'rb').read()).hexdigest()
    json.dump(made, open(note, 'w'), indent=0)
dict(refs=refs, speak=speak, check=check, finish=finish)[step]()
