"""Realistic head, hands, eyes, brows and hair for the hero. Used by karachi_boy.py; the clothes and shoes are never touched here.
Everything is painted in 3D space (metres, faces -Y, Z up) and rasterised into a new UV layout that only holds what is visible."""
import math, os
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

P = "mixamorig:"
RNG = np.random.default_rng(11)

# a leaner young South Asian face: longer straight nose with a slight bridge, defined cheekbones, relaxed mouth and brow
FACE = {"nose/nose-hump-incr": .50, "nose/nose-scale-vert-incr": .20, "nose/nose-scale-depth-incr": .25, "nose/nose-width1-decr": .25, "nose/nose-width2-decr": .35,
        "nose/nose-point-width-decr": .35, "nose/nose-flaring-decr": .25, "cheek/*-cheek-bones-incr": .35, "cheek/*-cheek-volume-decr": .45, "chin/chin-prominent-incr": .20,
        "chin/chin-bones-incr": .15, "head/head-oval": .25, "head/head-fat-decr": .30, "head/head-scale-horiz-decr": .25, "mouth/mouth-angles-up": .35,
        "mouth/mouth-lowerlip-volume-incr": .30, "mouth/mouth-upperlip-volume-incr": .20, "mouth/mouth-cupidsbow-incr": .25, "mouth/mouth-scale-horiz-decr": .12,
        "eyebrows/eyebrows-trans-forward": .30, "eyebrows/eyebrows-trans-down": .15, "eyes/*-eye-epicanthus-out": .50, "eyes/*-eye-height2-incr": .18, "eyes/*-eye-scale-incr": .30}


def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def gauss(d2, s):
    return np.exp(-d2 / (2 * s * s))


def shape_face(body, TS, targets):
    for k, w in FACE.items():
        for side in ("l", "r") if "*" in k else ("",):
            TS.load_target(body, os.path.join(targets, *k.replace("*", side).split("/")) + ".target.gz", weight=w)


def activate(ob):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def groups_of(ob, rig):
    names = {g.index: g.name.replace(P, "") for g in ob.vertex_groups if g.name in rig.data.bones}
    return [max(((g.weight, names[g.group]) for g in v.groups if g.group in names), default=(0, ""))[1] for v in ob.data.vertices]


class Head:
    """Landmarks measured on the finished face."""
    def __init__(self, body, eyes, nose):
        V = np.array([body.matrix_world @ v.co for v in body.data.vertices])
        E = np.array([eyes.matrix_world @ v.co for v in eyes.data.vertices])
        self.eyes = []
        for s in (1, -1):
            e = E[E[:, 0] * s > 0]
            self.eyes.append(((e.min(0) + e.max(0)) / 2, float((e[:, 2].max() - e[:, 2].min()) / 2)))
        self.ez, self.ey = float(self.eyes[0][0][2]), float(self.eyes[0][0][1])
        self.ex = abs(float(self.eyes[0][0][0]))
        self.nose = np.array(nose)
        near = V[(np.abs(V[:, 2] - self.ez) < .06) & (V[:, 1] > self.ey)]
        mx = np.abs(near[:, 0]).max()
        ear = near[np.abs(near[:, 0]) > mx - .012]
        self.ear_y, self.ear_top, self.ear_x = float(ear[:, 1].mean()), float(ear[:, 2].max()), float(mx)
        self.top = float(V[:, 2].max())
        self.back = float(V[V[:, 2] > self.ez][:, 1].max())
        print("HEAD eye z %.3f x %.3f r %.4f  ear y %.3f top %.3f  top %.3f back %.3f nose" % (self.ez, self.ex, self.eyes[0][1], self.ear_y, self.ear_top, self.top, self.back), self.nose)
        e = math.degrees
        t = self.ear_top - self.ez + .005
        self.line = np.array([(0, .063), (18, .065), (34, .067), (44, .060), (52, .044), (59, .026), (66, .004), (71, -.022), (77, -.026), (81, -.004),
                              (85, t), (104, t), (114, -.004), (126, -.040), (150, -.066), (180, -.070)])

    def az(self, p):
        return np.degrees(np.arctan2(np.abs(p[..., 0]), -(p[..., 1] - self.ear_y)))

    def inside(self, p):
        """Metres above the hairline (negative: bare skin)."""
        a = self.az(p)
        wob = .0022 * np.sin(p[..., 0] * 610) + .0016 * np.sin(p[..., 0] * 1370 + 1) + .0015 * np.sin(p[..., 1] * 900 + 2)
        return p[..., 2] - self.ez - np.interp(a, self.line[:, 0], self.line[:, 1]) + wob


