"""NEON DASH: KARACHI RUN - the police officer who chases the hero.
Uniform after the reference picture, as the Karachi police wear it: black beret and shirt, light brown trousers, maroon belt, holster, badges, baton. The face is a made-up one.
Body, suit, shoes and eyes: MPFB / MakeHuman CC0 assets, repainted here. Beret, badges, belt gear and baton are built here.
  blender --background --python Blender/karachi_police.py -- <output dir> [preview prefix]
Blender frame: faces -Y, his left is +X, Z up, metres."""
import math, os, sys, importlib, functools
print = functools.partial(print, flush=True)
import bpy, bmesh, addon_utils
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, PREVIEW = ARGS[0], ARGS[1] if len(ARGS) > 1 else None
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)
MPFB = next(m.__name__ for m in addon_utils.modules() if m.__name__.endswith(".mpfb"))
bpy.ops.preferences.addon_enable(module=MPFB)
HS = importlib.import_module(MPFB + ".services.humanservice").HumanService
LS = importlib.import_module(MPFB + ".services.locationservice").LocationService
DATA = os.path.dirname(LS.get_user_data("clothes"))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hero_realism as R
sstep, gauss = R.sstep, R.gauss
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
P = "mixamorig:"

# ------------------------------------------------------------------ body and clothes
body = HS.create_human(macro_detail_dict={'gender': 1.0, 'age': 0.66, 'muscle': 0.60, 'weight': 0.60, 'proportions': 0.60, 'height': 0.60, 'cupsize': 0.5, 'firmness': 0.5,
                                          'race': {'asian': 0.27, 'caucasian': 0.60, 'african': 0.13}})
TS = importlib.import_module(MPFB + ".services.targetservice").TargetService
FACE = {"eyes/*-eye-height2-decr": .55, "eyes/*-eye-scale-incr": .15, "head/head-fat-incr": .25, "cheek/*-cheek-volume-incr": .20, "nose/nose-scale-vert-incr": .15, "nose/nose-width2-incr": .2, "chin/chin-jaw-drop-incr": .1,
        "eyebrows/eyebrows-trans-down": .35, "eyebrows/eyebrows-trans-forward": .3}
for q, wgt in FACE.items():
    for sd in ("l", "r") if "*" in q else ("",):
        f_ = os.path.join(LS.get_mpfb_data("targets"), *q.replace("*", sd).split("/")) + ".target.gz"
        if os.path.exists(f_):
            TS.load_target(body, f_, weight=wgt)
        else:
            print("COP no target", q)
rig = HS.add_builtin_rig(body, "mixamo_unity")


def add(rel, kind):
    before = set(bpy.data.objects)
    HS.add_mhclo_asset(os.path.join(DATA, rel), body, asset_type=kind, subdiv_levels=0, material_type="MAKESKIN")
    return [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]


eyes, suit, shoes = add("eyes/low-poly/low-poly.mhclo", "Eyes"), add("clothes/male_casualsuit01/male_casualsuit01.mhclo", "Clothes"), add("clothes/shoes03/shoes03.mhclo", "Clothes")
for ob in (body, eyes, suit, shoes):
    R.activate(ob)
    if ob.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for m in list(ob.modifiers):
        if m.type != 'ARMATURE':
            bpy.ops.object.modifier_apply(modifier=m.name)

pb = rig.pose.bones[P + "Jaw"]                          # rest the mouth closed
pb.rotation_mode = 'XYZ'
pb.rotation_euler.x = math.radians(-5.5)
bpy.context.view_layer.update()
for ob in (body, eyes, suit, shoes):
    m = next(m.name for m in ob.modifiers if m.type == 'ARMATURE')
    R.activate(ob)
    bpy.ops.object.modifier_copy(modifier=m)
    bpy.ops.object.modifier_apply(modifier=m)
R.activate(rig)
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')


def head(n):
    return rig.matrix_world @ rig.data.bones[P + n].head_local


def points(o):
    return np.array([o.matrix_world @ v.co for v in o.data.vertices])


def tree(o):
    return BVHTree.FromPolygons([Vector(p) for p in points(o)], [list(p.vertices) for p in o.data.polygons])


gname = {g.index: g.name.replace(P, "") for g in body.vertex_groups}
bones = {b.name.replace(P, "") for b in rig.data.bones}
dom = []
for v in body.data.vertices:
    w = [(g.weight, gname[g.group]) for g in v.groups if gname[g.group] in bones]
    dom.append(max(w)[1] if w else "")
