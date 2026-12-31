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
sys.path.insert(0, os.path.join(ROOT, "Blender"))
from shop_interiors import NAMES as SHOPS      # rendered interiors: their own 4 x 4 sheet, material K_Shops
CELLS.update({"s_" + n: (i % 4 * 512, i // 4 * 512, 512, 512) for i, n in enumerate(SHOPS)})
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
        self.light = {}                                    # face: least light it gets, for boards and rendered interiors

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
                ao = max(ao, self.light.get(i, 0))
                ca.data[li].color = (col[0] * ao, col[1] * ao, col[2] * ao, 1)
        near = {}
        for poly in me.polygons:
            if poly.use_smooth:
                for v in poly.vertices:
                    near.setdefault(v, []).append((poly.normal.copy(), poly.area))
        cn = []
        for poly in me.polygons:
            for v in poly.vertices:
                n = poly.normal.copy()
                if poly.use_smooth:
                    q = sum((m * a for m, a in near[v] if m.dot(n) > .45), Vector())
                    n = q.normalized() if q.length > 1e-9 else n
                cn.append(n)
        me.normals_split_custom_set(cn)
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
# What each sign sells (the names are in build_atlas.mjs). None: always shut.
SELLS = ["food", "gadget", "cloth", "food", "books", "shoes", "gadget", "cloth", "food", "sweets", "medicine", None, "food", "grocery", "gadget",
         "gadget", "grocery", "sweets", "books", "sweets", "salon", "cloth", "tyres", "tyres", "office", "office", "food", "crockery", "office", "food"]
CANVAS = (0x3F6F86, 0x9C4034, 0x4C7A55, 0xCBBB97, 0xC07A33, 0x5C6E8C)
FABRIC = (0x9E2A4A, 0x2D5F8A, 0x3E7550, 0xD29A2E, 0xE4DCCB, 0x5E3A78, 0xB5542C, 0x1F4E5F)
JUTE, ALU = lin(0xB79E72), lin(0xB4B8BA)


def sheet(p, fn, nu, nv, m, col, n, uv=None, back=.014):
    """Hanging or stretched cloth, seen from both sides. fn(s, t) gives a point for s and t in 0..1; n: the front's normal."""
    b = tuple(-c * back for c in Vector(n).normalized())
    for sgn, o in ((1, (0, 0, 0)), (-1, b)):
        g = [[tuple(a + c for a, c in zip(fn(i / nu, j / nv), o)) for i in range(nu + 1)] for j in range(nv + 1)]
        for j in range(nv):
            for i in range(nu):
                q = [g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]]
                t = [uv(a / nu, c / nv) for a, c in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))] if uv else None
                p.poly(q, m, col, tuple(sgn * c for c in n), t, smooth=True)


def ring(x, y, z, r, seg):
    return [(x + r * math.cos(2 * math.pi * i / seg), y, z + r * math.sin(2 * math.pi * i / seg)) for i in range(seg)]


def sack(p, rng, x, y, z, r, h, grain):
    """Jute sack with its mouth rolled down, heaped with grain or spice."""
    q = tuple(c * rng.uniform(.85, 1.1) for c in JUTE)
    prof = ((0, .86), (.12, 1.02), (.5, 1.05), (.84, .93), (.88, 1.04), (.97, 1.05), (1.0, .95), (.95, .84))
    p.loft([[(x + (a[0] - x) * (1 + .05 * math.sin(3 * i + k)), a[1], z + (a[2] - z) * (1 + .05 * math.cos(2 * i + k))) for i, a in enumerate(ring(x, y + h * v, z, r * s, 9))] for k, (v, s) in enumerate(prof)], "K_Paint", q, True)
    p.loft([ring(x, y + h * .94, z, r * .88, 9), ring(x, y + h * 1.06, z, r * .6, 9), ring(x, y + h * 1.17, z, r * .2, 9)], "K_Paint", grain, True)
    p.poly(ring(x, y + h * 1.17, z, r * .2, 9), "K_Paint", grain, (0, 1, 0))


def pot(p, x, y, z, r, col=ALU, seg=12):
    """Deg: round belly, narrow neck, wide lip."""
    prof = ((0, .5), (.12, .86), (.42, 1.0), (.78, .86), (.98, .68), (1.06, .68), (1.12, .84), (1.16, .82))
    p.loft([ring(x, y + v * r * 1.25, z, r * s, seg) for v, s in prof], "K_Gloss", col, True)
    p.loft([ring(x, y + 1.16 * r * 1.25, z, r * .82, seg), ring(x, y + 1.3 * r * 1.25, z, r * .3, seg)], "K_Gloss", col, True)
    p.tube((x, y + 1.3 * r * 1.25, z), (x, y + 1.42 * r * 1.25, z), r * .1, "K_Gloss", col, 6)


def tyre(p, x, y, z, r, w, flat=True, lean=0.0):
    """A tyre lying down (flat) or leaning against the wall."""
    prof = ((-.5, .62), (-.5, .86), (-.3, 1.0), (.3, 1.0), (.5, .86), (.5, .62), (0, .56), (-.5, .62))
    c = lin(0x1B1C1E)
    R = []
    for v, s in prof:
        a = ring(0, v * w, 0, r * s, 16)
        R.append([(x + q[0], y + w / 2 + q[1], z + q[2]) if flat else (x + q[0], y + r + q[2] * math.cos(lean) - q[1] * math.sin(lean), z + q[1] * math.cos(lean) + q[2] * math.sin(lean) * -1) for q in a])
    p.loft(R[:6], "K_Paint", c, True)
    if flat:
        p.poly(ring(x, y + w * .55, z, r * .62, 16), "K_Paint", lin(0x0C0C0D), (0, 1, 0))
    else:
        p.poly(R[0], "K_Paint", lin(0x0C0C0D), (0, 0, -1))
        p.poly(R[5], "K_Paint", lin(0x0C0C0D), (0, 0, 1))


def suit(p, rng, x, y, z, col, turn=0.0):
    """Shalwar kameez on a hanger, front to the street."""
    h, f = rng.uniform(.95, 1.1), rng.uniform(0, 6)
    W = lambda t: .25 + .1 * t if t < .72 else .2 + .06 * (1 - t) / .28 * 2.8       # t: 0 hem, 1 shoulder
    fold = lambda s, t: .035 * (1 - .75 * t) * math.sin(s * 15 + f) + .04 * math.cos((s - .5) * 2.6)
    trim = tuple(min(1, c * .45 + .28) for c in col)
    sheet(p, lambda s, t: (x + (s - .5) * 2 * W(t), y - h * (1 - t), z + fold(s, t) + turn * (s - .5)), 6, 5, "K_Paint", col, (0, 0, 1))
    for s in (-1, 1):                                       # sleeves
        sheet(p, lambda a, t, s=s: (x + s * (.16 + .1 * a + .15 * (1 - t)), y - .62 * (1 - t) - .05 * a, z + .045 + .03 * math.sin(a * 3.1)), 2, 3, "K_Paint", col, (0, 0, 1))
    p.box(x - .025, x + .025, y - .46, y - .02, z + .046, z + .056, "K_Paint", trim, "b")
    p.box(x - .1, x + .1, y - .035, y, z + .02, z + .055, "K_Paint", trim, "b")
    p.tube((x, y - .02, z + .02), (x, y + .09, z + .02), .008, col=DARK, seg=4, caps=False)


def counter(p, x0, x1, y0, z0, z1, row, top=None):
    """Shop counter; its front is one of the four rendered ones: 0 sweets, 1 gadgets, 2 medicine, 3 painted boards."""
    f = min(1, (x1 - x0) / 3.0)
    p.quad((x0, y0, z1), (x1, y0, z1), (x1, y0 + .8, z1), (x0, y0 + .8, z1), "K_Shops", W_, (0, 0, 1), "s_counters", (0, row * .25 + .003, f, row * .25 + .247))
    p.box(x0, x1, y0, y0 + .8, z0, z1 - .004, "K_Paint", ALU if row < 3 else WOOD, "dfb")
    p.box(x0 - .02, x1 + .02, y0 + .8, y0 + .84, z0 - .02, z1 + .03, "K_Gloss" if row < 3 else "K_Paint", top or ALU)