# ------------------------------------------------------------------ mesh
def relayout(body, rig):
    """New UVs: the head gets most of the picture, the hands the rest. Returns the old UVs for sampling the source photo."""
    me, dom = body.data, groups_of(body, rig)
    lay = me.uv_layers.active.data
    old = np.array([l.uv for l in lay], np.float32)
    kind = np.zeros(len(old), np.int8)                  # 0 head, 1 left hand, 2 right hand, 3 inside of the mouth, 4 front of the neck
    for p in me.polygons:
        d = dom[p.vertices[0]]
        li = list(p.loop_indices)
        c = old[li].mean(0)
        k = (1 if d.startswith("Left") else 2) if ("Hand" in d or "ForeArm" in d) else 0 if c[0] > .63 and .14 < c[1] < .84 else 4 if c[1] > .86 and .12 < c[0] < .62 else 3
        kind[li] = k
    new = np.full_like(old, .5455)
    for k, (x0, y0, w, h) in {0: (.008, .008, .53, .984), 1: (.56, .605, .43, .385), 2: (.56, .21, .43, .385), 4: (.56, .01, .43, .19)}.items():
        q = kind == k
        a, b = old[q].min(0), old[q].max(0)
        s = min(w / (b[0] - a[0]), h / (b[1] - a[1]))
        new[q] = (old[q] - a) * s + (x0, y0)
        print("UV", k, "from", a, b, "scale", s)
    if (kind == 3).any():
        new[kind == 3] += (old[kind == 3] - old[kind == 3].mean(0)) * .006
    lay.foreach_set("uv", new.ravel())
    return old, new, kind


def occlusion(body, others, n=40, far=.07):
    vs, fs = [], []
    for o in [body] + others:
        b = len(vs)
        vs += [o.matrix_world @ v.co for v in o.data.vertices]
        fs += [[b + i for i in p.vertices] for p in o.data.polygons]
    t = BVHTree.FromPolygons(vs, fs)
    i = np.arange(n) + .5
    r, a = np.sqrt(i / n), i * 2.399963
    dirs = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - i / n)], 1)
    out = np.zeros(len(body.data.vertices), np.float32)
    for k, v in enumerate(body.data.vertices):
        q = Vector((0, 0, 1)).rotation_difference(v.normal).to_matrix()
        p = vs[k] + v.normal * .0008
        s = 0
        for d in dirs:
            hit = t.ray_cast(p, q @ Vector(d), far)[3]
            s += 1 if hit is None else min(1, hit / far) ** 1.5
        out[k] = s / n
    return out


def rasterise(body, old, new, kind, ao, S):
    """Per texel: position, normal, old uv, occlusion, kind (-1 empty)."""
    me = body.data
    me.calc_loop_triangles()
    co = np.array([body.matrix_world @ v.co for v in me.vertices], np.float32)
    no = np.array([v.normal for v in me.vertices], np.float32)
    lv = np.array([l.vertex_index for l in me.loops])
    att = np.concatenate([co[lv], no[lv], old, ao[lv][:, None]], 1).astype(np.float32)
    buf = np.zeros((S, S, att.shape[1]), np.float32)
    k = np.full((S, S), -1, np.int8)
    for t in me.loop_triangles:
        l = list(t.loops)
        uv = new[l] * S
        x0, y0 = np.maximum(np.floor(uv.min(0)).astype(int) - 1, 0)
        x1, y1 = np.minimum(np.ceil(uv.max(0)).astype(int) + 1, S - 1)
        (ax, ay), (bx, by), (cx, cy) = uv
        d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(d) < 1e-9 or x1 < x0 or y1 < y0:
            continue
        gy, gx = np.mgrid[y0:y1 + 1, x0:x1 + 1] + .5
        w0 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / d
        w1 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / d
        w2 = 1 - w0 - w1
        e = .02
        q = (w0 > -e) & (w1 > -e) & (w2 > -e)
        W = np.stack([w0[q], w1[q], w2[q]], 1).astype(np.float32)
        buf[y0:y1 + 1, x0:x1 + 1][q] = W @ att[l]
        k[y0:y1 + 1, x0:x1 + 1][q] = kind[l[0]]
    return buf, k


def bleed(img, empty, n=10):
    """Spread colours a few pixels past the islands, so mip maps never show seams."""
    empty = empty.copy()
    for _ in range(n):
        for ax, st in ((0, 1), (0, -1), (1, 1), (1, -1)):
            src, ok = np.roll(img, st, ax), ~np.roll(empty, st, ax)
            q = empty & ok
            img[q] = src[q]
            empty &= ~q
    return img


def blur(m, rx, ry=None):
    m = m.astype(np.float32)
    for ax, r in ((1, rx), (0, rx if ry is None else ry)):
        if r > 0:
            c = np.pad(m, [(r + 1, r) if i == ax else (0, 0) for i in range(2)], mode='wrap')
            np.cumsum(c, axis=ax, out=c)
            w = 2 * r + 1
            m = (c[:, w:] - c[:, :-w] if ax else c[w:] - c[:-w]) / w
    return m


def noise(S, rx, ry=None):
    n = blur(blur(RNG.random((S, S), np.float32), rx, ry), rx, ry)
    return (n - n.mean()) / (n.std() + 1e-9)


