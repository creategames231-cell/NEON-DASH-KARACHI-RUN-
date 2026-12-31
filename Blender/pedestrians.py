"""NEON DASH: KARACHI RUN - four different passers-by, drivers and shopkeepers, made from the detailed figure in ND_Hero.blend.
That file is only read. Each man gets his own face shape, hair, beard and dress; all four share one 2048 picture.
Run:  blender --background --factory-startup Blender/ND_Hero.blend --python Blender/pedestrians.py -- <project dir> [preview prefix]
Writes Characters/Hero/ND_Npc1..4.fbx and Karachi/Textures/People.jpg. Vertex colour white = cloth to be dyed in Unity, anything darker = skin and other fixed colours."""
import bpy, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hero_realism import Head

ARGS = sys.argv[sys.argv.index("--") + 1:]
PROJECT, PREVIEW = ARGS[0], ARGS[1] if len(ARGS) > 1 else None
CHAR = os.path.join(PROJECT, "Assets/NeonDash/Art/Characters/Hero")
OUT = os.path.join(PROJECT, "Assets/NeonDash/Art/Karachi/Textures/People.jpg")
D, scene, rng = bpy.data.objects, bpy.context.scene, np.random.default_rng(11)
P, T = "mixamorig:", 2048
rig = D["Hero"]
# cells of the picture: x, y from the top, width, height
CELL = {**{f"face{i}": (i * 512, 0, 512, 1024) for i in range(4)}, "cloth0": (0, 1024, 832, 1024), "cloth1": (832, 1024, 832, 1024),
        "hand": (1664, 1024, 384, 344), "neck": (1664, 1368, 384, 168), "hair": (1664, 1536, 384, 256), "eye": (1664, 1792, 128, 128), "topi": (1792, 1792, 256, 128), "shoe": (1664, 1920, 384, 128)}
PEOPLE = (dict(hair=True, tone=(.80, .77, .75), beard=(1, 0), dark=.97, face=(0, .03, .10, .003), belly=0, cloth=0),
          dict(hair=True, tone=(.87, .87, .87), beard=(1, 1), dark=.97, face=(-.02, -.03, -.06, 0), belly=0, cloth=1),
          dict(hair=False, tone=(.84, .82, .80), beard=(1, 1), dark=.25, face=(-.04, -.05, .14, -.003), belly=.015, cloth=0, topi=True),
          dict(hair=False, tone=(.72, .68, .65), beard=(1, 0), dark=.97, face=(.05, .10, .18, .007), belly=.055, cloth=1))
NOSE, EZ, EX, CHIN = np.array([0, -.175, 1.613]), 1.6555, .030, 1.545


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(d2, s):
    return np.exp(-d2 / (2 * s * s))


def picture(name):
    im = bpy.data.images.load(os.path.join(CHAR, "Textures", name + ".png"), check_existing=True)
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


def area(img, u0, v0, u1, v1, w, h):
    """Part of a picture, averaged down to w x h (row 0 at the bottom)."""
    H, W = img.shape[:2]
    n = 3
    x = np.clip(((np.arange(w * n) + .5) / (w * n) * (u1 - u0) + u0) * W, 0, W - 1).astype(int)
    y = np.clip(((np.arange(h * n) + .5) / (h * n) * (v1 - v0) + v0) * H, 0, H - 1).astype(int)
    return img[np.ix_(y, x)].reshape(h, n, w, n, -1).mean((1, 3))


def smooth(m, r):
    for ax in (0, 1):
        for _ in range(2):
            c = np.cumsum(np.pad(m, [(r + 1, r) if i == ax else (0, 0) for i in range(m.ndim)], mode='edge'), ax, dtype=np.float64)
            m = (np.take(c, range(2 * r + 1, c.shape[ax]), ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), ax)) / (2 * r + 1)
    return m


def noise(h, w, ry, rx):
    m = rng.random((h, w))
    for ax, r in ((0, ry), (1, rx)):
        if r:
            m = sum(np.roll(m, k, ax) for k in range(-r, r + 1))
    return (m - m.mean()) / m.std()


def raster(tri_uv, tri_att, w, h):
    """Attributes for every pixel of a cell; uv 0..1 in the cell."""
    buf, ok = np.zeros((h, w, tri_att.shape[2]), np.float32), np.zeros((h, w), bool)
    for uv, att in zip(tri_uv * (w, h), tri_att):
        x0, y0 = np.maximum(np.floor(uv.min(0)).astype(int) - 1, 0)
        x1, y1 = np.minimum(np.ceil(uv.max(0)).astype(int) + 1, (w - 1, h - 1))
        (ax, ay), (bx, by), (cx, cy) = uv
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-9 or x1 < x0 or y1 < y0:
            continue
        gy, gx = np.mgrid[y0:y1 + 1, x0:x1 + 1] + .5
        a, b = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / d, ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / d
        q = (a > -.03) & (b > -.03) & (a + b < 1.03)
        buf[y0:y1 + 1, x0:x1 + 1][q] = np.stack([a[q], b[q], 1 - a[q] - b[q]], 1) @ att
        ok[y0:y1 + 1, x0:x1 + 1][q] = True
    return buf, ok


