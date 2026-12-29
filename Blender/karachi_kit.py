"""NEON DASH: KARACHI RUN - Saddar street kit, vehicles and obstacles.
Run: blender --background --factory-startup --python Blender/karachi_kit.py -- <project dir> [preview prefix]
Writes ND_KarachiCity.fbx (street, building and furniture pieces) and ND_KarachiTraffic.fbx (vehicles and obstacles).

Written in UNITY coordinates (x right, y up, z forward, metres). Colour and baked ambient occlusion live in the vertex
colours (linear), so a whole block needs only a few materials: K_Road, K_Paver, K_Wall, K_Stone, K_Paint, K_Gloss, K_Atlas."""
import bpy, json, math, os, random, sys, faulthandler
faulthandler.enable()
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
ROOT, PREVIEW = ARGS[0], ARGS[1] if len(ARGS) > 1 else None
OUT = os.path.join(ROOT, "Assets/NeonDash/Art/Karachi")
os.makedirs(OUT, exist_ok=True)
CELLS = json.load(open(os.path.join(ROOT, "Blender/signs/atlas.json")))
CHUNK, KERB, FAC = 40.0, 4.35, 8.6          # facade line at x = +-8.6
PAVE = 0.16


def lin(h):
    c = [((h >> s) & 255) / 255 for s in (16, 8, 0)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c)


W_ = (1.0, 1.0, 1.0)
STEEL, DARK, BLACK, WOOD, RUST = lin(0x9AA0A6), lin(0x34383D), lin(0x15161A), lin(0x7A5434), lin(0x7B4A2E)
CREAM, TEAL, RED, YEL, GRN, BLUE, WHITE = lin(0xE6D9B8), lin(0x2F8F8B), lin(0xB3201C), lin(0xF2B81F), lin(0x176B45), lin(0x1B62A8), lin(0xECEAE2)


def tob(p):
    return Vector((-p[0], -p[2], p[1]))


class Piece:
    def __init__(self, name, ao=True):
        self.name, self.ao, self.v, self.f = name, ao, [], []      # f: (indices, mat, col, uvs, smooth)
        self.xf = lambda p: p

    def poly(self, pts, m, col=W_, n=None, uv=None, smooth=False):
        """n: wanted normal in local space. uv: corner list, or None for planar metres."""
        w = [self.xf(p) for p in pts]
        a, b, c = Vector(w[0]), Vector(w[1]), Vector(w[2])
        q = (b - a).cross(c - a)
        if n is not None:
            o = Vector(self.xf((0, 0, 0)))
            nw = Vector(self.xf(n)) - o
            # cross() of a left-handed frame and the mirrored mapping cancel: compare in Blender space
            qb = (tob(w[1]) - tob(w[0])).cross(tob(w[2]) - tob(w[0]))
            if qb.dot(tob(nw)) < 0:
                w = w[::-1]
                uv = uv[::-1] if uv else None
        if uv is None:
            ax = max(range(3), key=lambda i: abs(q[i]))
            uv = [((p[2], p[1]), (p[0], p[2]), (p[0], p[1]))[ax] for p in w]
        i0 = len(self.v)
        self.v += w
        self.f.append((list(range(i0, i0 + len(w))), m, col, uv, smooth))

    def quad(self, a, b, c, d, m, col=W_, n=None, cell=None, crop=(0, 0, 1, 1)):
        """a bottom-left, b bottom-right, c top-right, d top-left as the viewer sees it."""
        uv = None
        if cell:
            x, y, w, h = CELLS[cell]
            u0, u1 = (x + 2 + (w - 4) * crop[0]) / 2048, (x + 2 + (w - 4) * crop[2]) / 2048
            v0, v1 = 1 - (y + h - 2 - (h - 4) * crop[1]) / 2048, 1 - (y + h - 2 - (h - 4) * crop[3]) / 2048
            uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        self.poly([a, b, c, d], m, col, n, uv)

    def box(self, x0, x1, y0, y1, z0, z1, m="K_Paint", col=W_, skip="", cells=None):
        """Faces l r d u b f (-x +x -y +y -z +z). cells: {face: atlas cell}."""
        x0, x1, y0, y1, z0, z1 = min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), min(z0, z1), max(z0, z1)
        F = {"l": ((x0, y0, z1), (x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (-1, 0, 0)), "r": ((x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0), (1, 0, 0)),
             "d": ((x0, y0, z1), (x1, y0, z1), (x1, y0, z0), (x0, y0, z0), (0, -1, 0)), "u": ((x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1), (0, 1, 0)),
             "b": ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (0, 0, -1)), "f": ((x1, y0, z1), (x0, y0, z1), (x0, y1, z1), (x1, y1, z1), (0, 0, 1))}
        for k, (a, b, c, d, n) in F.items():
            if k in skip:
                continue
            if cells and k in cells:
                self.quad(a, b, c, d, "K_Atlas", W_, n, cells[k])
            else:
                self.quad(a, b, c, d, m, col, n)

    def tube(self, a, b, r, m="K_Paint", col=STEEL, seg=6, r2=None, caps=True):
        a, b = Vector(a), Vector(b)
        ax = (b - a).normalized()
        u = ax.cross(Vector((0, 1, 0)) if abs(ax.y) < .9 else Vector((1, 0, 0))).normalized()
        w = ax.cross(u)
        r2 = r if r2 is None else r2
        d = [u * math.cos(2 * math.pi * i / seg) + w * math.sin(2 * math.pi * i / seg) for i in range(seg)]
        for i in range(seg):
            j = (i + 1) % seg
            self.poly([a + d[i] * r, a + d[j] * r, b + d[j] * r2, b + d[i] * r2], m, col, tuple(d[i] + d[j]), smooth=True)
        if caps:
            self.poly([a + q * r for q in d], m, col, tuple(-ax))
            if r2 > 1e-4:
                self.poly([b + q * r2 for q in d], m, col, tuple(ax))

    def ball(self, c, r, m="K_Paint", col=W_, seg=6, rows=4, sy=1.0):
        P = lambda i, j: (c[0] + r * math.sin(math.pi * j / rows) * math.cos(2 * math.pi * i / seg), c[1] + r * sy * math.cos(math.pi * j / rows), c[2] + r * math.sin(math.pi * j / rows) * math.sin(2 * math.pi * i / seg))
        for j in range(rows):
            for i in range(seg):
                q = [P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)]
                if j == 0:
                    q = [q[0], q[2], q[3]]
                elif j == rows - 1:
                    q = [q[0], q[1], q[2]]
                mid = [sum(p[k] for p in q) / len(q) - c[k] for k in range(3)]
                self.poly(q, m, col, tuple(mid), smooth=True)

    def loft(self, rings, m, col=W_, smooth=True, close=False, cols=None):
        """rings: lists of points with equal count, closed around; faces point away from the ring centre."""
        for r in range(len(rings) - 1):
            A, B = rings[r], rings[r + 1]
            cen = sum((Vector(p) for p in A + B), Vector()) / (2 * len(A))
            for i in range(len(A)):
                j = (i + 1) % len(A)
                q = [A[i], A[j], B[j], B[i]]
                mid = sum((Vector(p) for p in q), Vector()) / 4 - cen
                self.poly(q, m, cols[r] if cols else col, tuple(mid), smooth=smooth)
        if close:
            for R, o in ((rings[0], rings[1]), (rings[-1], rings[-2])):
                self.poly(R, m, col, tuple(Vector(R[0]) - Vector(o[0])))

    def wire(self, a, b, sag=.5, r=.012, col=BLACK, n=7):
        """Three-sided cable; thick enough not to shimmer at a distance."""
        a, b = Vector(a), Vector(b)
        P = [a.lerp(b, i / n) - Vector((0, sag * 4 * (i / n) * (1 - i / n), 0)) for i in range(n + 1)]
        for i in range(n):
            self.tube(P[i], P[i + 1], r, col=col, seg=3, caps=False)

    def done(self):
        """Weld for smooth shading, bake AO x colour into the corners, make the object."""
        key, vs, remap = {}, [], []
        for p in self.v:
            k = (round(p[0], 4), round(p[1], 4), round(p[2], 4))
            if k not in key:
                key[k] = len(vs)
                vs.append(tob(p))
            remap.append(key[k])
        faces = [[remap[i] for i in f[0]] for f in self.f]
        ok = [i for i, f in enumerate(faces) if len(set(f)) == len(f)]
        me = bpy.data.meshes.new(self.name)
        me.from_pydata(vs, [], [faces[i] for i in ok])
        mats = []
        uvl, ca = me.uv_layers.new(name="UVMap"), me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
        bvh = BVHTree.FromPolygons(vs, [faces[i] for i in ok]) if self.ao else None
        rng, cache = random.Random(1), {}
        dirs = []
        for i in range(14):                              # cosine-weighted directions around +z
            u, a = (i + .5) / 14, i * 2.399963
            dirs.append(Vector((math.sqrt(u) * math.cos(a), math.sqrt(u) * math.sin(a), math.sqrt(1 - u))))
        for poly, i in zip(me.polygons, ok):
            idx, m, col, uv, smooth = self.f[i]
            if m not in mats:
                mats.append(m)
            poly.material_index, poly.use_smooth = mats.index(m), smooth
            n, cen = poly.normal.copy(), poly.center.copy()
            q = Vector((0, 0, 1)).rotation_difference(n)
            for c, li in enumerate(poly.loop_indices):
                uvl.data[li].uv = uv[c]
                ao = 1.0
                if bvh:
                    p = me.vertices[me.loops[li].vertex_index].co
                    p = p.lerp(cen, min(.12, .06 / max(.01, (p - cen).length))) + n * .012
                    k = (tuple(round(x, 2) for x in p), tuple(round(x, 1) for x in n))
                    if k not in cache:
                        hit = 0
                        for d in dirs:
                            w = q @ d
                            h = bvh.ray_cast(p, w, 2.2)
                            if h[0] is not None:
                                hit += 1 - (h[3] / 2.2) * .7
                            elif w.z < -.02 and p.z > 0 and p.z / -w.z < 2.2:
                                hit += .55                # the street itself
                        cache[k] = max(.22, 1 - .95 * hit / len(dirs))
                    ao = cache[k]
                ca.data[li].color = (col[0] * ao, col[1] * ao, col[2] * ao, 1)
        for m in mats:
            me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        print(f"KIT {self.name}: {sum(len(f) - 2 for f in faces)} tris {mats}", flush=True)
        return ob


