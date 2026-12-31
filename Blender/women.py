"""NEON DASH: KARACHI RUN - four women for the pavements: two with a dupatta over the head, one in abaya and hijab, one with a plait.
Heads: MPFB / MakeHuman CC0 bodies and skins. Clothes: re-cut from the hero's shalwar kameez, printed like lawn; scarves are draped here.
Run (needs MPFB, so no --factory-startup):  blender --background --python Blender/women.py -- <project dir> [preview prefix]
Writes Characters/Hero/ND_Woman1..4.fbx and Karachi/Textures/Women.jpg. ND_Hero.blend is only read. Vertex colours: white = suit dye, yellow = scarf dye."""
import bpy, math, os, sys, importlib, addon_utils
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from hero_realism import Head
MPFB = next(m.__name__ for m in addon_utils.modules() if m.__name__.endswith(".mpfb"))
bpy.ops.preferences.addon_enable(module=MPFB)
HS = importlib.import_module(MPFB + ".services.humanservice").HumanService
LS = importlib.import_module(MPFB + ".services.locationservice").LocationService
DATA = os.path.dirname(LS.get_user_data("clothes"))
B = "mixamorig:"
WOMEN = (dict(age=.50, race=(.30, .58, .12), weight=.45, skin="young_asian_female", tone=(.84, .82, .80), scarf="dupatta", cloth=0, hair=(.075, .058, .050)),
         dict(age=.44, race=(.22, .68, .10), weight=.42, skin="young_caucasian_female", tone=(.87, .86, .85), scarf="hijab", cloth=1, hair=None),
         dict(age=.46, race=(.34, .50, .16), weight=.40, skin="young_asian_female", tone=(.78, .75, .72), scarf="stole", cloth=0, hair=(.070, .050, .042)),
         dict(age=.74, race=(.30, .58, .12), weight=.60, skin="middleage_asian_female", tone=(.82, .79, .77), scarf="dupatta", cloth=1, hair=(.34, .32, .31)))
HEAD_UV, THROAT_UV = (.63, .14, 1.0, .84), (.12, .86, .62, 1.0)


def photo_of(name):
    d = os.path.join(DATA, "skins", name)
    return os.path.join(d, sorted((f for f in os.listdir(d) if f.lower().endswith(".png") and "thumb" not in f), key=len)[-1])


raw = []
for q in WOMEN:                                             # heads first: this needs an empty scene and the add-on
    bpy.ops.wm.read_factory_settings(use_empty=True)
    a, c, f = q["race"]
    body = HS.create_human(macro_detail_dict={'gender': 0.0, 'age': q["age"], 'muscle': .45, 'weight': q["weight"], 'proportions': .7, 'height': .5, 'cupsize': .5, 'firmness': .5,
                                              'race': {'asian': a, 'caucasian': c, 'african': f}})
    rig = HS.add_builtin_rig(body, "mixamo_unity")
    HS.add_mhclo_asset(os.path.join(DATA, "eyes/low-poly/low-poly.mhclo"), body, asset_type="Eyes", subdiv_levels=0, material_type="MAKESKIN")
    eyes = next(o for o in bpy.data.objects if o.type == 'MESH' and o is not body)
    for o in (body, eyes):
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        if o.data.shape_keys:
            bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
        for m in list(o.modifiers):
            if m.type != 'ARMATURE':
                bpy.ops.object.modifier_apply(modifier=m.name)
    r = {}
    neck = np.array(rig.matrix_world @ rig.data.bones[B + "Neck"].head_local)
    for k, o in (("body", body), ("eyes", eyes)):
        me = o.data
        me.calc_loop_triangles()
        uv = np.array([l.uv for l in me.uv_layers.active.data])
        names = {g.index: g.name for g in o.vertex_groups if g.name.startswith(B)}
        v = np.array([o.matrix_world @ x.co for x in me.vertices])
        f = np.array([list(t.vertices) for t in me.loop_triangles])
        tuv = np.array([uv[list(t.loops)] for t in me.loop_triangles])
        cu = tuv.mean(1)
        if k == "body":
            ok = ((cu[:, 0] > .63) & (cu[:, 1] > .14) & (cu[:, 1] < .84) | (cu[:, 1] > .86) & (cu[:, 0] > .12) & (cu[:, 0] < .62)) & (v[f].mean(1)[:, 2] > neck[2] - .035) & (np.abs(v[f].mean(1)[:, 0]) < .11)
            f, tuv = f[ok], tuv[ok]
        used = np.unique(f)
        ix = np.zeros(len(v), int)
        ix[used] = np.arange(len(used))
        r[k] = (v[used], np.array([x.normal for x in me.vertices])[used], ix[f], tuv, [[(names[g.group], g.weight) for g in me.vertices[i].groups if g.group in names] for i in used])
    V = r["body"][0]
    mid = V[(np.abs(V[:, 0]) < .012) & (V[:, 2] > r["eyes"][0][:, 2].min() - .09) & (V[:, 2] < r["eyes"][0][:, 2].min())]

    class Fake:                                             # what Head() needs to see of an object
        def __init__(self, v):
            self.matrix_world = 1
            self.data = type("d", (), {"vertices": [type("p", (), {"co": _Co(x)}) for x in v]})

    class _Co(tuple):
        def __rmatmul__(self, m):
            return tuple(self)
    r["nose"] = mid[np.argmin(mid[:, 1])]
    r["hd"] = Head(Fake(V), Fake(r["eyes"][0]), r["nose"])
    r["neck"] = neck
    raw.append(r)