def bleed(img, ok, n=14):
    ok = ok.copy()
    for _ in range(n):
        for ax, st in ((0, 1), (0, -1), (1, 1), (1, -1)):
            q = ~ok & np.roll(ok, st, ax)
            img[q] = np.roll(img, st, ax)[q]
            ok |= q
    return img


# ------------------------------------------------------------------ meshes as plain arrays
class Part:
    """v, n: vertices and normals; f: triangles; uv: per corner, 0..1 in the cell; w: weights per vertex; col: colour."""


def read(ob, keep=None):
    me = ob.data
    me.calc_loop_triangles()
    p = Part()
    M = ob.matrix_world
    v, n = np.array([M @ q.co for q in me.vertices]), np.array([q.normal for q in me.vertices])
    lay = me.uv_layers.active.data
    uv = np.array([q.uv for q in lay])
    tr = [t for t in me.loop_triangles if keep is None or keep(uv[list(t.loops)].mean(0))]
    names = {g.index: g.name for g in ob.vertex_groups if g.name in rig.data.bones}
    used = sorted({i for t in tr for i in t.vertices})
    ix = {o: k for k, o in enumerate(used)}
    p.v, p.n = v[used], n[used]
    p.f, p.uv = np.array([[ix[i] for i in t.vertices] for t in tr]), np.array([uv[list(t.loops)] for t in tr])
    p.w = [[(names[g.group], g.weight) for g in me.vertices[i].groups if g.group in names] for i in used]
    return p


def reduce(ob, ratio, keep=None):
    """Fewer triangles, but with the shading of the detailed mesh."""
    fine = ob if isinstance(ob, Part) else read(ob, keep)
    me = bpy.data.meshes.new("t")
    me.from_pydata(fine.v.tolist(), [], fine.f.tolist())
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", fine.uv.ravel())
    o = D.new("t", me)
    scene.collection.objects.link(o)
    for i, ws in enumerate(fine.w):
        for n, w in ws:
            (o.vertex_groups.get(n) or o.vertex_groups.new(name=n)).add([i], w, 'REPLACE')
    m = o.modifiers.new("d", 'DECIMATE')
    m.ratio = ratio
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier="d")
    p = read(o)
    t = BVHTree.FromPolygons(fine.v.tolist(), fine.f.tolist())
    own = np.zeros_like(p.v)
    fn = np.cross(p.v[p.f[:, 1]] - p.v[p.f[:, 0]], p.v[p.f[:, 2]] - p.v[p.f[:, 0]])
    for k in range(3):
        np.add.at(own, p.f[:, k], fn)
    own /= np.linalg.norm(own, axis=1, keepdims=True) + 1e-12
    for i, q in enumerate(p.v):
        at, _, k, _ = t.find_nearest(Vector(q))
        a = fine.v[fine.f[k]]
        d = 1 / (np.linalg.norm(a - np.array(at), axis=1) + 1e-5)
        n = (fine.n[fine.f[k]] * d[:, None]).sum(0)
        n = n / np.linalg.norm(n)
        p.n[i] = n if n @ own[i] > .55 else own[i]          # the nearest surface can be a different fold
    p.ob, p.fine = o, fine
    return p


def shaded(fine_v, fine_f, v, n, far=.12, k=36):
    t = BVHTree.FromPolygons(fine_v.tolist(), fine_f.tolist())
    i = np.arange(k) + .5
    r, a = np.sqrt(i / k), i * 2.399963
    ds, out = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / k)], 1), []
    for q, m in zip(v, n):
        R = Vector((0, 0, 1)).rotation_difference(Vector(m)).to_matrix()
        hits = [t.ray_cast(Vector(q) + Vector(m) * .010, R @ Vector(d), far)[3] for d in ds]
        out.append(sum(1 if h is None else h / far for h in hits) / k)
    return np.array(out)