# ================================================================= street
def street(kind):
    """One 40 m stretch: three lanes, painted kerbs, pavements."""
    p, rng = Piece("Street_" + kind, ao=False), random.Random(kind)
    for z in range(0, 40, 4):
        for x0, x1 in ((-KERB, -1.25), (-1.25, 1.25), (1.25, KERB)):
            g = .93 + .1 * rng.random()
            p.quad((x0, 0, z), (x1, 0, z), (x1, 0, z + 4), (x0, 0, z + 4), "K_Road", (g, g, g * .98), (0, 1, 0))
    for x in (-1.25, 1.25):                                # worn lane dashes
        for z in range(1, 40, 5):
            p.quad((x - .06, .006, z), (x + .06, .006, z), (x + .06, .006, z + 2.4), (x - .06, .006, z + 2.4), "K_Paint", lin(0xCFC9B4), (0, 1, 0))
    for _ in range(5):                                     # tar patches, manholes
        x, z, w, l = rng.uniform(-3.4, 3.2), rng.uniform(2, 36), rng.uniform(.5, 1.3), rng.uniform(.8, 2.4)
        p.quad((x, .004, z), (x + w, .004, z), (x + w * .9, .004, z + l), (x + .1, .004, z + l), "K_Road", (.52, .52, .54), (0, 1, 0))
    if kind != "B":
        c = (rng.choice((-2.5, 0, 2.5)), .008, 21)
        p.poly([(c[0] + .36 * math.cos(a * math.pi / 6), .008, c[2] + .36 * math.sin(a * math.pi / 6)) for a in range(12)], "K_Paint", lin(0x55524C), (0, 1, 0))
    for s in (-1, 1):
        for i in range(40):                                # yellow and black kerb blocks
            col = lin(0xE8B21A) if i % 2 else lin(0x24221F)
            p.box(s * KERB, s * (KERB + .22), 0, PAVE + .02, i, i + 1, "K_Paint", col, "dbf" + ("r" if s > 0 else "l"))
        for z in range(0, 40, 4):
            g = .8 + .16 * rng.random()
            p.quad((s * (KERB + .2), PAVE, z), (s * (FAC + 2.2), PAVE, z), (s * (FAC + 2.2), PAVE, z + 4), (s * (KERB + .2), PAVE, z + 4), "K_Paver", (g, g * .97, g * .92), (0, 1, 0))
        p.quad((s * (KERB - .02), .005, 0), (s * (KERB - .5), .005, 0), (s * (KERB - .5), .005, 40), (s * (KERB - .02), .005, 40), "K_Road", (.72, .66, .56), (0, 1, 0))
    return p.done()


def frame(side, z0, w):
    """Facade frame: u to the viewer's right, v up, d out of the wall."""
    return (lambda p: (-FAC + p[2], p[1], z0 + p[0])) if side == "L" else (lambda p: (FAC - p[2], p[1], z0 + w - p[0]))


SIGNS = [i for i in range(30)]


def shopfront(p, rng, W, H=4.3, wall=("K_Wall", CREAM)):
    n = max(2, round(W / 3.35))
    b = W / n
    rng.shuffle(SIGNS)
    for i in range(n):
        u0, u1 = i * b, (i + 1) * b
        p.box(u0 - .02, u0 + .2, 0, H, -.05, .12, *wall, skip="d")
        p.box(u1 - .2, u1 + .02, 0, H, -.05, .12, *wall, skip="d")
        a0, a1 = u0 + .2, u1 - .2
        if rng.random() < .24:                             # closed shutter
            p.quad((a0, .1, -.12), (a1, .1, -.12), (a1, 3.1, -.12), (a0, 3.1, -.12), "K_Atlas", W_, (0, 0, 1), rng.choice(("shutter", "shutterB")))
        else:
            D = -1.7
            p.quad((a0, 0, D), (a1, 0, D), (a1, 3.1, D), (a0, 3.1, D), "K_Atlas", (1.0, .95, .86), (0, 0, 1), rng.choice(("in_cloth", "in_jars", "in_phones", "in_boxes")))
            for x, nx in ((a0, 1), (a1, -1)):
                p.quad((x, 0, D), (x, 0, 0), (x, 3.1, 0), (x, 3.1, D), "K_Wall", lin(0xD9CDB0), (nx, 0, 0))
            p.quad((a0, .12, D), (a1, .12, D), (a1, .12, .1), (a0, .12, .1), "K_Paver", (.8, .78, .72), (0, 1, 0))
            p.quad((a0, 3.1, D), (a1, 3.1, D), (a1, 3.1, 0), (a0, 3.1, 0), "K_Wall", (.8, .76, .7), (0, -1, 0))
            for k in range(2):
                p.box(a0 + b * (.25 + .4 * k), a0 + b * (.25 + .4 * k) + .06, 2.9, 2.96, -1.2, -.3, "K_Glow", (1, .93, .78))
            c = rng.random()
            if c < .5:                                     # counter with goods
                cc = rng.choice((WOOD, TEAL, BLUE, lin(0xB9AD94)))
                p.box(a0 + .05, a1 - .9, .12, .95, -.55, .1, "K_Paint", cc)
                for k in range(6):
                    q = lin(rng.choice((0xD6402B, 0xE9B626, 0x2A7F62, 0x2A5CAA, 0xE07A2F, 0xEFE8D8)))
                    x = a0 + .15 + k * (b - 1.6) / 6
                    p.box(x, x + .26, .95, .95 + rng.uniform(.12, .4), -.45, -.05, "K_Paint", q, "d")
            else:                                          # sacks / hanging clothes
                for k in range(4):
                    x = a0 + .45 + k * (b - 1.2) / 4
                    if c < .75:
                        p.tube((x, .12, .05), (x, .66, .05), .24, col=lin(0xCDB78A), seg=8)
                        p.ball((x, .68, .05), .22, col=lin(rng.choice((0xC47A24, 0x8E2F1C, 0xE3C878, 0x55692B))), seg=8, sy=.45)
                    else:
                        q = lin(rng.choice((0xC2185B, 0x1565C0, 0x2E7D32, 0xF9A825, 0xEDE7DA, 0x6A1B9A)))
                        p.box(x - .22, x + .22, 1.55, 2.75, .0, .05, "K_Paint", q)
                        p.box(x - .36, x + .36, 2.35, 2.7, .005, .045, "K_Paint", q)
        # the shutter box and the big board over the shop
        p.box(a0, a1, 3.05, 3.3, -.1, .14, "K_Paint", DARK)
        s, h = SIGNS[i % 30], rng.uniform(.95, 1.15)
        t, x0, x1, y0 = rng.uniform(.18, .34), u0 + .03, u1 - .03, 3.28
        p.quad((x0, y0, .2), (x1, y0, .2), (x1, y0 + h, .2 + t), (x0, y0 + h, .2 + t), "K_Atlas", W_, (0, -.2, 1), f"sign{s}")
        p.quad((x0, y0 + h, .2 + t), (x1, y0 + h, .2 + t), (x1, y0 + h, 0), (x0, y0 + h, 0), "K_Paint", DARK, (0, 1, 0))
        for x, nx in ((x0, -1), (x1, 1)):
            p.poly([(x, y0, .2), (x, y0 + h, .2 + t), (x, y0 + h, 0), (x, y0, 0)], "K_Paint", DARK, (nx, 0, 0))
        if rng.random() < .5:                              # cloth awning on two bamboo poles
            c = rng.choice(("stripe", None, None))
            q = lin(rng.choice((0x2C6E8F, 0xB23A2E, 0x3E7D4F, 0xD8C9A3, 0xD9822B)))
            o, zt, zb = rng.uniform(1.5, 2.0), 3.2, rng.uniform(2.45, 2.65)
            for d, cn in ((0, (0, 1, .5)), (.02, (0, -1, -.5))):
                p.quad((u0 + .1, zb - d, o), (u1 - .1, zb - d, o), (u1 - .1, zt - d, .15), (u0 + .1, zt - d, .15), "K_Atlas" if c else "K_Paint", W_ if c else q, cn, c)
            p.quad((u0 + .1, zb - .22, o + .01), (u1 - .1, zb - .22, o + .01), (u1 - .1, zb, o + .01), (u0 + .1, zb, o + .01), "K_Atlas" if c else "K_Paint", W_ if c else q, (0, 0, 1), c)
            for x in (u0 + .14, u1 - .14):
                p.tube((x, PAVE, o - .03), (x, zb, o - .03), .025, col=lin(0xA58A55), seg=5, caps=False)
        if rng.random() < .6:                              # blade sign sticking out to the street
            s2 = SIGNS[(i + 9) % 30]
            y, z = rng.uniform(4.6, 5.3), u1 - .15
            for nx, a, bb in ((-1, .15, 1.75), (1, 1.75, .15)):
                e = z - .05 if nx < 0 else z + .05
                q = ((e, y, .1), (e, y, 1.9), (e, y + .6, 1.9), (e, y + .6, .1))
                p.quad(*(q if nx < 0 else (q[1], q[0], q[3], q[2])), "K_Atlas", W_, (nx, 0, 0), f"sign{s2}")
            p.box(z - .06, z + .06, y - .03, y + .63, .1, 1.93, "K_Paint", DARK, "lr")
    p.box(-.02, W + .02, H + .2, H + .5, -.02, .5, *wall)     # slab over the shops


def ac(p, u, v, d=0.0):
    p.box(u - .42, u + .42, v, v + .55, d, d + .34, "K_Paint", lin(0xD9D6CB))
    p.poly([(u - .12 + .2 * math.cos(a * math.pi / 5), v + .275 + .2 * math.sin(a * math.pi / 5), d + .345) for a in range(10)], "K_Paint", DARK, (0, 0, 1))
    p.tube((u + .3, v, d + .05), (u + .3, v - 1.2, d + .03), .015, col=lin(0xBDB8A8), seg=3, caps=False)


def laundry(p, rng, u0, u1, v, d):
    p.wire((u0, v, d), (u1, v, d), .08, .008, n=4)
    u = u0 + .15
    while u < u1 - .5:
        w, h = rng.uniform(.35, .6), rng.uniform(.5, .95)
        q = lin(rng.choice((0xEFEDE4, 0xD4573B, 0x3C7DB3, 0xE8C24A, 0x5B8C5A, 0xC45C8C, 0xEFEDE4)))
        for n in (1, -1):
            p.quad((u, v - h - .05, d + .04), (u + w, v - h - .05, d + .04), (u + w, v - .05, d), (u, v - .05, d), "K_Paint", q, (0, 0, n))
        u += w + .12


