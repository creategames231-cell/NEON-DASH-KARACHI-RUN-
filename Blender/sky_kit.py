"""Far Karachi skyline, smoke puffs and cloud noise.  blender -b --factory-startup -P Blender/sky_kit.py -- <skyline|puffs|noise|all> [quick]
Skyline.png: 180 degrees round (it fits itself when repeated), -1.5 to 21 degrees high. Colour = the lit buildings, alpha = how much of them comes through the haze.
Puffs.png: 2 x 2 puffs of real smoke volume. CloudNoise.png: repeats in both directions; R = heaps, G = fine detail, B = where clouds are."""
import bpy, sys, os, math, random, tempfile
import numpy as np
args = sys.argv[sys.argv.index("--") + 1:]; what, quick = args[0], "quick" in args
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets/NeonDash/Art/Karachi/Textures/"); TMP = tempfile.mkdtemp()

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.device = 'CPU'; s.cycles.use_denoising = False; s.render.film_transparent = True
    s.view_settings.view_transform = 'Standard'; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'; w = bpy.data.worlds.new("W"); s.world = w; w.use_nodes = True; return s
def sky(s, col, k): b = next(n for n in s.world.node_tree.nodes if n.type == 'BACKGROUND'); b.inputs[0].default_value = (*col, 1); b.inputs[1].default_value = k
def sun(rot, k, col): l = bpy.data.lights.new("Sun", 'SUN'); l.energy = k; l.color = col; l.angle = .02; o = bpy.data.objects.new("Sun", l); o.rotation_euler = rot; bpy.context.collection.objects.link(o)
def render(s, name): s.render.filepath = TMP + "/" + name + ".png"; bpy.ops.render.render(write_still=True); return read(s.render.filepath)
def read(p): i = bpy.data.images.load(p); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; a = np.empty(len(i.pixels), np.float32); i.pixels.foreach_get(a); return a.reshape(i.size[1], i.size[0], 4)
def write(name, a):
    i = bpy.data.images.new(name, a.shape[1], a.shape[0], alpha=True); i.colorspace_settings.name = 'Non-Color'; i.alpha_mode = 'CHANNEL_PACKED'; i.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel()); i.filepath_raw = OUT + name + ".png"; i.file_format = 'PNG'; i.save(); print("wrote", name, a.shape)