def goods(p, rng, kind, a0, a1):
    """What stands in the doorway. a0..a1: the opening; the street is towards +z."""
    y, w, C = .12, a1 - a0, (a0 + a1) / 2
    pick = lambda a: lin(rng.choice(a))
    if kind == "cloth":
        p.tube((a0 + .05, 2.72, .02), (a1 - .05, 2.72, .02), .016, col=ALU, seg=5, caps=False)
        n = 4 if w > 2.6 else 3
        for k in range(n):
            if k != 1:
                suit(p, rng, a0 + (k + .5) * w / n, 2.62, .02, pick(FABRIC), rng.uniform(-.1, .1))
        counter(p, a0 + .05, a0 + w * .58, y, -.85, -.35, 3, WOOD)
        for k in range(3):                                  # folded lengths on the table
            v, x = y + .84, a0 + .28 + k * w * .17
            for _ in range(rng.randint(4, 7)):
                h = rng.uniform(.035, .055)
                p.box(x - .18, x + .18, v, v + h, -.8, -.42, "K_Paint", pick(FABRIC), "db")
                v += h
        for k in range(5):                                  # bolts leaning in the corner
            x = a1 - .12 - k * .13
            p.tube((x, y, -.3 - .05 * (k % 2)), (x + .05, y + rng.uniform(1.0, 1.25), -.62), .055, col=pick(FABRIC), seg=8)
    elif kind == "grocery":
        counter(p, a0 + .05, a0 + w * .5, y, -.75, -.2, 3, WOOD)
        for k in range(4):                                  # jars on the counter
            x, c = a0 + .22 + k * w * .115, pick((0xB8742A, 0x8C2F1C, 0xD9BC6A, 0x55692B, 0xE4D8BC))
            p.tube((x, y + .84, -.45), (x, y + 1.08, -.45), .075, "K_Gloss", c, 9)
            p.tube((x, y + 1.08, -.45), (x, y + 1.12, -.45), .065, "K_Gloss", RED, 9)
        for k in range(5):
            sack(p, rng, a0 + w * .56 + (k % 3) * .44 + (.2 if k > 2 else 0), y, .0 - (k // 3) * .46, rng.uniform(.19, .22), rng.uniform(.46, .6), pick((0xC47A24, 0x8E2F1C, 0xE3C878, 0x55692B, 0xE9E2D0, 0x6B3B1E)))
    elif kind in ("gadget", "medicine", "sweets"):
        r = {"sweets": 0, "gadget": 1, "medicine": 2}[kind]
        counter(p, a0 + .04, a1 - .7, y, -.72, -.12, r)
        x = a0 + .2
        while x < a1 - 1.0:                                 # boxes and trays on the glass
            if kind == "sweets":
                p.box(x, x + .34, y + .84, y + .87, -.62, -.25, "K_Gloss", ALU, "d")
                c = pick((0xE8D9A8, 0xD9822B, 0xE6B422, 0x8C4A22, 0xF1E9D6))
                for i in range(4):
                    for j in range(4):
                        p.ball((x + .05 + i * .08, y + .9, -.57 + j * .085), .042, "K_Paint", c, 6, 4)
                p.ball((x + .17, y + .96, -.44), .05, "K_Paint", c, 6, 4)
                x += .42
            else:
                h, u = rng.uniform(.1, .3), rng.uniform(.16, .3)
                p.box(x, x + u, y + .84, y + .84 + h, -.6, -.36, "K_Paint", pick((0xEDEDE8, 0x23437A, 0xB93A28, 0x2F7F63, 0xC9A477)), "db")
                x += u + rng.uniform(.03, .2)
    elif kind == "books":
        counter(p, a0 + .05, a1 - .8, y, -.65, -.08, 3, WOOD)
        x = a0 + .2
        while x < a1 - 1.05:
            v = y + .84
            for _ in range(rng.randint(4, 10)):
                h, o = rng.uniform(.018, .045), rng.uniform(-.015, .015)
                p.box(x + o, x + .2 + o, v, v + h, -.52, -.24, "K_Paint", pick((0x7B1E2B, 0x1F3F68, 0x2F5D3A, 0xE6DCC6, 0xC9A227, 0xB5542C, 0xEFEAE0)), "db")
                v += h
            x += .24
        for k in range(5):                                  # magazines on a string
            x = a0 + .3 + k * (w - .5) / 5
            p.quad((x, 2.3, .05), (x + .3, 2.3, .05), (x + .3, 2.72, .04), (x, 2.72, .04), "K_Shops", W_, (0, 0, 1), "s_office", (.08 + (k % 4) * .233, .52, .23 + (k % 4) * .233, .78))
        p.wire((a0, 2.76, .04), (a1, 2.76, .04), .03, .008, n=3)
    elif kind == "food":
        p.box(a0 + .02, a1 - .75, y, y + .72, -.6, .1, "K_Paint", lin(0x8C4A32), "db")
        p.box(a0, a1 - .72, y + .72, y + .76, -.63, .13, "K_Gloss", ALU)
        n = 3 if w > 2.4 else 2
        for k in range(n):
            pot(p, a0 + .38 + k * (w - 1.05) / n, y + .76, -.26, rng.uniform(.23, .29), rng.choice((ALU, ALU, lin(0xA9793F))))
        x = a1 - .4                                         # a stack of plastic stools for the customers
        c = pick((0xB4342A, 0x2C62A0, 0xE8E4DA))
        for k in range(rng.randint(2, 5)):
            v = y + k * .1
            for sx in (-1, 1):
                for sz in (-1, 1):
                    p.tube((x + sx * .15, v, -.1 + sz * .15), (x + sx * .11, v + .42, -.1 + sz * .11), .02, "K_Gloss", c, 4, caps=False)
            p.tube((x, v + .42, -.1), (x, v + .46, -.1), .17, "K_Gloss", c, 9)
    elif kind == "crockery":
        for s, (z0, z1) in enumerate(((-.75, -.42), (-.42, -.1))):     # two steps full of pans
            v = y + (.62 if s == 0 else .3)
            p.box(a0 + .05, a1 - .6, y, v, z0, z1, "K_Paint", WOOD, "db")
            x = a0 + .25
            while x < a1 - .85:
                r = rng.uniform(.11, .16)
                if rng.random() < .6:
                    pot(p, x, v, (z0 + z1) / 2, r, rng.choice((ALU, ALU, lin(0xB98A4A))), 9)
                else:
                    c = pick((0xB4342A, 0x2C62A0, 0x2F7F4F, 0xE0A030))
                    p.loft([ring(x, v, (z0 + z1) / 2, r * .75, 10), ring(x, v + .24, (z0 + z1) / 2, r, 10), ring(x, v + .25, (z0 + z1) / 2, r * 1.08, 10)], "K_Gloss", c, True)
                    p.poly(ring(x, v + .2, (z0 + z1) / 2, r * .97, 10), "K_Gloss", tuple(q * .4 for q in c), (0, 1, 0))
                x += r * 2 + .08
    elif kind == "tyres":
        for s, k in ((a0 + .42, rng.randint(4, 6)), (a0 + 1.1, rng.randint(2, 4))):
            for i in range(k):
                tyre(p, s + rng.uniform(-.03, .03), y + i * .17, -.35, .31, .17)
        tyre(p, a1 - .45, y, -.05, .34, .16, False, .22)
        p.box(a1 - .95, a1 - .6, y, y + .5, -.6, -.3, "K_Gloss", RED, "d")     # compressor
        p.tube((a1 - .98, y + .62, -.45), (a1 - .5, y + .62, -.45), .13, "K_Gloss", RED, 9)
    elif kind == "shoes":
        for s in range(3):                                  # sloping rack
            v, z = y + .18 + s * .3, .02 - s * .2
            p.box(a0 + .08, a1 - .7, v, v + .025, z - .2, z, "K_Paint", WOOD)
            x = a0 + .16
            while x < a1 - .85:
                c = pick((0x2A1A12, 0x17171A, 0x6B3F1F, 0xE9E6DD, 0x8A5A2B, 0x7B1E2B))
                for o in (0, .09):
                    p.box(x + o, x + o + .075, v + .025, v + .06, z - .2, z + .05, "K_Paint", c, "db")
                    p.ball((x + o + .038, v + .07, z - .12), .05, "K_Paint", c, 6, 4, .9)
                x += .24
        for x in (a0 + .06, a1 - .7):
            p.box(x, x + .03, y, y + .95, -.62, .02, "K_Paint", WOOD)
    else:                                                   # salon, office: waiting bench
        p.box(a0 + .15, a0 + 1.35, y + .4, y + .45, -.35, .0, "K_Gloss", DARK)
        p.box(a0 + .15, a0 + 1.35, y + .55, y + .9, -.4, -.36, "K_Gloss", DARK)
        for x in (a0 + .22, a0 + 1.24):
            p.box(x, x + .04, y, y + .9, -.4, -.02, "K_Paint", ALU, "db")


def awning(p, rng, u0, u1, zt, zb, o):
    """Old canvas on two bamboo poles: it sags between them and its edge flaps."""
    st, W, f = rng.random() < .4, u1 - u0, rng.uniform(0, 6)
    c = W_ if st else lin(rng.choice(CANVAS))
    m = "K_Atlas" if st else "K_Paint"
    x, y, w, h = CELLS["stripe"]
    uv = (lambda s, t: ((x + 3 + (w - 6) * s) / 2048, 1 - (y + h - 3 - (h - 6) * min(1, t)) / 2048)) if st else None
    sag = rng.uniform(.1, .19)
    edge = lambda s: zb - sag * math.sin(math.pi * s) + .018 * math.sin(s * 19 + f)
    top = lambda s, t: (u0 + W * s, edge(s) + (zt - edge(s)) * t - .45 * sag * math.sin(math.pi * t) * (1 + .3 * math.sin(s * 9 + f)), o + (.15 - o) * t)
    sheet(p, top, 9, 5, m, c, (0, 1, .5), uv)
    hang = lambda s, t: (u0 + W * s, edge(s) - (1 - t) * (.2 + .035 * abs(math.sin(s * math.pi * 5))), o + .004 + (1 - t) * .035 * math.sin(s * 21 + f))
    sheet(p, hang, 14, 1, m, tuple(q * .86 for q in c), (0, 0, 1), uv)
    B = lin(0x9A8052)
    for x in (u0 + .04, u1 - .04):
        lean = rng.uniform(-.05, .05)
        p.tube((x + lean, PAVE, o - .03), (x, zb + .05, o - .02), .03, col=B, seg=6, r2=.024, caps=False)
        for k in range(1, 4):                               # knots of the bamboo
            v = PAVE + k * .62
            p.tube((x + lean * (1 - v / zb), v, o - .03), (x + lean * (1 - v / zb), v + .025, o - .03), .037, col=tuple(q * .8 for q in B), seg=6, caps=False)
    p.wire((u0, zb, o - .02), (u1, zb, o - .02), sag * .8, .012, B, 5)


def shopfront(p, rng, W, H=4.3, wall=("K_Wall", CREAM)):
    n = max(2, round(W / 3.35))
    b = W / n
    rng.shuffle(SIGNS)
    for i in range(n):
        u0, u1 = i * b, (i + 1) * b
        p.box(u0 - .02, u0 + .2, 0, H, -.05, .12, *wall, skip="d")
        p.box(u1 - .2, u1 + .02, 0, H, -.05, .12, *wall, skip="d")
        a0, a1 = u0 + .2, u1 - .2
        s = SIGNS[i % 30]
        kind = SELLS[s]
        if kind is None or rng.random() < .16:             # closed shutter in its steel rails
            p.quad((a0, .1, -.1), (a1, .1, -.1), (a1, 3.1, -.1), (a0, 3.1, -.1), "K_Shops", W_, (0, 0, 1), rng.choice(("s_shutterA", "s_shutterA", "s_shutterB", "s_shutterC")))
            for x in (a0, a1 - .07):
                p.box(x, x + .07, .1, 3.1, -.1, -.03, "K_Paint", ALU, "udb")
            p.box(a0, a1, 0, .1, -.12, .16, "K_Wall", (.6, .57, .5), "db")
        else:
            D = -1.7
            p.quad((a0, .12, D), (a1, .12, D), (a1, 3.1, D), (a0, 3.1, D), "K_Shops", W_, (0, 0, 1), "s_" + kind)
            p.light[len(p.f) - 1] = .8
            for x, nx in ((a0, 1), (a1, -1)):
                p.quad((x, 0, D), (x, 0, 0), (x, 3.1, 0), (x, 3.1, D), "K_Wall", lin(0xC9BC9D), (nx, 0, 0))
            p.quad((a0, .12, D), (a1, .12, D), (a1, .12, .16), (a0, .12, .16), "K_Paver", (.7, .67, .6), (0, 1, 0))
            p.quad((a0, 0, .16), (a1, 0, .16), (a1, .12, .16), (a0, .12, .16), "K_Wall", (.6, .57, .5), (0, 0, 1))
            p.quad((a0, 3.1, D), (a1, 3.1, D), (a1, 3.1, 0), (a0, 3.1, 0), "K_Wall", (.6, .56, .5), (0, -1, 0))
            for k in range(2):
                x = a0 + b * (.2 + .4 * k)
                p.box(x, x + .7, 3.0, 3.04, -.62, -.58, "K_Glow", (1, .95, .84), "u")
                p.box(x - .04, x + .74, 3.04, 3.08, -.63, -.57, "K_Paint", ALU, "u")
            goods(p, rng, kind, a0, a1)
        # the rolled-up shutter's box and the big board over the shop, in an aluminium frame
        p.box(a0, a1, 3.05, 3.3, -.1, .14, "K_Paint", lin(0x6D7175))
        h = rng.uniform(.95, 1.15)
        t, x0, x1, y0 = rng.uniform(.18, .34), u0 + .03, u1 - .03, 3.28
        p.quad((x0, y0, .2), (x1, y0, .2), (x1, y0 + h, .2 + t), (x0, y0 + h, .2 + t), "K_Atlas", W_, (0, -.2, 1), f"sign{s}")
        p.light[len(p.f) - 1] = .97
        p.quad((x0, y0 + h, .2 + t), (x1, y0 + h, .2 + t), (x1, y0 + h, 0), (x0, y0 + h, 0), "K_Paint", DARK, (0, 1, 0))
        p.quad((x0, y0, 0), (x1, y0, 0), (x1, y0, .2), (x0, y0, .2), "K_Paint", DARK, (0, -1, 0))
        for x, nx in ((x0, -1), (x1, 1)):
            p.poly([(x, y0, .2), (x, y0 + h, .2 + t), (x, y0 + h, 0), (x, y0, 0)], "K_Paint", DARK, (nx, 0, 0))
        for v, d in ((y0, .2), (y0 + h - .045, .2 + t * (1 - .045 / h))):
            p.box(x0 - .01, x1 + .01, v, v + .045, d, d + .035, "K_Paint", ALU, "b")
        for x in (x0 - .01, x1 - .03):
            q = [(x, y0, .235), (x + .04, y0, .235), (x + .04, y0 + h, .235 + t), (x, y0 + h, .235 + t)]
            p.poly(q, "K_Paint", ALU, (0, -.2, 1))
        if rng.random() < .55:
            awning(p, rng, u0 + .1, u1 - .1, 3.2, rng.uniform(2.5, 2.7), rng.uniform(1.5, 2.0))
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
    sheet(p, lambda a, t: (x0 - .5 + (x1 - x0 + 1) * t, 2.4 + .35 * t - .13 * math.sin(math.pi * a) * (1 - .3 * t) + .015 * math.sin(a * 17), -.3 + 3.2 * a), 9, 4, "K_Paint", lin(0x3B7468), (0, 1, 0))
    p.quad((x0 - .3, 1.0, -.08), (x1 + .3, 1.0, -.08), (x1 + .3, .35, -.08), (x0 - .3, .35, -.08), "K_Paint", WOOD) if False else None
    p.box(x0 - .02, x1 + .02, .1, .85, -.03, 0, "K_Paint", DARK, skip="b")
    a, b = (x0 - .02, x1 + .02) if s > 0 else (x1 + .02, x0 - .02)      # the left stall is mirrored, its writing is not
    p.quad((a, .1, -.03), (b, .1, -.03), (b, .85, -.03), (a, .85, -.03), "K_Atlas", W_, (0, 0, -1), "sign3")
    for z in (3.6, 4.7):                                   # benches
        p.box(5.7, 7.5, .42, .47, z, z + .34, "K_Paint", WOOD)
        for x in (5.8, 7.4):
            p.box(x - .03, x + .03, 0, .42, z + .04, z + .3, "K_Paint", WOOD)
    p.box(6.1, 7.1, .55, .6, 4.1, 4.55, "K_Paint", TEAL)
    p.box(6.55, 6.65, 0, .55, 4.28, 4.38, "K_Paint", DARK)
    return p.done()


FRUIT = ((0xD9781E, .085), (0xA8231C, .08), (0x7D9A35, .085), (0xD9B53A, .075), (0x7A1B33, .07))


def rbox(p, x0, x1, y0, y1, z0, z1, r, m="K_Paint", col=W_, n=2, cap=True):
    """Box with round edges, for tins, seats and covers."""
    r = min(r, (x1 - x0) / 2.01, (y1 - y0) / 2.01, (z1 - z0) / 2.01)
    R = []
    for up in (0, 1):
        for k in range(n + 1):
            a = math.pi / 2 * (k / n if not up else 1 - k / n)
            i, y = r * (1 - math.sin(a)), (y0 + r * (1 - math.cos(a))) if not up else (y1 - r * (1 - math.cos(a)))
            q = []
            for cx, cz, a0 in ((x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180), (x1 - r, z0 + r, 270)):
                for j in range(n + 1):
                    b = math.radians(a0 + 90 * j / n)
                    q.append((cx + (r - i) * math.cos(b), y, cz + (r - i) * math.sin(b)))
            R.append(q)
    # the innermost ring collapses its corners to points: nudge them apart so that no face is lost
    p.loft(R, m, col, True)
    if cap:
        for q, s in ((R[0], -1), (R[-1], 1)):
            e = [v for i, v in enumerate(q) if i % (n + 1) == 0]
            p.poly(e, m, col, (0, s, 0), smooth=True)


def bent(p, pts, r, m="K_Gloss", col=STEEL, seg=6):
    """Pipe through several points."""
    for a, b in zip(pts, pts[1:]):
        p.tube(a, b, r, m, col, seg, caps=False)
    for a, b in ((pts[0], pts[1]), (pts[-1], pts[-2])):
        p.tube(a, tuple(Vector(a) + (Vector(a) - Vector(b)).normalized() * .002), r, m, col, seg)


def fruit_pile(p, rng, cx, cz, y, hx, r, m=4, layers=4):
    """A shopkeeper's pyramid. Only the fruit that can be seen."""
    for ly in range(layers):
        k = m - ly
        for i in range(k):
            for j in range(k):
                if 0 < i < k - 1 and 0 < j < k - 1:
                    continue
                g = rng.uniform(.78, 1.12)
                c = tuple(v * g * rng.uniform(.93, 1.07) for v in lin(hx))
                o = (cx + (i - (k - 1) / 2) * r * 1.8 + rng.uniform(-.006, .006), y + r + ly * r * 1.4, cz + (j - (k - 1) / 2) * r * 1.9 + rng.uniform(-.006, .006))
                p.ball(o, r, "K_Fruit", c, 8, 5, .94)


def thela_into(p, ox=0.0, oz=0.0, seed=1, umbrella=True, y0=0.0):
    """Four-wheeled wooden hand cart piled with fruit, with scales and an old umbrella."""
    rng = random.Random(seed)
    f0 = p.xf
    p.xf = lambda q: f0((q[0] + ox, q[1] + y0, q[2] + oz))
    c = tuple(v * .8 for v in rng.choice((TEAL, BLUE, GRN)))
    for k in range(5):                                      # planks of the bed
        x = -.6 + k * .24
        p.box(x, x + .232, .76, .80, -1.0, 1.0, "K_Paint", tuple(v * rng.uniform(.8, 1.1) for v in WOOD))
    for s in (-1, 1):
        for y in (.74, .85):                                # two boards a side, not quite straight
            d = rng.uniform(-.008, .008)
            p.box(s * .63, s * .595, y, y + .1, -1.02, 1.02, "K_Paint", c if y < .8 else tuple(v * .85 for v in YEL))
            p.box(-.62, .62, y + d, y + .1 + d, s * 1.02, s * .985, "K_Paint", c if y < .8 else tuple(v * .85 for v in YEL))
        for z in (-.62, .62):
            wheel(p, (s * .56, .33, z), .33, .026, 20, spokes=True)
            p.box(s * .5, s * .44, .3, .74, z - .035, z + .035, "K_Paint", WOOD)
        bent(p, [(s * .5, .8, -.98), (s * .5, .9, -1.2), (s * .5, .95, -1.45)], .022, "K_Paint", WOOD)
    p.tube((-.52, .95, -1.45), (.52, .95, -1.45), .022, col=WOOD, seg=7)
    for z in (-.62, .62):
        p.tube((-.55, .33, z), (.55, .33, z), .02, col=DARK, seg=6, caps=False)
    r2 = random.Random(seed)
    kinds = r2.sample(FRUIT, 4)
    for k, (hx, r) in enumerate(kinds):
        cx, cz = (-.3 if k % 2 else .3), (-.48 if k < 2 else .48)
        p.box(cx - .27, cx + .27, .8, .835, cz - .33, cz + .33, "K_Paint", JUTE, "d")
        fruit_pile(p, r2, cx, cz, .835, hx, r)
    if umbrella:
        p.tube((0, .8, 0), (0, 2.5, 0), .022, col=STEEL, seg=7)
        n = 8
        a_ = lambda i: 2 * math.pi * i / n
        for i in range(n):
            col = tuple(v * .85 for v in (RED, WHITE)[i % 2])
            for sg in (1, -1):
                def at(s, t, i=i):                          # each panel sags between its ribs
                    a, rr = a_(i + s), 1.15 * t
                    return (rr * math.cos(a) * (1 - .035 * math.sin(math.pi * s) * t), 2.62 - .1 * t - .32 * t * t - .05 * math.sin(math.pi * s) * t * t - (0 if sg > 0 else .012), rr * math.sin(a) * (1 - .035 * math.sin(math.pi * s) * t))
                for j, (t0, t1) in enumerate(((0, .4), (.4, .75), (.75, 1))):
                    for h in range(2):
                        q = [at(h / 2, t0), at(h / 2, t1), at((h + 1) / 2, t1), at((h + 1) / 2, t0)]
                        m_ = a_(i + (h + .5) / 2)
                        p.poly(q[1:] if j == 0 and False else (q[:3] if j == 0 else q), "K_Paint", col if sg > 0 else tuple(v * .55 for v in col), (sg * math.cos(m_) * .3, sg, sg * math.sin(m_) * .3), smooth=True)
                for h in range(2):                          # the hanging edge
                    b0, b1 = at(h / 2, 1), at((h + 1) / 2, 1)
                    m_ = a_(i + (h + .5) / 2)
                    p.poly([b0, b1, (b1[0], b1[1] - .09, b1[2]), (b0[0], b0[1] - .09, b0[2])], "K_Paint", col, (sg * math.cos(m_), 0, sg * math.sin(m_)), smooth=True)
            p.tube((0, 2.3, 0), at(0, .62), .006, col=STEEL, seg=3, caps=False)
        p.tube((0, 2.6, 0), (0, 2.68, 0), .02, col=RED, seg=6)
    # scales: beam, two pans on strings, weights
    p.tube((0, .8, .02), (0, 1.32, .02), .013, col=lin(0xA8823A), seg=6)
    p.tube((-.24, 1.32, .02), (.24, 1.3, .02), .009, col=lin(0xA8823A), seg=5)
    for s in (-1, 1):
        y = 1.02 + (.02 if s < 0 else 0)
        p.loft([ring(s * .24, y - .03, .02, .05, 10), ring(s * .24, y, .02, .1, 10)], "K_Gloss", lin(0xB89048), True)
        p.poly(ring(s * .24, y - .02, .02, .08, 10), "K_Gloss", lin(0x8A6A34), (0, 1, 0))
        for k in range(3):
            a = 2.1 * k
            p.tube((s * .24, 1.31, .02), (s * .24 + .095 * math.cos(a), y, .02 + .095 * math.sin(a)), .003, col=DARK, seg=3, caps=False)
    p.xf = f0


def wheel(p, c, r, w, seg=20, spokes=False, rim=STEEL):
    """Wheel on the x axis: round tyre with shoulders, steel rim, crossed wire spokes or a pressed disc with a hub cap."""
    x, y, z = c
    R = lambda q, h: [(x + h, y + q * math.cos(2 * math.pi * i / seg), z + q * math.sin(2 * math.pi * i / seg)) for i in range(seg)]
    N = lambda i: (math.cos(2 * math.pi * (i + .5) / seg), math.sin(2 * math.pi * (i + .5) / seg))

    def band(prof, m, col):
        for (h0, q0), (h1, q1) in zip(prof, prof[1:]):
            A, B = R(q0, h0), R(q1, h1)
            for i in range(seg):
                j, (cy, cz) = (i + 1) % seg, N(i)
                nx, nr = -(q1 - q0), h1 - h0                # turned a quarter: out of the tyre
                p.poly([A[i], A[j], B[j], B[i]], m, col, (nx, nr * cy, nr * cz), smooth=True)
    if spokes:
        ri = r * .88
        band([(-w * .8, ri), (-w, r * .94), (-w * .5, r), (w * .5, r), (w, r * .94), (w * .8, ri)], "K_Paint", lin(0x1D1D1F))
        band([(w * .8, ri), (0, ri * .96), (-w * .8, ri)], "K_Gloss", tuple(v * .9 for v in rim))
        p.tube((x - w * 1.5, y, z), (x + w * 1.5, y, z), r * .11, "K_Gloss", rim, 8)
        for i in range(18):
            a, b, s = 2 * math.pi * i / 18, 2 * math.pi * i / 18 + (.55 if i % 2 else -.55), (1 if i % 2 else -1)
            p.tube((x + s * w * 1.2, y + r * .1 * math.cos(b), z + r * .1 * math.sin(b)), (x, y + ri * .97 * math.cos(a), z + ri * .97 * math.sin(a)), .0035, "K_Gloss", rim, 3, caps=False)
    else:
        ri = r * .64
        band([(-w * .85, ri), (-w, r * .8), (-w * .92, r * .93), (-w * .6, r), (w * .6, r), (w * .92, r * .93), (w, r * .8), (w * .85, ri)], "K_Paint", lin(0x1D1D1F))
        for s in (1, -1):                                   # rim lip, dished disc, hub cap
            prof = [(s * w * .85, ri), (s * w * .95, ri * .95), (s * w * .55, ri * .78), (s * w * .6, ri * .45), (s * w * .95, ri * .36), (s * w * 1.05, ri * .16)]
            band(prof[::-1] if s < 0 else prof, "K_Gloss", tuple(v * .8 for v in rim))
            for (h0, q0), (h1, q1) in zip(prof, prof[1:]):
                pass
            p.poly(R(ri * .16, s * w * 1.05), "K_Gloss", rim, (s, 0, 0))
            for k in range(5):
                a = 2 * math.pi * k / 5
                q = (y + ri * .6 * math.cos(a), z + ri * .6 * math.sin(a))
                p.tube((x + s * w * .5, *q), (x + s * w * .78, *q), r * .035, col=DARK, seg=5)


def lamp(p, x, y, z, r, s, glow, G="K_Gloss"):
    """Round lamp in a chrome ring. s: +1 looks forward, -1 back."""
    pr = [(0, .62), (.35, .95), (.8, 1.12), (1.0, 1.1), (1.0, .92)]
    R = [[(x + r * q * math.cos(2 * math.pi * i / 14), y + r * q * math.sin(2 * math.pi * i / 14), z + s * h * r * .7) for i in range(14)] for h, q in pr]
    p.loft(R, G, STEEL, True)
    p.poly(R[0], G, STEEL, (0, 0, -s))
    D = [[(x + r * q * math.cos(2 * math.pi * i / 14), y + r * q * math.sin(2 * math.pi * i / 14), z + s * (r * .66 + h * r)) for i in range(14)] for h, q in ((0, .93), (.12, .6), (.16, .25))]
    for A, B in zip(D, D[1:]):
        for i in range(14):
            j, a = (i + 1) % 14, 2 * math.pi * (i + .5) / 14
            p.poly([A[i], A[j], B[j], B[i]], "K_Glow", glow, (.3 * math.cos(a), .3 * math.sin(a), s), smooth=True)
    p.poly(D[-1], "K_Glow", glow, (0, 0, s), smooth=True)


def mirror(p, x, y, z, r=.07):
    """Round mirror; its glass looks back."""
    E = lambda q, dz: [(x + r * 1.25 * q * math.cos(2 * math.pi * i / 12), y + r * q * math.sin(2 * math.pi * i / 12), z + dz) for i in range(12)]
    p.loft([E(1, 0), E(1.02, .012), E(.8, .035), E(.3, .045)], "K_Gloss", lin(0x17181B), True)
    p.poly(E(.3, .045), "K_Gloss", lin(0x17181B), (0, 0, 1))
    p.poly(E(1, 0), "K_Glass", lin(0x9FB9C4), (0, 0, -1))


# ================================================================= vehicles (front is +z, origin on the ground at the centre)
def rickshaw(name, paint, canopy=0x17181B):
    """The Karachi CNG three-wheeler: tin nose with one headlamp, open sides, black hood, painted tail."""
    p = Piece(name)
    c, k = tuple(v * .9 for v in lin(paint)), lin(canopy)
    G, V2 = "K_Gloss", lin(0x6E1C27)
    # nose: a curved tin shield, narrow at the bottom
    rows = [(.34, .38, .94), (.42, .47, 1.04), (.55, .55, 1.12), (.72, .59, 1.15), (.90, .60, 1.13), (1.0, .60, 1.09), (1.08, .60, 1.04)]
    N = 16
    grid = [[(w * math.sin(-math.pi / 2 + math.pi * i / N), y, z - .42 + (.42 * math.cos(-math.pi / 2 + math.pi * i / N) ** .7 if 0 < i < N else 0)) for i in range(N + 1)] for y, w, z in rows]
    for a, b in zip(grid, grid[1:]):
        for i in range(N):
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], G, c, (a[i][0] + a[i + 1][0], .1, 1.2), smooth=True)
    for i in range(N):                                     # chrome belt and the painted flower strip
        a, b = grid[4][i], grid[4][i + 1]
        o = lambda q, h, d=1.012: (q[0] * d, q[1] + h, q[2] + .012)
        p.poly([o(a, -.03), o(b, -.03), o(b, .02), o(a, .02)], G, STEEL, (a[0] + b[0], 0, 1.2), smooth=True)
        a, b = grid[6][i], grid[6][i + 1]
        x, y, w, h = CELLS["crown"]
        u = lambda t: (x + 4 + (w - 8) * t) / 2048
        p.poly([o(a, -.1), o(b, -.1), o(b, 0), o(a, 0)], "K_Atlas", W_, (a[0] + b[0], 0, 1.2), [(u(i / N), 1 - (y + h - 3) / 2048), (u((i + 1) / N), 1 - (y + h - 3) / 2048), (u((i + 1) / N), 1 - (y + h - 30) / 2048), (u(i / N), 1 - (y + h - 30) / 2048)], smooth=True)
    lamp(p, 0, .74, 1.1, .135, 1, (1, .95, .8))
    for s in (-1, 1):                                      # small indicators
        lamp(p, s * .42, .8, .98, .045, 1, (1, .42, .03))
    # front mudguard: a round arch over the wheel
    arch = lambda a, w, r: [(w * math.sin(t) , .22 + (r + .05 * math.cos(t)) * math.sin(a), 1.28 + (r + .05 * math.cos(t)) * math.cos(a)) for t in [math.radians(d) for d in (-90, -55, -20, 20, 55, 90)]]
    A_ = [arch(math.radians(d), .115, .235) for d in range(8, 176, 21)]
    for a, b in zip(A_, A_[1:]):
        for i in range(5):
            m = [(a[i][q] + b[i + 1][q]) / 2 - (0, .22, 1.28)[q] for q in range(3)]
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], G, c, tuple(m), smooth=True)
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], G, DARK, tuple(-v for v in m), smooth=True)
    for s in (-1, 1):                                      # fork and spring
        p.tube((s * .085, .22, 1.28), (s * .085, .52, 1.12), .018, G, DARK, 6)
        p.tube((s * .085, .3, 1.24), (s * .085, .46, 1.155), .032, G, STEEL, 8)
    # windscreen
    y0, y1, z0, z1 = 1.08, 1.66, .98, .74
    p.quad((.54, y0, z0), (-.54, y0, z0), (-.50, y1, z1), (.50, y1, z1), "K_Glass", lin(0x9FB9C4), (0, .3, 1))
    for a, b in (((-.58, y0, z0), (-.54, y1, z1)), ((.58, y0, z0), (.54, y1, z1)), ((-.54, y1, z1), (.54, y1, z1)), ((-.58, y0, z0), (.58, y0, z0)), ((0, y0, z0 + .01), (0, y1, z1 + .01))):
        p.tube(a, b, .02, G, STEEL, 8)
    p.tube((-.05, 1.1, .99), (.24, 1.5, .83), .006, col=BLACK, seg=4)    # wiper
    # tub
    for s in (-1, 1):
        x0, x1 = min(s * .66, s * .60), max(s * .66, s * .60)
        rbox(p, x0, x1, .34, .98, -1.12, -.12, .028, G, c)
        p.box(s * .665, s * .67, .52, .74, -1.06, -.18, "K_Paint", W_, cells={"l" if s < 0 else "r": "checker"})
        p.tube((s * .645, 1.0, -1.1), (s * .645, 1.0, -.12), .026, G, STEEL, 8)
        rbox(p, min(s * .54, s * .60), max(s * .54, s * .60), .33, .46, -.13, .74, .025, G, c)
        p.tube((s * .62, .98, -.14), (s * .57, 1.68, -.1), .02, G, STEEL, 8)
        p.tube((s * .55, .4, .62), (s * .53, 1.68, .70), .02, G, STEEL, 8)
        for q in range(4):                                 # chrome lattice on the passenger side
            z = -1.08 + q * .24
            p.tube((s * .64, 1.03, z), (s * .62, 1.42, z + .24), .009, G, STEEL, 5, caps=False)
            p.tube((s * .64, 1.03, z + .24), (s * .62, 1.42, z), .009, G, STEEL, 5, caps=False)
        F = []                                             # rear mudguard, following the wheel
        for d in range(0, 181, 22):
            a = math.radians(d)
            cy, cz = .22 + .29 * math.sin(a), -.73 + .29 * math.cos(a)
            F.append([(s * x_, cy + e * math.sin(a), cz + e * math.cos(a)) for x_, e in ((.58, .0), (.58, .03), (.70, .03), (.765, .0), (.775, -.04), (.76, -.04), (.70, 0))])
        p.loft(F, G, tuple(v * .85 for v in RED), True)
        bent(p, [(s * .6, 1.2, .93), (s * .72, 1.24, .97), (s * .84, 1.27, .98)], .009, G, STEEL, 5)
        mirror(p, s * .84, 1.33, .98)
        for q in range(5):                                 # coloured tassels under the hood
            z = -.02 + q * .15
            p.tube((s * .6, 1.6 + .02 * q, z), (s * .6, 1.48 + .02 * q, z), .004, "K_Paint", lin((0xC2185B, 0xE0A81C, 0x2E7D32, 0x1565C0, 0xC4392B)[q]), 5, r2=.018)
    p.box(-.62, .62, .30, .36, -1.12, .70, "K_Paint", DARK)
    p.poly([(-.6, .36, .70), (.6, .36, .70), (.36, .36, .98), (-.36, .36, .98)], "K_Paint", DARK, (0, 1, 0))
    p.poly([(-.6, .33, .70), (.6, .33, .70), (.36, .33, .98), (-.36, .33, .98)], "K_Paint", DARK, (0, -1, 0))
    rbox(p, -.56, .56, .4, .72, -1.0, -.5, .06, "K_Paint", V2)
    rbox(p, -.56, .56, .72, 1.3, -1.06, -.9, .05, "K_Paint", V2)
    for q in range(1, 6):                                  # stitched seams of the seat
        x = -.56 + q * .187
        p.box(x - .004, x + .004, .74, 1.26, -.9, -.894, "K_Paint", tuple(v * .4 for v in V2))
    rbox(p, -.3, .3, .5, .72, .0, .34, .05, "K_Paint", BLACK)
    p.box(-.26, .26, .36, .5, .04, .3, "K_Paint", DARK)
    bent(p, [(-.34, 1.0, .58), (-.2, 1.03, .66), (.2, 1.03, .66), (.34, 1.0, .58)], .017, G, DARK, 7)
    p.tube((0, .5, .82), (0, 1.02, .66), .025, col=DARK, seg=7)
    # hood: stretched canvas over hoops
    HP = [(-.68, 1.42), (-.685, 1.56), (-.67, 1.69), (-.62, 1.79), (-.5, 1.865), (-.3, 1.905), (0, 1.92), (.3, 1.905), (.5, 1.865), (.62, 1.79), (.67, 1.69), (.685, 1.56), (.68, 1.42)]
    st = [(-1.17, .965, -.02), (-1.13, 1.0, 0), (-.85, .985, -.012), (-.6, 1.0, 0), (-.35, .985, -.012), (-.1, 1.0, 0), (.18, .97, -.006), (.45, .94, .0)]
    H = [[(x * g, y + d, z) for x, y in HP] for z, g, d in st] + [[(x * .9, max(1.66, y) - .02, .80) for x, y in HP]]
    for a, b in zip(H, H[1:]):
        for i in range(12):
            m = (a[i][0] + a[i + 1][0], max(.0, a[i][1] + a[i + 1][1] - 3.3), 0)
            for sg, cc in ((1, k), (-1, tuple(v * .8 for v in k))):
                p.poly([a[i], a[i + 1], b[i + 1], b[i]], "K_Paint", cc, tuple(v * sg for v in m), smooth=True)
    for q in (1, 3, 5):                                    # hoops showing through
        for a, b in zip(H[q], H[q][1:]):
            p.tube((a[0] * 1.004, a[1] + .004, a[2]), (b[0] * 1.004, b[1] + .004, b[2]), .011, "K_Paint", tuple(v * 1.5 + .01 for v in k), 4, caps=False)
    for s in (0, -1):
        for a, b in zip(H, H[1:]):
            p.tube((a[s][0], a[s][1], a[s][2]), (b[s][0], b[s][1], b[s][2]), .012, G, STEEL, 5, caps=False)
    # tail: painted panel, small window, lights, plate
    p.poly(H[0], "K_Paint", k, (0, 0, -1))
    p.quad((-.64, .36, -1.13), (.64, .36, -1.13), (.64, 1.42, -1.13), (-.64, 1.42, -1.13), "K_Atlas", W_, (0, 0, -1), "rickback")
    for s in (-1, 1):
        p.tube((s * .645, .36, -1.12), (s * .645, 1.42, -1.12), .03, G, c, 8)
        lamp(p, s * .54, .5, -1.13, .055, -1, (.85, .05, .03))
        lamp(p, s * .54, .64, -1.13, .035, -1, (1, .42, .03))
    p.tube((-.65, 1.42, -1.13), (.65, 1.42, -1.13), .018, G, STEEL, 7)
    p.quad((-.34, 1.5, -1.178), (.34, 1.5, -1.178), (.34, 1.74, -1.178), (-.34, 1.74, -1.178), "K_Glass", lin(0x6F8894), (0, 0, -1))
    for a, b in (((-.35, 1.49), (.35, 1.49)), ((.35, 1.49), (.35, 1.75)), ((.35, 1.75), (-.35, 1.75)), ((-.35, 1.75), (-.35, 1.49))):
        p.tube((*a, -1.178), (*b, -1.178), .012, "K_Paint", tuple(v * .6 for v in k), 5)
    p.quad((-.17, .37, -1.15), (.17, .37, -1.15), (.17, .52, -1.15), (-.17, .52, -1.15), "K_Atlas", W_, (0, 0, -1), "plate")
    bent(p, [(-.6, .3, -1.12), (-.56, .29, -1.21), (.56, .29, -1.21), (.6, .3, -1.12)], .028, G, STEEL, 8)
    p.tube((.3, .24, -.6), (.36, .22, -1.24), .024, G, tuple(v * .6 for v in STEEL), 8)     # exhaust
    # painted crown over the windscreen
    p.quad((.56, 1.72, .84), (-.56, 1.72, .84), (-.5, 2.06, .78), (.5, 2.06, .78), "K_Atlas", W_, (0, 0, 1), "crown")
    p.quad((-.56, 1.72, .83), (.56, 1.72, .83), (.5, 2.06, .77), (-.5, 2.06, .77), "K_Paint", RED, (0, 0, -1))
    for a, b in (((-.57, 1.71, .835), (-.51, 2.07, .775)), ((.57, 1.71, .835), (.51, 2.07, .775)), ((-.51, 2.07, .775), (.51, 2.07, .775)), ((-.57, 1.71, .835), (.57, 1.71, .835))):
        p.tube(a, b, .014, G, STEEL, 6)
    wheel(p, (0, .22, 1.28), .22, .055, 18)
    for s in (-1, 1):
        wheel(p, (s * .67, .22, -.73), .22, .055, 18)
    return p.done()