V = points(body)
neck, hips, hz = head("Neck"), head("Hips"), head("Head").z
mid = (np.abs(V[:, 0]) < 0.012) & (V[:, 2] > hz)
nose = V[mid][np.argmin(V[mid][:, 1])]
hd = R.Head(body, eyes, nose)
S0 = points(suit)
print("COP height", hd.top - points(shoes)[:, 2].min(), "neck", neck, "hips", hips, "suit", S0.min(0), S0.max(0), "faces", len(suit.data.polygons))
arm = {s: (head(s + "Arm"), head(s + "ForeArm"), head(s + "Hand")) for s in ("Left", "Right")}


# ------------------------------------------------------------------ textures
def img_np(path, size=None):
    im = bpy.data.images.load(path)
    if size:
        im.scale(size, size)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], im.channels)
    bpy.data.images.remove(im)
    return a


def save(name, a):
    h, w = a.shape[:2]
    if a.shape[2] == 3:
        a = np.dstack([a, np.ones((h, w), np.float32)])
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    im.filepath_raw, im.file_format = os.path.join(TEX, name + ".png"), 'PNG'
    im.save()


N = 2048
C = lambda h: np.array([(h >> 16 & 255) / 255, (h >> 8 & 255) / 255, (h & 255) / 255], np.float32)
NAVY, KHAKI, MAROON, GOLD, SILVER, WHITE, GREEN = C(0x1D1E22), C(0xB0936A), C(0x5E1C1E), C(0xD9A93A), C(0xC9CBD0), C(0xEDEDEA), C(0x1E8A5B)


def layout(o):
    return np.array([l.uv for l in o.data.uv_layers.active.data], np.float32)


CL = "clothes/male_casualsuit01/male_casualsuit01"
uv = layout(suit)
kind = np.zeros(len(uv), np.int8)                       # 0 shirt, 1 trousers, 2 the shoes the suit brings along
for p in suit.data.polygons:
    li = list(p.loop_indices)
    c = uv[li].mean(0)
    kind[li] = 1 if .35 < c[0] < .705 else 2 if (c[0] < .31 and c[1] > .69) or (c[0] > .72 and c[1] > .80) else 0
buf, k = R.rasterise(suit, uv, uv, kind, np.ones(len(suit.data.vertices), np.float32), N)
p, n, empty = buf[..., :3], buf[..., 3:6], k < 0
x, y, z = p[..., 0], p[..., 1], p[..., 2]
ao = img_np(os.path.join(DATA, CL + "_ao.png"), N)[..., 0]
src = img_np(os.path.join(DATA, CL + "_diffuse.png"), N)[..., :3]
lum = src @ np.array([.3, .59, .11], np.float32)
rng = R.RNG
weave = R.noise(N, 1)
shirt, legs = k == 0, k == 1
rgb = np.empty((N, N, 3), np.float32)
rgb[:] = NAVY
rgb[legs] = KHAKI
rgb *= (1 + .025 * weave)[..., None]
top = float(z[legs].max())
beltc = legs & (lum < .20) & (z > top - .075)
print("COP trouser top", top, "belt z", z[beltc].min() if beltc.any() else None, z[beltc].max() if beltc.any() else None)
mm = 1 / 1000


def paint(mask, col, k_=1.0):
    global rgb
    a = (np.clip(mask, 0, 1) * k_)[..., None].astype(np.float32)
    rgb = rgb * (1 - a) + np.asarray(col, np.float32) * a


def box(u, w, u0, w0, hu, hw, soft=.6 * mm):
    d = np.maximum(np.abs(u - u0) - hu, np.abs(w - w0) - hw)
    return sstep(soft, -soft, d), d


def seam(d, where, width=1.5 * mm):
    """A stitched edge: a dark line with a lighter one beside it."""
    paint(where * sstep(width, 0, np.abs(d)), NAVY * .30, .95)
    paint(where * sstep(width, 0, np.abs(d + 2 * mm)), NAVY * 2.4, .5)


front = shirt & (n[..., 1] < -.15) & (np.abs(x) < arm["Left"][0].x + .01)
chest = neck.z - .155                                    # top edge of the pockets
for s in (1, -1):
    m, d = box(x, z, s * .092, chest - .066, .052, .066)
    paint(m * front, NAVY * .88)
    seam(d, front & (d < 4 * mm))
    fx = np.abs(x - s * .092)                              # the flap, with its point in the middle
    fd = chest - .030 - .012 * (1 - fx / .052) - z
    fl = np.maximum(np.maximum(fd, fx - .053), z - chest - 2 * mm)
    paint(front * sstep(.6 * mm, -.6 * mm, fl), NAVY * 1.25)
    seam(fl, front & (fl < 4 * mm))
    paint(front * sstep(.6 * mm, 0, np.abs(x - s * .092) - .6 * mm) * (z < chest - .045) * (z > chest - .13), NAVY * .6, .6)