def roof(p, rng, W, H, D, wall):
    p.box(0, W, H, H + .75, -.18, 0, *wall)
    p.box(0, .18, H, H + .75, -D, -.18, *wall, skip="f")
    p.box(W - .18, W, H, H + .75, -D, -.18, *wall, skip="f")
    p.quad((0, H, 0), (W, H, 0), (W, H, -D), (0, H, -D), "K_Wall", (.5, .47, .42), (0, 1, 0))
    u = rng.uniform(1.5, W - 2)
    c = rng.choice((lin(0x20507E), lin(0x1E2022)))
    p.tube((u, H, -1.6), (u, H + 1.5, -1.6), .62, col=c, seg=10)
    p.tube((u, H + 1.5, -1.6), (u, H + 1.75, -1.6), .62, col=c, seg=10, r2=.2)
    u = (u + W * .45) % (W - 1.5) + .7
    p.tube((u, H, -.6), (u, H + 1.3, -.6), .03, col=DARK, seg=4)
    p.tube((u, H + 1.3, -.6), (u + .1, H + 1.4, -.35), .1, col=lin(0xCFCFCB), seg=9, r2=.55, caps=False)


def body(p, W, H, D, wall, y0=0):
    p.quad((0, y0, 0), (W, y0, 0), (W, H, 0), (0, H, 0), *wall, n=(0, 0, 1)) if y0 == 0 else None
    for u, n in ((0, -1), (W, 1)):
        p.quad((u, 0, 0), (u, 0, -D), (u, H, -D), (u, H, 0), *wall, n=(n, 0, 0))


def arch_window(p, u, v, w, h, m, col, cell="green"):
    """Colonial Saddar window: louvred shutters under a stone arch."""
    r, n = w / 2, 8
    uv = CELLS[cell]
    U = lambda x, y: ((uv[0] + 4 + (uv[2] - 8) * (x + r) / w) / 2048, 1 - (uv[1] + uv[3] - 4 - (uv[3] - 8) * min(1, y / (h + r))) / 2048)
    pts = [(-r, 0), (r, 0)] + [(r * math.cos(a * math.pi / n), h + r * math.sin(a * math.pi / n)) for a in range(n + 1)]
    p.poly([(u + x, v + y, .02) for x, y in pts], "K_Atlas", W_, (0, 0, 1), [U(x, y) for x, y in pts])
    arc = [(r, 0)] + [(r * math.cos(a * math.pi / n), h + r * math.sin(a * math.pi / n)) for a in range(n + 1)] + [(-r, 0)]
    k = (r + .16) / r
    for a, b in zip(arc, arc[1:]):
        A = [(u + a[0], v + a[1]), (u + b[0], v + b[1])]
        O = [(u + a[0] * k, v + h + (a[1] - h) * k if a[1] >= h else v + a[1]), (u + b[0] * k, v + h + (b[1] - h) * k if b[1] >= h else v + b[1])]
        p.poly([(*A[0], .14), (*O[0], .14), (*O[1], .14), (*A[1], .14)], m, col, (0, 0, 1))
        mid = ((a[0] + b[0]) / 2, max(0, (a[1] + b[1]) / 2 - h) if a[1] >= h else 0)
        p.poly([(*A[0], .02), (*A[1], .02), (*A[1], .14), (*A[0], .14)], m, col, (-mid[0], -mid[1], 0))
        p.poly([(*O[0], 0), (*O[1], 0), (*O[1], .14), (*O[0], .14)], m, col, (mid[0], mid[1], 0))
    p.box(u - .09, u + .09, v + h + r - .02, v + h + r + .3, .02, .22, m, col)
    p.box(u - r - .22, u + r + .22, v - .14, v, 0, .24, m, col)