def bike_into(p, col=0xA81C1C, lean=0.0, box=False):
    """Honda-70-shaped commuter bike; the shape every Karachi street is full of."""
    f0, a = p.xf, math.radians(lean)
    p.xf = lambda q: f0((q[0] * math.cos(a) + q[1] * math.sin(a), q[1] * math.cos(a) - q[0] * math.sin(a), q[2]))
    c, G, ENG = lin(col), "K_Gloss", lin(0x8B8E90)
    for z in (-.6, .6):
        wheel(p, (0, .29, z), .29, .03, 20, spokes=True)
    egg = lambda z, w, h, y: [(w * math.copysign(abs(math.cos(t)) ** .75, math.cos(t)), y + h * math.copysign(abs(math.sin(t)) ** .85, math.sin(t)), z) for t in [2 * math.pi * i / 12 for i in range(12)]]
    # tank, side cover, seat with its hump
    p.loft([egg(z, w, h, y) for z, w, h, y in ((-.15, .05, .05, .8), (-.12, .085, .075, .805), (0, .112, .1, .82), (.14, .12, .11, .83), (.26, .11, .105, .83), (.35, .075, .08, .83), (.385, .03, .04, .82))], G, c, True, True)
    p.loft([egg(z, w * 1.03, h * .3, y) for z, w, h, y in ((-.1, .085, .09, .82), (0, .112, .1, .82), (.14, .12, .11, .83), (.26, .11, .105, .83), (.34, .08, .08, .83))], G, STEEL, True, True)
    p.tube((0, .935, .16), (0, .955, .16), .03, G, STEEL, 9)
    p.loft([egg(z, w, h, y) for z, w, h, y in ((-.79, .05, .03, .85), (-.77, .1, .05, .85), (-.6, .125, .055, .845), (-.35, .13, .05, .83), (-.16, .1, .045, .825), (-.09, .05, .03, .82))], "K_Paint", BLACK, True, True)
    for s in (-1, 1):
        p.tube((s * .128, .822, -.76), (s * .118, .81, -.12), .006, G, STEEL, 5)
        S = [[(s * q[0], q[1], q[2]) for q in r_] for r_ in ([(.055, .5, -.14), (.055, .5, -.38), (.055, .74, -.44), (.055, .76, -.16)], [(.1, .52, -.16), (.1, .52, -.36), (.1, .72, -.41), (.1, .74, -.18)])]
        p.loft(S, G, c, True)
        p.poly(S[1], G, c, (s, 0, 0), smooth=True)
    # frame and engine: crank case, finned cylinder, chain cover
    bent(p, [(0, .9, .4), (0, .74, .1), (0, .7, -.4), (0, .74, -.75)], .022, "K_Paint", DARK, 7)
    bent(p, [(0, .86, .4), (0, .34, .24), (0, .28, -.1)], .02, "K_Paint", DARK, 7)
    rbox(p, -.09, .09, .27, .47, -.12, .2, .05, G, ENG)
    for s in (-1, 1):
        p.tube((s * .085, .38, -.02), (s * .125, .38, -.02), .085, G, ENG, 12, r2=.075)
    for q in range(5):
        p.tube((0, .42 + q * .022, .2 + q * .032), (0, .428 + q * .022, .212 + q * .032), .075 - .002 * q, G, tuple(v * .75 for v in ENG), 10)
    rbox(p, -.11, -.075, .26, .36, -.62, -.08, .015, G, c)
    bent(p, [(.05, .46, .3), (.1, .3, .28), (.125, .24, .1), (.13, .27, -.3)], .016, G, STEEL, 8)
    p.tube((.13, .27, -.28), (.145, .33, -.84), .03, G, STEEL, 10, r2=.038)
    bent(p, [(-.2, .3, .0), (.2, .3, .0)], .012, "K_Paint", BLACK, 6)
    for s in (-1, 1):
        p.tube((s * .06, .29, .6), (s * .06, .62, .5), .02, G, STEEL, 8)
        p.tube((s * .06, .6, .505), (s * .06, .95, .395), .027, G, DARK, 8)
        p.tube((s * .075, .29, -.6), (s * .08, .5, -.55), .014, G, STEEL, 7)
        p.tube((s * .08, .42, -.57), (s * .085, .74, -.49), .028, G, STEEL, 8)
        p.tube((s * .07, .29, -.6), (s * .05, .36, -.1), .014, "K_Paint", DARK, 6)
        bent(p, [(0, .98, .38), (s * .1, 1.03, .37), (s * .24, 1.05, .33), (s * .3, 1.03, .28)], .011, G, STEEL, 6)
        p.tube((s * .29, 1.033, .29), (s * .36, 1.01, .23), .017, "K_Paint", BLACK, 7)
        bent(p, [(s * .22, 1.05, .33), (s * .25, 1.15, .345), (s * .28, 1.2, .34)], .005, G, STEEL, 4)
        mirror(p, s * .285, 1.225, .335, .045)
        lamp(p, s * .13, .7, -.7, .028, -1, (1, .4, .02))
        lamp(p, s * .13, .83, .46, .028, 1, (1, .4, .02))
    lamp(p, 0, .88, .42, .088, 1, (1, .95, .8))
    p.tube((0, .98, .4), (0, 1.02, .37), .04, G, DARK, 10)
    for z in (.6, -.6):                                    # mudguards, rounded across
        T = [math.radians(d) for d in (-90, -45, 0, 45, 90)]
        rr = [[(.05 * math.sin(t), .29 + (.315 + .02 * math.cos(t)) * math.sin(b), z + (.315 + .02 * math.cos(t)) * math.cos(b)) for t in T] for b in [math.radians(d) for d in (range(28, 171, 20) if z > 0 else range(20, 201, 20))]]
        for A, B in zip(rr, rr[1:]):
            for i in range(4):
                m = ((A[i][0] + A[i + 1][0]) * 2, (A[i][1] + B[i][1]) / 2 - .29, (A[i][2] + B[i][2]) / 2 - z)
                for sg, cc in ((1, STEEL if z > 0 else c), (-1, DARK)):
                    p.poly([A[i], A[i + 1], B[i + 1], B[i]], G, cc, tuple(sg * v for v in m), smooth=True)
    rbox(p, -.05, .05, .58, .66, -.965, -.925, .02, "K_Glow", (.8, .04, .03))
    p.box(-.04, .04, .42, .7, -.94, -.9, "K_Paint", DARK)
    p.tube((0, .69, -.92), (0, .76, -.72), .022, "K_Paint", DARK, 7)
    p.box(-.09, .09, .44, .55, -.95, -.94, "K_Paint", YEL, cells={"b": "plate"})
    if box:
        rbox(p, -.27, .27, .87, 1.36, -.98, -.44, .035, G, lin(0xB01C24))
        for f, q in (("b", ((-.22, .93, -.984), (.22, .93, -.984), (.22, 1.3, -.984), (-.22, 1.3, -.984))), ("l", ((-.274, .93, -.5), (-.274, .93, -.92), (-.274, 1.3, -.92), (-.274, 1.3, -.5))), ("r", ((.274, .93, -.92), (.274, .93, -.5), (.274, 1.3, -.5), (.274, 1.3, -.92)))):
            p.quad(*q, "K_Atlas", W_, {"b": (0, 0, -1), "l": (-1, 0, 0), "r": (1, 0, 0)}[f], "sign0")
        p.tube((-.26, 1.27, -.44), (.26, 1.27, -.44), .008, col=DARK, seg=4)
    p.xf = f0