FACE_UV, HAND_UV, NECK_UV = (.008, .008, .538, .992), (.56, .605, .99, .99), (.56, .01, .99, .20)
inside = lambda c, r: r[0] - .004 <= c[0] <= r[2] + .004 and r[1] - .004 <= c[1] <= r[3] + .004
fit = lambda uv, r: (uv - (r[0], r[1])) / (r[2] - r[0], r[3] - r[1])
body = D["Hero_Body"]
face = reduce(body, .15, lambda c: inside(c, FACE_UV) and c[0] < .541 or inside(c, NECK_UV))
hands = reduce(body, .055, lambda c: c[0] > .55 and c[1] > .205)
bone = lambda n: np.array(rig.matrix_world @ rig.data.bones[P + n].head_local)


def outer(p):
    """The hero's clothes are two layers thick. From a distance the outer one is enough."""
    t = BVHTree.FromPolygons(p.v.tolist(), p.f.tolist())
    axes = {s + "Arm": (bone(s + "Arm"), bone(s + "Hand")) for s in ("Left", "Right")}
    axes.update({s + "Leg": (bone(s + "UpLeg"), bone(s + "Foot")) for s in ("Left", "Right")})
    keep = []
    for f in p.f:
        c, d = p.v[f].mean(0), np.cross(p.v[f[1]] - p.v[f[0]], p.v[f[2]] - p.v[f[0]])
        d = d / (np.linalg.norm(d) + 1e-12)
        hit = t.ray_cast(Vector(c - d * .0004), Vector(-d), .012)
        n = max(p.w[f[0]], key=lambda q: q[1])[0].replace(P, "")
        k = n[:4 if n[0] == "L" else 5] + ("Arm" if "Arm" in n or "Hand" in n else "Leg") if n.startswith(("Left", "Right")) and any(q in n for q in ("Arm", "Hand", "Leg", "Foot")) else None
        if k:
            a, b = axes[k]
            r = c - a - (b - a) * ((c - a) @ (b - a)) / ((b - a) @ (b - a))
        else:
            r = c - (0, -.02 if c[2] < 1.4 else -.06, c[2])
        keep.append(hit[0] is None or hit[1].dot(Vector(d)) > -.5 or d @ r > 0)
    # one vote for each piece of cloth: at an elbow or armpit single faces can point the wrong way, and that would tear a hole
    fn = np.cross(p.v[p.f[:, 1]] - p.v[p.f[:, 0]], p.v[p.f[:, 2]] - p.v[p.f[:, 0]])
    area = np.linalg.norm(fn, axis=1)
    fn /= area[:, None] + 1e-12
    weld = np.unique(np.round(p.v, 5), axis=0, return_inverse=True)[1].ravel()[p.f]
    edges, root = {}, list(range(len(p.f)))

    def find(q):
        while root[q] != q:
            root[q] = root[root[q]]
            q = root[q]
        return q
    for i_, t_ in enumerate(weld):
        for a_, b_ in ((t_[0], t_[1]), (t_[1], t_[2]), (t_[2], t_[0])):
            edges.setdefault((min(a_, b_), max(a_, b_)), []).append(i_)
    for e_ in edges.values():
        if len(e_) == 2 and fn[e_[0]] @ fn[e_[1]] > .3:                      # a hem turns further than this: there the two layers meet
            root[find(e_[0])] = find(e_[1])
    piece = np.array([find(i_) for i_ in range(len(p.f))])
    raw, keep = np.array(keep, float), np.ones(len(p.f), bool)
    for k in np.unique(piece):
        m_ = piece == k
        keep[m_] = (raw[m_] * area[m_]).sum() >= .5 * area[m_].sum()
        if m_.sum() > 300:
            print("LAYER", m_.sum(), "outer share %.2f" % ((raw[m_] * area[m_]).sum() / area[m_].sum()), "kept" if keep[m_][0] else "dropped")
    p.f, p.uv = p.f[keep], p.uv[keep]
    used = np.unique(p.f)
    ix = np.zeros(len(p.v), int)
    ix[used] = np.arange(len(used))
    p.v, p.n, p.f, p.w = p.v[used], p.n[used], ix[p.f], [p.w[i] for i in used]
    return p


cloth = reduce(outer(read(D["Hero_Clothes"])), .15)
shoes = reduce(D["Hero_Shoes"], .09)
eyes = reduce(D["Hero_Eyes"], .09)
hd = Head(body, D["Hero_Eyes"], np.array((0, -.1751, 1.6127)))


