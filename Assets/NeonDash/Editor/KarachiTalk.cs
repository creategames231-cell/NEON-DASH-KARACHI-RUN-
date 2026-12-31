using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Fourth part of the Karachi builder: who says what, with which voice, and the subtitles.</summary>
    public static partial class KarachiBuilder
    {
        const string TalkSource = "Blender/audio/talk.json", Voices = Snd + "Voice/";
        [Serializable] sealed class Script { public ScriptTalk[] talks; }
        [Serializable] sealed class ScriptTalk { public string topic; public ScriptLine[] lines; }
        [Serializable] sealed class ScriptLine { public string id, who, text; }

        /// <summary>topic, weight, chance, rest, fresh.</summary>
        static readonly (TalkTopic, int, float, float, float)[] Manners =
        {
            (TalkTopic.Caught, 100, 1f, 0f, 2f), (TalkTopic.ChaseStart, 90, 1f, 0f, 1f), (TalkTopic.WearRaincoat, 95, 1f, 0f, 1f), (TalkTopic.WearJacket, 95, 1f, 0f, 1f), (TalkTopic.CoatOff, 95, 0.6f, 0f, 1f),
            (TalkTopic.LastChance, 78, 1f, 6f, 1.2f), (TalkTopic.NakaAhead, 72, 1f, 8f, 2f), (TalkTopic.PoliceClose, 64, 0.9f, 7f, 1.2f), (TalkTopic.NakaEscaped, 58, 0.85f, 8f, 1.5f),
            (TalkTopic.PedestrianCrossing, 62, 0.9f, 8f, 1f), (TalkTopic.CartCrossing, 62, 0.9f, 8f, 1f), (TalkTopic.FastBike, 62, 0.9f, 8f, 1f), (TalkTopic.BusStopping, 60, 0.9f, 8f, 1.2f), (TalkTopic.LaneRickshaw, 60, 0.8f, 10f, 1f),
            (TalkTopic.RainStart, 52, 1f, 0f, 9f), (TalkTopic.ColdStart, 52, 1f, 0f, 9f), (TalkTopic.HotStart, 52, 1f, 0f, 9f), (TalkTopic.HotCoat, 52, 1f, 0f, 9f), (TalkTopic.RainReady, 52, 1f, 0f, 9f), (TalkTopic.ColdReady, 52, 1f, 0f, 9f),
            (TalkTopic.Jetpack, 50, 1f, 12f, 1.5f), (TalkTopic.SpeedChai, 48, 1f, 12f, 1.5f), (TalkTopic.Saved, 48, 1f, 8f, 1f), (TalkTopic.PoliceGone, 46, 0.9f, 25f, 2.5f),
            (TalkTopic.NearMiss, 40, 0.7f, 11f, 0.6f), (TalkTopic.ManyCoins, 34, 0.9f, 20f, 1.5f), (TalkTopic.ChaiStall, 28, 0.8f, 14f, 0.8f), (TalkTopic.FruitStall, 24, 0.55f, 16f, 0.8f), (TalkTopic.RickshawStand, 24, 0.7f, 16f, 0.8f),
            (TalkTopic.GoodJump, 20, 0.22f, 22f, 0.5f), (TalkTopic.Street, 10, 0.85f, 10f, 1f),
        };

        static TalkBank Talks()
        {
            var bank = Asset(Data + "Talk_Karachi.asset", ScriptableObject.CreateInstance<TalkBank>); var script = JsonUtility.FromJson<Script>(File.ReadAllText(TalkSource)); int silent = 0;
            bank.talks = script.talks.Select(t => new Talk { topic = (TalkTopic)Enum.Parse(typeof(TalkTopic), t.topic), lines = t.lines.Select(l =>
            {
                var clip = VoiceClip(l.id); if (clip == null) silent++; return new TalkLine { id = l.id, who = (Speaker)Enum.Parse(typeof(Speaker), l.who), text = l.text, clip = clip };
            }).ToArray() }).ToArray();
            bank.manners = Manners.Select(m => new TalkManner { topic = m.Item1, weight = m.Item2, chance = m.Item3, rest = m.Item4, fresh = m.Item5 }).ToArray();
            TalkVoice V(string name, int color, float volume) => new TalkVoice { name = name, color = Hex(color), volume = volume };
            bank.voices = new[] { V("Hero", 0xFFD23A, 1f), V("Police", 0x7FC4FF, 1f), V("Chai wala", 0xFFB067, 0.95f), V("Phal wala", 0xA6E36B, 0.95f), V("Rickshaw", 0x6FE0C8, 0.95f), V("Uncle", 0xE8E0D0, 0.95f), V("Aunty", 0xFFA6C9, 0.95f) };
            EditorUtility.SetDirty(bank); if (silent > 0) Debug.LogWarning($"{silent} lines have no voice yet: they are shown as words only."); return bank;
        }

        /// <summary>A recording may be wav, ogg or mp3, under the name of the line.</summary>
        static AudioClip VoiceClip(string id)
        {
            string path = new[] { ".ogg", ".mp3", ".wav" }.Select(e => Voices + id + e).FirstOrDefault(File.Exists); if (path == null) return null;
            if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path); var s = imp.defaultSampleSettings;
            // Small in memory, opened when spoken: about a hundred clips would otherwise take many megabytes on a phone.
            if (s.loadType != AudioClipLoadType.CompressedInMemory || !imp.forceToMono || !s.preloadAudioData) { s.loadType = AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f; s.preloadAudioData = true; imp.forceToMono = true; imp.defaultSampleSettings = s; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static void BuildTalk(GameObject systems, GameFlow flow, RunnerMotor motor, ObstacleField field, PickupField pickups, RunnerPowers powers, PoliceChaser police, WeatherDirector weather, AudioDirector sound)
        {
            var talk = systems.AddComponent<TalkDirector>(); Wire(talk, ("bank", Talks()), ("flow", flow), ("motor", motor), ("obstacles", field), ("pickups", pickups), ("powers", powers), ("police", police), ("weather", weather)); Wire(sound, ("talk", talk));
            var ui = UnityEngine.Object.FindAnyObjectByType<RunHud>(FindObjectsInactive.Include).transform; Vector2 low = new Vector2(0.5f, 0f), mid = Vector2.one * 0.5f;
            RectTransform Rect(string n, Transform parent, Vector2 anchor, Vector2 size) { var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.sizeDelta = size; return r; }
            var safe = Rect("Subtitles", ui, mid, Vector2.zero); safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.gameObject.AddComponent<SafeArea>(); var group = safe.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = group.interactable = false; group.alpha = 0f;
            var plate = Rect("Plate", safe, low, new Vector2(700f, 74f)); plate.anchoredPosition = new Vector2(0f, 26f); var back = plate.gameObject.AddComponent<Image>(); back.sprite = Sprite("plate"); back.type = Image.Type.Sliced; back.color = new Color(0.03f, 0.06f, 0.05f, 0.74f); back.raycastTarget = false; back.pixelsPerUnitMultiplier = 1.3f;
            var words = Rect("Words", plate, mid, new Vector2(900f, 60f)).gameObject.AddComponent<Text>(); words.font = AssetDatabase.LoadAssetAtPath<Font>(Ui + "LilitaOne-Regular.ttf"); words.fontSize = 38; words.color = Color.white; words.alignment = TextAnchor.MiddleCenter; words.supportRichText = true; words.raycastTarget = false; words.horizontalOverflow = HorizontalWrapMode.Overflow; words.verticalOverflow = VerticalWrapMode.Overflow;
            Wire(ui.gameObject.AddComponent<Subtitles>(), ("talk", talk), ("flow", flow), ("plate", plate), ("group", group), ("words", words));
        }

        /// <summary>Only the lines and voices again, after changing talk.py or adding recordings.</summary>
        [MenuItem("Neon Dash/Refresh Dialogue")]
        public static string RefreshTalks() { AssetDatabase.Refresh(); var b = Talks(); AssetDatabase.SaveAssets(); return $"{b.talks.Length} talks, {b.talks.Sum(t => t.lines.Length)} lines, {b.talks.Sum(t => t.lines.Count(l => l.clip != null))} with a voice"; }
    }
}