def minibus():
    """W-11 style minibus covered in truck art."""
    p = Piece("Minibus")
    G, X, L0, L1 = "K_Gloss", 1.08, -3.0, 3.0
    GOLD, CRE = lin(0xC79A3A), lin(0xE4DAC0)
    for s, f in ((-1, "l"), (1, "r")):
        q = lambda y0, y1, z0, z1, cell, crop=(0, 0, 1, 1): p.quad((s * X, y0, z1 if s < 0 else z0), (s * X, y0, z0 if s < 0 else z1), (s * X, y1, z0 if s < 0 else z1), (s * X, y1, z1 if s < 0 else z0), "K_Atlas", W_, (s, 0, 0), cell, crop)
        q(.5, 1.42, L0, L1, "bus")
        q(2.2, 2.42, L0, L1, "bus", (0, 0, 1, .22))
        for y, r in ((1.42, .022), (2.2, .022), (.52, .03), (.98, .012)):      # beadings along the side
            p.tube((s * X, y, L0), (s * X, y, L1), r, G, STEEL if y != .98 else GOLD, 6)
        for k in range(6):
            z = L0 + .12 + k * .97
            p.quad((s * (X - .045), 1.42, z), (s * (X - .045), 1.42, z + .85), (s * (X - .045), 2.2, z + .85), (s * (X - .045), 2.2, z), "K_Glass", lin(0x41525B), (s, 0, 0))
            rbox(p, min(s * (X + .012), s * (X - .06)), max(s * (X + .012), s * (X - .06)), 1.4, 2.22, z - .11, z + .0, .02, G, GOLD if k % 2 else tuple(v * .85 for v in RED))
            for y in (1.62, 1.8):
                p.tube((s * (X + .012), y, z), (s * (X + .012), y, z + .86), .009, G, STEEL, 5, caps=False)
            p.quad((s * (X - .04), 1.95, z), (s * (X - .04), 1.95, z + .85), (s * (X - .04), 2.2, z + .85), (s * (X - .04), 2.2, z), "K_Paint", lin((0x7A1F2B, 0x1F4E5F)[k % 2]), (s, 0, 0))     # short curtain
        rbox(p, min(s * X, s * (X - .06)), max(s * X, s * (X - .06)), 1.42, 2.2, L1 - .1, L1, .02, G, RED)
        for z in (-1.9, 1.9):
            wheel(p, (s * .95, .42, z), .42, .13, 22)
            F = []
            for d in range(-4, 185, 21):
                a = math.radians(d)
                F.append([(s * x_, .42 + e * math.sin(a), z + e * math.cos(a)) for x_, e in ((X - .02, .47), (X - .02, .54), (X + .05, .55), (X + .1, .52), (X + .1, .48), (X + .04, .47))])
            p.loft(F, G, tuple(v * .8 for v in RED), True)
            p.poly([(s * (X + .004), .42 + .48 * math.sin(math.radians(d)), z + .48 * math.cos(math.radians(d))) for d in range(8, 173, 14)], "K_Paint", BLACK, (s, 0, 0))
        for k in range(13):                                # chrome chains with bells
            z = L0 + .25 + k * .46
            if min(abs(z + 1.9), abs(z - 1.9)) > .6:
                p.tube((s * (X + .01), .5, z), (s * (X + .01), .36, z), .006, G, STEEL, 4, caps=False)
                p.tube((s * (X + .01), .37, z), (s * (X + .01), .3, z), .008, G, GOLD, 7, r2=.026)
        for z in (L0, L1):                                 # round corners
            p.tube((s * (X - .012), .46, z), (s * (X - .012), 2.44, z), .045, G, tuple(v * .85 for v in RED), 9)
    p.box(-X, X, .42, .5, L0, L1, "K_Paint", DARK)
    p.box(-.8, .8, .28, .42, L0 + .3, L1 - .3, "K_Paint", BLACK)
    prof = ((-X - .05, 2.42), (-X - .03, 2.47), (-X * .8, 2.53), (-X * .4, 2.57), (0, 2.58), (X * .4, 2.57), (X * .8, 2.53), (X + .03, 2.47), (X + .05, 2.42))
    for a, b in zip(prof, prof[1:]):                       # arched tin roof
        p.poly([(a[0], a[1], L0 - .06), (b[0], b[1], L0 - .06), (b[0], b[1], L1 + .1), (a[0], a[1], L1 + .1)], G, CRE, ((a[0] + b[0]) * .3, 1, 0), smooth=True)
    for z, n in ((L0 - .06, -1), (L1 + .1, 1)):
        p.poly([(x, y, z) for x, y in prof], G, CRE, (0, 0, n))
    p.box(-X - .05, X + .05, 2.41, 2.425, L0 - .06, L1 + .1, G, CRE, "u")
    # rear, with ladder
    p.quad((-X, .5, L0), (X, .5, L0), (X, 1.42, L0), (-X, 1.42, L0), "K_Atlas", W_, (0, 0, -1), "busfront")
    p.quad((-X, 1.42, L0), (X, 1.42, L0), (X, 2.2, L0), (-X, 2.2, L0), "K_Glass", lin(0x41525B), (0, 0, -1))
    p.quad((-X, 2.2, L0), (X, 2.2, L0), (X, 2.42, L0), (-X, 2.42, L0), "K_Atlas", W_, (0, 0, -1), "crown", (0, 0, 1, .4))
    for y in (1.42, 2.2):
        p.tube((-X, y, L0), (X, y, L0), .025, G, STEEL, 7)
    p.tube((0, 1.42, L0), (0, 2.2, L0), .025, G, RED, 7)
    for x in (.62, .92):
        bent(p, [(x, .7, L0 - .07), (x, 2.55, L0 - .07), (x, 2.7, L0 + .15)], .014, G, STEEL, 6)
    for k in range(7):
        p.tube((.62, .8 + k * .27, L0 - .07), (.92, .8 + k * .27, L0 - .07), .011, G, STEEL, 6)
    # front with a raked screen
    p.quad((X, .5, L1), (-X, .5, L1), (-X, 1.35, L1 + .05), (X, 1.35, L1 + .05), "K_Atlas", W_, (0, 0, 1), "busfront")
    p.quad((X, 1.35, L1 + .05), (-X, 1.35, L1 + .05), (-X, 2.2, L1 - .02), (X, 2.2, L1 - .02), "K_Glass", lin(0x5E747E), (0, .1, 1))
    p.tube((0, 1.35, L1 + .055), (0, 2.2, L1 - .015), .028, G, RED, 8)
    p.tube((-X, 1.35, L1 + .05), (X, 1.35, L1 + .05), .03, G, STEEL, 8)
    for s in (-1, 1):
        p.tube((s * .12, 1.38, L1 + .07), (s * .62, 1.86, L1 + .03), .008, col=BLACK, seg=4)
        bent(p, [(s * X, 1.9, L1 - .05), (s * (X + .1), 1.92, L1 + .12)], .012, G, STEEL, 6)
        rbox(p, s * (X + .1) - .06, s * (X + .1) + .06, 1.72, 2.02, L1 + .1, L1 + .15, .02, G, DARK)
    for k in range(5):                                     # grille
        p.tube((-.42, .66 + k * .055, L1 + .025), (.42, .66 + k * .055, L1 + .025), .012, G, STEEL, 6)
    p.quad((1.0, 2.5, L1 + .1), (-1.0, 2.5, L1 + .1), (-.9, 2.95, L1), (.9, 2.95, L1), "K_Atlas", W_, (0, 0, 1), "crown")
    p.quad((-1.0, 2.5, L1 + .09), (1.0, 2.5, L1 + .09), (.9, 2.95, L1 - .01), (-.9, 2.95, L1 - .01), "K_Paint", RED, (0, 0, -1))
    bent(p, [(-1.01, 2.5, L1 + .095), (-.91, 2.96, L1 - .005), (.91, 2.96, L1 - .005), (1.01, 2.5, L1 + .095)], .02, G, GOLD, 7)
    for z in (L0, L1 + .06):
        s = -1 if z < 0 else 1
        bent(p, [(-X - .02, .47, z - s * .06), (-X + .06, .46, z + s * .1), (X - .06, .46, z + s * .1), (X + .02, .47, z - s * .06)], .075, G, STEEL, 10)
        for x in (-.86, .86):
            lamp(p, x, .78, z - (.05 if s > 0 else 0), .1, s, (1, .95, .8) if s > 0 else (.85, .06, .04))
            lamp(p, x * .74, .72, z - (.05 if s > 0 else 0), .05, s, (1, .42, .03))
        p.quad((-.22 * -s, .39, z + s * .18), (.22 * -s, .39, z + s * .18), (.22 * -s, .54, z + s * .18), (-.22 * -s, .54, z + s * .18), "K_Atlas", W_, (0, 0, s), "plate")
    for x in (-.95, .95):                                  # roof rack with luggage
        p.tube((x, 2.74, L0 + .3), (x, 2.74, L1 - .9), .02, G, STEEL, 7)
        p.tube((x, 2.63, L0 + .3), (x, 2.63, L1 - .9), .012, G, STEEL, 5)
    for k in range(5):
        z = L0 + .3 + k * 1.2
        p.tube((-.95, 2.74, z), (.95, 2.74, z), .016, G, STEEL, 6)
        for x in (-.95, .95):
            p.tube((x, 2.46, z), (x, 2.74, z), .016, G, STEEL, 6)
    rbox(p, -.72, .08, 2.76, 3.04, -2.2, -1.2, .05, "K_Paint", lin(0x35567A))
    rbox(p, .15, .8, 2.76, 3.12, -1.6, -.6, .02, "K_Paint", lin(0xA57C45))
    for z in (-1.95, -1.45):
        p.box(-.73, .09, 2.75, 3.05, z, z + .05, "K_Paint", lin(0x2A1A12))
    for x, z, r in ((-.4, .1, .3), (.25, .3, .26), (-.1, .72, .24)):         # bundles in cloth
        p.ball((x, 2.9, z), r, col=lin((0xCDB78A, 0x7A3B3B, 0x5B7A5E)[int(z * 3) % 3]), seg=10, rows=6, sy=.62)
        p.ball((x, 2.9 + r * .62, z), r * .22, col=lin(0xCDB78A), seg=7, rows=4)
    return p.done()