def scalp():
    """Short hair: the skull above the hairline, lifted, higher at the front and combed to one side."""
    p = read(body, lambda c: c[0] < .541)
    d = hd.inside(p.v)
    a = hd.az(p.v)
    ear = np.abs(p.v[:, 0]) > hd.ear_x - .012
    f = p.f[(d[p.f].min(1) > -.007) & ~ear[p.f].any(1)]
    top, front = step(1.70, 1.765, p.v[:, 2]), step(-.01, -.12, p.v[:, 1])
    lift = -.0035 + step(-.002, .030, d) * (.0115 + top * (.011 + .013 * front))
    lift = lift * (1 + .10 * np.sin(p.v[:, 0] * 210 + p.v[:, 1] * 60) + .08 * np.sin(p.v[:, 0] * 390 - p.v[:, 1] * 130 + 1))
    lift = lift - .006 * bell((p.v[:, 0] - .040) ** 2, .0045) * top                      # the parting
    q = Part()
    used = np.unique(f)
    ix = np.zeros(len(p.v), int)
    ix[used] = np.arange(len(used))
    v = p.v + p.n * lift[:, None]
    v[:, 1] -= .006 * top * front
    q.v, q.f, q.uv, q.w = v[used], ix[f], np.zeros((len(f), 3, 2)), [p.w[i] for i in used]
    n = np.zeros_like(q.v)
    fn = np.cross(q.v[q.f[:, 1]] - q.v[q.f[:, 0]], q.v[q.f[:, 2]] - q.v[q.f[:, 0]])
    for k in range(3):
        np.add.at(n, q.f[:, k], fn)
    q.n = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)
    q.a = a
    return q


hair = reduce(scalp(), .30)
print("PED parts", {k: len(p.f) for k, p in dict(face=face, hands=hands, cloth=cloth, shoes=shoes, eyes=eyes, hair=hair).items()})

# ------------------------------------------------------------------ faces
skin = picture("Hero_Skin")[..., :3]
W, H = CELL["face0"][2:]
hi = face.fine
on = np.array([c.mean(0)[0] < .541 for c in hi.uv])
fuv = fit(hi.uv[on], FACE_UV)
pos, ok = raster(fuv, hi.v[hi.f[on]], W, H)
base = area(skin, *FACE_UV, W, H)
x, dz, dy, up = np.abs(pos[..., 0]), pos[..., 2] - NOSE[2], pos[..., 1] - NOSE[1], pos[..., 2] - EZ


def beard(x, dz, dy):
    """0..1 where a beard grows, and the part of it that is the moustache."""
    top = np.interp(x, [0, .026, .036, .050, .060, .068], [-.014, -.019, -.040, -.030, -.004, .040])
    m = step(top + .006, top - .010, dz) * step(-.008, .010, dz - np.interp(dy, [0, .03, .07, .11, .15], [-.118, -.116, -.102, -.080, -.060])) * step(0, -.012, dy - np.interp(dz, [-.045, -.022], [.150, .116]))      # stops at the ear
    tache = step(.033, .022, x) * step(-.0125, -.019, dz + .10 * x) * step(-.0305, -.0265, dz + .16 * np.maximum(x - .010, 0)) * (dy < .05)
    return m, tache


full, tache = beard(x, dz, dy)
red = (base[..., 0] - base[..., 1]) / (base[..., 0] + 1e-4)
lip = smooth(step(.36, .46, red) * (x < .032) * (dz > -.060) * (dz < -.022) * (dy < .045), 2)
cheek = base[ok & (np.abs(x - .040) < .008) & (np.abs(dz) < .010) & (dy < .06)].mean(0)
a = np.clip(smooth(full, 6) * (1 - lip) * 1.4, 0, 1)[..., None]
clean = base * (1 - a) + cheek * (.93 + .035 * noise(H, W, 9, 9)[..., None]) * a                 # shaved: the hero's stubble goes
t = (x - (EX - .0205)) / .046                                                                     # brows
bz = .0145 + .0062 * np.sin(np.clip(t / .66, 0, 1) * math.pi / 2) - .0085 * np.clip(t - .62, 0, 1) / .38
brow = ok * step(1.25, .5, np.abs(up - bz) / np.interp(t, [0, .12, .5, .75, 1], [.0026, .0038, .0036, .0026, .0010])) * step(-.06, .06, t) * step(1.04, .9, t) * (dy < .06)
rim = ok * bell((np.sqrt((x - EX) ** 2 * .45 + (up - .001) ** 2) - .0075) ** 2, .0017) * (up > -.001) * (dy < .06)      # upper lashes
strands = np.clip(.78 + .20 * noise(H, W, 0, 4) + .12 * noise(H, W, 2, 2), .25, 1.15)
sheet = np.zeros((T, T, 3), np.float32)


def put(cell, img):
    cx, cy, w, h = CELL[cell]
    sheet[T - cy - h:T - cy, cx:cx + w] = np.clip(img, 0, 1)