def cells(S, c):
    """Distance to the nearest of a jittered grid of points: pores and the fine net of lines between them."""
    n = S // c
    j = RNG.random((n, n, 2), np.float32)
    y, x = np.mgrid[0:S, 0:S].astype(np.float32) / c
    iy, ix = np.floor(y).astype(np.int32), np.floor(x).astype(np.int32)
    best = np.full((S, S), 9, np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            a, b = iy + dy, ix + dx
            q = j[a % n, b % n]
            best = np.minimum(best, (a + q[..., 0] - y) ** 2 + (b + q[..., 1] - x) ** 2)
    return np.sqrt(best)


def sample(img, uv):
    H, W = img.shape[:2]
    x, y = np.clip(uv[..., 0] * W - .5, 0, W - 1.001), np.clip(uv[..., 1] * H - .5, 0, H - 1.001)
    ix, iy = x.astype(np.int32), y.astype(np.int32)
    fx, fy = (x - ix)[..., None], (y - iy)[..., None]
    return (img[iy, ix] * (1 - fx) + img[iy, ix + 1] * fx) * (1 - fy) + (img[iy + 1, ix] * (1 - fx) + img[iy + 1, ix + 1] * fx) * fy


def beard_mask(p, hd, lip):
    x, dz, dy = np.abs(p[..., 0]), p[..., 2] - hd.nose[2], p[..., 1] - hd.nose[1]
    up = np.interp(x, [0, .026, .036, .050, .060, .068], [-.017, -.021, -.045, -.036, -.008, .040])     # upper edge: moustache, cheek line, sideburn
    m = sstep(up + .009, up - .013, dz)
    low = np.interp(dy, [0, .03, .07, .11], [-.118, -.116, -.100, -.055])                                # fades out under the jaw
    m = m * sstep(low - .008, low + .010, dz) * sstep(.126, .110, dy)
    m *= 1 - .45 * gauss((x) ** 2, .0035) * (dz > -.036)                                                  # philtrum
    m *= 1 - .55 * gauss((x - .017) ** 2 + (dz + .060) ** 2, .0055)                                       # beside the soul patch
    return m * (1 - np.clip(lip * 2.2, 0, 1))


def brow_line(hd):
    """Centre height above the eye, half width and lean of the hairs along the brow (t: 0 inner end, 1 tail)."""
    x = lambda t: hd.ex - .0205 + .046 * t
    z = lambda t: hd.ez + .0145 + .0062 * math.sin(min(1, t / .66) * math.pi / 2) - .0085 * max(0, t - .62) / .38
    h = lambda t: np.interp(t, [0, .12, .5, .75, 1], [.0022, .0033, .0031, .0021, .0006])
    return x, z, h


def paint_skin(body, hd, photo, old, new, kind, ao, S, save):
    buf, k = rasterise(body, old, new, kind, ao, S)
    p, n, ouv, occ = buf[..., :3], buf[..., 3:6], buf[..., 6:8], buf[..., 8]
    empty = k < 0
    u = S / 2048                                         # sizes below are in 2048 pixels, about 0.3 mm each on the face
    R = lambda q: max(1, int(round(q * u)))
    src = sample(photo, ouv).astype(np.float32)
    lum = src @ np.array([.3, .59, .11], np.float32)
    head = (k == 0) | (k == 4)
    hand = (k == 1) | (k == 2)
    x, dz, dy, up = np.abs(p[..., 0]), p[..., 2] - hd.nose[2], p[..., 1] - hd.nose[1], p[..., 2] - hd.ez
    lip = sstep(.32, .41, (src[..., 0] - src[..., 1]) / (src[..., 0] + 1e-4)) * (head & (x < .034) & (dz > -.066) & (dz < -.024) & (dy < .045))
    lip = blur(lip.astype(np.float32), R(2))
    face = head & (x < .05) & (dy < .06) & (up < .05) & (dz > -.09) & (lip < .05)
    mean = src[face].mean(0)
    base = np.array([.735, .540, .420], np.float32)       # warm wheat brown
    rgb = src / mean
    hmean = src[hand].mean(0) if hand.any() else mean
    rgb[hand] = src[hand] / hmean * (1.0, 1.0, 1.0)
    rgb = 1 + (rgb - 1) * np.array([.85, .85, .85], np.float32)
    # the painted shave of the photo is replaced by our own hairline
    ins = hd.inside(p)
    shave = head * sstep(-.030, .004, ins) + head * (hd.az(p) > 95) * sstep(-.12, -.05, up) * .8
    shave = np.clip(shave, 0, 1)[..., None]
    lo = blur(lum, R(14))[..., None]
    rgb = rgb * (1 - shave) + (1 + .7 * (lum[..., None] - lo)) * shave
    rgb *= base

    def tint(mask, col, k_):
        nonlocal rgb
        a = (np.clip(mask, 0, 1) * k_)[..., None].astype(np.float32)
        rgb = rgb * (1 - a) + rgb * np.array(col, np.float32) * a

    blot = noise(S, R(40)) * .5 + noise(S, R(16)) * .5
    fine = noise(S, R(3))
    ear = head * sstep(hd.ear_x - .016, hd.ear_x - .006, x) * (np.abs(dy - (hd.ear_y - hd.nose[1])) < .04)
    nose = gauss(x ** 2 + (dz - .002) ** 2 + dy ** 2 * .3, .012) * head
    cheek = gauss((x - .040) ** 2 + (dz + .004) ** 2 + (dy - .032) ** 2 * .4, .016) * head
    tint(nose + cheek * .8 + ear, (1.03, .86, .82), .55)
    tint(gauss((x - hd.ex) ** 2 + (up + .015) ** 2 * 2.2 + (p[..., 1] - hd.ey + .010) ** 2 * .3, .010) * head, (.80, .74, .76), .60)    # under the eyes
    tint(gauss((x - hd.ex) ** 2 * .6 + (up - .008) ** 2 * 2 + (p[..., 1] - hd.ey + .010) ** 2 * .3, .010) * head, (.86, .78, .76), .55)    # lids
    tint(head * sstep(.03, .055, up) * (dy < .07), (1.02, 1.0, .94), .5)
    tint(head * gauss((dz + .125) ** 2, .02), (.93, .89, .87), .7)                                            # neck, a little darker
    tint(np.clip(blot, 0, 2) / 2, (.97, .90, .88), .45)
    tint(np.clip(-blot, 0, 2) / 2, (1.03, 1.03, 1.0), .45)
    rgb *= (1 + .012 * fine)[..., None]
    for _ in range(9):                                   # a few small marks
        c = np.array([RNG.uniform(-.055, .055), 0, RNG.uniform(-.06, .05)])
        q = gauss((p[..., 0] - c[0]) ** 2 + (dz - c[2]) ** 2, RNG.uniform(.0005, .0009)) * head * (dy < .07)
        tint(q, (.62, .50, .45), .6)
    lipc = np.array([.590, .350, .315], np.float32) * (.86 + .28 * (lum / (mean @ np.array([.3, .59, .11])))[..., None])
    a = (lip * .82)[..., None]
    rgb = rgb * (1 - a) + lipc * a

    # stubble: a soft shadow plus single hairs, longer along the face's vertical (u in this layout)
    bm_ = beard_mask(p, hd, lip) * head
    patch = np.clip(.85 + .22 * noise(S, R(12)), .35, 1.1)
    hairs = blur((RNG.random((S, S), np.float32) > 1 - .055 / u).astype(np.float32), R(2) if u >= 1 else 1, 0) * 5
    hairs = np.clip(hairs, 0, 1) * sstep(.05, .9, bm_ * patch)
    tint(bm_ * patch, (.66, .67, .71), .60)
    a = (hairs * .52)[..., None]
    rgb = rgb * (1 - a) + np.array([.085, .062, .05], np.float32) * a

    # scalp under the hair, with a hairline made of follicles instead of an edge
    sc = head * sstep(-.004, .011, ins)
    fol = blur((RNG.random((S, S), np.float32) > .80).astype(np.float32), R(1), R(1)) * 5
    edge = np.clip(sc * 1.25 - (1 - np.clip(fol, 0, 1)) * (1 - sc) * .8, 0, 1)
    a = (edge * .95)[..., None]
    rgb = rgb * (1 - a) + np.array([.060, .046, .038], np.float32) * a

    # brows: soft base under the hair cards
    bx, bz, bh = brow_line(hd)
    ts = np.linspace(0, 1, 60)
    tt = np.interp(x, [bx(t) for t in ts], ts)
    zc = np.interp(x, [bx(t) for t in ts], [bz(t) for t in ts])
    hh = np.interp(x, [bx(t) for t in ts], [bh(t) for t in ts])
    brow = head * (dy < .06) * sstep(1.25, .45, np.abs(p[..., 2] - zc) / hh) * sstep(bx(0) - .003, bx(0) + .004, x) * sstep(bx(1) + .001, bx(1) - .005, x)
    bf = np.clip(.65 + .35 * noise(S, R(1), R(3)), 0, 1)
    a = (brow * bf * .50)[..., None]
    rgb = rgb * (1 - a) + np.array([.075, .055, .045], np.float32) * a

    if hand.any():                                       # knuckles and nails keep the photo; add warmth where the skin creases
        hp = np.clip((blur(lum, R(10)) - lum) * 9, 0, 1) * hand
        tint(hp, (.86, .68, .62), .6)
    rgb *= (.80 + .20 * np.clip(occ, 0, 1))[..., None]
    rgb[k == 3] = (.25, .08, .07)

    # ---- relief in millimetres
    pore = 1 - np.clip(cells(S, max(3, R(4))) / .55, 0, 1)
    net = cells(S, max(4, R(7)))
    porous = head * (.55 + .9 * nose + .7 * cheek + .4 * gauss(x ** 2 + (up - .04) ** 2, .02)) * (1 - lip) * (1 - .8 * sc) + hand * .35
    h = -.034 * pore * porous + .020 * net * (1 - lip) + .010 * fine
    h += .030 * noise(S, R(6)) * (1 - lip) * .5
    h += np.clip((lum - blur(lum, R(6))) * 1.9, -.16, .16) * (1 - shave[..., 0]) * np.where(hand, 1.3, 1)
    wr = noise(S, R(9), R(1))                            # lip lines run up and down the lip
    h += lip * (.040 * wr - .02 * np.abs(wr))
    fl = noise(S, R(1), R(26))
    h += .012 * fl * head * gauss((up - .043) ** 2, .012) * (dy < .06)
    h += .030 * hairs + .05 * brow * noise(S, R(1), R(3))
    h[empty] = 0
    h = h.astype(np.float32)
    # millimetres per texel, measured on each kind of island
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / 2
    mm = np.linalg.norm(np.roll(p, -1, 1) - p, axis=2) * 1000
    inner = ~(empty | np.roll(empty, 1, 0) | np.roll(empty, -1, 0) | np.roll(empty, 1, 1) | np.roll(empty, -1, 1))
    mm = np.where(hand, np.median(mm[hand & inner]) if hand.any() else 1, np.median(mm[head & inner]))
    print("SKIN mm per texel: head %.3f" % np.median(mm[head]), "lip texels", int((lip > .5).sum()), "beard", int((bm_ > .5).sum()), "mean", mean)
    g = np.where(inner, 1 / mm, 0)
    nm = np.dstack([-gx * g, -gy * g, np.ones_like(h)])
    nm /= np.linalg.norm(nm, axis=2, keepdims=True)

    smooth = .40 + .10 * nose + .07 * head * gauss(x ** 2 + (up - .035) ** 2, .022) + .03 * blot - .10 * pore * porous
    smooth = smooth * (1 - lip) + .54 * lip
    smooth -= .10 * bm_ + .22 * sc + .06 * hand
    thin = np.clip(ear * 1.0 + nose * .5 + lip * .4 + hand * .25, 0, 1)
    one = np.ones((S, S, 1), np.float32)
    save("Hero_Skin", bleed(np.concatenate([rgb.astype(np.float32), one], 2), empty))
    save("Hero_Skin_Normal", np.concatenate([bleed(nm.astype(np.float32), empty) * .5 + .5, one], 2))
    save("Hero_Skin_Mask", bleed(np.concatenate([np.dstack([smooth, np.clip(occ, 0, 1), thin]).astype(np.float32), one], 2), empty))


# ------------------------------------------------------------------ eyes
def build_eyes(old, hd, rig):
    """Two spheres with a raised cornea. uv: polar, 0.5 = the pupil, 0.5 of radius = 110 degrees off it."""
    vs, fs, uvs, RINGS, SEG = [], [], [], 18, 32
    for c, r in hd.eyes:
        r *= .992
        b = len(vs)
        vs.append((c[0], c[1] - r * 1.055, c[2]))
        uvs.append((.5, .5))
        for i in range(1, RINGS + 1):
            th = math.radians(110) * (i / RINGS) ** 1.25
            bulge = 1 + .055 * float(sstep(math.radians(33), math.radians(12), th))
            for s in range(SEG):
                f = 2 * math.pi * s / SEG
                vs.append((c[0] + r * bulge * math.sin(th) * math.cos(f), c[1] - r * bulge * math.cos(th), c[2] + r * bulge * math.sin(th) * math.sin(f)))
                q = .5 * th / math.radians(110)
                uvs.append((.5 + q * math.cos(f), .5 + q * math.sin(f)))
        for s in range(SEG):
            fs.append((b, b + 1 + s, b + 1 + (s + 1) % SEG))
        for i in range(RINGS - 1):
            for s in range(SEG):
                a0, a1 = b + 1 + i * SEG + s, b + 1 + i * SEG + (s + 1) % SEG
                fs.append((a0, a0 + SEG, a1 + SEG, a1))
    return head_mesh("Eyes", vs, fs, uvs, rig, old)


def head_mesh(name, vs, fs, uvs, rig, replace=None, normals=None, colors=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, v)) for v in vs], [], fs)
    lv = np.array([l.vertex_index for l in me.loops])
    lay = me.uv_layers.new(name="UVMap")
    lay.data.foreach_set("uv", np.array(uvs, np.float32)[lv].ravel())
    if colors is not None:
        ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
        ca.data.foreach_set("color", np.array(colors, np.float32)[lv].ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    if normals is not None:
        me.normals_split_custom_set_from_vertices([tuple(map(float, q)) for q in normals])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.vertex_groups.new(name=P + "Head").add(range(len(vs)), 1.0, 'REPLACE')
    ob.parent = rig
    ob.matrix_parent_inverse = rig.matrix_world.inverted()
    ob.modifiers.new("Armature", 'ARMATURE').object = rig
    return ob


def paint_eyes(S, save):
    y, x = (np.mgrid[0:S, 0:S].astype(np.float32) + .5) / S - .5
    r, a = np.hypot(x, y) * 220, np.arctan2(y, x)                        # degrees off the pupil
    IR, PU = 26.0, 9.5
    def ang(n, seed):                                                    # noise around the circle, periodic
        g = np.random.default_rng(seed).random(n)
        q = (a / (2 * math.pi) % 1) * n
        i = q.astype(int) % n
        f = q - np.floor(q)
        return g[i] * (1 - f) + g[(i + 1) % n] * f
    fib = .45 * ang(230, 1) + .35 * ang(110, 2) + .2 * ang(37, 3)
    t = np.clip((r - PU) / (IR - PU), 0, 1)
    dark, mid, lite = np.array([.085, .045, .028]), np.array([.235, .125, .065]), np.array([.40, .235, .115])
    iris = dark + (mid - dark) * sstep(.0, .35, t)[..., None]
    iris = iris + (lite - iris) * (np.clip(fib * 1.5 - .45, 0, 1) * sstep(.05, .3, t) * sstep(1, .55, t))[..., None]
    iris *= (1 - .75 * sstep(.72, 1.0, t))[..., None]                     # limbal ring
    iris *= (sstep(PU - .8, PU + 1.2, r))[..., None] * .97 + .03
    sc = np.empty((S, S, 3))
    sc[:] = (.80, .765, .735)
    sc *= (1 - .30 * sstep(40, 85, r))[..., None] ** np.array([.5, 1.2, 1.2])
    rng = np.random.default_rng(5)
    vein = np.zeros((S, S), np.float32)                                  # thin wandering vessels from the corners inwards
    for _ in range(46):
        th, rad = rng.choice([0, math.pi]) + rng.normal() * .55, rng.uniform(80, 105)
        for _ in range(int(rng.uniform(60, 150))):
            px, py = int((.5 + rad / 220 * math.cos(th)) * S), int((.5 + rad / 220 * math.sin(th)) * S)
            if 0 <= px < S and 0 <= py < S:
                vein[py, px] = 1
            rad -= .32
            th += rng.normal() * .010
            if rad < 38:
                break
    vein = np.clip(blur(vein, 1) * 3, 0, 1) * sstep(34, 60, r)
    sc = sc * (1 - .30 * vein[..., None]) + np.array([.62, .22, .18]) * .30 * vein[..., None]
    m = sstep(IR - 1.6, IR + 1.4, r)[..., None]
    col = iris * (1 - m) + sc * m
    lid = 1 - .55 * sstep(.045, .135, y) - .16 * sstep(-.09, -.15, y)      # the lids shade the ball
    lid *= 1 - .25 * sstep(.16, .26, np.abs(x))
    col *= lid[..., None]
    save("Hero_Eyes", np.dstack([col, np.ones((S, S))]).astype(np.float32))


# ------------------------------------------------------------------ hair cards
def strand_sheet(S, cols, per, save, name, seed, width=1.5):
    """One column per kind of card. v: root 0 to tip 1. rgb: strand shade, alpha: coverage.
    `per`: strands on a card, or one number for each column."""
    rng = np.random.default_rng(seed)
    W = S // cols
    out = np.zeros((S, S, 4), np.float32)
    v = (np.arange(S, dtype=np.float32) + .5) / S
    xs = np.arange(W, dtype=np.float32) + .5
    for c in range(cols):
        al, sh = np.zeros((S, W), np.float32), np.full((S, W), .5, np.float32)
        for i in range(per[c] if isinstance(per, (list, tuple)) else per):
            x0 = rng.uniform(.13, .87) * W
            to = .5 * W + (x0 - .5 * W) * rng.uniform(.25, .95) + rng.normal() * W * .05       # locks close towards the tip
            end = rng.uniform(.62, .985)
            cx = x0 + (to - x0) * v ** 1.6 + rng.normal() * W * .035 * np.sin(v * rng.uniform(2, 5) + rng.random() * 6)
            w = width * S / 1024 * rng.uniform(.7, 1.35) * np.clip((end - v) / (end * .45), 0, 1) ** .6
            d = np.abs(xs[None, :] - cx[:, None])
            a = np.clip(w[:, None] - d + .5, 0, 1) * (v < end)[:, None]
            s = rng.uniform(.35, 1.0)
            q = a > .02
            sh[q] = sh[q] * (1 - a[q]) + s * a[q]
            al = np.maximum(al, a)
        out[:, c * W:(c + 1) * W, :3] = sh[..., None]
        out[:, c * W:(c + 1) * W, 3] = al
    save(name, out)


class Cards:
    def __init__(self, cols):
        self.v, self.f, self.uv, self.n, self.c, self.cols = [], [], [], [], [], cols

    def add(self, pts, sides, nors, width, col, shade, full=1.0):          # full 0: the root fades in, for the hairline
        b, m = len(self.v), len(pts) - 1
        for i, (p, s, n) in enumerate(zip(pts, sides, nors)):
            t = i / m
            w = width * (1 - .25 * t) / 2
            for q in (-1, 1):
                self.v.append(p + s * w * q + n * (-.0006 * 1))
                self.uv.append(((col + .5 + .47 * q) / self.cols, .002 + .996 * t))
                self.n.append(n)
                g = (.38 + .62 * t ** .7) * shade
                self.c.append((g, t, full, 1))
            if i < m:
                k = b + 2 * i
                self.f.append((k, k + 1, k + 3, k + 2))


def scatter(body, weight, n):
    me = body.data
    me.calc_loop_triangles()
    co = np.array([body.matrix_world @ v.co for v in me.vertices])
    no = np.array([v.normal for v in me.vertices])
    tr = np.array([t.vertices for t in me.loop_triangles])
    a, b, c = co[tr[:, 0]], co[tr[:, 1]], co[tr[:, 2]]
    ar = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2 * weight((a + b + c) / 3)
    i = RNG.choice(len(tr), n, p=ar / ar.sum())
    r1, r2 = np.sqrt(RNG.random((n, 1))), RNG.random((n, 1))
    w = np.concatenate([1 - r1, r1 * (1 - r2), r1 * r2], 1)[..., None]
    q = (co[tr[i]] * w).sum(1)
    m = (no[tr[i]] * w).sum(1)
    return q, m / np.linalg.norm(m, axis=1, keepdims=True)


def unit(a):
    return a / (np.linalg.norm(a) + 1e-9)


def build_hair(body, hd, rig, tree, old):
    """Side-swept short cut: a lifted fringe brushed to his left, close sides and nape."""
    K = Cards(8)
    ctr = np.array([0, hd.ear_y - .004, hd.ez + .030])
    whorl = np.array([-.014, hd.back - .034, hd.top])
    dead = lambda p: (np.abs(p[:, 0]) > hd.ear_x - .015) & (p[:, 2] < hd.ear_top + .010) & (np.abs(p[:, 1] - hd.ear_y) < .042)
    fronty = hd.ey - .012

    def dens(p):
        i = hd.inside(p)
        d = sstep(-.0005, .003, i) * (1 + 1.1 * sstep(.022, .004, i))           # thicker along the hairline
        whirl = gauss(((p[:, :2] - whorl[:2]) ** 2).sum(1), .020) * (p[:, 2] > hd.ez + .05)          # hairs part here: more of them, or the scalp shows
        return d * ~dead(p) * (1 + .5 * sstep(.05, .085, p[:, 2] - hd.ez) + 3.5 * whirl)

    def fine(p):                                                                  # single thin hairs that break up the hairline
        i = hd.inside(p)
        return sstep(-.0045, .001, i) * sstep(.011, .005, i) * ~dead(p)

    roots, nor = scatter(body, dens, 2150)
    r2, n2 = scatter(body, fine, 620)
    thin = np.arange(len(roots) + len(r2)) >= len(roots)
    roots, nor = np.concatenate([roots, r2]), np.concatenate([nor, n2])
    clump = RNG.normal(size=(9, 3)) * 60
    for p0, n0, wisp in zip(roots, nor, thin):
        ins = float(hd.inside(p0[None])[0])
        if (not wisp and ins < .0015) or dead(p0[None])[0]:
            continue
        T = float(sstep(.40, .80, n0[2]))                                         # top of the head
        up = p0[2] - hd.ez
        front = float(sstep(fronty + .055, fronty + .012, p0[1])) * float(sstep(.045, .058, up))
        T = max(T, front)
        rad = p0 - whorl
        rad[2] = 0
        dist = np.linalg.norm(rad)
        out = unit(rad)
        swirl = unit(np.array([-out[1], out[0], 0]))
        crown = unit(out + .7 * swirl)
        sweep = unit(np.array([.95, .30 - .75 * float(sstep(.10, .03, abs(p0[1] - fronty))) * 0 + .25, .0]))        # to his left and back
        fw = max(float(sstep(.035, .075, dist)), float(sstep(.013, .006, dist)))                     # the very middle is combed over
        dtop = unit(crown * (1 - fw) + sweep * fw)
        dtop = unit(dtop * (1 - .55 * front) + np.array([.55, .55, .75]) * .55 * front)
        back = float(sstep(.0, .06, p0[1] - hd.ear_y))
        dside = unit(np.array([0, .60 * (1 - back) + .05, -1.0]))
        d = unit(dtop * T + dside * (1 - T))
        c = np.sin(clump @ p0 + np.arange(9))                                     # neighbours lean the same way: locks
        d = unit(d + np.array([c[0] + c[1], c[2] + c[3], .5 * c[4]]) * (.10 + .10 * T) + RNG.normal(size=3) * .09)
        low = float(sstep(.035, -.045, up))
        L = (.047 + .017 * front) * T + (.023 - .010 * low) * (1 - T)
        L *= RNG.uniform(.78, 1.15) * (1 + .10 * c[5]) * (RNG.uniform(.35, .75) if wisp else 1)
        lift = (.42 + .42 * front) * T + .16 * (1 - T)
        lift *= RNG.uniform(.55, 1.2) * (.35 + .65 * fw * T + .65 * (1 - T))                        # lies flat around the whorl
        seg = 6 if T > .5 else 4
        p, st = p0 - n0 * .001, L / seg
        pts, nn, sd = [], [], []
        n = n0
        for i in range(seg + 1):
            t = i / seg
            tan = unit(d - n * d.dot(n))
            h = lift * (1 - t) ** 1.2 - .10 * t * T                              # rises at the root, lies down at the tip
            g = unit(tan * math.cos(h) + n * math.sin(h))
            s = unit(np.cross(g, n))
            sph = unit((p - ctr) * np.array([1, .85, 1]))
            pts.append(p.copy())
            sd.append(s)
            nn.append(unit(n * .45 + sph * .55 + s * .22 * c[6] + RNG.normal(size=3) * .02))
            p = p + g * st
            loc, nb, _, dd = tree.find_nearest(Vector(p))
            nb, loc = np.array(nb), np.array(loc)
            off = (p - loc).dot(nb)
            least = .0014 + .0035 * T * min(1, t * 2)
            if off < least:
                p = p + nb * (least - off)
            if nb.dot(sph) > .3:
                n = unit(n * .4 + nb * .6)
        w = (.0125 * T + .0095 * (1 - T)) * RNG.uniform(.8, 1.25) * (.55 if wisp else 1)
        K.add(pts, sd, nn, w, int(RNG.integers(6, 8) if wisp else RNG.integers(6)), RNG.uniform(.78, 1.1), 0. if wisp else float(sstep(.004, .012, ins)))
    print("HAIR cards", len(K.f))
    return head_mesh("Hair", K.v, K.f, K.uv, rig, old, K.n, K.c)


def build_brows(body, hd, rig, tree, old):
    K = Cards(8)
    bx, bz, bh = brow_line(hd)
    for s in (1, -1):
        for i in range(190):
            t = RNG.random() ** 1.1
            x, h = bx(t), float(bh(t))
            e = RNG.uniform(-1, 1)
            z = bz(t) + e * h
            hit = tree.ray_cast(Vector((s * x, -1, z)), Vector((0, 1, 0)))
            if hit[0] is None:
                continue
            p, n = np.array(hit[0]), np.array(hit[1])
            a = math.radians(np.interp(t, [0, .15, .5, 1], [80, 52, 22, -14]) - e * 20 * (t > .1) + RNG.normal() * 7)
            d = np.array([s * math.cos(a), 0, math.sin(a)])
            L = np.interp(t, [0, .3, .8, 1], [.0065, .0085, .0080, .0055]) * RNG.uniform(.8, 1.15)
            pts, sd, nn = [], [], []
            for q in range(4):
                g = unit(d - n * d.dot(n))
                pts.append(p + n * (.0009 + .0012 * math.sin(q / 3 * math.pi * .8)))
                sd.append(unit(np.cross(g, n)))
                nn.append(n)
                p = p + g * L / 3
                loc, nb, _, _ = tree.find_nearest(Vector(p))
                p, n = np.array(loc), unit(np.array(nb) + n)
            K.add(pts, sd, nn, .0024, int(RNG.integers(8)), RNG.uniform(.8, 1.1), 0.)
    return head_mesh("Brows", K.v, K.f, K.uv, rig, old, K.n, K.c)


def upgrade(body, clothes, parts, rig, nose, photo, save, size):
    """Replaces eyes, brows and hair in `parts` and repaints the skin. Returns the new parts; the old ones are for the pedestrian."""
    hd = Head(body, parts["Eyes"], nose)
    old, new, kind = relayout(body, rig)
    me = body.data
    tree = BVHTree.FromPolygons([body.matrix_world @ v.co for v in me.vertices], [list(p.vertices) for p in me.polygons])
    out = dict(parts)
    out["Eyes"] = build_eyes(parts["Eyes"], hd, rig)
    ao = occlusion(body, [clothes, out["Eyes"]])
    paint_skin(body, hd, photo, old, new, kind, ao, size, save)
    paint_eyes(1024, save)
    out["Hair"] = build_hair(body, hd, rig, tree, parts["Hair"])
    out["Brows"] = build_brows(body, hd, rig, tree, parts["Brows"])
    strand_sheet(1024, 8, [34] * 6 + [11] * 2, save, "Hero_Hair", 21)
    strand_sheet(512, 8, 5, save, "Hero_Brows", 22, 1.9)
    return out