def b_colonial(name, side, seed, W=20):
    """Two and a half storeys of buff stone, like the old Saddar blocks."""
    p, rng = Piece(f"B_{name}_{side}"), random.Random(seed)
    p.xf = frame(side, 0, W)
    col = lin(rng.choice((0xD8BE8C, 0xCFAE86)))
    S = ("K_Stone", col)
    L = tuple(c * 1.12 for c in col)
    H = 12.4
    p.quad((0, 4.3, 0), (W, 4.3, 0), (W, H, 0), (0, H, 0), *S, n=(0, 0, 1))
    body(p, W, H, 9, S, 1)
    shopfront(p, rng, W, 4.3, S)
    n = round(W / 2.85)
    for i in range(n):
        u = (i + .5) * W / n
        arch_window(p, u, 5.55, 1.25, 1.7, "K_Stone", L)
        p.box(u - .5, u + .5, 9.3, 11.1, 0, .04, "K_Paint", W_, "dlrubf")
        arch_window(p, u, 9.55, 1.0, 1.05, "K_Stone", L, "green" if rng.random() < .8 else "dark")
        if i:
            x = i * W / n
            p.box(x - .16, x + .16, 4.8, H, 0, .12, "K_Stone", L, "db")
        if rng.random() < .35:
            ac(p, u, 8.55 if rng.random() < .5 else 4.95, .12)
    for v, h, d in ((8.75, .22, .3), (8.97, .1, .4), (H - .25, .25, .35), (H, .16, .55)):
        p.box(-.02, W + .02, v, v + h, 0, d, "K_Stone", L, "b")
    k = 0
    while k * .8 < W:                                      # dentils
        p.box(k * .8 + .2, k * .8 + .5, H - .5, H - .25, 0, .26, "K_Stone", L, "ub")
        k += 1
    c0 = W / n * (n // 2)                                  # wooden balcony in the middle
    p.box(c0 - 2.6, c0 + 2.6, 5.05, 5.2, 0, 1.15, "K_Paint", WOOD)
    for x in range(14):
        p.box(c0 - 2.55 + x * .388, c0 - 2.51 + x * .388, 5.2, 6.05, 1.06, 1.1, "K_Paint", GRN, "du")
    p.box(c0 - 2.6, c0 + 2.6, 6.05, 6.13, 1.02, 1.14, "K_Paint", GRN)
    roof(p, rng, W, H + .16, 9, S)
    return p.done()


def b_flats(name, side, seed, W=10, floors=5, col=None):
    """Concrete flats: balconies, grilles, washing, air conditioners, monsoon stains."""
    p, rng = Piece(f"B_{name}_{side}"), random.Random(seed)
    p.xf = frame(side, 0, W)
    col = lin(col or rng.choice((0xC9C2AE, 0xA9BDBE, 0xD3B79A, 0xBFC4A6)))
    wall = ("K_Wall", col)
    H = 4.7 + floors * 3.05
    shopfront(p, rng, W, 4.3, wall)
    body(p, W, H, 9, wall, 1)
    n, dk = max(2, round(W / 5)), tuple(c * .72 for c in col)
    bw = W / n
    rail = lin(rng.choice((0x2E6F74, 0x7C3B2A, 0x43484D, 0x2B5C8A)))
    for f in range(floors):
        v = 4.7 + f * 3.05
        p.quad((0, v, 0), (W, v, 0), (W, v + 3.05, 0), (0, v + 3.05, 0), "K_Wall", tuple(c * (1 - .05 * ((f * 7 + seed) % 3)) for c in col), (0, 0, 1))
        p.box(0, W, v + 2.92, v + 3.05, 0, .1, "K_Wall", dk, "b")
        for i in range(n):
            u = i * bw
            if (i + f * (seed % 2)) % 2 == 0:              # balcony
                p.box(u + .25, u + bw - .25, v - .12, v + .02, 0, 1.25, *wall)
                p.quad((u + .7, v + .02, .02), (u + 1.65, v + .02, .02), (u + 1.65, v + 2.2, .02), (u + .7, v + 2.2, .02), "K_Atlas", W_, (0, 0, 1), rng.choice(("green", "dark", "window")))
                p.quad((u + 2.1, v + .8, .02), (u + bw - .6, v + .8, .02), (u + bw - .6, v + 2.2, .02), (u + 2.1, v + 2.2, .02), "K_Atlas", W_, (0, 0, 1), "window")
                if rng.random() < .4:                      # solid parapet
                    p.box(u + .25, u + bw - .25, v + .02, v + .95, 1.15, 1.25, "K_Wall", dk)
                else:
                    x = u + .28
                    while x < u + bw - .28:
                        p.box(x, x + .035, v + .02, v + .95, 1.19, 1.225, "K_Paint", rail, "du")
                        x += .19
                    p.box(u + .25, u + bw - .25, v + .93, v + 1.0, 1.17, 1.25, "K_Paint", rail)
                for x in (u + .25, u + bw - .29):
                    p.box(x, x + .04, v + .02, v + .95, 0, 1.2, "K_Paint", rail)
                if rng.random() < .65:
                    laundry(p, rng, u + .35, u + bw - .35, v + 2.35 if rng.random() < .3 else v + 1.75, 1.18)
            else:
                for x in ((u + bw * .3), (u + bw * .7)):
                    w = .62
                    p.quad((x - w, v + .85, .02), (x + w, v + .85, .02), (x + w, v + 2.2, .02), (x - w, v + 2.2, .02), "K_Atlas", W_, (0, 0, 1), rng.choice(("window", "window", "green")))
                    p.box(x - w - .12, x + w + .12, v + 2.24, v + 2.34, 0, .5, "K_Wall", dk)
                    p.box(x - w - .06, x + w + .06, v + .75, v + .84, 0, .16, "K_Wall", dk)
                    if rng.random() < .45:
                        ac(p, x, v + .12, 0)
        # rain stains running down from the slab edge
        for _ in range(3):
            x, h = rng.uniform(.3, W - .6), rng.uniform(.8, 2.2)
            p.quad((x + .1, v + 2.9 - h, .012), (x + .2, v + 2.9 - h, .012), (x + .35, v + 2.9, .012), (x, v + 2.9, .012), "K_Wall", tuple(c * .66 for c in col), (0, 0, 1))
    p.tube((W - .15, 4.6, .08), (W - .15, H, .08), .05, col=lin(0x6E6A60), seg=5, caps=False)
    p.box(0, W, 4.5, H, -.3, 0, *wall, skip="dfbulr")
    roof(p, rng, W, H, 9, wall)
    return p.done()


def b_plaza(name, side, seed, W=20, floors=4, board="dash"):
    """Sixties commercial plaza: fins, ribbon windows, a hoarding on the roof."""
    p, rng = Piece(f"B_{name}_{side}"), random.Random(seed)
    p.xf = frame(side, 0, W)
    col = lin(rng.choice((0xD9D3C2, 0xBFC9CC)))
    wall, H = ("K_Wall", col), 4.7 + floors * 3.2
    shopfront(p, rng, W, 4.3, wall)
    body(p, W, H, 9, wall, 1)
    for f in range(floors):
        v = 4.7 + f * 3.2
        p.quad((0, v, 0), (W, v, 0), (W, v + 1.0, 0), (0, v + 1.0, 0), *wall, n=(0, 0, 1))
        for i in range(10):
            u = i * W / 10
            p.quad((u, v + 1, -.2), (u + W / 10, v + 1, -.2), (u + W / 10, v + 2.7, -.2), (u, v + 2.7, -.2), "K_Atlas", W_, (0, 0, 1), "glass" if rng.random() < .75 else "window")
            if rng.random() < .3:
                ac(p, u + W / 20, v + .35, .02)
        p.quad((0, v + 1, 0), (W, v + 1, 0), (W, v + 1, -.2), (0, v + 1, -.2), *wall, n=(0, 1, 0))
        p.quad((0, v + 2.7, 0), (W, v + 2.7, 0), (W, v + 2.7, -.2), (0, v + 2.7, -.2), *wall, n=(0, -1, 0))
        p.quad((0, v + 2.7, 0), (W, v + 2.7, 0), (W, v + 3.2, 0), (0, v + 3.2, 0), *wall, n=(0, 0, 1))
    acc = lin(rng.choice((0x2A7C86, 0xA5452E, 0x7B8B3E)))
    for i in range(11):
        u = min(W - .12, i * W / 10)
        p.box(u - .12, u + .12, 4.7, H, 0, .5, "K_Wall", acc if i % 2 else col, "db")
    for s in range(2):                                     # office boards between the floors
        k, u = SIGNS[(s + 14) % 30], 1.4 + s * W / 2
        p.box(u, u + 7, 7.75, 9.25, .5, .62, "K_Paint", DARK, "b", {"f": f"sign{k}"}) if side == "X" else p.quad((u, 7.75, .56), (u + 6, 7.75, .56), (u + 6, 9.25, .56), (u, 9.25, .56), "K_Atlas", W_, (0, 0, 1), f"sign{k}")
    roof(p, rng, W, H, 9, wall)
    # hoarding angled towards the player
    a0, a1 = ((2.5, -4.2), (11.5, -.4)) if side == "R" else ((W - 11.5, -.4), (W - 2.5, -4.2))
    y0, y1 = H + 1.6, H + 6.1
    p.quad((a0[0], y0, a0[1]), (a1[0], y0, a1[1]), (a1[0], y1, a1[1]), (a0[0], y1, a0[1]), "K_Atlas", W_, (0, 0, 1), board)
    p.quad((a0[0], y0, a0[1] - .1), (a1[0], y0, a1[1] - .1), (a1[0], y1, a1[1] - .1), (a0[0], y1, a0[1] - .1), "K_Paint", RUST, (0, 0, -1))
    for t in (.1, .37, .63, .9):
        x, d = a0[0] + (a1[0] - a0[0]) * t, a0[1] + (a1[1] - a0[1]) * t - .2
        p.tube((x, H, d), (x, y1, d), .07, col=RUST, seg=4)
        p.tube((x, H, d - 1.6), (x, y0 + 2.5, d), .05, col=RUST, seg=4)
    return p.done()


def empress(side="L"):
    """Empress Market: long buff wings with pointed arches and the clock tower, set back behind the pavement."""
    W = 40.0
    p = Piece("Empress_" + side)
    p.xf = frame(side, 0, W)
    c, l, r_ = lin(0xD2A867), lin(0xE0BC7E), lin(0x9C5A3E)
    S, Lt = ("K_Stone", c), ("K_Stone", l)

    def gothic(u, v, w, h, d, cell="green", tall=1.0):
        n, r, uv = 5, w / 2, CELLS[cell]
        side_ = [(r * (1 - (k / n) ** 1.7), h + tall * w * .85 * math.sin(k / n * math.pi / 2)) for k in range(n + 1)]
        out = [(-r, 0), (r, 0)] + side_[:-1] + [(0, side_[-1][1])] + [(-x, y) for x, y in side_[-2::-1]]
        top_ = side_[-1][1]
        U = lambda x, y: ((uv[0] + 4 + (uv[2] - 8) * (x + r) / w) / 2048, 1 - (uv[1] + uv[3] - 4 - (uv[3] - 8) * y / top_) / 2048)
        p.poly([(u + x, v + y, d + .02) for x, y in out], "K_Atlas", W_, (0, 0, 1), [U(*q) for q in out])
        arc = [(r, 0)] + side_[:-1] + [(0, side_[-1][1])] + [(-x, y) for x, y in side_[-2::-1]] + [(-r, 0)]
        for a, b in zip(arc, arc[1:]):
            o = lambda q: (q[0] * (1 + .3 / w), q[1] + .22 * max(0, (q[1] - h)) / (tall * w * .85) + (0 if q[1] <= h else .05))
            A, B, C, D_ = a, o(a), o(b), b
            p.poly([(u + q[0], v + q[1], d + .2) for q in (A, B, C, D_)], *Lt, n=(0, 0, 1))
            m = ((a[0] + b[0]) / 2, max(0, (a[1] + b[1]) / 2 - h))
            p.poly([(u + a[0], v + a[1], d + .02), (u + b[0], v + b[1], d + .02), (u + b[0], v + b[1], d + .2), (u + a[0], v + a[1], d + .2)], *Lt, n=(-m[0], -m[1] - .01, 0))
            p.poly([(u + B[0], v + B[1], d), (u + C[0], v + C[1], d), (u + C[0], v + C[1], d + .2), (u + B[0], v + B[1], d + .2)], *Lt, n=(m[0], m[1] + .01, 0))

    def corbels(u0, u1, v, d, step=.62):
        x = u0 + .15
        while x < u1 - .2:
            p.box(x, x + .3, v - .4, v, d, d + .3, *Lt, skip="ub")
            x += step
        p.box(u0 - .1, u1 + .1, v, v + .3, d - .2, d + .42, *Lt)

    B = -2.6                                               # wing wall, back from the shop line
    p.quad((0, PAVE, 0), (W, PAVE, 0), (W, PAVE, B), (0, PAVE, B), "K_Paver", (.86, .82, .74), (0, 1, 0))
    for u0, u1 in ((0, 16.2), (23.8, 40)):
        p.quad((u0, 0, B), (u1, 0, B), (u1, 6.2, B), (u0, 6.2, B), *S, n=(0, 0, 1))
        p.box(u0, u1, 0, .9, B, B + .22, *S, skip="db")
        corbels(u0, u1, 5.9, B)
        p.poly([(u0, 6.2, B + .5), (u1, 6.2, B + .5), (u1, 9.0, B - 4), (u0, 9.0, B - 4)], "K_Paint", r_, (0, 1, .6))
        k = u0
        while k < u1:                                      # roof seams
            p.poly([(k, 6.24, B + .5), (k + .07, 6.24, B + .5), (k + .07, 9.04, B - 4), (k, 9.04, B - 4)], "K_Paint", tuple(q * .7 for q in r_), (0, 1, .6))
            k += .8
    for u in (7.5, 10.2, 12.9, 27.1, 29.8, 32.5):
        gothic(u, 1.15, 1.3, 1.9, B)
        p.box(u + 1.2, u + 1.5, .9, 5.5, B, B + .28, *Lt, skip="db")
    for u0 in (.3, 34.0):                                  # end pavilions
        u1, d = u0 + 5.7, B + 1.0
        p.box(u0, u1, 0, 8.2, B - 4, d, *S, skip="db")
        for q in (-1.75, 0, 1.75):
            gothic((u0 + u1) / 2 + q, 1.1, 1.25, 2.3 + (.7 if q == 0 else 0), d)
        corbels(u0, u1, 7.9, d)
        m = ((u0 + u1) / 2, 11.6, B - 1.5)
        a = [(u0 - .4, 8.2, d + .4), (u1 + .4, 8.2, d + .4), (u1 + .4, 8.2, B - 4), (u0 - .4, 8.2, B - 4)]
        t = [(m[0] - 1.1, m[1], m[2] + .5), (m[0] + 1.1, m[1], m[2] + .5), (m[0] + 1.1, m[1], m[2] - .5), (m[0] - 1.1, m[1], m[2] - .5)]
        p.loft([a, t], "K_Paint", r_, smooth=False)
        p.poly(t, "K_Paint", r_, (0, 1, 0))
    # tower
    u0, u1, d0, d1 = 16.2, 23.8, -8.6, -1.0
    c0 = (u0 + u1) / 2
    p.box(u0, u1, 0, 17.6, d0, d1, *S, skip="du")
    for x in (u0, u1):                                     # clasping buttresses
        p.box(x - .55, x + .55, 0, 9.5, d1 - .8, d1 + .55, *S, skip="d")
        p.box(x - .35, x + .35, 9.5, 17.2, d1 - .5, d1 + .3, *Lt)
    gothic(c0, 0, 3.0, 3.1, d1 + .02, "dark")
    p.box(u0, u1, 7.2, 7.5, d1, d1 + .35, *Lt)
    p.box(c0 - 2.6, c0 + 2.6, 9.1, 9.35, d1, d1 + 1.0, *Lt)  # tower balcony
    for k in range(14):
        p.box(c0 - 2.5 + k * .38, c0 - 2.45 + k * .38, 9.35, 10.1, d1 + .88, d1 + .93, "K_Paint", GRN)
    p.box(c0 - 2.6, c0 + 2.6, 10.1, 10.18, d1 + .85, d1 + .98, "K_Paint", GRN)
    for q in (-1.6, 0, 1.6):
        gothic(c0 + q, 9.4, 1.1, 1.9, d1 + .02, "dark")
    corbels(u0, u1, 13.0, d1)
    for zf, n in ((d1 + .03, 1),):
        p.quad((c0 - 1.25, 14.0, zf), (c0 + 1.25, 14.0, zf), (c0 + 1.25, 16.5, zf), (c0 - 1.25, 16.5, zf), "K_Atlas", W_, (0, 0, 1), "clock")
    p.quad((u0 - .02, 14.0, d1 - 2.5), (u0 - .02, 14.0, d1 - 5), (u0 - .02, 16.5, d1 - 5), (u0 - .02, 16.5, d1 - 2.5), "K_Atlas", W_, (-1, 0, 0), "clock")
    p.quad((u1 + .02, 14.0, d1 - 5), (u1 + .02, 14.0, d1 - 2.5), (u1 + .02, 16.5, d1 - 2.5), (u1 + .02, 16.5, d1 - 5), "K_Atlas", W_, (1, 0, 0), "clock")
    corbels(u0, u1, 17.4, d1, .5)
    for x, n in ((u0, -1), (u1, 1)):
        for k in range(12):
            z = d1 - .4 - k * .62
            p.box(x, x + n * .3, 17.0, 17.4, z - .3, z, *Lt)
        p.box(x, x + n * .42, 17.4, 17.7, d0, d1 + .42, *Lt)
    e = .15
    zc = (d0 + d1) / 2
    sq = lambda h, y: [(c0 - h, y, zc + h), (c0 + h, y, zc + h), (c0 + h, y, zc - h), (c0 - h, y, zc - h)]
    p.loft([sq(3.9, 17.7), sq(3.1, 20.0), sq(1.25, 26.2)], "K_Paint", lin(0x8A4B34), smooth=False)
    p.box(c0 - 1.4, c0 + 1.4, 26.2, 26.5, zc - 1.4, zc + 1.4, "K_Paint", lin(0x6E3A29))
    p.tube((c0, 26.5, zc), (c0, 30.0, zc), .06, col=DARK, seg=5)
    p.quad((c0 + .06, 28.7, zc), (c0 + 1.9, 28.7, zc), (c0 + 1.9, 29.8, zc), (c0 + .06, 29.8, zc), "K_Atlas", W_, (0, 0, 1), "flag", (0, .32, 1, 1))
    p.quad((c0 + 1.9, 28.7, zc - .01), (c0 + .06, 28.7, zc - .01), (c0 + .06, 29.8, zc - .01), (c0 + 1.9, 29.8, zc - .01), "K_Atlas", W_, (0, 0, -1), "flag", (0, .32, 1, 1))
    for q in (-1, 1):                                      # dormers
        p.poly([(c0 + q * 1.4 - .5, 18.6, zc + 3.55), (c0 + q * 1.4 + .5, 18.6, zc + 3.55), (c0 + q * 1.4, 20.4, zc + 3.4)], "K_Atlas", W_, (0, 0, 1), [(.65, .24), (.7, .24), (.68, .2)])
    return p.done()


# ================================================================= street furniture
def poles():
    """Concrete poles with transformers and the cable tangle; the cables meet across chunk ends."""
    p = Piece("Poles", ao=False)
    rng = random.Random(4)
    att = {}
    for s in (-1, 1):
        for z in (0, 20):
            x, zz = s * 4.95, z + 4
            p.tube((x, 0, zz), (x, 9.6, zz), .15, col=lin(0x9C958A), seg=7, r2=.1)
            for y in (8.9, 8.2):
                p.box(x - .95, x + .95, y, y + .1, zz - .05, zz + .05, "K_Paint", DARK)
                for k in (-.85, -.45, .45, .85):
                    p.tube((x + k, y + .1, zz), (x + k, y + .28, zz), .045, col=lin(0x7A2E1E), seg=5)
            if (z == 20) == (s < 0):                       # pole-mounted transformer
                p.box(x - .55, x + .55, 5.7, 5.8, zz - .5, zz + .5, "K_Paint", DARK)
                p.box(x - .4, x + .4, 5.8, 6.9, zz - .33, zz + .33, "K_Paint", lin(0x6F7F86))
                for k in range(7):
                    p.box(x - .42 + k * .14, x - .39 + k * .14, 5.9, 6.75, zz - .42, zz + .42, "K_Paint", lin(0x5A686E))
            # street light arm
            p.tube((x, 7.3, zz + .1), (x - s * 1.5, 7.9, zz + .1), .035, col=STEEL, seg=5)
            p.box(x - s * 1.4, x - s * 1.95, 7.84, 7.95, zz - .02, zz + .22, "K_Paint", lin(0xC9CCD0))
            for k in range(3):                             # coil of spare cable
                p.tube((x + .13, 4.6 + k * .1, zz - .2), (x + .15, 4.8 + k * .06, zz + .22), .03, col=BLACK, seg=4)
        for k in (-.85, -.45, .45, .85):
            for y in (9.18, 8.48):
                for z in (4, 24):
                    p.wire((s * 4.95 + k, y, z), (s * 4.95 + k, y, z + 20), .35 + .25 * rng.random(), .014, n=6)
        for k in range(5):                                 # low bundle, sagging, with drops to the shops
            for z in (4, 24):
                p.wire((s * 4.95 + rng.uniform(-.1, .1), 6.4 + k * .16, z), (s * 4.95 + rng.uniform(-.1, .1), 6.4 + k * .16, z + 20), rng.uniform(.5, 1.0), .016, n=6)
        for z in (4, 24):
            for k in range(5):
                p.wire((s * 4.95, 6.6 + .2 * k, z), (s * (FAC - .1), rng.uniform(5.0, 9.5), z + rng.uniform(-6, 9)), .3, .012, n=4)
    for z in (4, 24):                                      # across the road
        for k in range(3):
            p.wire((-4.95, 7.2 + .35 * k, z), (4.95, 7.4 + .3 * k, z + rng.uniform(-5, 5)), .45, .014, n=6)
    return p.done()


def bunting():
    """Green and white flags across the street, as on 14 August."""
    p, rng = Piece("Bunting", ao=False), random.Random(9)
    for z, y in ((9, 7.6), (15, 8.1), (21, 7.5), (30, 8.0)):
        a, b = Vector((-FAC, y, z)), Vector((FAC, y + .3, z + 1.5))
        p.wire(a, b, .8, .01, col=lin(0xDDDDDD), n=8)
        for i in range(1, 30):
            t = i / 30
            q = a.lerp(b, t) - Vector((0, 3.2 * t * (1 - t), 0))
            c = lin(0x01411C) if i % 2 else (.9, .9, .88)
            for n in (1, -1):
                p.poly([q + Vector((-.17, 0, 0)), q + Vector((.17, 0, 0)), q + Vector((.02, -.42, .06 * rng.uniform(-1, 1)))], "K_Paint", c, (0, 0, n))
    return p.done()


def gantry():
    """Green overhead direction sign."""
    p = Piece("Gantry")
    for s in (-1, 1):
        p.tube((s * 4.9, 0, 0), (s * 4.9, 7.3, 0), .16, col=STEEL, seg=8)
    for y in (6.9, 7.25):
        p.tube((-4.9, y, 0), (4.9, y, 0), .07, col=STEEL, seg=6)
    p.box(-2.9, 2.9, 4.95, 7.85, -.16, -.08, "K_Paint", STEEL, cells={"b": "road"})
    return p.done()


def footbridge():
    """Pedestrian overhead bridge with an advert along its side."""
    p = Piece("Footbridge")
    c = lin(0xB9B4A6)
    p.box(-FAC, FAC, 5.6, 5.95, 0, 2.4, "K_Wall", c)
    for z in (0, 2.36):
        for y in (6.5, 7.0):
            p.box(-FAC, FAC, y, y + .06, z, z + .05, "K_Paint", BLUE)
        for i in range(24):
            x = -FAC + i * .747
            p.box(x, x + .05, 5.95, 7.0, z, z + .05, "K_Paint", BLUE)
    for s in (-1, 1):
        p.box(s * 4.75, s * 5.35, 0, 5.6, .7, 1.7, "K_Wall", c, "d")
    for x, cell in ((-6.0, "chai"), (-1.0, "flag"), (3.6, "chai")):
        w = 2.4 if cell == "chai" else 3.4
        p.box(x, x + w, 5.75, 7.35, -.08, -.02, "K_Paint", DARK, cells={"b": cell})
    p.quad((-1, 0, 0), (-1, 0, 0), (-1, 0, 0), (-1, 0, 0), "K_Paint") if False else None
    return p.done()


def dhaba(side):
    """Tea stall: counter, big kettles, wooden benches, charpai."""
    p = Piece("Dhaba_" + side)
    s = 1 if side == "R" else -1
    p.xf = lambda q: (s * q[0], q[1] + PAVE, q[2])
    x0, x1 = 5.75, 6.75
    p.box(x0, x1, 0, .92, 0, 2.6, "K_Paint", lin(0xA8432B))
    p.box(x0 - .06, x1 + .06, .92, .98, -.06, 2.66, "K_Paint", STEEL)
    for z, r in ((.45, .2), (1.05, .24), (1.7, .17)):
        p.tube((6.2, .98, z), (6.2, 1.3, z), r, col=lin(0xB9BDC0), seg=9, r2=r * .75)
        p.ball((6.2, 1.32, z), r * .74, col=lin(0xA7ABAE), seg=9, sy=.5)
        p.tube((6.2 - r * .8, 1.08, z), (6.2 - r * 1.7, 1.36, z), .03, col=lin(0xB9BDC0), seg=5)
    for k in range(6):
        p.tube((5.9, .98, 2.0 + k * .1), (5.9, 1.08, 2.0 + k * .1), .035, col=lin(0xB5652A), seg=6)
    for z in (-.05, 2.65):
        for x in (x0, x1 + .3):
            p.tube((x, 0, z), (x, 2.5, z), .03, col=lin(0xA58A55), seg=5)
    for n in (1, -1):
        p.quad((x0 - .5, 2.4, -.3), (x1 + .5, 2.75, -.3), (x1 + .5, 2.75, 2.9), (x0 - .5, 2.4, 2.9), "K_Paint", lin(0x1F7A6B), (0, n, 0))
    p.quad((x0 - .3, 1.0, -.08), (x1 + .3, 1.0, -.08), (x1 + .3, .35, -.08), (x0 - .3, .35, -.08), "K_Paint", WOOD) if False else None
    p.box(x0 - .02, x1 + .02, .1, .85, -.03, 0, "K_Paint", DARK, cells={"b": "sign3"} if side == "R" else {"b": "sign3"})
    for z in (3.6, 4.7):                                   # benches
        p.box(5.7, 7.5, .42, .47, z, z + .34, "K_Paint", WOOD)
        for x in (5.8, 7.4):
            p.box(x - .03, x + .03, 0, .42, z + .04, z + .3, "K_Paint", WOOD)
    p.box(6.1, 7.1, .55, .6, 4.1, 4.55, "K_Paint", TEAL)
    p.box(6.55, 6.65, 0, .55, 4.28, 4.38, "K_Paint", DARK)
    return p.done()


FRUIT = ((0xE8891C, .085), (0xC62A21, .08), (0x7FA22E, .085), (0xF0C32A, .075), (0x9C1F3A, .07))


def thela_into(p, ox=0.0, oz=0.0, seed=1, umbrella=True, y0=0.0):
    """Four-wheeled wooden hand cart piled with fruit."""
    rng = random.Random(seed)
    f0 = p.xf
    p.xf = lambda q: f0((q[0] + ox, q[1] + y0, q[2] + oz))
    c = rng.choice((TEAL, BLUE, GRN))
    p.box(-.62, .62, .72, .84, -1.0, 1.0, "K_Paint", c)
    p.box(-.62, .62, .84, .94, -1.0, -.95, "K_Paint", c)
    p.box(-.62, .62, .84, .94, .95, 1.0, "K_Paint", c)
    for s in (-1, 1):
        p.box(s * .62, s * .57, .84, .94, -1, 1, "K_Paint", YEL)
        for z in (-.62, .62):
            wheel(p, (s * .56, .33, z), .33, .05, 8, spokes=True)
            p.box(s * .5, s * .44, .33, .72, z - .04, z + .04, "K_Paint", WOOD)
        p.tube((s * .5, .8, -1), (s * .5, .95, -1.45), .025, col=WOOD, seg=5)
    p.tube((-.5, .95, -1.45), (.5, .95, -1.45), .025, col=WOOD, seg=5)
    rng2 = random.Random(seed)
    kinds = rng2.sample(FRUIT, 4)
    for k, (hx, r) in enumerate(kinds):
        cx, cz = (-.3 if k % 2 else .3), (-.48 if k < 2 else .48)
        for ly in range(4):
            m = 4 - ly
            for i in range(m):
                for j in range(m):
                    p.ball((cx + (i - (m - 1) / 2) * r * 1.75, .86 + r + ly * r * 1.35, cz + (j - (m - 1) / 2) * r * 1.9), r, col=tuple(v * rng2.uniform(.8, 1.1) for v in lin(hx)), seg=5, rows=3)
    if umbrella:
        p.tube((0, .84, 0), (0, 2.5, 0), .025, col=STEEL, seg=5)
        n = 8
        for i in range(n):
            a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            q = [(0, 2.62, 0), (1.15 * math.cos(a), 2.2, 1.15 * math.sin(a)), (1.15 * math.cos(b), 2.2, 1.15 * math.sin(b))]
            col = (RED, WHITE)[i % 2]
            p.poly(q, "K_Paint", col, (math.cos((a + b) / 2) * .3, 1, math.sin((a + b) / 2) * .3))
            p.poly(q, "K_Paint", tuple(v * .5 for v in col), (0, -1, 0))
    p.xf = f0


def wheel(p, c, r, w, seg=14, spokes=False, rim=STEEL):
    """Wheel on the x axis."""
    x, y, z = c
    ring = lambda q, h: [(x + h, y + q * math.cos(2 * math.pi * i / seg), z + q * math.sin(2 * math.pi * i / seg)) for i in range(seg)]
    ri = r * (.86 if spokes else .62)
    A, B, C, D = ring(r, -w), ring(r, w), ring(ri, w * .9), ring(ri, -w * .9)
    for i in range(seg):
        j = (i + 1) % seg
        a = 2 * math.pi * (i + .5) / seg
        o = (0, math.cos(a), math.sin(a))
        p.poly([A[i], A[j], B[j], B[i]], "K_Paint", BLACK, o, smooth=True)
        p.poly([B[i], B[j], C[j], C[i]], "K_Paint", BLACK, (1, 0, 0))
        p.poly([A[i], A[j], D[j], D[i]], "K_Paint", BLACK, (-1, 0, 0))
        if spokes:
            p.poly([C[i], C[j], D[j], D[i]], "K_Paint", rim, tuple(-v for v in o))
    if spokes:
        for i in range(6):
            a = math.pi * i / 6
            p.tube((x, y + ri * math.cos(a), z + ri * math.sin(a)), (x, y - ri * math.cos(a), z - ri * math.sin(a)), .012, col=rim, seg=3, caps=False)
    else:
        for s in (1, -1):
            p.poly(C if s > 0 else D, "K_Gloss", rim, (s, 0, 0))
            p.tube((x + s * w * .9, y, z), (x + s * w * 1.25, y, z), r * .2, col=DARK, seg=6)


# ================================================================= vehicles (front is +z, origin on the ground at the centre)
def rickshaw(name, paint, canopy=0x17181B):
    """The Karachi CNG three-wheeler: tin nose with one headlamp, open sides, black hood, painted tail."""
    p = Piece(name)
    c, k = lin(paint), lin(canopy)
    G = "K_Gloss"
    # nose: a curved tin shield, narrow at the bottom
    sec = lambda z, w, y0, y1: [(w * math.sin(a), y, z + .30 * math.cos(a)) for y in (y0, y1) for a in ()]
    rows = [(.34, .40, .96), (.55, .55, 1.12), (.85, .60, 1.14), (1.08, .60, 1.04)]
    N = 10
    grid = [[(w * math.sin(-math.pi / 2 + math.pi * i / N), y, z - .42 + .42 * math.cos(-math.pi / 2 + math.pi * i / N) ** .7 if 0 < i < N else z - .42) for i in range(N + 1)] for y, w, z in rows]
    for a, b in zip(grid, grid[1:]):
        for i in range(N):
            m = (a[i][0] + a[i + 1][0], .1, 1.2)
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], G, c, m, smooth=True)
    for i in range(N):                                     # chrome belt and the painted flower strip
        a, b = grid[2][i], grid[2][i + 1]
        o = lambda q, h: (q[0] * 1.012, q[1] + h, q[2] + .012)
        p.poly([o(a, 0), o(b, 0), o(b, .07), o(a, .07)], G, STEEL, (a[0] + b[0], 0, 1.2))
        a, b = grid[3][i], grid[3][i + 1]
        x, y, w, h = CELLS["crown"]
        u = lambda t: (x + 4 + (w - 8) * t) / 2048
        p.poly([o(a, -.1), o(b, -.1), o(b, 0), o(a, 0)], "K_Atlas", W_, (a[0] + b[0], 0, 1.2), [(u(i / N), 1 - (y + h - 3) / 2048), (u((i + 1) / N), 1 - (y + h - 3) / 2048), (u((i + 1) / N), 1 - (y + h - 30) / 2048), (u(i / N), 1 - (y + h - 30) / 2048)])
    # headlamp and mudguard
    p.tube((0, .74, 1.08), (0, .74, 1.27), .125, G, c, 12)
    p.tube((0, .74, 1.27), (0, .74, 1.285), .105, "K_Glow", (1, .95, .8), 12)
    p.loft([[(x, y, 1.02) for x, y in ((-.13, .28), (.13, .28), (.13, .58), (-.13, .58))], [(x, y, 1.42) for x, y in ((-.12, .30), (.12, .30), (.1, .52), (-.1, .52))], [(x, y, 1.62) for x, y in ((-.1, .27), (.1, .27), (.08, .36), (-.08, .36))]], G, c, False, True)
    p.quad((-.11, .33, 1.625), (.11, .33, 1.625), (.11, .5, 1.50), (-.11, .5, 1.50), "K_Atlas", W_, (0, .3, 1), "plate") if False else None
    # windscreen
    y0, y1, z0, z1 = 1.08, 1.66, .98, .74
    p.quad((.54, y0, z0), (-.54, y0, z0), (-.50, y1, z1), (.50, y1, z1), "K_Glass", lin(0x9FB9C4), (0, .3, 1))
    for a, b in (((-.58, y0, z0), (-.54, y1, z1)), ((.58, y0, z0), (.54, y1, z1)), ((-.54, y1, z1), (.54, y1, z1)), ((-.58, y0, z0), (.58, y0, z0)), ((0, y0, z0 + .01), (0, y1, z1 + .01))):
        p.tube(a, b, .025, G, STEEL, 5)
    # tub
    for s in (-1, 1):
        p.box(s * .66, s * .60, .34, .98, -1.12, -.12, G, c)
        p.box(s * .665, s * .67, .52, .74, -1.08, -.16, "K_Paint", W_, cells={"l" if s < 0 else "r": "checker"})
        p.box(s * .67, s * .62, .98, 1.03, -1.12, -.12, G, STEEL)
        p.box(s * .55, s * .60, .34, .46, -.12, .72, G, c)
        p.tube((s * .62, .98, -.14), (s * .57, 1.68, -.1), .022, G, STEEL, 5)
        p.tube((s * .55, .4, .62), (s * .53, 1.68, .70), .022, G, STEEL, 5)
        for q in range(4):                                 # chrome lattice on the passenger side
            z = -1.08 + q * .24
            p.tube((s * .64, 1.03, z), (s * .62, 1.42, z + .24), .012, G, STEEL, 4, caps=False)
            p.tube((s * .64, 1.03, z + .24), (s * .62, 1.42, z), .012, G, STEEL, 4, caps=False)
        p.loft([[(s * x, y, z) for x, y, z in ((.60, .34, -1.02), (.74, .34, -1.02), (.74, .42, -1.02), (.60, .46, -1.02))], [(s * x, y, z) for x, y, z in ((.60, .56, -.86), (.76, .54, -.86), (.76, .60, -.86), (.60, .66, -.86))],
                [(s * x, y, z) for x, y, z in ((.60, .56, -.60), (.76, .54, -.60), (.76, .60, -.60), (.60, .66, -.60))], [(s * x, y, z) for x, y, z in ((.60, .34, -.44), (.74, .34, -.44), (.74, .42, -.44), (.60, .46, -.44))]], G, RED, False, True)
        p.tube((s * .6, 1.2, .93), (s * .82, 1.32, 1.0), .012, col=STEEL, seg=4)
        p.box(s * .76, s * .92, 1.24, 1.4, .98, 1.01, G, lin(0x202326))
    p.box(-.62, .62, .30, .36, -1.12, .95, "K_Paint", DARK)
    p.box(-.56, .56, .36, .72, -1.0, -.52, "K_Paint", lin(0x7A1F2B))
    p.box(-.56, .56, .72, 1.28, -1.04, -.90, "K_Paint", lin(0x7A1F2B))
    p.box(-.3, .3, .36, .74, .02, .32, "K_Paint", BLACK)
    p.tube((-.3, 1.02, .66), (.3, 1.02, .66), .02, col=STEEL, seg=5)
    p.tube((0, .5, .82), (0, 1.02, .66), .025, col=DARK, seg=5)
    # hood
    hood = lambda z, g: [(x * g, 1.66 + (y - 1.66) * g, z) for x, y in ((-.68, 1.42), (-.67, 1.72), (-.52, 1.86), (0, 1.92), (.52, 1.86), (.67, 1.72), (.68, 1.42))]
    H0, H1, H2 = hood(-1.16, 1), hood(-.1, 1.0), [(x * .9, max(1.66, y) - .02, .80) for x, y, _ in hood(0, 1)]
    for A, B in ((H0, H1), (H1, H2)):
        for i in range(6):
            m = (A[i][0] + A[i + 1][0], max(.0, A[i][1] + A[i + 1][1] - 3.2), 0)
            for sg, cc in ((1, k), (-1, tuple(v * .8 for v in k))):
                p.poly([A[i], A[i + 1], B[i + 1], B[i]], "K_Paint", cc, tuple(v * sg for v in m), smooth=True)
    # tail: painted panel, small window, lights, plate
    p.poly(H0, "K_Paint", k, (0, 0, -1))
    p.quad((-.66, .36, -1.13), (.66, .36, -1.13), (.66, 1.42, -1.13), (-.66, 1.42, -1.13), "K_Atlas", W_, (0, 0, -1), "rickback")
    p.quad((-.34, 1.5, -1.17), (.34, 1.5, -1.17), (.34, 1.74, -1.17), (-.34, 1.74, -1.17), "K_Glass", lin(0x6F8894), (0, 0, -1))
    for s in (-1, 1):
        p.box(s * .5, s * .62, .42, .54, -1.17, -1.13, "K_Glow", (.85, .06, .04))
    p.quad((-.17, .37, -1.15), (.17, .37, -1.15), (.17, .52, -1.15), (-.17, .52, -1.15), "K_Atlas", W_, (0, 0, -1), "plate", (0, .1, 1, .9))
    p.box(-.62, .62, .26, .31, -1.24, -1.18, G, STEEL)
    # painted crown over the windscreen
    p.quad((.56, 1.72, .84), (-.56, 1.72, .84), (-.5, 2.06, .78), (.5, 2.06, .78), "K_Atlas", W_, (0, 0, 1), "crown")
    p.quad((-.56, 1.72, .83), (.56, 1.72, .83), (.5, 2.06, .77), (-.5, 2.06, .77), "K_Paint", RED, (0, 0, -1))
    wheel(p, (0, .22, 1.28), .22, .055, 12)
    for s in (-1, 1):
        wheel(p, (s * .62, .22, -.73), .22, .06, 12)
    return p.done()