for i, q in enumerate(PEOPLE):
    ink = np.array((.075, .058, .048)) if q["dark"] > .5 else np.array((.60, .575, .55))
    g = clean.copy()
    if q["dark"] < .5:                                      # an old man: grey scalp, lines on forehead, beside the nose and eyes
        scalp = (1 - step(.10, .22, g.mean(2)))[..., None] * ok[..., None]
        g = g * (1 - scalp) + np.array((.40, .37, .35)) * (.9 + .12 * strands[..., None]) * scalp
        lines = sum(bell((up - z0 - .002 * np.sin(x * 160 + z0 * 900)) ** 2, .0009) for z0 in (.036, .044, .052)) * step(.045, .03, x)
        lines = lines + bell((x - .024 - (-.008 - dz) * .5) ** 2, .0013) * step(.004, -.004, dz) * step(-.034, -.024, dz) * 1.2
        lines = lines + sum(bell((up + s * (x - .047) * .5 + .002) ** 2, .0008) for s in (-1, 0, 1)) * step(.047, .052, x) * step(.066, .058, x)
        g *= 1 - .30 * np.clip(lines * (dy < .07), 0, 1)[..., None]
    shadow = np.clip(full * (.30 if not q["beard"][1] else 0) * (1 - lip), 0, 1)[..., None]       # shaved this morning
    g = g * (1 - shadow) + g * np.array((.66, .68, .72)) * shadow
    m = np.maximum(tache * q["beard"][0], full * q["beard"][1]) * (1 - np.clip(lip * 1.6, 0, 1))
    m = np.clip(m * (.55 + .6 * strands), 0, 1)[..., None] * .96
    g = g * (1 - m) + ink * (.65 + .55 * strands[..., None]) * m
    for mask, c, s in ((brow * strands, ink * (1 if q["dark"] > .5 else .75), .88), (rim, np.array((.06, .045, .04)), .75)):
        k = np.clip(mask * s, 0, 1)[..., None]
        g = g * (1 - k) + c * k
    put(f"face{i}", bleed(g, ok))
put("hand", area(skin, *HAND_UV, *CELL["hand"][2:]))
put("neck", smooth(area(skin, *NECK_UV, *CELL["neck"][2:]), 3))
put("eye", area(picture("Hero_Eyes")[..., :3], 0, 0, 1, 1, 128, 128))
sh = picture("Hero_Shoes")[..., :3]
put("shoe", np.array((.30, .20, .13)) * (.55 + .9 * area(sh, 0, 0, 1, 1, 384, 128).mean(2, keepdims=True)))
w, h = CELL["hair"][2:]
put("hair", np.array((.075, .060, .052)) * (1 + .38 * noise(h, w, 26, 0) + .2 * noise(h, w, 8, 1))[..., None])
w, h = CELL["topi"][2:]
gy, gx = np.mgrid[0:h, 0:w]
net = .80 + .10 * np.sin(gx * math.pi / 8) * np.sin(gy * math.pi / 8) - .22 * (((gx % 16 - 8) ** 2 + (gy % 16 - 8) ** 2) < 7) - .12 * (np.abs(gy - 30) < 1.5) - .12 * (np.abs(gy - 6) < 1.5)
put("topi", net[..., None] * np.array((1, .985, .95)))

# ------------------------------------------------------------------ clothes: own layout, folds and seams
o = cloth.ob
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=.006, area_weight=.3)
bpy.ops.object.mode_set(mode='OBJECT')
cloth.uv = read(o).uv
arm = np.array([sum(w for n, w in ws if n.endswith(("Arm", "ForeArm", "Hand"))) for ws in cloth.w])
leg = np.array([sum(w for n, w in ws if "Leg" in n or "Foot" in n) for ws in cloth.w])
occ = shaded(cloth.fine.v, cloth.fine.f, cloth.v, cloth.n)
near = [[] for _ in cloth.v]                                # a single dark corner would smear over its triangles
for a_, b_, c_ in cloth.f:
    near[a_] += [b_, c_]
    near[b_] += [a_, c_]
    near[c_] += [a_, b_]
occ = np.array([max(o_, np.median(occ[n_]) if n_ else 0) for o_, n_ in zip(occ, near)])
W, H = CELL["cloth0"][2:]
att, ok = raster(cloth.uv, np.concatenate([cloth.v, cloth.n, arm[:, None], leg[:, None], occ[:, None]], 1)[cloth.f], W, H)
X, Y, Z, NY, ARM, LEG, OCC = (att[..., i] for i in (0, 1, 2, 4, 6, 7, 8))
sh_, el, wr = bone("LeftArm"), bone("LeftForeArm"), bone("LeftHand")
ax = (wr - sh_) / np.linalg.norm(wr - sh_)
rel = np.stack([np.abs(X), Y, Z], -1) - sh_
along = rel @ ax
elbow = float((el - sh_) @ ax)
knee, hip = bone("LeftLeg"), bone("LeftUpLeg")
th = np.arctan2(X, -(Y + .02))
thl = np.arctan2(np.abs(X) - np.interp(Z, [.1, hip[2]], [bone("LeftFoot")[0], hip[0]]), -(Y - .0)) + (X > 0) * 1.7