def simple(name, fn, ao=True):
    p = Piece(name, ao)
    fn(p)
    return p.done()


def barrier(p):
    """Jump: red and white work barrier with a board and lamps."""
    for x in (-.95, .95):
        p.tube((x, 0, -.3), (x * .97, .98, 0), .026, col=YEL, seg=8)
        p.tube((x, 0, .3), (x * .97, .98, 0), .026, col=YEL, seg=8)
    for y in (.2,):
        for k in range(10):
            p.box(-1.05 + k * .21, -.84 + k * .21, y, y + .16, -.03, .03, "K_Paint", RED if k % 2 else WHITE)
    p.box(-1.05, 1.05, .46, .94, -.035, .035, "K_Paint", YEL, cells={"b": "work", "f": "work"})
    for x in (-.9, .9):
        p.tube((x, .93, 0), (x, .97, 0), .045, "K_Paint", BLACK, 10)
        p.ball((x, 1.03, 0), .06, "K_Glow", (1, .35, .03), 10, 6)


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
            c = lin(0x2C6DAE)
            prof = ((0, .2), (.015, .225), (.1, .24), (.13, .232), (.16, .24), (.27, .24), (.3, .225), (.36, .225), (.39, .24), (.5, .24), (.53, .232), (.56, .24), (.62, .215), (.67, .15), (.7, .085), (.73, .07))
            p.loft([ring(x, y, 0, r, 16) for y, r in prof], "K_Gloss", c, True)
            p.poly(ring(x, 0, 0, .2, 16), "K_Gloss", c, (0, -1, 0))
            p.tube((x, .73, 0), (x, .81, 0), .078, "K_Gloss", lin(0xE4E4DE), 14, r2=.07)
        else:
            c = tuple(v * .85 for v in lin(0xE3A81C))
            rbox(p, x - .19, x + .19, 0, .6, -.15, .15, .05, "K_Gloss", c, 3)
            rbox(p, x - .14, x + .14, .1, .46, -.158, .158, .03, "K_Gloss", tuple(v * .9 for v in c))
            bent(p, [(x - .06, .59, 0), (x - .04, .71, 0), (x + .11, .71, 0), (x + .15, .59, 0)], .025, "K_Gloss", c, 8)
            p.tube((x - .13, .59, 0), (x - .13, .66, 0), .042, "K_Gloss", RED, 10)