def bike_into(p, col=0xA81C1C, lean=0.0, box=False):
    """Honda-70-shaped commuter bike; the shape every Karachi street is full of."""
    f0, a = p.xf, math.radians(lean)
    p.xf = lambda q: f0((q[0] * math.cos(a) + q[1] * math.sin(a), q[1] * math.cos(a) - q[0] * math.sin(a), q[2]))
    c, G = lin(col), "K_Gloss"
    for z in (-.6, .6):
        wheel(p, (0, .29, z), .29, .035, 14, spokes=True)
    p.loft([[(x, y, -.12) for x, y in ((-.06, .74), (.06, .74), (.07, .84), (-.07, .84))], [(x, y, .12) for x, y in ((-.12, .70), (.12, .70), (.11, .93), (-.11, .93))], [(x, y, .36) for x, y in ((-.08, .74), (.08, .74), (.06, .90), (-.06, .90))]], G, c, True, True)
    p.box(-.11, .11, .76, .85, -.72, -.1, "K_Paint", BLACK)
    p.box(-.09, .09, .50, .74, -.42, -.12, G, c)
    p.box(-.1, .1, .28, .56, -.08, .26, "K_Paint", lin(0x8B8E90))
    p.tube((-.12, .42, .1), (.12, .42, .1), .1, col=lin(0x9FA2A4), seg=8)
    p.tube((.13, .30, .15), (.14, .33, -.78), .035, G, STEEL, 7)
    for s in (-1, 1):
        p.tube((s * .06, .29, .6), (s * .06, .92, .40), .018, G, STEEL, 5)
        p.tube((s * .08, .29, -.6), (s * .08, .74, -.5), .02, G, STEEL, 5)
        p.tube((s * .03, .98, .38), (s * .34, 1.02, .28), .014, G, STEEL, 5)
        p.tube((s * .2, 1.0, .33), (s * .27, 1.18, .34), .007, col=STEEL, seg=3)
        p.box(s * .22, s * .33, 1.16, 1.24, .335, .35, "K_Paint", DARK)
        p.box(s * .13, s * .16, .72, .76, -.72, -.64, "K_Glow", (.9, .35, .02))
    p.tube((0, .86, .44), (0, .86, .54), .085, G, STEEL, 10)
    p.tube((0, .86, .54), (0, .86, .55), .07, "K_Glow", (1, .95, .8), 10)
    p.tube((0, .5, .42), (0, .9, .40), .03, col=DARK, seg=5)
    for z in (.6, -.6):                                    # mudguards
        for k in range(5):
            b0, b1 = math.radians(-20 + k * 34), math.radians(14 + k * 34)
            P = lambda b, w: (w, .29 + .335 * math.sin(b), z + (.335 * math.cos(b) if z < 0 else -.335 * math.cos(b)) * (-1 if z < 0 else 1) * (1 if z < 0 else -1))
            p.poly([P(b0, -.05), P(b0, .05), P(b1, .05), P(b1, -.05)], G, c, (0, math.sin((b0 + b1) / 2) + .01, 0), smooth=True)
    p.box(-.05, .05, .58, .68, -.96, -.92, "K_Glow", (.8, .04, .03))
    p.box(-.09, .09, .44, .55, -.945, -.935, "K_Paint", YEL, cells={"b": "plate"})
    if box:
        p.box(-.27, .27, .87, 1.36, -.98, -.44, G, lin(0xD81E5B), cells={"b": "sign0", "l": "sign0", "r": "sign0"})
    p.xf = f0