ARGS = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ARGS[0], "Blender/ND_Hero.blend"))
_src = open(os.path.join(HERE, "pedestrians.py"), encoding="utf-8").read()
exec(_src[:_src.index("face = reduce(body")].replace('"cloth0": (0', '"scarf": (1792, 1792, 256, 128), "cloth0": (0'))     # helpers: Part, read, reduce, raster, bleed, noise...
exec(_src[_src.index("# ------------------------------------------------------------------ the four men"):_src.index("def shape(v, q)")])                  # into()
OUT = os.path.join(PROJECT, "Assets/NeonDash/Art/Karachi/Textures/Women.jpg")
exec(_src[_src.index("bone = lambda n"):_src.index("cloth = reduce(outer")])                                            # bone(), outer()
scene = bpy.context.scene
sheet = np.zeros((T, T, 3), np.float32)


def put(cell, img):
    cx, cy, w, h = CELL[cell]
    sheet[T - cy - h:T - cy, cx:cx + w] = np.clip(img, 0, 1)


def part(v, f, uv, w, n=None):
    p = Part()
    p.v, p.f, p.uv, p.w = np.asarray(v, float), np.asarray(f, int), np.asarray(uv, float), w
    if n is None:
        fn = np.cross(p.v[p.f[:, 1]] - p.v[p.f[:, 0]], p.v[p.f[:, 2]] - p.v[p.f[:, 0]])
        n = np.zeros_like(p.v)
        for k in range(3):
            np.add.at(n, p.f[:, k], fn)
        n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
    p.n = n
    return p


# ------------------------------------------------------------------ narrower shoulders: bones and clothes move together
SHIFT, neck0 = .026, bone("Neck")
s0, h0 = bone("LeftArm"), bone("LeftHand")
ax0 = (h0 - s0) / np.linalg.norm(h0 - s0)
bpy.ops.object.select_all(action='DESELECT')
rig.hide_set(False)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for b in rig.data.edit_bones:
    for s, nm in ((1, "Left"), (-1, "Right")):
        n = b.name.replace(P, "")
        if n == nm + "Shoulder":
            b.tail.x -= s * SHIFT
        elif n.startswith((nm + "Arm", nm + "ForeArm", nm + "Hand")):
            b.use_connect = False
            b.head.x -= s * SHIFT
            b.tail.x -= s * SHIFT
bpy.ops.object.mode_set(mode='OBJECT')
ARMS = ("Arm", "ForeArm")
armw = lambda p: np.array([sum(w for n, w in ws if n.endswith(ARMS) or "Hand" in n) for ws in p.w])
legw = lambda p: np.array([sum(w for n, w in ws if "Leg" in n or "Foot" in n) for ws in p.w])


def slim(p, k):
    """Arms: towards the body and thinner around their own axis."""
    a, s = armw(p), np.where(p.v[:, 0] > 0, 1, -1)
    m = p.v * np.stack([s, np.ones(len(s)), np.ones(len(s))], 1)
    r = m - s0
    along = (r @ ax0)[:, None] * ax0
    m = s0 + along + (r - along) * (1 - (1 - k) * a)[:, None]
    m[:, 0] -= SHIFT * a
    return m * np.stack([s, np.ones(len(s)), np.ones(len(s))], 1)