def crates(p):
    """Jump: slatted fruit crates from a shop display."""
    rng = random.Random(3)
    for k, x in enumerate((-.78, 0, .78)):
        w = lin((0xA87B47, 0x8F6A3E, 0x9C7444)[k])
        for y in (.03, .16, .29):                           # three slats around, corner posts inside
            for z in (-.28, .28):
                p.box(x - .35, x + .35, y, y + .1, z - .01, z + .01, "K_Paint", tuple(v * rng.uniform(.75, 1.15) for v in w))
            for s in (-1, 1):
                p.box(x + s * .35, x + s * .332, y, y + .1, -.28, .28, "K_Paint", tuple(v * rng.uniform(.75, 1.15) for v in w))
        for s in (-1, 1):
            for z in (-.25, .25):
                p.box(x + s * .33, x + s * .28, 0, .41, z - .02, z + .02, "K_Paint", w)
        p.box(x - .33, x + .33, .02, .32, -.265, .265, "K_Paint", lin(0x3A2A1C))
        h, r = FRUIT[k]
        for i in range(4):
            for j in range(3):
                p.ball((x - .235 + i * .157, .38 + rng.uniform(-.015, .03), -.165 + j * .165), r, "K_Fruit", tuple(v * rng.uniform(.78, 1.12) for v in lin(h)), 9, 6, .94)
        for i in range(3):
            p.ball((x - .15 + i * .15, .49, rng.uniform(-.06, .06)), r, "K_Fruit", tuple(v * rng.uniform(.78, 1.12) for v in lin(h)), 9, 6, .94)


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