def minibus():
    """W-11 style minibus covered in truck art."""
    p = Piece("Minibus")
    G, X, L0, L1 = "K_Gloss", 1.08, -3.0, 3.0
    base = lin(0x0F7F5A)
    for s, f in ((-1, "l"), (1, "r")):
        q = lambda y0, y1, z0, z1, cell, crop=(0, 0, 1, 1): p.quad((s * X, y0, z1 if s < 0 else z0), (s * X, y0, z0 if s < 0 else z1), (s * X, y1, z0 if s < 0 else z1), (s * X, y1, z1 if s < 0 else z0), "K_Atlas", W_, (s, 0, 0), cell, crop)
        q(.5, 1.42, L0, L1, "bus")
        q(2.2, 2.42, L0, L1, "bus", (0, 0, 1, .22))
        for k in range(6):
            z = L0 + .12 + k * .97
            p.quad((s * (X - .02), 1.42, z), (s * (X - .02), 1.42, z + .85), (s * (X - .02), 2.2, z + .85), (s * (X - .02), 2.2, z), "K_Glass", lin(0x41525B), (s, 0, 0))
            p.box(s * X, s * (X - .04), 1.42, 2.2, z - .06, z + .0, G, lin(0xE8C24A) if k % 2 else RED)
            for y in (1.62, 1.8):
                p.box(s * (X + .01), s * (X + .025), y, y + .02, z, z + .88, G, STEEL)
        p.box(s * X, s * (X - .04), 1.42, 2.2, L1 - .1, L1, G, RED)
        for z in (-1.9, 1.9):
            wheel(p, (s * .92, .42, z), .42, .13, 14)
            p.box(s * (X + .06), s * (X - .1), .84, .9, z - .52, z + .52, G, RED)
        for k in range(9):                                 # chrome tassels
            z = L0 + .3 + k * .68
            p.tube((s * X, .5, z), (s * X, .32, z), .02, G, STEEL, 4)
    p.box(-X, X, .42, .5, L0, L1, "K_Paint", DARK)
    p.box(-X, X, 2.42, 2.52, L0 - .05, L1 + .1, G, lin(0xF1E8D0))
    # rear
    p.quad((-X, .5, L0), (X, .5, L0), (X, 1.42, L0), (-X, 1.42, L0), "K_Atlas", W_, (0, 0, -1), "busfront")
    p.quad((-X, 1.42, L0), (X, 1.42, L0), (X, 2.2, L0), (-X, 2.2, L0), "K_Glass", lin(0x41525B), (0, 0, -1))
    p.quad((-X, 2.2, L0), (X, 2.2, L0), (X, 2.42, L0), (-X, 2.42, L0), "K_Atlas", W_, (0, 0, -1), "crown", (0, 0, 1, .4))
    p.box(-.03, .03, 1.42, 2.2, L0 - .03, L0, G, RED)
    # front with a raked screen
    p.quad((X, .5, L1), (-X, .5, L1), (-X, 1.35, L1 + .05), (X, 1.35, L1 + .05), "K_Atlas", W_, (0, 0, 1), "busfront")
    p.quad((X, 1.35, L1 + .05), (-X, 1.35, L1 + .05), (-X, 2.2, L1 - .02), (X, 2.2, L1 - .02), "K_Glass", lin(0x5E747E), (0, .1, 1))
    p.box(-.03, .03, 1.35, 2.2, L1 + .0, L1 + .07, G, RED)
    p.quad((1.0, 2.35, L1 + .1), (-1.0, 2.35, L1 + .1), (-.9, 2.95, L1), (.9, 2.95, L1), "K_Atlas", W_, (0, 0, 1), "crown")
    p.quad((-1.0, 2.35, L1 + .09), (1.0, 2.35, L1 + .09), (.9, 2.95, L1 - .01), (-.9, 2.95, L1 - .01), "K_Paint", RED, (0, 0, -1))
    for z in (L0, L1 + .06):
        s = -1 if z < 0 else 1
        p.box(-X - .02, X + .02, .36, .56, z, z + s * .16, G, STEEL)
        for x in (-.86, .86):
            p.tube((x, .74, z), (x, .74, z + s * .05), .11, "K_Glow", (1, .95, .8) if s > 0 else (.85, .06, .04), 10)
        p.quad((-.22 * -s, .39, z + s * .165), (.22 * -s, .39, z + s * .165), (.22 * -s, .54, z + s * .165), (-.22 * -s, .54, z + s * .165), "K_Atlas", W_, (0, 0, s), "plate", (0, .2, 1, .8))
    for x in (-.95, .95):                                  # roof rack with luggage
        p.tube((x, 2.72, L0 + .3), (x, 2.72, L1 - .9), .025, G, STEEL, 5)
    for k in range(5):
        z = L0 + .3 + k * 1.2
        p.tube((-.95, 2.72, z), (.95, 2.72, z), .02, G, STEEL, 5)
        for x in (-.95, .95):
            p.tube((x, 2.52, z), (x, 2.72, z), .02, G, STEEL, 4)
    p.box(-.7, .1, 2.74, 3.05, -2.2, -1.2, "K_Paint", lin(0x3B6EA5))
    p.box(.15, .8, 2.74, 3.15, -1.6, -.6, "K_Paint", lin(0xB98A4B))
    p.ball((-.3, 2.95, .2), .36, col=lin(0xCDB78A), seg=7, sy=.6)
    return p.done()