hands = reduce(body_ := D["Hero_Body"], .055, lambda c: c[0] > .55 and c[1] > .205)
hands.v = slim(hands, .84)
shoes = reduce(D["Hero_Shoes"], .09)
fine = outer(read(D["Hero_Clothes"]))
cloth = reduce(fine, .15)
arm, leg = armw(cloth), legw(cloth)
v = slim(cloth, .84)
body_part = (1 - arm) * (1 - np.clip(leg * 1.5, 0, 1))
z = v[:, 2]
v[:, 0] *= 1 - body_part * np.interp(z, [.60, .88, .97, 1.10, 1.22, 1.34, 1.46], [.0, .0, .02, .16, .12, .08, .10])
v[:, 1] = -.02 + (v[:, 1] + .02) * (1 - body_part * np.interp(z, [.88, 1.0, 1.10, 1.2, 1.4], [0, .04, .14, .06, 0]))
bust = bell((np.abs(v[:, 0]) - .068) ** 2 + (z - 1.265) ** 2, .055) * body_part * (cloth.n[:, 1] < .1)
v[:, 1] -= .030 * bust
cloth.v = v
long_ = v.copy()                                            # the abaya: the same cut down to the ankles
sk = np.array([sum(w for n, w in ws if n.startswith("Skirt") or n.endswith("Hips")) for ws in cloth.w]) * (leg < .2)
hem = v[(sk > .5)][:, 2].min()
low = step(1.02, .98, z) * (sk > .3)
long_[:, 2] = np.where(low > 0, 1.0 - (1.0 - z) * (1 + low * ((1 - .075) / (1 - hem) - 1)), z)
o = cloth.ob
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=.006, area_weight=.3)
bpy.ops.object.mode_set(mode='OBJECT')
cloth.uv = read(o).uv

# ------------------------------------------------------------------ lawn prints, embroidered borders
W, H = CELL["cloth0"][2:]
att, ok = raster(cloth.uv, np.concatenate([cloth.v, cloth.n, arm[:, None], leg[:, None]], 1)[cloth.f], W, H)
X, Y, Z, NY, ARM, LEG = (att[..., i].astype(float) for i in (0, 1, 2, 4, 6, 7))
s1 = s0 - (SHIFT, 0, 0)
along = (np.stack([np.abs(X), Y, Z], -1) - s1) @ ax0
wrist = np.linalg.norm(h0 - s0)
th, thl = np.arctan2(X, -(Y + .02)), np.arctan2(np.abs(X) - .1, -Y) + (X > 0) * 1.7


def waves(a, b, ks, seed):
    r = np.random.default_rng(seed)
    return sum(np.sin(k * a + r.uniform(0, 6.3) + 1.5 * np.sin(b * r.uniform(5, 11) + r.uniform(0, 6.3))) for k in ks) / math.sqrt(len(ks))