def waves(a, b, ks, seed):
    r = np.random.default_rng(seed)
    return sum(np.sin(k * a + r.uniform(0, 6.3) + 1.5 * np.sin(b * r.uniform(5, 11) + r.uniform(0, 6.3)) + .8 * np.sin(b * r.uniform(14, 24) + 2 * a)) for k in ks) / math.sqrt(len(ks))


drape = waves(th, Z, (7, 11, 17, 23), 1)                                                          # hanging folds of the kameez
pleat = waves(thl, Z, (6, 9, 14, 19), 2)                                                          # shalwar
cross = waves(along * 40, th, (1.0, 1.7, 2.9), 3)                                                 # creases round the sleeve
pull = waves(Z * 34 + np.abs(X) * 30, th, (1.0, 1.9), 4)                                          # slanting pulls on the chest
low = step(1.10, .92, Z)
f = ARM * cross * (.35 + .9 * bell((along - elbow) ** 2, .07)) + (1 - ARM) * (LEG * (pleat + .5 * waves(Z * 45, thl, (1, 1.8), 5) * step(.30, .14, Z)) + (1 - LEG) * (drape * (.18 + .8 * low) + pull * .42 * (1 - low)))
shade = .84 + .055 * f - .10 * np.clip(f - .55, 0, 1.4) ** 1.5
shade *= (.58 + .42 * np.clip(OCC, 0, 1)) * (1 + .013 * noise(H, W, 0, 1) + .013 * noise(H, W, 1, 0))
front = (NY < -.15) * (ARM < .5) * (LEG < .5)
ax_ = np.abs(X)
line = lambda d, s=.0016: bell(d ** 2, s)
hem = cloth.v[leg < .3][:, 2].min()
seam = front * (Z > 1.17) * line(ax_ - .017) * .5 + (LEG < .4) * (ARM < .5) * line(Z - hem - .035) * .3 + (ARM > .6) * line(along - np.linalg.norm(wr - sh_) * .88) * .4
box = (X > .055) * (X < .135) * (Z > 1.245) * (Z < 1.345)
edge = np.minimum(np.minimum(np.abs(X - .055), np.abs(X - .135)), np.minimum(np.abs(Z - 1.245), np.abs(Z - 1.345)))
pocket = front * line(edge) * ((X > .053) & (X < .137) & (Z > 1.243) & (Z < 1.347)) * .45 + front * box * .03
butt = front * sum(((X ** 2 + (Z - z) ** 2) < .0050 ** 2) for z in (1.40, 1.33, 1.26, 1.19)) * .5
dust = LEG * step(.26, .09, Z) * .16
plain = shade * (1 - np.clip(seam + pocket + butt, 0, .8))
col = np.repeat(plain[..., None], 3, 2) * (1 - dust[..., None] * np.array((.7, 1, 1.35)))
put("cloth0", bleed(col.astype(np.float32), ok))
# the same clothes under a dark waistcoat
vee = np.interp(Z, [1.24, 1.47], [.0, .062])
vest = (ARM < .42) * (LEG < .6) * step(.905, .912, Z + .12 * np.maximum(0, .05 - ax_) * (NY < 0)) * step(.192, .186, ax_) * (Z < 1.485) * np.where(NY < .1, step(-.002, .002, ax_ - vee), 1)
trimmed = front * vest * (line(ax_ - vee - .004, .002) + line(ax_ - .002, .0014) * (Z < 1.24)) * .5
wb = front * vest * sum((((X - .012) ** 2 + (Z - z) ** 2) < .0058 ** 2) for z in (1.21, 1.13, 1.05, .97))
flap = front * vest * line(Z - 1.03 - .12 * (ax_ - .1)) * (ax_ > .06) * (ax_ < .14) * .6
wool = np.array((.155, .150, .165)) * ((plain / .84) * (1 + .06 * noise(H, W, 1, 1)))[..., None] * (1 - trimmed - flap)[..., None] + wb[..., None] * .22
put("cloth1", bleed((col * (1 - vest[..., None]) + wool * vest[..., None]).astype(np.float32), ok))

im = bpy.data.images.new("People", T, T)
im.pixels.foreach_set(np.dstack([sheet, np.ones((T, T), np.float32)]).astype(np.float32).ravel())
scene.render.image_settings.file_format, scene.render.image_settings.quality = 'JPEG', 93
scene.view_settings.view_transform = 'Standard'
im.save_render(OUT, scene=scene)