def simple(name, fn, ao=True):
    p = Piece(name, ao)
    fn(p)
    return p.done()


def barrier(p):
    """Jump: red and white work barrier with a board and lamps."""
    for x in (-.95, .95):
        p.tube((x, 0, -.3), (x * .97, .98, 0), .03, col=YEL, seg=5)
        p.tube((x, 0, .3), (x * .97, .98, 0), .03, col=YEL, seg=5)
    for y in (.2,):
        for k in range(10):
            p.box(-1.05 + k * .21, -.84 + k * .21, y, y + .16, -.03, .03, "K_Paint", RED if k % 2 else WHITE)
    p.box(-1.05, 1.05, .46, .94, -.035, .035, "K_Paint", YEL, cells={"b": "work", "f": "work"})
    for x in (-.9, .9):
        p.tube((x, .95, 0), (x, 1.1, 0), .05, "K_Glow", (1, .35, .03), 7)


def scaffold(p):
    """Slide: bamboo frame with a low painted board."""
    B = lin(0xB08E52)
    for x in (-1.14, 1.14):
        for z in (-.3, .3):
            p.tube((x, 0, z), (x, 2.75, z), .04, col=B, seg=6)
        p.tube((x, .1, -.3), (x, 1.3, .3), .03, col=B, seg=5)
    for y in (1.2, 1.95, 2.6):
        for z in (-.3, .3):
            p.tube((-1.3, y, z), (1.3, y, z), .035, col=B, seg=6)
    p.box(-1.12, 1.12, 1.22, 1.92, -.37, -.33, "K_Paint", RED, cells={"b": "slow"})
    p.box(-1.2, 1.2, 1.97, 2.02, -.34, .34, "K_Paint", WOOD)
    for x, c in ((-.7, 0x9A9A96), (.1, 0x9A9A96), (.6, 0xB98A4B)):
        p.tube((x, 2.02, 0), (x, 2.28, 0), .15, col=lin(c), seg=8, r2=.19)
    for k in range(7):                                     # hanging rags warn at head height
        x = -1.0 + k * .33
        p.poly([(x, 1.22, -.35), (x + .2, 1.22, -.35), (x + .1, 1.02, -.35)], "K_Paint", RED if k % 2 else YEL, (0, 0, -1))