plk, d = box(x, z, 0, neck.z - .3, .016, .4)             # button strip
seam(d, front & (z < neck.z - .06))
for i in range(6):
    r = np.hypot(x, z - (neck.z - .085 - .075 * i))
    paint(front * sstep(5.6 * mm, 5.0 * mm, r), C(0x1D2A66))
    paint(front * sstep(1 * mm, .4 * mm, np.abs(r - 4 * mm)), C(0x4A5CA8), .7)


def disc(cx, cz, r, rings, where=None, u=x, w=z, rays=0):
    """A round badge. rings: (outer share of the radius, colour) from the outside in."""
    a = np.arctan2(w - cz, u - cx)
    q = np.hypot(u - cx, w - cz) / (r * (1 + (.07 * np.cos(a * rays) if rays else 0)))
    for out, col in rings:
        paint((front if where is None else where) * sstep(out + .03, out - .03, q), col)
    paint((front if where is None else where) * sstep(.10, .0, np.abs(q - 1.06)), NAVY * .35, .6)


disc(-.075, chest + .072, .021, [(1, C(0x14161C)), (.93, C(0xE6DFC4)), (.68, GREEN), (.32, C(0xA23A2E))], rays=0)
disc(-.080, chest + .028, .017, [(1, SILVER), (.72, WHITE), (.35, SILVER * .7)], rays=16)
disc(-.105, chest - .030, .016, [(1, SILVER * .85), (.78, SILVER), (.45, C(0x3C4048)), (.25, SILVER)], rays=20)
disc(.092, chest - .070, .028, [(1, C(0xB98A28)), (.90, C(0xEFD27A)), (.62, C(0xD9A93A)), (.40, C(0xF3DF9C))], rays=14)
disc(.092, chest - .034, .006, [(1, SILVER)])
b, d = box(x, z, .092, chest + .020, .047, .0085)          # name strip: only unreadable marks, nobody's name
paint(b * front, WHITE)
b, _ = box(x, z, .092, chest + .020, .045, .0065)
paint(b * front, C(0xB3202C))
glyph = (np.sin(x * 2100) + np.sin(x * 3300 + 1) > .2) & (np.abs(z - chest - .020 - .0012 * np.sin(x * 1500)) < .0026) & (np.abs(x - .092) < .028)
paint(front * glyph, WHITE, .9)
for s, side in ((1, "Left"), (-1, "Right")):               # patches on the upper arms
    a, b_, _ = arm[side]
    ax = np.array((b_ - a).normalized())
    out = np.cross(ax, (0, 1, 0))
    out *= np.sign(out[0] * s + out[2]) or 1
    q = p - np.array(a)
    t, w, o = q @ ax, q[..., 1], n @ out
    where = shirt & (o > .25) & (q @ out > 0) & (x * s > 0)
    if side == "Left":
        b, d = box(w, t, 0, .115, .024, .030)
        paint(b * where, WHITE)
        b, d = box(w, t, 0, .115, .0225, .0285)
        paint(b * where, GREEN)
        paint(where * ((np.abs(t - .118 - .004 * np.sin(w * 480)) < .0022) & (np.abs(w) < .014) | (np.hypot(w - .004, t - .108) < .002)), WHITE)
    else:
        e = np.maximum(np.hypot(w / .024, (t - .115) / .036), 0)
        for r, col in ((1, GOLD), (.90, C(0x15171F)), (.62, GOLD), (.50, C(0x7E2A24)), (.26, WHITE)):
            paint(where * sstep(r + .03, r - .03, e), col)
    fore, hand = np.array(arm[side][1]), np.array(arm[side][2])
    q = ((p - fore) @ ((hand - fore) / np.linalg.norm(hand - fore) ** 2))
    seam((q - .80) * .25, shirt & (x * s > arm[side][1].x * s - .02), 1.2 * mm)       # cuff