# ------------------------------------------------------------------ the four men
def into(cell, uv):
    cx, cy, w, h = CELL[cell]
    return (np.array((cx, T - cy - h)) + 1 + np.clip(uv, 0, 1) * (w - 2, h - 2)) / T


def shape(v, q):
    """Another man's face: width, jaw, nose, cheeks."""
    wide, jaw, nose, fat = q["face"]
    v = v.copy()
    k = step(1.50, 1.56, v[:, 2])
    v[:, 0] *= 1 + k * (wide + jaw * step(1.625, 1.575, v[:, 2]))
    d = bell((v[:, 0]) ** 2 + (v[:, 2] - NOSE[2]) ** 2 + (v[:, 1] - NOSE[1]) ** 2, .013)
    v[:, 0] *= 1 + nose * 1.6 * d
    v[:, 1] -= .035 * nose * d
    v[:, 0] += np.sign(v[:, 0]) * fat * bell((np.abs(v[:, 0]) - .050) ** 2 + (v[:, 2] - 1.585) ** 2 + (v[:, 1] + .10) ** 2 * .5, .022)
    v[:, 2] += (.004 * np.sign(jaw)) * bell((v[:, 2] - CHIN) ** 2, .02) * -k
    return v


def cap(q):
    """Round embroidered topi, fitted to the skull."""
    t = BVHTree.FromPolygons(shape(face.fine.v, q).tolist(), face.fine.f.tolist())
    c, n, R = np.array((0, -.055, 0)), 20, []
    for z, grow, tilt in ((1.703, .006, 1), (1.722, .0075, 1), (1.745, .008, .8), (1.764, .004, .5), (1.776, -.016, .2), (1.780, -.05, 0)):
        r = []
        for i in range(n):
            a = 2 * math.pi * i / n
            d = Vector((math.sin(a), -math.cos(a), 0))
            zz = z + .009 * tilt * math.cos(a)
            hz = min(zz, 1.745)
            hit = t.ray_cast(Vector((0, c[1], hz)) + d * .3, -d)[0]
            rr = (Vector((hit.x, hit.y - c[1])).length if hit else .06) + grow
            r.append((d.x * rr, c[1] + d.y * rr, zz))
        R.append(r)
    p = Part()
    v = [q_ for r in R for q_ in r] + [(0, c[1], 1.781)]
    f, uv = [], []
    for j in range(len(R) - 1):
        for i in range(n):
            k = (i + 1) % n
            A, B, C_, E_ = j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i
            u0, u1, v0, v1 = i / n, (i + 1) / n, j / 5.2, (j + 1) / 5.2
            f += [(A, B, C_), (A, C_, E_)]
            uv += [((u0, v0), (u1, v0), (u1, v1)), ((u0, v0), (u1, v1), (u0, v1))]
    j = (len(R) - 1) * n
    for i in range(n):
        f.append((j + i, j + (i + 1) % n, len(v) - 1))
        uv.append(((i / n, .96), ((i + 1) / n, .96), ((i + .5) / n, 1)))
    p.v, p.f, p.uv = np.array(v), np.array(f), np.array(uv, float)
    fn = np.cross(p.v[p.f[:, 1]] - p.v[p.f[:, 0]], p.v[p.f[:, 2]] - p.v[p.f[:, 0]])
    p.n = np.zeros_like(p.v)
    for k in range(3):
        np.add.at(p.n, p.f[:, k], fn)
    p.n /= np.linalg.norm(p.n, axis=1, keepdims=True)
    p.w = [[(P + "Head", 1.0)]] * len(v)
    return p