f = ARM * waves(along * 40, th, (1, 1.7, 2.9), 3) * .6 + (1 - ARM) * (LEG * waves(thl, Z, (6, 9, 14), 2) + (1 - LEG) * waves(th, Z, (7, 11, 17), 1) * (.25 + .7 * step(1.1, .92, Z)))
shade = (.90 + .05 * f - .10 * np.clip(f - .55, 0, 1.4) ** 1.5) * (1 + .015 * noise(H, W, 1, 1))
motif, leaf = np.zeros((H, W)), np.zeros((H, W))
gy, gx = np.mgrid[0:H, 0:W].astype(float)
for cy in range(12, H, 34):                                 # scattered five-petal flowers, two leaves each
    for cx in range(12, W, 34):
        x0, y0, r0, a0 = cx + rng.uniform(-9, 9) + (cy // 34 % 2) * 17, cy + rng.uniform(-9, 9), rng.uniform(6, 10.5), rng.uniform(0, 6.3)
        ya, yb, xa, xb = max(0, int(y0) - 22), min(H, int(y0) + 22), max(0, int(x0) - 22), min(W, int(x0) + 22)
        if xb <= xa or yb <= ya:
            continue
        dx, dy = gx[ya:yb, xa:xb] - x0, gy[ya:yb, xa:xb] - y0
        r, a = np.hypot(dx, dy), np.arctan2(dy, dx) + a0
        motif[ya:yb, xa:xb] = np.maximum(motif[ya:yb, xa:xb], np.clip(r0 * (.62 + .38 * np.cos(5 * a)) - r + .8, 0, 1) * (r > r0 * .22))
        for s in (0, 2.4):
            lx, ly = dx - 14 * math.cos(s - a0), dy - 14 * math.sin(s - a0)
            c_, s_ = math.cos(s - a0), math.sin(s - a0)
            leaf[ya:yb, xa:xb] = np.maximum(leaf[ya:yb, xa:xb], np.clip(1.5 - ((lx * c_ + ly * s_) / 6) ** 2 - ((ly * c_ - lx * s_) / 2.4) ** 2, 0, 1))
hemd = np.where(ARM > .5, wrist * .93 - along, np.where(LEG > .4, Z - .13, Z - hem))         # distance from the edge of the cloth
band = step(.052, .048, hemd) * ((ARM > .5) | (LEG < .4) | (Z < .2))
ang = np.where(ARM > .5, th * 9, np.where(LEG > .4, thl * 8, th * 22))
work = np.clip(1.4 * np.cos(ang) * np.cos((hemd - .025) * 120) + .15, 0, 1) + (np.abs(hemd - .046) < .0025) + (np.abs(hemd - .006) < .003)
yoke = (ARM < .5) * (LEG < .4) * (NY < -.1) * step(.055, .050, np.abs(X)) * step(1.19, 1.20, Z)
stitch = np.clip(1.5 * np.cos(X * 210) * np.cos(Z * 210), 0, 1) + (np.abs(np.abs(X) - .048) < .003)
gold = np.array((1.0, .86, .52))


def dyed(base, flowers, leaves):
    g = np.repeat((base * np.ones((H, W)))[..., None], 3, 2)
    g = g * (1 - motif[..., None] * flowers) + np.array((1, .97, .92)) * motif[..., None] * flowers
    g = g * (1 - leaf[..., None] * leaves) + np.array((.42, .50, .40)) * leaf[..., None] * leaves
    for zone, thread in ((band, work), (yoke, stitch)):
        k = np.clip(zone * .85, 0, 1)[..., None]
        t = np.clip(thread, 0, 1)[..., None]
        g = g * (1 - k) + (g * .74 * (1 - t) + gold * t) * k
    return bleed((g * shade[..., None]).astype(np.float32), ok)



put("cloth0", dyed(.60, np.where(LEG > .4, 0, 1)[..., None] * 1.0, np.where(LEG > .4, 0, .8)[..., None]))
put("cloth1", dyed(.74, 0, 0))

# ------------------------------------------------------------------ small cells
skin = picture("Hero_Skin")[..., :3]
put("hand", area(skin, .56, .605, .99, .99, *CELL["hand"][2:]) * (1.05, 1.06, 1.08))
w, h = CELL["hair"][2:]
put("hair", np.array((.30, .30, .30)) * (1 + .30 * noise(h, w, 26, 0) + .16 * noise(h, w, 8, 1))[..., None])
im = bpy.data.images.load(os.path.join(DATA, "eyes/materials/brown_eye.png"))
e = np.empty(im.size[0] * im.size[1] * 4, np.float32)
im.pixels.foreach_get(e)
e = area(e.reshape(im.size[1], im.size[0], 4)[..., :3], 0, 0, 1, 1, 128, 128)
grey = e.mean(2, keepdims=True)
put("eye", np.where(grey > .45, grey * 1.12, grey * .55 + e * (.40, .62, .75)))
w, h = CELL["scarf"][2:]
sy, sx = np.mgrid[0:h, 0:w].astype(float)
dots = ((sx % 16 - 8) ** 2 + ((sy + (sx // 16 % 2) * 8) % 16 - 8) ** 2) < 3
g = (.80 + .05 * np.sin(sx * math.pi / 16 + .8 * np.sin(sy / 14)) + .03 * noise(h, w, 2, 1))[..., None] * np.ones(3)
g = np.where(dots[..., None], (.97, .93, .84), g)
g = np.where(((sy < 9) & ((sy < 2) | (sy > 6) | (sx % 8 < 4)))[..., None], gold, g)       # row 0 is the lower edge
put("scarf", g)
put("shoe", np.array((.42, .27, .17)) * (.7 + .5 * area(picture("Hero_Shoes")[..., :3], 0, 0, 1, 1, 384, 128).mean(2, keepdims=True)))

# ------------------------------------------------------------------ faces
W, H = CELL["face0"][2:]


for i, (q, r) in enumerate(zip(WOMEN, raw)):
    off = neck0 - r["neck"]
    v, n, f, uv, ws = r["body"]
    ws = [[(b, w) for b, w in x if b in rig.data.bones] or [(P + "Neck", 1.0)] for x in ws]
    r["ws"] = ws
    nz = r["nose"]
    wide, jaw, eye = ((-.01, -.05, .05), (-.03, -.09, .08), (.01, -.07, .07), (.02, .0, .02))[i]
    for k_ in ("body", "eyes"):
        x_ = r[k_][0]
        hold = step(nz[2] - .115, nz[2] - .07, x_[:, 2])
        x_[:, 0] *= 1 + hold * (wide + jaw * step(nz[2] + .01, nz[2] - .05, x_[:, 2]))
        d_ = bell((x_ - nz) ** 2 @ np.ones(3), .013)
        x_[:, 0] *= 1 - .16 * d_
        x_[:, 1] += .0025 * d_
        c_ = np.array((r["hd"].ex * (1 + wide), r["hd"].ey, r["hd"].ez))
        m_ = np.where(x_[:, 0] > 0, 1, -1)[:, None] * (1, 0, 0) + np.array((0, 1, 1))
        l_ = x_ * m_ - c_
        x_ += m_ * l_ * (1, 0, 1) * (eye * bell((l_ * (1, .5, 1)) ** 2 @ np.ones(3), .016))[:, None]
    hd, nose = r["hd"], r["nose"]
    src = bpy.data.images.load(photo_of(q["skin"]))
    a = np.empty(src.size[0] * src.size[1] * 4, np.float32)
    src.pixels.foreach_get(a)
    a = a.reshape(src.size[1], src.size[0], 4)[..., :3]
    isface = uv.mean(1)[:, 0] > .625
    pos, ok = raster(fit(uv[isface], HEAD_UV), v[f[isface]], W, H)
    g = area(a, *HEAD_UV, W, H)
    x, dz, dy, up = np.abs(pos[..., 0]), pos[..., 2] - nose[2], pos[..., 1] - nose[1], pos[..., 2] - hd.ez
    cheek = ok & (np.abs(x - .036) < .010) & (np.abs(dz) < .014) & (dy < .06)
    mean = g[cheek].mean(0)
    want = np.array((.80, .60, .475))
    g = (1 + (g / mean - 1) * .85) * want
    red = (g[..., 0] - g[..., 1]) / (g[..., 0] + 1e-4)
    lip = smooth(step(np.percentile(red[cheek], 90) + .03, np.percentile(red[cheek], 90) + .10, red) * (x < .028) * (dz > -.058) * (dz < -.018) * (dy < .045), 2)[..., None]
    g = g * (1 - .7 * lip) + np.array((.60, .27, .26)) * .7 * lip
    blush = bell((x - .042) ** 2 + (dz - .004) ** 2 + (dy - .032) ** 2 * .4, .014)[..., None] * ok[..., None]
    g = g * (1 - .06 * blush * np.array((0, 1, .9)))
    ex = hd.ex
    t = (x - (ex - .019)) / .043
    bz = .0150 + .0066 * np.sin(np.clip(t / .66, 0, 1) * math.pi / 2) - .0085 * np.clip(t - .62, 0, 1) / .38
    ink = np.array((.09, .065, .05)) if q["age"] < .6 else np.array((.30, .27, .25))
    brow = ok * step(1.25, .5, np.abs(up - bz) / np.interp(t, [0, .12, .5, .75, 1], [.0018, .0027, .0026, .0018, .0007])) * step(-.06, .06, t) * step(1.04, .9, t) * (dy < .06)
    rim = ok * bell((np.sqrt((x - ex) ** 2 * .42 + (up - .0005) ** 2) - .0070) ** 2, .0010) * step(-.001, .003, up) * (dy < .06)
    for mask, c, s in ((brow, ink, .80), (rim, np.array((.05, .035, .035)), .75)):
        k = np.clip(mask * s, 0, 1)[..., None]
        g = g * (1 - k) + c * k
    if q["hair"]:
        k = (step(.006, .020, hd.inside(pos)) * ok)[..., None]                 # scalp under the hair
        g = g * (1 - k) + np.array(q["hair"]) * .8 * k
    put(f"face{i}", bleed(g.astype(np.float32), ok))
    if i == 0:
        nk = smooth(area(a, *THROAT_UV, *CELL["neck"][2:]), 3)
        put("neck", nk / nk.mean((0, 1)) * want * .95)
    r["off"] = off

img = bpy.data.images.new("Women", T, T)
img.pixels.foreach_set(np.dstack([sheet, np.ones((T, T), np.float32)]).astype(np.float32).ravel())
scene.render.image_settings.file_format, scene.render.image_settings.quality = 'JPEG', 93
scene.view_settings.view_transform = 'Standard'
img.save_render(OUT, scene=scene)


# ------------------------------------------------------------------ hair and scarves
def plait(r):
    """A long plait down the back."""
    hd, off = r["hd"], r["off"]
    pts = []
    y0 = hd.back - .004
    for k in range(27):
        t = k / 26
        z = hd.ez - .015 - .52 * t
        y = y0 + .012 * math.sin(t * 3) + np.interp(t, [0, .18, .3, .6, 1], [-.004, -.012, .030, .062, .050])
        rr = (.027 * (1 - .55 * t)) * (1 + .20 * abs(math.sin(t * 26))) if 0 < k < 26 else .006
        pts.append((0.004 * math.sin(t * 26), y, z, rr))
    v, f, uv, ws = [], [], [], []
    m = 8
    for k, (x, y, z, rr) in enumerate(pts):
        for j in range(m):
            a = 2 * math.pi * j / m
            v.append((x + 1.15 * rr * math.cos(a), y + .8 * rr * math.sin(a), z))
            h_ = float(step(.45, .12, k / 26))
            ws.append([(P + "Head", h_), (P + "Spine2", 1 - h_)] if h_ < 1 else [(P + "Head", 1.0)])
    for k in range(26):
        for j in range(m):
            a, b, c, d = k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j
            u = lambda jj, kk: ((abs(((jj / m) * 2) % 2 - 1) * .5 + .15 * (kk % 2)), kk / 26)
            f += [(a, c, b), (a, d, c)]
            uv += [(u(j, k), u(j + 1, k + 1), u(j + 1, k)), (u(j, k), u(j, k + 1), u(j + 1, k + 1))]
    return part(v, f, uv, ws)


def drape(r, q, inner, cl):
    """Cloth hanging from head and shoulders: never narrower than the fold above it. inner: things under it on the head."""
    kind, hd, off = q["scarf"], r["hd"], r["off"]
    ez, yc = hd.ez + off[2], hd.ear_y + off[1] - .005
    vs, fs, b = [], [], 0
    for p_v, p_f in inner + ([(cl, cloth.f)] if kind != "hair" else []):
        vs.append(p_v), fs.append(p_f + b)
        b += len(p_v)
    t = BVHTree.FromPolygons(np.concatenate(vs).tolist(), np.concatenate(fs).tolist())
    crown = max(p[:, 2].max() for p, _ in inner)
    top = ez + (.082 if kind == "dupatta" else .058)            # upper end of the opening
    chin = ez - (.150 if kind == "dupatta" else .118)
    if kind == "hair":
        top = ez + .064
        zs = [crown + .012, crown + .007, crown - .004, crown - .016, crown - .030, ez + .078, ez + .068, ez + .056, ez + .030, ez + .004, ez - .018, ez - .040, ez - .062, ez - .082, ez - .100]
    elif kind == "stole":
        zs = [1.515, 1.50, 1.48, 1.455, 1.42, 1.38, 1.34, 1.29, 1.24, 1.19]
    else:
        end = 1.12 if kind == "dupatta" else 1.27
        zs = [crown + .006, crown - .004, crown - .018, top + .006, top - .008, top - .026, ez + .02, ez - .012, ez - .045, ez - .075, chin + .022, chin + .008, chin - .008]
        zs += [chin - .008 - (chin - .008 - end) * k / 8 for k in range(1, 9)]
    n, R, prev = 34, [], None
    for j, z in enumerate(zs):
        if kind == "stole":
            ph = .42 * step(1.36, 1.50, z) + .10
        elif kind == "hair":
            ph = float(np.interp(z - ez, [-.10, -.07, -.03, .02, .045, .062, .084], [1.95, 1.66, 1.40, 1.22, 1.02, .66, 0]))
        else:
            m, hh = (top + chin) / 2, (top - chin) / 2
            ph = (1.10 if kind == "dupatta" else .98) * math.sqrt(max(0, 1 - ((z - m) / hh) ** 2))
        az = ph + (2 * math.pi - 2 * ph) * np.arange(n + 1) / n
        t_ = (zs[0] - z) / (zs[0] - zs[-1]) if kind == "stole" else step(1.44, 1.12, z)
        drop = 0
        if kind == "dupatta":                                                 # longer behind, one end thrown over the left shoulder
            drop = t_ * (.17 * (1 - np.cos(az)) / 2 + .13 * np.clip(np.sin(az - .5), 0, 1) - .05)
        elif kind == "stole":                                                 # two ends hanging down in front
            drop = t_ ** 1.5 * (.42 * bell(np.arctan2(np.sin(az), np.cos(az)) ** 2, .42) + .05 * np.sin(az))
        elif kind == "hijab":
            drop = step(1.44, 1.27, z) * (.05 * np.cos(az) + .03 * np.sin(az))
        drop = drop * np.ones(n + 1)                                          # the width is measured where the cloth ends up
        rad = []
        for a, dr in zip(az, drop):
            d = Vector((math.sin(a), -math.cos(a), 0))
            cap = 1 / math.hypot(math.sin(a) / .205, math.cos(a) / .200)
            best = 0
            for dz in (-.024, -.012, 0, .012, .024):
                hit = t.ray_cast(Vector((0, yc, min(z - dr + dz, crown - .010))) + d * .6, -d, .62)[0]
                if hit:
                    best = max(best, math.hypot(hit.x, hit.y - yc))
            rad.append(min(best if best else .05, cap) + (.007 if kind == 'hair' else .009 if z > 1.5 else .024 if kind == 'stole' else .013))
        rad = np.array(rad)
        if j < 3 and kind != "stole":
            rad *= (.12, .55, .86)[j]
        inn = rad.copy()
        for _ in range(3):
            rad[1:-1] = np.maximum(inn[1:-1] * .985, (rad[:-2] + rad[1:-1] * 2 + rad[2:]) / 4)
        if prev is not None and j > 3 and kind != "hair":
            back = np.abs(np.arctan2(np.sin(az), np.cos(az)))                 # 0 in front, pi behind
            hold = np.interp(back, [.4, 1.3, 3.1], [.90, .955, .985]) if kind != "hijab" else .86
            rad = np.maximum(rad, np.interp(az, prev[0], prev[1]) * hold)
        fold = (.0035 if z > 1.5 else .0075) * step(1.70, 1.45, z)
        if kind == "hair":
            fr = np.arctan2(np.sin(az), np.cos(az))
            rad = rad + .0010 * np.sin(np.abs(fr) * 34) - .006 * bell(fr ** 2, .07) * (z > ez + .05) + .006 * step(1.2, 2.2, np.abs(fr)) * step(ez - .09, ez - .02, z)
            if ph > 0:
                rad[[0, -1]] -= .009                                          # the edge lies on the skin
            fold = 0
        rad = rad + fold * (1 + np.sin(az * 9 + z * 14 + 2 * np.sin(z * 11)) + .5 * np.sin(az * 17 - z * 23))
        prev = (az, rad)
        R.append(np.stack([np.sin(az) * rad, yc - np.cos(az) * rad, z - drop], 1))
    v = np.concatenate(R)
    f, uv = [], []
    J = len(R)
    uvp = lambda i, j: (abs(i / n * 2 - 1) if kind == "hair" else i / n, 1 - j / (J - 1))
    for j in range(J - 1):
        for i in range(n):
            a, b_, c, d = j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i
            f += [(a, c, b_), (a, d, c)]
            uv += [(uvp(i, j), uvp(i + 1, j + 1), uvp(i + 1, j)), (uvp(i, j), uvp(i, j + 1), uvp(i + 1, j + 1))]
    ct = BVHTree.FromPolygons(cl.tolist(), cloth.f.tolist())
    ws = []
    for q_ in v:
        h_ = float(step(neck0[2] + .005, neck0[2] + .075, q_[2])) if kind != "stole" else 0.0
        k = ct.find_nearest(Vector(q_))[2]
        near = cloth.w[cloth.f[k][int(np.argmin(np.linalg.norm(cl[cloth.f[k]] - q_, axis=1)))]]
        arm_ = sum(w for n_, w in near if n_.endswith(ARMS) or "Hand" in n_)
        w = {}
        for n_, x_ in near:                                        # half of what the arms would pull
            n_, x_ = (n_, x_ * .5) if n_.endswith(ARMS) else (n_, x_)
            w[n_] = w.get(n_, 0) + x_ * (1 - h_)
        w[P + "Spine2"] = w.get(P + "Spine2", 0) + arm_ * .5 * (1 - h_)
        w[P + "Head"] = w.get(P + "Head", 0) + h_
        best = sorted(w.items(), key=lambda x_: -x_[1])[:4]
        ws.append([(a_, b_) for a_, b_ in best if b_ > .001])
    p = part(v, f, uv, ws)
    out = p.n * (v - (0, yc, 0)) * (1, 1, 0)
    if out.sum() < 0:
        p.n, p.f, p.uv = -p.n, p.f[:, ::-1], p.uv[:, ::-1]
    return p



def under(cl, sc):
    """The dress without the part that the scarf hides, so that it cannot poke through while walking. A strip along the scarf's edge stays."""
    t = BVHTree.FromPolygons(sc.v.tolist(), sc.f.tolist())
    count = {}
    for a, b, c in sc.f:
        for e in ((a, b), (b, c), (c, a)):
            count[tuple(sorted(e))] = count.get(tuple(sorted(e)), 0) + 1
    rim = np.concatenate([np.linspace(sc.v[a], sc.v[b], 4) for (a, b), n in count.items() if n == 1])
    hid = np.zeros(len(cl), bool)
    for i, q in enumerate(cl):
        if abs(q[0]) > .15 or sum(w for n_, w in cloth.w[i] if "Arm" in n_ or "Hand" in n_) > .15:
            continue                                                          # sleeves swing: what they uncover must be there
        if t.find_nearest(Vector(q), .07)[0] is not None and np.linalg.norm(rim - q, axis=1).min() > .05:
            r = Vector((q[0], q[1] - .02, 0)).normalized()
            hid[i] = t.ray_cast(Vector(q), r, .07)[0] is not None or t.ray_cast(Vector(q), -r, .03)[0] is not None
    keep = ~hid[cloth.f].all(1)
    p, used = Part(), np.unique(cloth.f[keep])
    ix = np.zeros(len(cl), int)
    ix[used] = np.arange(len(used))
    p.v, p.n, p.f, p.uv, p.w = cloth.v[used], cloth.n[used], ix[cloth.f[keep]], cloth.uv[keep], [cloth.w[i] for i in used]
    print("UNDER", (~keep).sum(), "of", len(keep), "faces hidden")
    return p, cl[used]


mat = bpy.data.materials.new("Npc")
mat.use_nodes = True
tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(OUT)
mat.node_tree.links.new(tex.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs[0])
mat.node_tree.nodes.active = tex
made = []
for i, (q, r) in enumerate(zip(WOMEN, raw)):
    V, N, F, U, C, WT = [], [], [], [], [], []

    def add(p, v, uv, col):
        b = sum(map(len, V))
        V.append(v), N.append(p.n), F.append(p.f + b), U.append(uv), C.append(np.tile(col, (len(p.f) * 3, 1)))
        WT.extend(p.w)
    v, n, f, uv, _ = r["body"]
    face = reduce(part(v, f, uv, r["ws"], n), .24)
    off = r["off"]
    isface = face.uv.mean(1)[:, 0] > .625
    add(face, face.v + off, np.where(isface[:, None, None], into(f"face{i}", fit(face.uv, HEAD_UV)), into("neck", fit(face.uv, THROAT_UV))), q["tone"])
    ev, en, ef, euv, _ = r["eyes"]
    add(part(ev, ef, euv, [[(P + "Head", 1.0)]] * len(ev), en), ev + off, into("eye", euv), (.87, .87, .87))
    right = np.array([hands.v[t_][:, 0].mean() < 0 for t_ in hands.f])
    add(hands, hands.v, into("hand", np.where(right[:, None, None], fit(hands.uv, (.56, .21, .99, .595)), fit(hands.uv, HAND_UV))), q["tone"])
    sv = shoes.v.copy()
    sv[:, 0] = np.where(sv[:, 0] > 0, 1, -1) * (np.abs(sv[:, 0]) * .90 + .012)
    add(shoes, sv, into("shoe", shoes.uv), ((.87, .7, .5), (.12, .11, .11), (.87, .55, .5), (.6, .5, .45))[i])
    cl = long_ if q["scarf"] == "hijab" else cloth.v
    inner = [(face.v + off, face.f)]
    if q["hair"]:
        hp = drape(r, dict(scarf="hair"), inner, cl)
        hp.v, hp.w = hp.v - off, [[(P + "Head", 1.0)]] * len(hp.v)
        hp.uv = hp.uv * (1, .96) + (0, .02)
        tint = tuple(np.array(q["hair"]) ** 1.1 * 3.0) if q["age"] < .6 else (.85, .82, .80)
        add(hp, hp.v + off, into("hair", hp.uv), tint)
        inner.append((hp.v + off, hp.f))
        if q["scarf"] == "stole":
            pl = plait(r)
            add(pl, pl.v + off, into("hair", pl.uv), tint)
    sc = drape(r, q, inner, cl)
    dress, seen = under(cl, sc)
    add(dress, seen, into(f"cloth{q['cloth']}", dress.uv), (.030, .028, .034) if q["scarf"] == "hijab" else (1, 1, 1))
    add(sc, sc.v, into("scarf", sc.uv), (1, 1, 0))
    F_, N_ = np.concatenate(F), np.concatenate(N)
    me = bpy.data.meshes.new(f"Woman{i + 1}")
    me.from_pydata(np.concatenate(V).tolist(), [], F_.tolist())
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.concatenate(U).ravel())
    me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER').data.foreach_set("color", np.hstack([np.concatenate(C), np.ones((len(F_) * 3, 1))]).ravel())
    me.normals_split_custom_set_from_vertices(N_.tolist())
    ped = D.new(f"Woman{i + 1}", me)
    scene.collection.objects.link(ped)
    for k, ws in enumerate(WT):
        s = sum(w for _, w in ws)
        for nm, w in ws:
            (ped.vertex_groups.get(nm) or ped.vertex_groups.new(name=nm)).add([k], w / s, 'REPLACE')
    assert all(WT), "a vertex without bones"
    me.materials.append(mat)
    ped.parent, ped.matrix_parent_inverse = rig, rig.matrix_world.inverted()
    ped.modifiers.new("Armature", 'ARMATURE').object = rig
    print("PED", ped.name, "tris", len(F_), "height %.2f" % np.concatenate(V)[:, 2].max())
    made.append(ped)
    if os.environ.get("DRY"):
        continue
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True), ped.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(CHAR, f"ND_Woman{i + 1}.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                             armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP', colors_type='LINEAR')
exec(_src[_src.index("if PREVIEW:"):])