# ---------------------------------------------------------------- skyline
def skyline():
    s = clear(); rnd = random.Random(5); verts, faces, mats = [], [], []
    def mat(name, col, win=None, step=(3.4, 3.2), glass=False):
        m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = .25 if glass else .9
        if win is None: b.inputs['Base Color'].default_value = (*col, 1); return m
        # rows of windows, worked out from the place on the wall: across (x + y) and up (z)
        N = t.nodes.new; L = t.links.new; g = N('ShaderNodeNewGeometry'); x = N('ShaderNodeSeparateXYZ'); L(g.outputs['Position'], x.inputs[0])
        def M(op, a, c): n = N('ShaderNodeMath'); n.operation = op; [L(v, n.inputs[i]) if hasattr(v, 'links') else setattr(n.inputs[i], 'default_value', v) for i, v in enumerate((a, c))]; return n.outputs[0]
        def band(v, size, share): return M('LESS_THAN', M('FRACT', M('DIVIDE', v, size), 0), share)
        both = M('MULTIPLY', band(M('ADD', x.outputs[0], x.outputs[1]), step[0], .55), band(x.outputs[2], step[1], .5)); mix = N('ShaderNodeMix'); mix.data_type = 'RGBA'; L(both, mix.inputs['Factor'])
        c = [i for i in mix.inputs if i.type == 'RGBA']; c[0].default_value = (*col, 1); c[1].default_value = (*win, 1); L(next(o for o in mix.outputs if o.type == 'RGBA'), b.inputs['Base Color']); return m
    dark = (.05, .06, .08)
    M = [mat("a", (.62, .54, .42), dark), mat("b", (.55, .50, .46), dark), mat("c", (.70, .66, .58), dark, (4.2, 3.4)), mat("d", (.46, .36, .28), dark), mat("e", (.60, .58, .56), (.16, .12, .10), (5.5, 3.0)),
         mat("white", (.82, .80, .76)), mat("tower", (.58, .50, .40), (.07, .08, .09), (2.6, 90)), mat("glass", (.20, .28, .34), (.10, .15, .20), (4, 4), True), mat("steel", (.45, .30, .12)), mat("tank", (.16, .22, .30))]
    def solid(vs, fs, m): k = len(verts); verts.extend(vs); faces.extend([tuple(k + i for i in f) for f in fs]); mats.extend([m] * len(fs))
    def spin(p, at, yaw): c, n = math.cos(yaw), math.sin(yaw); return (at[0] + p[0] * c - p[1] * n, at[1] + p[0] * n + p[1] * c, p[2])
    def box(at, w, d, z0, z1, m, yaw=0., off=(0, 0), taper=1.):
        v = [spin((off[0] + a * w / 2 * k, off[1] + b * d / 2 * k, z), at, yaw) for z, k in ((z0, 1), (z1, taper)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        solid(v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)], m)
    def lathe(at, prof, m, n=20, off=(0, 0), yaw=0.):
        v = [spin((off[0] + r * math.cos(i * math.tau / n), off[1] + r * math.sin(i * math.tau / n), z), at, yaw) for r, z in prof for i in range(n)]
        solid(v, [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i) for a in range(len(prof) - 1) for i in range(n)], m)
    def dome(at, r, z, m, off=(0, 0), yaw=0., fat=1.05): lathe(at, [(r * .95, z)] + [(r * fat * math.cos(a) if a < 1.5 else .02, z + r * .15 + r * 1.15 * math.sin(a)) for a in np.linspace(0, 1.571, 9)], m, off=off, yaw=yaw)
    def minaret(at, h, m, off=(0, 0), yaw=0.): r = h * .035; lathe(at, [(r * 1.25, 0), (r, h * .3), (r, h * .62), (r * 1.8, h * .64), (r * 1.8, h * .66), (r * .9, h * .66), (r * .85, h * .84), (r * 1.6, h * .855), (r * 1.6, h * .87), (r * .8, h * .87), (r * .75, h * .92), (.02, h)], m, 12, off, yaw)
    def place(az, far): a = math.radians(az); return (math.sin(a) * far, math.cos(a) * far), -a
    def flats(az, far, h):
        at, yaw = place(az, far); w, d = rnd.uniform(16, 34), rnd.uniform(14, 24); yaw += rnd.uniform(-.5, .5); m = rnd.choice([0, 0, 1, 1, 2, 3, 4]); box(at, w, d, -5, h, m, yaw)
        if h > 20:
            box(at, w * .28, d * .5, h, h + rnd.uniform(3, 5), m, yaw, (w * rnd.uniform(-.3, .3), 0))                                           # stair head
            for _ in range(rnd.randint(1, 3)): o = (w * rnd.uniform(-.4, .4), d * rnd.uniform(-.3, .3)); box(at, 2.6, 2.6, h + .8, h + 3, 9, yaw, o)      # water tanks
            if rnd.random() < .35: box(at, .5, .5, h, h + rnd.uniform(8, 16), 8, yaw, (w * .2, 0))                                              # mast
    def crane(az, far, h):
        at, yaw = place(az, far); box(at, 2.4, 2.4, 0, h, 8, yaw); box(at, h * .8, 1.6, h, h + 2, 8, yaw, (h * .22, 0)); box(at, 1.2, 1.2, h, h + 9, 8, yaw); box(at, 5, 3, h - 3, h, 3, yaw, (-h * .16, 0)); box(at, 30, 24, 0, h * .72, 4, yaw, (22, 14))
    def icon(az, far):        # two tall glass and stone towers, like the one at Clifton
        at, yaw = place(az, far); yaw += .35; box(at, 90, 50, 0, 32, 2, yaw)
        for o, h, w in ((-20, 262, 34), (23, 158, 28)): box(at, w, 30, 30, h * .86, 7, yaw, (o, 0)); box(at, w * .32, 33, 30, h * .93, 2, yaw, (o, 0)); box(at, w * .8, 26, h * .86, h, 7, yaw, (o, 0), .55); box(at, 1.2, 1.2, h, h + 26 * (h > 200), 8, yaw, (o, 0))
    def bank(az, far):        # the round ribbed bank tower of I. I. Chundrigar Road
        at, yaw = place(az, far); box(at, 62, 50, 0, 14, 2, yaw); n = 28
        lathe(at, [(17, 12), (17, 92), (19, 93), (19, 99), (12, 99), (12, 106), (.1, 106)], 6, n)
        for i in range(n): a = i * math.tau / n; box(at, 1.1, 1.6, 12, 95, 5, a, (17.6, 0))
    def mosque(az, far, k=1.):
        at, yaw = place(az, far); box(at, 46 * k, 34 * k, 0, 17 * k, 5, yaw); dome(at, 12 * k, 17 * k, 5, yaw=yaw)
        for x in (-16, 16): dome(at, 5 * k, 17 * k, 5, (x * k, 0), yaw)
        for x in (-25, 25): minaret(at, 58 * k, 5, (x * k, -14 * k), yaw)
    def mazar(az, far): at, yaw = place(az, far); box(at, 90, 90, 0, 8, 5, yaw); box(at, 46, 46, 8, 38, 5, yaw, taper=.86); dome(at, 17, 38, 5, yaw=yaw, fat=1.08)
    # near the middle only what the gap at the end of the street can show; the street hides the rest up to about 5 degrees
    icon(-2.9, 1250); bank(3.4, 620); mosque(.7, 560, 1.15); crane(-6.2, 700, 92); mazar(-14, 900); bank(38, 700); mosque(24, 480); mosque(-33, 520); icon(-52, 1500); crane(15, 620, 84); crane(-64, 600, 80); mosque(66, 600)
    for far, lo, hi, step in ((2100, 40, 150, 1.15), (1450, 30, 120, 1.5), (950, 24, 92, 1.9), (620, 18, 58, 2.5), (420, 12, 34, 3.4)):
        az = -88.
        while az < 88:
            if far < 700 and -1.9 < az < 3.3: az = 3.4 if far < 500 else 5.2      # the mosque and the bank tower stand free
            flats(az, far * rnd.uniform(.9, 1.12), lo + (hi - lo) * rnd.random() ** 2.2); az += step * rnd.uniform(.6, 1.4)
    me = bpy.data.meshes.new("City"); me.from_pydata(verts, [], faces); [me.materials.append(m) for m in M]; me.polygons.foreach_set("material_index", mats); me.update(); city = bpy.data.objects.new("City", me); bpy.context.collection.objects.link(city)
    # the same light as in the game: the sun high behind the runner's left shoulder
    sun((math.radians(46), 0, math.radians(-38)), 3.1, (1, .87, .70)); sky(s, (.62, .74, .90), .75)
    c = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", c); cam.location = (0, 0, 3); cam.rotation_euler = (math.pi / 2, 0, 0); bpy.context.collection.objects.link(cam); s.camera = cam; c.type = 'PANO'; c.clip_end = 9000; c.clip_start = .1
    p = c if hasattr(c, 'panorama_type') else c.cycles; p.panorama_type = 'EQUIRECTANGULAR'; p.longitude_min, p.longitude_max = -math.pi / 2, math.pi / 2; p.latitude_min, p.latitude_max = math.radians(-1.5), math.radians(21)
    s.render.resolution_x, s.render.resolution_y = (2048, 256) if quick else (4096, 512); s.cycles.samples = 12 if quick else 40; s.cycles.max_bounces = 3
    a = render(s, "city")
    far = bpy.data.materials.new("Far"); far.use_nodes = True; t = far.node_tree; t.nodes.clear(); o = t.nodes.new('ShaderNodeOutputMaterial'); e = t.nodes.new('ShaderNodeEmission'); cd = t.nodes.new('ShaderNodeCameraData'); dv = t.nodes.new('ShaderNodeMath'); dv.operation = 'DIVIDE'; dv.inputs[1].default_value = 2600
    t.links.new(cd.outputs['View Distance'], dv.inputs[0]); t.links.new(dv.outputs[0], e.inputs[0]); t.links.new(e.outputs[0], o.inputs[0])
    bpy.context.view_layer.material_override = far; s.cycles.samples = 8; e = render(s, "far")[..., 0]; dist = np.where(e <= .04045, e / 12.92, ((e + .055) / 1.055) ** 2.4) * 2600
    out = a.copy(); out[..., 3] = a[..., 3] * np.clip(np.exp(-dist / 1150) * 1.05, .2, .8)
    # the empty sky takes the colour of what is next to it, so that no dark line shows round the roofs
    rgb, have = a[..., :3] * (a[..., 3:] > .5), (a[..., 3] > .5).astype(np.float32)
    for _ in range(6):
        add = sum(np.roll(rgb, r, (0, 1)) for r in ((1, 0), (-1, 0), (0, 1), (0, -1))); n = sum(np.roll(have, r, (0, 1)) for r in ((1, 0), (-1, 0), (0, 1), (0, -1))); new = (have == 0) & (n > 0); rgb[new] = add[new] / n[new][:, None]; have[new] = 1
    mean = a[..., :3][a[..., 3] > .9].mean(0); rgb[have == 0] = mean; out[..., :3] = rgb; out[0] = out[1]; write("Skyline", out); print("mean", mean, "distance", dist[a[..., 3] > .9].min(), dist.max())
    p2 = np.ones_like(out); haze = np.array([.85, .80, .72]); p2[..., :3] = haze * (1 - out[..., 3:]) + out[..., :3] * out[..., 3:]; i = bpy.data.images.new("look", out.shape[1], out.shape[0]); i.colorspace_settings.name = 'Non-Color'; i.pixels.foreach_set(p2.astype(np.float32).ravel()); i.filepath_raw = os.path.join(os.path.dirname(OUT), "../../../../../Screenshots/skyline_look.png"); i.file_format = 'PNG'; i.save()