yoke = shirt & (n[..., 1] > .1) & (np.abs(x) < .2)            # the back: yoke seam and a pressed middle pleat
seam(z - (neck.z - .115), yoke)
seam(np.abs(x) - .017, yoke & (z < neck.z - .118))
az_ = np.arctan2(y[beltc] - hips.y, x[beltc])                 # where the belt runs, all the way round
bins = np.linspace(-math.pi, math.pi, 37)
mids_ = (bins[1:] + bins[:-1]) / 2
belt_h = np.array([np.median(z[beltc][(az_ >= p0) & (az_ < p1)]) if ((az_ >= p0) & (az_ < p1)).sum() > 30 else np.nan for p0, p1 in zip(bins, bins[1:])])
belt_h = np.interp(mids_, mids_[~np.isnan(belt_h)], belt_h[~np.isnan(belt_h)])
belt_h = sum(np.roll(belt_h, q) for q in (-2, -1, 0, 1, 2)) / 5
belt_z = lambda a: float(np.interp((a + math.pi) % (2 * math.pi) - math.pi, np.r_[mids_ - 2 * math.pi, mids_, mids_ + 2 * math.pi], np.r_[belt_h, belt_h, belt_h]))
print("COP belt", belt_h.round(3))
side_seam = legs & (np.abs(y - (hips.y + .01)) < .0012) & (np.abs(x) > .06) & (z < top - .08)
paint(side_seam, KHAKI * .6, .7)
nmap = img_np(os.path.join(DATA, CL + "_normal.png"), N)[..., :3]
ny = R.blur(nmap[..., 0], 1) + R.blur(nmap[..., 1], 1) - 1.0
rgb *= (np.where(legs, np.maximum(ao, .6), np.clip(ao, 0, 1)) ** .8 * .55 + .45)[..., None]
rgb *= (1 + np.where(legs, .32, .42) * ny)[..., None]
alpha = np.where(legs, .10, .14).astype(np.float32)
save("Police_Cloth", R.bleed(np.dstack([rgb, alpha]).astype(np.float32), empty, 6))
nm = nmap * 2 - 1
bad = nmap[..., 2] < .55                                  # the green rims in the original
nm[bad] = (0, 0, 1)
save("Police_Cloth_Normal", (nm * .5 + .5).astype(np.float32))

# ---- skin: photo base in the hero's tone, moustache, grey goatee, brows and cropped hair painted in 3D
uvb = layout(body)
bk = np.zeros(len(uvb), np.int8)
for q in body.data.polygons:
    bk[list(q.loop_indices)] = 0 if dom[q.vertices[0]] in ("Head", "Neck", "Jaw") or "Eye" in dom[q.vertices[0]] else 1
buf, k = R.rasterise(body, uvb, uvb, bk, np.ones(len(body.data.vertices), np.float32), N)
p, empty = buf[..., :3], k < 0
photo = img_np(os.path.join(DATA, "skins/middleage_asian_male/middleage_lightskinned_male_diffuse2.png"), N)[..., :3]
hx, up, dz, dy = np.abs(p[..., 0]), p[..., 2] - hd.ez, p[..., 2] - nose[2], p[..., 1] - nose[1]
hm = k == 0
face = hm & (hx < .05) & (dy < .06) & (up < .05) & (dz > -.09)
rgb = photo / photo[face].mean(0) * np.array([.735, .53, .41], np.float32)
strand = np.clip(.95 + .22 * R.noise(N, 2, 1), .3, 1.2)
lipz = -.040
mst = hm * sstep(.031, .026, hx) * (dy < .05) * sstep(-.040 - .30 * np.maximum(hx - .018, 0) - .003, -.036 - .30 * np.maximum(hx - .018, 0), dz) * sstep(-.017 - .25 * hx, -.021 - .25 * hx, dz)
gote = hm * (dy < .062) * sstep(.029, .022, hx) * sstep(-.054, -.060, dz) * sstep(-.108, -.098, dz)
sides = hm * (dy < .055) * gauss((hx - .030) ** 2, .0035) * sstep(-.030, -.036, dz) * sstep(-.085, -.075, dz)
paint(mst * strand, C(0x1C1613), .92)
grey = np.clip(.25 + 14 * np.maximum(-.060 - dz, 0) + .2 * R.noise(N, 2, 1), 0, 1)[..., None]
paint(np.maximum(gote, sides * .8) * strand, C(0x2A2422) * (1 - grey) + C(0xB9B2AA) * grey, .85)
bx, bz, bh = R.brow_line(hd)
ts = np.linspace(0, 1, 50)
zc, hh = np.interp(hx, [bx(t) for t in ts], [bz(t) for t in ts]), np.interp(hx, [bx(t) for t in ts], [bh(t) for t in ts])
brow = hm * (dy < .06) * sstep(1.3, .5, np.abs(p[..., 2] - zc) / hh) * sstep(bx(0) - .003, bx(0) + .004, hx) * sstep(bx(1) + .001, bx(1) - .005, hx)
paint(brow * strand, C(0x1F1916), .85)
sc = hm * sstep(-.002, .010, hd.inside(p))
paint(sc, C(0x2B2523), .8)
save("Police_Skin", R.bleed(np.dstack([rgb, np.full((N, N), .34, np.float32)]).astype(np.float32), empty, 6)[::2, ::2])