def cans(p):
    """Jump: blue water cans and yellow jerrycans in a row."""
    for i, x in enumerate((-.82, -.28, .28, .82)):
        if i % 2 == 0:
            c = lin(0x2F7FD0)
            p.loft([[(x + r * math.cos(a * math.pi / 5), y, r * math.sin(a * math.pi / 5)) for a in range(10)] for y, r in ((0, .22), (.12, .24), (.3, .235), (.33, .22), (.36, .235), (.56, .24), (.68, .16), (.74, .07), (.82, .07))], "K_Gloss", c, True, True)
        else:
            c = lin(0xF0B41C)
            p.box(x - .19, x + .19, 0, .62, -.15, .15, "K_Gloss", c)
            p.box(x - .1, x + .12, .62, .76, -.03, .03, "K_Gloss", c)
            p.tube((x - .13, .62, 0), (x - .13, .72, 0), .04, col=RED, seg=6)


def crates(p):
    """Jump: fruit crates from a shop display."""
    rng = random.Random(3)
    for k, x in enumerate((-.78, 0, .78)):
        c = lin(rng.choice((0xA87B47, 0x2B6CB0, 0xB23A2E)))
        for z in (-.28, .28):
            p.box(x - .35, x + .35, 0, .42, z - .02, z + .02, "K_Paint", c)
        for s in (-1, 1):
            p.box(x + s * .35, x + s * .31, 0, .42, -.28, .28, "K_Paint", c)
        p.box(x - .33, x + .33, .02, .3, -.27, .27, "K_Paint", DARK)
        h, r = FRUIT[k]
        for i in range(4):
            for j in range(3):
                p.ball((x - .24 + i * .16, .42 + rng.uniform(-.02, .05), -.17 + j * .17), r, col=lin(h), seg=6, rows=4)
        p.ball((x, .54, 0), r, col=lin(h), seg=6, rows=4)


def export(objs, fname):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fname), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False, colors_type="LINEAR")


bpy.ops.wm.read_factory_settings(use_empty=True)
city = [street("A"), street("B"), poles(), bunting(), gantry(), footbridge(), empress("L")]
for s in "LR":
    k = 0 if s == "L" else 50
    city += [b_colonial("Colonial", s, 3 + k), b_plaza("Plaza", s, 11 + k, board="dash" if s == "L" else "chai"), b_flats("FlatsA", s, 21 + k), b_flats("FlatsB", s, 32 + k, floors=4, col=0xD9B49A if s == "L" else 0x9FBFC4),
             b_flats("FlatsC", s, 43 + k, W=20, floors=5, col=0xCFC6A8 if s == "L" else 0xC8A98B), dhaba(s)]
    q = 1 if s == "R" else -1

    def stall(p, q=q):
        thela_into(p, q * 5.7, 0, 5 + q, True, PAVE)
    city.append(simple("Stall_" + s, stall))

    def bikes(p, q=q):
        for i, c in enumerate((0xA81C1C, 0x1C1C20, 0x1E4FA0)):
            z0, f0 = i * .85, lambda v: v
            p.xf = lambda v, i=i: (q * (5.35 + v[2] * .82 * -1 * .9), v[1] + PAVE, i * .85 + v[0] + v[2] * .35)
            bike_into(p, c, 8)
        p.xf = lambda v: v
    city.append(simple("Bikes_" + s, bikes))
export(city, "ND_KarachiCity.fbx")
traffic = [rickshaw("RickshawBlue", 0x1F6FC2), rickshaw("RickshawGreen", 0x1E8A4C), rickshaw("RickshawYellow", 0xE9B11E, 0x12301F), minibus(),
           simple("Motorbike", lambda p: bike_into(p, lean=7)), simple("DeliveryBike", lambda p: bike_into(p, 0x1C1C20, 0, True)),
           simple("FruitCart", lambda p: thela_into(p, seed=2)), simple("Barrier", barrier), simple("Scaffold", scaffold), simple("WaterCans", cans), simple("Crates", crates)]
export(traffic, "ND_KarachiTraffic.fbx")

if PREVIEW:
    img = bpy.data.images.load(os.path.join(OUT, "Textures/KarachiAtlas.png"))
    for m in bpy.data.materials:
        m.use_nodes = True
        nt = m.node_tree
        b = nt.nodes["Principled BSDF"]
        vc = nt.nodes.new("ShaderNodeVertexColor")
        vc.layer_name = "Col"
        out = vc.outputs[0]
        if m.name == "K_Atlas":
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = img
            mx = nt.nodes.new("ShaderNodeVectorMath")
            mx.operation = 'MULTIPLY'
            nt.links.new(t.outputs[0], mx.inputs[0])
            nt.links.new(vc.outputs[0], mx.inputs[1])
            out = mx.outputs[0]
        e = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(out, e.inputs[0])
        nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs[0])
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.view_settings.view_transform = 'Standard'
    sc.eevee.taa_render_samples = 8
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .68, .85, 1)
    cd = bpy.data.cameras.new("c")
    cam = bpy.data.objects.new("c", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam

    def shot(i, show, loc, look, lens, res=(1100, 800)):
        for o in city + traffic:
            o.hide_render = o.name not in show
            if o.name in show:
                o.location = tob(show[o.name])
        cam.location, cd.lens = tob(loc), lens
        cam.rotation_euler = (tob(look) - tob(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.resolution_x, sc.render.resolution_y = res
        sc.render.filepath = f"{PREVIEW}_{i}.png"
        bpy.ops.render.render(write_still=True)
    o = (0, 0, 0)
    shot(0, {"Street_A": o, "Poles": o, "Empress_L": o, "B_Colonial_R": o, "B_Plaza_R": (0, 0, 20), "Stall_R": (0, 0, 8), "Bikes_R": (0, 0, 14), "Dhaba_R": (0, 0, 24), "Bunting": o}, (0, 3.2, -6), (0, 5, 14), 24)
    shot(1, {"Street_B": o, "Poles": o, "B_FlatsA_L": o, "B_FlatsB_L": (0, 0, 10), "B_Plaza_L": (0, 0, 20), "B_FlatsC_R": o, "B_Colonial_R": (0, 0, 20), "Footbridge": (0, 0, 28), "Gantry": (0, 0, 12), "Stall_L": (0, 0, 6), "Bikes_L": (0, 0, 14)}, (0, 3.2, -6), (0, 5, 14), 24)
    shot(2, {"RickshawBlue": (-2, 0, 0), "RickshawGreen": o, "Motorbike": (2, 0, 0), "DeliveryBike": (3.2, 0, 0)}, (2.6, 1.8, 5.2), (.4, .8, 0), 35)
    shot(3, {"RickshawBlue": (-2, 0, 0), "Minibus": (1, 0, 3), "Motorbike": (3, 0, -1)}, (-1.2, 2.2, -6.5), (0, 1, 0), 30)
    shot(4, {"FruitCart": (-3.6, 0, 0), "Barrier": (-1.2, 0, 0), "Scaffold": (1.4, 0, 0), "WaterCans": (3.9, 0, -.5), "Crates": (6.2, 0, 0)}, (1, 2.4, -7), (1, .9, 0), 32)
print("KIT done", flush=True)