# ---------------------------------------------------------------- smoke
def puffs():
    s = clear(); sun((math.radians(38), math.radians(-28), 0), 5.5, (1, .96, .9)); sky(s, (.75, .85, 1), .9)
    for k in range(4):
        bpy.ops.mesh.primitive_cube_add(size=2, location=((k % 2) * 2 - 1, (k // 2) * 2 - 1, 0)); o = bpy.context.object; m = bpy.data.materials.new(f"Smoke{k}"); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); N, L = t.nodes.new, t.links.new
        out = N('ShaderNodeOutputMaterial'); v = N('ShaderNodeVolumePrincipled'); v.inputs['Color'].default_value = (.93, .93, .93, 1); v.inputs['Anisotropy'].default_value = .2; L(v.outputs[0], out.inputs['Volume'])
        tc = N('ShaderNodeTexCoord'); ln = N('ShaderNodeVectorMath'); ln.operation = 'LENGTH'; L(tc.outputs['Object'], ln.inputs[0]); n = N('ShaderNodeTexNoise'); n.noise_dimensions = '4D'; n.inputs['W'].default_value = k * 7.3 + 1; n.inputs['Scale'].default_value = 1.9; n.inputs['Detail'].default_value = 5; n.inputs['Roughness'].default_value = .58; L(tc.outputs['Object'], n.inputs['Vector'])
        # thick in the middle, torn by the noise at the rim, nothing at the edge of the picture
        f = lambda op, a, b: (lambda x: ([L(q, x.inputs[i]) if hasattr(q, 'links') else setattr(x.inputs[i], 'default_value', q) for i, q in enumerate((a, b))], setattr(x, 'operation', op), x.outputs[0])[2])(N('ShaderNodeMath'))
        noise = next(q for q in n.outputs if q.type == 'VALUE'); body = f('SUBTRACT', f('MULTIPLY', f('SUBTRACT', noise, .5), 2.4), f('SUBTRACT', f('MULTIPLY', ln.outputs['Value'], 1.25), .62)); rim = f('SUBTRACT', .97, ln.outputs['Value'])
        L(f('MULTIPLY', f('MAXIMUM', f('MINIMUM', f('MULTIPLY', body, 9), f('MULTIPLY', rim, 14)), 0), 1), v.inputs['Density']); o.data.materials.append(m)
    c = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", c); cam.location = (0, 0, 8); bpy.context.collection.objects.link(cam); s.camera = cam; c.type = 'ORTHO'; c.ortho_scale = 4
    s.render.resolution_x = s.render.resolution_y = 128 if quick else 512; s.cycles.samples = 24 if quick else 64; s.cycles.volume_bounces = 2; a = render(s, "puffs")
    a[..., 3] = np.clip((a[..., 3] - .02) / .96, 0, 1); g = a[..., :3].mean(-1, keepdims=True); full = a[..., 3] > .15; a[..., :3] = a[..., :3] * .4 + g * .6; a[~full, :3] = a[full, :3].mean(0); a[..., :3] *= .92 / np.percentile(a[full, :3], 97); print("alpha mean", a[..., 3].mean(), "max", a[..., 3].max()); write("Puffs", a)

# ---------------------------------------------------------------- clouds
def noise():
    n = 512; r = np.random.default_rng(11); y, x = np.mgrid[0:n, 0:n] / n
    def value(k):        # smooth noise with k cells, repeating
        g = r.random((k, k)); fx, fy = x * k, y * k; i, j = fx.astype(int), fy.astype(int); u, v = fx - i, fy - j; u, v = u * u * u * (u * (u * 6 - 15) + 10), v * v * v * (v * (v * 6 - 15) + 10)
        return (g[j % k, i % k] * (1 - u) + g[j % k, (i + 1) % k] * u) * (1 - v) + (g[(j + 1) % k, i % k] * (1 - u) + g[(j + 1) % k, (i + 1) % k] * u) * v
    def heaps(k):        # 1 in the middle of each round heap, 0 between them
        p = r.random((k, k, 2)); best = np.full((n, n), 9.); i, j = (x * k).astype(int), (y * k).astype(int)
        for a in (-1, 0, 1):
            for b in (-1, 0, 1): q = p[(j + b) % k, (i + a) % k]; best = np.minimum(best, np.hypot(x * k - i - a - q[..., 0], y * k - j - b - q[..., 1]))
        return 1 - np.clip(best, 0, 1)
    fbm = lambda k, o: sum(value(k * 2 ** i) * .5 ** i for i in range(o)) / sum(.5 ** i for i in range(o)); even = lambda a: np.argsort(np.argsort(a.ravel())).reshape(n, n) / (n * n - 1.)      # every brightness equally often, so 'half the sky' means half
    R = even(.55 * fbm(5, 5) + .45 * (heaps(7) * .6 + heaps(15) * .28 + heaps(31) * .12)); G = even(.5 * fbm(16, 4) + .5 * (heaps(28) * .65 + heaps(60) * .35)); B = even(fbm(3, 3)); write("CloudNoise", np.dstack((R, G, B, np.ones_like(R))))

for name in (("noise", "puffs", "skyline") if what == "all" else (what,)): globals()[name]()