# ------------------------------------------------------------------ gear: one mesh, colours from a small palette
PAL = {"black": (C(0x17171A), .12), "trim": (C(0x0B0B0D), .55), "navy": (NAVY * .92, .2), "gold": (GOLD, .75), "silver": (SILVER, .85), "white": (WHITE, .3), "brown": (C(0x3E1B16), .5),
       "maroon": (MAROON, .55), "steel": (C(0x9A9DA4), .85), "shoe": (C(0x121214), .62), "sole": (C(0x0A0A0A), .2), "dark": (C(0x23262E), .4), "khaki": (KHAKI * .92, .1)}
names = list(PAL)
pal = np.zeros((32, 128, 4), np.float32)
for i, q in enumerate(names):
    pal[:, i * 8:i * 8 + 8] = (*PAL[q][0], PAL[q][1])
save("Police_Gear", pal)
bm = bmesh.new()
lay_uv, dl = bm.loops.layers.uv.new("UVMap"), bm.verts.layers.deform.verify()
groups = {}


def grp(bone):
    return groups.setdefault(bone, len(groups))


def face_of(vs, col, smooth=True):
    f = bm.faces.new(vs)
    f.smooth = smooth
    for l in f.loops:
        l[lay_uv].uv = ((names.index(col) * 8 + 4) / 128, .5)


def vert(co, bone):
    v = bm.verts.new(co)
    v[dl][grp(bone)] = 1.0
    return v


def loft(rows, col, close=True, caps=True, smooth=True):
    """rows of equal length, each a list of verts"""
    m = len(rows[0])
    for j in range(len(rows) - 1):
        c = col(j) if callable(col) else col
        for i in range(m if close else m - 1):
            face_of((rows[j][i], rows[j][(i + 1) % m], rows[j + 1][(i + 1) % m], rows[j + 1][i]), c, smooth)
    if caps and close:
        face_of(rows[0][::-1], col(0) if callable(col) else col, smooth)
        face_of(rows[-1], col(len(rows) - 2) if callable(col) else col, smooth)


def tube(path, rad, col, bone, seg=10, frame=None):
    d = (Vector(path[-1]) - Vector(path[0])).normalized()
    a = d.orthogonal().normalized()
    b = d.cross(a)
    loft([[vert(Vector(c) + (a * math.cos(2 * math.pi * i / seg) + b * math.sin(2 * math.pi * i / seg)) * r, bone) for i in range(seg)] for c, r in zip(path, rad)], col)


def slab(c, u, w, hu, hw, th, col, bone, corner=.3, seg=16):
    """A flat rounded plate: centre, two axes, half sizes, thickness along u x w"""
    c, u, w = Vector(c), Vector(u).normalized(), Vector(w).normalized()
    q = u.cross(w)
    e = 2 / (corner * 6)
    pt = lambda a, s, h: c + u * hu * s * math.copysign(abs(math.cos(a)) ** e, math.cos(a)) + w * hw * s * math.copysign(abs(math.sin(a)) ** e, math.sin(a)) + q * h
    loft([[vert(pt(2 * math.pi * (i + .5) / seg, s, h), bone) for i in range(seg)] for s, h in ((1, 0), (1, th * .7), (.9, th))], col)


T_body, T_suit = tree(body), tree(suit)
# beret: a leather band round the head, the crown pulled over his right ear
SEG = 40
cx, cyh = 0.0, hd.ear_y - .012
bandz = lambda a: hd.ez + .060 - .020 * (.5 + .5 * math.sin(a)) + .010 * math.cos(a)      # a=-90 deg is the front, 0 his left
rows = []
base = []
for i in range(SEG):
    a = 2 * math.pi * i / SEG
    d = Vector((math.cos(a), math.sin(a), 0))
    best = max(((T_body.ray_cast(Vector((cx, cyh, bandz(a) + dzz)) + d * .3, -d)[0] or Vector((cx, cyh, 0))) - Vector((cx, cyh, 0))).to_2d().length for dzz in (0, .014))
    base.append((d, best + .0045, bandz(a)))
H = hd.top + .016
prof = [(1.0, 0, 0), (1.012, .016, 0), (1.05, .022, .45), (1.10, .036, 1.0), (1.06, .052, 1.0), (.92, None, .85), (.72, None, .55), (.48, None, .3), (.24, None, .1)]
for j, (s, h, flop) in enumerate(prof):
    row = []
    for i, (d, r, z0) in enumerate(base):
        right = max(0, -d.x) ** 1.3
        rr = r * s + flop * (.030 * right + .003 * math.sin(i * 2 * math.pi / SEG * 5 + j)) + flop * .006
        zz = z0 + h if h is not None else H - .030 * s ** 3 - .004 * (1 - s)
        zz -= flop * .030 * right
        c = Vector((cx, cyh, 0)) + d * rr
        if h is None:
            hit = T_body.ray_cast(Vector((c.x, c.y, 3)), Vector((0, 0, -1)))[0]
            if hit and hit.z > hd.ez:
                zz = max(zz, hit.z + .007)
        row.append(vert((c.x, c.y, zz), "Head"))
    rows.append(row)