mat = bpy.data.materials.new("Npc")
mat.use_nodes = True
tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(OUT)
mat.node_tree.links.new(tex.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs[0])
mat.node_tree.nodes.active = tex
made = []
for i, q in enumerate(PEOPLE):
    V, N, F, U, C, WT = [], [], [], [], [], []

    def add(p, v, uv, col, n=None):
        b = sum(map(len, V))
        V.append(v), N.append(p.n if n is None else n), F.append(p.f + b), U.append(uv), C.append(np.tile(col, (len(p.f) * 3, 1)))
        WT.extend(p.w)
    fv = shape(face.v, q)
    m, tc = beard(np.abs(fv[:, 0]), face.v[:, 2] - NOSE[2], face.v[:, 1] - NOSE[1])
    if q["beard"][1]:                                       # a beard has thickness
        fv = fv + face.n * (m * (.007 + .012 * bell((face.v[:, 2] - CHIN) ** 2 + face.v[:, 0] ** 2, .03)))[:, None]
    fv = fv + face.n * (tc * .0022)[:, None]
    isneck = np.array([c.mean(0)[0] > .541 for c in face.uv])
    add(face, fv, np.where(isneck[:, None, None], into("neck", fit(face.uv, NECK_UV)), into(f"face{i}", fit(face.uv, FACE_UV))), q["tone"])
    right = np.array([hands.v[t][:, 0].mean() < 0 for t in hands.f])
    huv = np.where(right[:, None, None], fit(hands.uv, (.56, .21, .99, .595)), fit(hands.uv, HAND_UV))
    add(hands, hands.v, into("hand", huv), q["tone"])
    add(eyes, shape(eyes.v, q), into("eye", eyes.uv), (.87, .87, .87))
    add(shoes, shoes.v, into("shoe", shoes.uv), ((.87, .87, .87), (.5, .42, .36), (.87, .8, .7), (.35, .33, .33))[i])
    cv = cloth.v.copy()
    if q["belly"]:
        g = bell((cv[:, 2] - 1.06) ** 2, .13) * (arm < .4) * step(.10, -.10, cv[:, 1])
        cv[:, 1] -= q["belly"] * g * bell(cv[:, 0] ** 2, .13)
        cv[:, 0] *= 1 + q["belly"] * 1.6 * g
    add(cloth, cv, into(f"cloth{q['cloth']}", cloth.uv), (1, 1, 1))
    if q["hair"]:
        hv = shape(hair.v, q)
        if i == 1:                                          # flatter, combed down
            hv = hv - hair.n * (.007 * step(1.72, 1.77, hair.v[:, 2]))[:, None]
        a = np.abs(np.arctan2(hair.v[:, 0], -(hair.v[:, 1] + .055))) / math.pi
        add(hair, hv, into("hair", np.stack([a, (hair.v[:, 2] - 1.57) / .235], 1)[hair.f]), (.87, .87, .87))
    if q.get("topi"):
        p = cap(q)
        add(p, p.v, into("topi", p.uv), (.87, .87, .87))
    me = bpy.data.meshes.new(f"Npc{i + 1}")
    F_, N_ = np.concatenate(F), np.concatenate(N)
    me.from_pydata(np.concatenate(V).tolist(), [], F_.tolist())
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.concatenate(U).ravel())
    me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER').data.foreach_set("color", np.hstack([np.concatenate(C), np.ones((len(F_) * 3, 1))]).ravel())
    me.normals_split_custom_set_from_vertices(N_.tolist())
    ped = D.new(f"Npc{i + 1}", me)
    scene.collection.objects.link(ped)
    for k, ws in enumerate(WT):
        s = sum(w for _, w in ws)
        for n, w in ws:
            (ped.vertex_groups.get(n) or ped.vertex_groups.new(name=n)).add([k], w / s, 'REPLACE')
    assert all(WT), "a vertex without bones"
    me.materials.append(mat)
    ped.parent, ped.matrix_parent_inverse = rig, rig.matrix_world.inverted()
    ped.modifiers.new("Armature", 'ARMATURE').object = rig
    print("PED", ped.name, "tris", len(F_), "verts", len(me.vertices))
    made.append(ped)
    if os.environ.get("DRY"):
        continue
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True), ped.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(CHAR, f"ND_Npc{i + 1}.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                             armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP', colors_type='LINEAR')

if PREVIEW:
    for x_ in D:
        x_.hide_render = x_ not in made
    for i, p in enumerate(made):
        p.location.x += i * 1.05
    scene.render.engine = 'BLENDER_WORKBENCH'
    s = scene.display.shading
    s.light, s.color_type = 'STUDIO', 'TEXTURE'
    scene.render.image_settings.file_format = 'PNG'
    cam = D.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = 'ORTHO'
    for k, (dx, scale, z, rx, ry) in enumerate(((0, 4.5, .9, 1800, 760), (.0, 1, 0, 0, 0))):
        if k == 0:
            cam.location, cam.rotation_euler, cam.data.ortho_scale = (1.57, -4, z), (math.pi / 2, 0, 0), scale
            scene.render.resolution_x, scene.render.resolution_y = rx, ry
            scene.render.filepath = PREVIEW + "_all.png"
            bpy.ops.render.render(write_still=True)
        else:
            scene.render.resolution_x = scene.render.resolution_y = 600
            cam.data.ortho_scale = .36
            for i in range(4):
                for j, an in enumerate((0, 55)):
                    a = math.radians(an)
                    cam.location, cam.rotation_euler = (i * 1.05 + 2 * math.sin(a), -.07 - 2 * math.cos(a), 1.65), (math.pi / 2, 0, a)
                    scene.render.filepath = f"{PREVIEW}_f{j}{i}.png"
                    bpy.ops.render.render(write_still=True)
print("PED done")