loft(rows, lambda j: "trim" if j == 0 else "black", caps=False)
tip = vert((cx, cyh, H + .001), "Head")
for i in range(SEG):
    face_of((rows[-1][i], rows[-1][(i + 1) % SEG], tip), "black")
a = math.radians(-68)                                       # silver star above his left eye
i = min(range(SEG), key=lambda q: abs((2 * math.pi * q / SEG) - (a % (2 * math.pi))))
c = (rows[2][i].co + rows[4][i].co) / 2
nrm = Vector((math.cos(a), math.sin(a), .25)).normalized()
u = Vector((0, 0, 1)).cross(nrm).normalized()
w = nrm.cross(u)
cv = vert(c + nrm * .010, "Head")
ring = [vert(c + nrm * .004 + (u * math.cos(2 * math.pi * q / 24) + w * math.sin(2 * math.pi * q / 24)) * (.019 if q % 2 else .013), "Head") for q in range(24)]
for q in range(24):
    face_of((ring[q], ring[(q + 1) % 24], cv), "silver", False)


# shoulder straps that lie on the shirt, seen most from the chase camera
def shoulder(px, py):
    return T_suit.ray_cast(Vector((px, py, 3)), Vector((0, 0, -1)))[0]


for s, side in ((1, "Left"), (-1, "Right")):
    x0, x1 = .070, arm[side][0].x * s + .022
    yc = arm[side][0].y + .004
    K = 14
    grid = []
    for j in range(K + 1):
        px = x0 + (x1 - x0) * j / K
        half = .024 * min(1, .55 + j * .5)
        grid.append([shoulder(s * px, yc + half * q) + Vector((0, 0, h)) for q, h in ((-1.04, .000), (-1, .006), (0, .0075), (1, .006), (1.04, .000))])
    bone = lambda j: side + "Shoulder"
    g = [[vert(c, bone(j)) for c in r] for j, r in enumerate(grid)]
    for j in range(K):
        col = "gold" if j in (4, 6) else "white" if j in (10, 11) else "navy"
        for q in range(4):
            c = col if q in (1, 2) else "navy"
            face_of((g[j][q], g[j][q + 1], g[j + 1][q + 1], g[j + 1][q]) if s > 0 else (g[j][q], g[j + 1][q], g[j + 1][q + 1], g[j][q + 1]), c)
    for e in (g[0][::-1], g[-1]):
        face_of(e if s > 0 else e[::-1], "navy")
    c = grid[1][2] + Vector((0, 0, .001))
    slab(c, (1, 0, 0), (0, 1, 0), .007, .007, .003, "silver", bone(0))
    q = [T_suit.ray_cast(Vector((s * qx, -1, neck.z - qz)), Vector((0, 1, 0))) for qx, qz in ((.058, .045), (.064, .045), (.070, .050), (.076, .055))]        # collar pin
    q = next((c for c in q if c[0] and c[0].y < neck.y - .03), (None,))
    if q[0]:
        slab(q[0] + Vector((0, -.001, 0)), (1, 0, 0), (0, 0, 1), .006, .006, .002, "silver", "Neck" if q[0].z > neck.z else "Spine2")

# belt gear
bz_ = belt_z(-math.pi / 2)
BS = 48
ring = []
for i in range(BS):
    a = 2 * math.pi * i / BS
    d = Vector((math.cos(a), math.sin(a), 0))
    c = Vector((0, hips.y, belt_z(a)))
    r_ = max((T_suit.ray_cast(c + Vector((0, 0, e)) + d * .5, -d)[0] - c).to_2d().length for e in (-.016, 0, .012))
    ring.append((c, d, r_))
rad = [max(ring[i][2], (ring[i - 1][2] + ring[i][2] + ring[(i + 1) % BS][2]) / 3) for i in range(BS)]
loft([[vert(c + d * (r_ + o) + Vector((0, 0, h)), "Hips") for (c, d, _), r_ in zip(ring, rad)] for o, h in ((-.002, -.0205), (.0065, -.019), (.0075, 0), (.0065, .019), (-.002, .0205))], "maroon", caps=False)
for a in (-125, -55, -20, 40, 90, 140, 200):                # loops
    a = math.radians(a)
    i = round(a / (2 * math.pi) * BS) % BS
    c, d, _ = ring[i]
    slab(c + d * (rad[i] + .0085), d.cross(Vector((0, 0, 1))), (0, 0, 1), .006, .025, .005, "khaki", "Hips")
front_p = T_suit.ray_cast(Vector((0, -1, bz_)), Vector((0, 1, 0)))[0]
slab(front_p + Vector((0, -.004, 0)), (1, 0, 0), (0, 0, 1), .034, .023, .006, "silver", "Hips", .33)
slab(front_p + Vector((0, -.010, 0)), (1, 0, 0), (0, 0, 1), .022, .013, .003, "steel", "Hips")
side_p = T_suit.ray_cast(Vector((1, hips.y - .015, belt_z(0))), Vector((-1, 0, 0)))[0]
hold = []
for h, wy, wx, col in ((.045, .030, .012, 0), (.030, .036, .019, 0), (-.03, .036, .021, 0), (-.09, .028, .018, 0), (-.145, .018, .013, 0)):
    c = side_p + Vector((.015 + max(0, -h) * .16, .005 - h * .10, h - .012))
    hold.append([vert(c + Vector((wx * math.copysign(abs(math.cos(t)) ** .7, math.cos(t)), wy * math.copysign(abs(math.sin(t)) ** .7, math.sin(t)), 0)), "Hips") for t in [2 * math.pi * (q + .5) / 14 for q in range(14)]])
loft(hold, "brown")
c = side_p + Vector((.014, 0, .03))
tube([c, c + Vector((.004, -.012, .030)), c + Vector((.004, -.030, .052)), c + Vector((.004, -.034, .056))], (.012, .013, .012, .007), "silver", "Hips")
back_p = T_suit.ray_cast(Vector((-.075, 1, belt_z(math.pi / 2))), Vector((0, -1, 0)))[0]            # a radio on the belt behind, so the back view reads as police too
slab(back_p + Vector((0, -.002, .012)), (-1, 0, 0), (0, 0, 1), .026, .042, .030, "dark", "Hips", .33)
tube([back_p + Vector((-.014, .014, .05)), back_p + Vector((-.014, .014, .12))], (.0045, .003), "trim", "Hips", 8)

# watch on the right wrist, baton in the left hand
f, h = arm["Right"][1], arm["Right"][2]
ax = (h - f).normalized()
u = ax.cross(Vector((0, 1, 0))).normalized()
w = ax.cross(u)
rw = [max(.02, (T_body.ray_cast(h - ax * .012 + (u * math.cos(t) + w * math.sin(t)) * .12, -(u * math.cos(t) + w * math.sin(t)))[3] or .09)) for t in [2 * math.pi * q / 18 for q in range(18)]]
rows = []
for off, g_ in ((-.008, .0015), (-.007, .004), (.007, .004), (.008, .0015)):
    rows.append([vert(h + ax * (off - .012) + (u * math.cos(2 * math.pi * q / 18) + w * math.sin(2 * math.pi * q / 18)) * (.12 - rw[q] + g_), "RightHand") for q in range(18)])
loft(rows, "silver", caps=False)
kn = [head("LeftHand" + q + "1") for q in ("Index", "Pinky")]
mids = head("LeftHandMiddle1")
along = (kn[0] - kn[1]).normalized()                     # across the palm, from little finger to index
fing = (mids - arm["Left"][2]).normalized()
palm = fing.cross(along).normalized()
if palm.z > 0:
    palm = -palm                                        # the palm looks down in the rest pose
grip = mids + palm * .030 - fing * .004
tube([grip + along * t for t in (.085, .080, .055, .040)], (.006, .0125, .0125, .010), "silver", "LeftHand", 14)
tube([grip + along * t for t in (.040, -.44, -.445)], (.0095, .0085, .006), "trim", "LeftHand", 14)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
me = bpy.data.meshes.new("Gear")
bm.to_mesh(me)
bm.free()
gear = bpy.data.objects.new("Gear", me)
scene.collection.objects.link(gear)
for bone, i in sorted(groups.items(), key=lambda q: q[1]):
    gear.vertex_groups.new(name=P + bone)

# ------------------------------------------------------------------ drop what the clothes cover, and the suit's own shoes
def cut(o, gone):
    b = bmesh.new()
    b.from_mesh(o.data)
    b.verts.ensure_lookup_table()
    bmesh.ops.delete(b, geom=[b.verts[i] for i in gone], context='VERTS')
    b.to_mesh(o.data)
    b.free()


def covered(i):
    d, zz = dom[i], V[i][2]
    if not d:
        return True
    if d.endswith("Hand") or "Hand" in d:
        return False
    if d.endswith("ForeArm"):
        s = "Left" if d.startswith("Left") else "Right"
        a, b = arm[s][1], arm[s][2]
        return (Vector(V[i]) - a).dot(b - a) / (b - a).length_squared < .84
    if d in ("Head", "Neck", "Jaw") or "Eye" in d or "Head" in d:
        return zz < neck.z - .06
    return not (d.startswith("Spine") and zz > neck.z - .14 and abs(V[i][0]) < .085 or d.endswith("Shoulder") and zz > neck.z - .03 and abs(V[i][0]) < .07)


cut(body, [i for i in range(len(V)) if covered(i)])
foot = set()
for q in suit.data.polygons:
    if kind[q.loop_indices[0]] == 2:
        foot.update(q.vertices)
print("COP suit shoe verts", len(foot))
cut(suit, foot)
m = shoes.modifiers.new("dec", 'DECIMATE')
m.ratio = .45
R.activate(shoes)
bpy.ops.object.modifier_move_to_index(modifier="dec", index=0)
bpy.ops.object.modifier_apply(modifier="dec")
SP = points(shoes)                                      # the shafts end inside the trousers, or they come through the cloth
cut(shoes, [i for i in range(len(SP)) if SP[i][2] > SP[:, 2].min() + .175])
floor = min((shoes.matrix_world @ v.co).z for v in shoes.data.vertices)
lay = shoes.data.uv_layers.active.data
for q in shoes.data.polygons:
    low = max((shoes.matrix_world @ shoes.data.vertices[i].co).z for i in q.vertices) < floor + .018
    for l in q.loop_indices:
        lay[l].uv = ((names.index("sole" if low else "shoe") * 8 + 4) / 128, .5)


def material(name, tex):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(tex)
    m.node_tree.links.new(t.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    return m


eyes = R.build_eyes(eyes, hd, rig)
R.paint_eyes(512, lambda _, a: save("Police_Eyes", a))
GM = material("Police_Gear", os.path.join(TEX, "Police_Gear.png"))
for o, m in ((body, material("Police_Skin", os.path.join(TEX, "Police_Skin.png"))), (suit, material("Police_Cloth", os.path.join(TEX, "Police_Cloth.png"))), (shoes, GM), (gear, GM), (eyes, material("Police_Eyes", os.path.join(TEX, "Police_Eyes.png")))):
    o.data.materials.clear()
    o.data.materials.append(m)
    for q in o.data.polygons:
        q.material_index = 0
        if o != gear:
            q.use_smooth = True
    if o.parent != rig:
        o.parent = rig
        o.matrix_parent_inverse = rig.matrix_world.inverted()
    if not any(q.type == 'ARMATURE' for q in o.modifiers):
        o.modifiers.new("Armature", 'ARMATURE').object = rig
for o, nme in ((body, "Body"), (suit, "Uniform"), (shoes, "Shoes"), (gear, "Gear"), (eyes, "Eyes")):
    o.name = o.data.name = "Police_" + nme
rig.name = rig.data.name = "Police"
all_ = [body, suit, shoes, gear, eyes]
for o in all_:
    ok = {g.index for g in o.vertex_groups if g.name in rig.data.bones}
    loose = sum(abs(sum(g.weight for g in v.groups if g.group in ok) - 1) > .02 for v in o.data.vertices)
    print("COP", o.name, "tris", sum(len(q.vertices) - 2 for q in o.data.polygons), "loose weights", loose)

if PREVIEW:
    scene.render.engine = 'BLENDER_WORKBENCH'
    sh = scene.display.shading
    sh.light, sh.color_type, sh.show_cavity = 'STUDIO', 'TEXTURE', True
    scene.render.resolution_x, scene.render.resolution_y = 600, 860
    cd = bpy.data.cameras.new("c")
    cam = bpy.data.objects.new("c", cd)
    scene.collection.objects.link(cam)
    scene.camera = cam
    zc = nose[2]
    for i, (loc, look, lens) in enumerate([((.35, -1.5, .5), (0, 0, .55), 32), ((.0, -4.6, 1.0), (0, 0, .92), 50), ((1.6, 3.9, 1.9), (0, 0, .95), 50), ((.25, -1.9, 1.45), (0, 0, 1.38), 60), ((.22, -.85, zc + .05), (0, 0, zc + .02), 55)]):
        cam.location, cd.lens = loc, lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = f"{PREVIEW}_{i}.png"
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)

bpy.ops.object.select_all(action='DESELECT')
for o in [rig] + all_:
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "ND_Police.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                         armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP')
print("COP done")
