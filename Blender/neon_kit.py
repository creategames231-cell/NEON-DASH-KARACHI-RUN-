"""NEON DASH modular city kit and stand-in runner.
Run: blender --background --factory-startup --python Blender/neon_kit.py -- <out_dir>

All geometry is written in UNITY coordinates (x right, y up, z forward, metres).
UVs are planar in metres, so materials choose their own tiling."""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
LANE, CHUNK, FACADE = 2.5, 40.0, 8.5


def to_blender(p):
    # Blender's FBX axes (-Z fwd, Y up) plus Unity's handedness flip.
    return Vector((-p[0], -p[2], p[1]))


class Piece:
    def __init__(self, name):
        self.name, self.bm, self.mats, self.lettering = name, bmesh.new(), [], set()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def mat(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def face(self, pts, m, smooth=False, uv=None):
        """pts: Unity-space corners. Winding is fixed later by recalc."""
        f = self.bm.faces.new([self.bm.verts.new(to_blender(p)) for p in pts])
        self._finish(f, pts, m, smooth, uv)

    def _finish(self, f, pts, m, smooth, uv=None):
        f.material_index, f.smooth = self.mat(m), smooth
        a, b, c = (Vector(pts[i]) for i in range(3))
        n = (b - a).cross(c - a)
        ax = max(range(3), key=lambda i: abs(n[i]))
        for i, l in enumerate(f.loops):
            p = pts[i]
            l[self.uv].uv = uv[i] if uv else ((p[2], p[1]), (p[0], p[2]), (p[0], p[1]))[ax]

    def box(self, x0, x1, y0, y1, z0, z1, m, skip=""):
        x0, x1 = min(x0, x1), max(x0, x1)
        c = [(x, y, z) for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]
        vs = [self.bm.verts.new(to_blender(p)) for p in c]
        quads = {"l": (0, 1, 3, 2), "r": (4, 6, 7, 5), "d": (0, 4, 5, 1),
                 "u": (2, 3, 7, 6), "b": (0, 2, 6, 4), "f": (1, 5, 7, 3)}
        made = []
        for k, q in quads.items():
            f = self.bm.faces.new([vs[i] for i in q])
            self._finish(f, [c[i] for i in q], m, False)
            made.append(f)
        # Hidden faces are dropped after normals are fixed on the closed box.
        if skip:
            self.drop = getattr(self, "drop", [])
            self.drop += [f for f, k in zip(made, quads) if k in skip]

    def loft(self, rings, m, seg=16, power=2.0, mats=None):
        """rings: (y, cx, cz, rx, rz) bottom to top; smooth closed body."""
        grid = []
        for y, cx, cz, rx, rz in rings:
            row = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                ca, sa = math.cos(a), math.sin(a)
                e = 2.0 / power
                row.append((cx + rx * math.copysign(abs(ca) ** e, ca), y,
                            cz + rz * math.copysign(abs(sa) ** e, sa)))
            grid.append((row, [self.bm.verts.new(to_blender(p)) for p in row]))
        for r in range(len(grid) - 1):
            (pa, va), (pb, vb) = grid[r], grid[r + 1]
            mm = mats[r] if mats else m
            for i in range(seg):
                j = (i + 1) % seg
                f = self.bm.faces.new((va[i], va[j], vb[j], vb[i]))
                self._finish(f, [pa[i], pa[j], pb[j], pb[i]], mm, True)
        for (p, v), mm in ((grid[0], mats[0] if mats else m), (grid[-1], mats[-1] if mats else m)):
            self._finish(self.bm.faces.new(v), p, mm, True)

    def text(self, body, x, y, z, size, m, depth=0.12, align="CENTER", line=0.85):
        """Sign lettering that reads correctly for a player looking along +z."""
        cu = bpy.data.curves.new("t", "FONT")
        cu.body, cu.size, cu.extrude, cu.offset = body, size, depth / 2, size * 0.018
        cu.align_x, cu.align_y, cu.resolution_u, cu.space_line = align, "CENTER", 2, line
        ob = bpy.data.objects.new("t", cu)
        bpy.context.scene.collection.objects.link(ob)
        bpy.context.view_layer.update()
        me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        pts = [(x + v.co.x, y + v.co.y, z - v.co.z) for v in me.vertices]
        vs = [self.bm.verts.new(to_blender(p)) for p in pts]
        for poly in me.polygons:
            idx = list(poly.vertices)
            try:
                f = self.bm.faces.new([vs[i] for i in idx])
                self._finish(f, [pts[i] for i in idx], m, False)
                self.lettering.add(f)
            except ValueError:
                pass
        bpy.data.objects.remove(ob)

    def done(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5) if self.name.startswith("R_") else None
        # Letter caps are separate flat islands that recalc would guess wrong; their winding is already right.
        bmesh.ops.recalc_face_normals(self.bm, faces=[f for f in self.bm.faces if f not in self.lettering])
        if getattr(self, "drop", None):
            bmesh.ops.delete(self.bm, geom=self.drop, context="FACES")
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        me.calc_loop_triangles()
        print(f"KIT {self.name}: {len(me.loop_triangles)} tris, {len(self.mats)} mats")
        return ob


def export(objs, fname):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fname), use_selection=True,
                             object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
                             mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False)


# ---------------------------------------------------------------- track
def track():
    p = Piece("Track")
    p.box(-4.3, 4.3, -0.5, -0.12, 0, CHUNK, "Ballast", "lrdbf")
    for lane in (-1, 0, 1):
        cx = lane * LANE
        z = 0.4
        while z < CHUNK:                                    # sleepers
            p.box(cx - 1.0, cx + 1.0, -0.14, -0.03, z - 0.14, z + 0.14, "Concrete", "d")
            z += 0.8
        for s in (-0.7, 0.7):                               # rails: foot + head
            p.box(cx + s - 0.09, cx + s + 0.09, -0.03, 0.0, 0, CHUNK, "DarkMetal", "dbf")
            p.box(cx + s - 0.04, cx + s + 0.04, 0.0, 0.12, 0, CHUNK, "Rail", "dbf")
    for x in (-LANE / 2, LANE / 2):                         # guide lights between lanes
        p.box(x - 0.09, x + 0.09, -0.12, -0.04, 0, CHUNK, "DarkMetal", "dbf")
        z = 1.0
        while z < CHUNK:
            p.box(x - 0.04, x + 0.04, -0.04, -0.015, z, z + 2.0, "NeonCyan", "d")
            z += 4.0
    for s in (-1, 1):                                       # platform edge and pavement
        p.box(s * 4.2, s * 4.6, -0.5, 1.02, 0, CHUNK, "Concrete", "dbf")
        p.box(s * 4.1, s * 4.7, 1.02, 1.14, 0, CHUNK, "DarkMetal", "dbf")
        p.box(s * 4.08, s * 4.11, 1.05, 1.11, 0, CHUNK, "NeonMagenta" if s < 0 else "NeonCyan", "dbf")
        for i in range(10):                                 # wall ribs
            z = 2 + i * 4
            p.box(s * 4.08, s * 4.2, -0.12, 1.02, z - 0.15, z + 0.15, "DarkMetal", "d")
        p.box(s * 4.6, s * (FACADE + 0.5), 0.6, 1.0, 0, CHUNK, "Paving", "dbf")
        p.box(s * 4.75, s * 5.1, 1.0, 1.012, 0, CHUNK, "Hazard", "dbf")
        for i in range(2):                                  # street lamps
            z = 10 + i * 20
            p.box(s * 5.6, s * 5.74, 1.0, 6.6, z - 0.07, z + 0.07, "DarkMetal", "d")
            p.box(s * 4.0, s * 5.74, 6.5, 6.62, z - 0.05, z + 0.05, "DarkMetal")
            p.box(s * 4.0, s * 5.3, 6.45, 6.5, z - 0.09, z + 0.09, "LampWhite")
            p.box(s * 5.4, s * 5.94, 1.0, 1.35, z - 0.27, z + 0.27, "Concrete", "d")
        for z in (5.0, 25.0):                               # planters / vending units
            p.box(s * 7.2, s * 8.2, 1.0, 1.55, z, z + 3.0, "Concrete", "d")
            p.box(s * 7.3, s * 8.1, 1.55, 2.15, z + 0.1, z + 2.9, "Foliage", "d")
        z = 16.0
        p.box(s * 7.5, s * 8.4, 1.0, 3.0, z, z + 1.1, "DarkMetal", "d")
        p.box(s * 7.44, s * 7.5, 1.7, 2.8, z + 0.12, z + 0.98, "NeonViolet")
    return p.done()


# ---------------------------------------------------------------- buildings
BUILDINGS = {
    # name: depth(z), height, width(x), facade mat, trim neon, vertical sign, shop sign
    "A": (20, 34, 14, "FacadeBlue", "NeonCyan", "N\nO\nV\nA", "METRO MART"),
    "B": (20, 22, 13, "FacadeViolet", "NeonMagenta", "R\nA\nM\nE\nN", "NIGHT NOODLES"),
    "C": (20, 52, 15, "FacadeBlue", "NeonViolet", "S\nK\nY\nL\nI\nN\nE", "HOTEL ORBIT"),
    "D": (20, 28, 14, "FacadeWarm", "NeonYellow", "A\nR\nC\nA\nD\nE", "PIXEL PALACE"),
    "E": (20, 42, 14, "FacadeViolet", "NeonCyan", "S\nY\nN\nT\nH", "ECHO RECORDS"),
    "F": (20, 18, 12, "FacadeWarm", "NeonMagenta", "2\n4\nH", "VOLT CAFE"),
}


def building(key, side):
    d, h, w, fac, neon, vsign, shop = BUILDINGS[key]
    rnd = random.Random(key)
    p = Piece(f"Building_{key}_{'L' if side < 0 else 'R'}")
    X = lambda a: side * (FACADE + a)
    base = 5.0
    z0, z1 = 0.4, d - 0.4
    # shopfront: recessed glowing glass between piers
    p.box(X(0.5), X(w), 0.6, base, z0, z1, "ShopGlass", "d")
    for i in range(6):
        z = z0 + (z1 - z0) * i / 5
        p.box(X(0), X(0.7), 0.6, base, max(z0, z - 0.35), min(z1, z + 0.35), "DarkMetal", "d")
    p.box(X(-0.9), X(w), base, base + 0.35, z0, z1, "DarkMetal")            # canopy
    p.box(X(-0.95), X(-0.9), base + 0.08, base + 0.24, z0, z1, neon)
    # tower with setback
    split = h * 0.68 if h > 25 else h
    p.box(X(0), X(w), base + 0.35, split, z0, z1, fac, "d")
    for i in range(5):                                                       # fins
        z = z0 + (z1 - z0) * i / 4
        p.box(X(-0.22), X(0), base + 0.35, split, max(z0, z - 0.18), min(z1, z + 0.18), "DarkMetal")
    for y in (base + 0.35 + 7 * k for k in range(1, 9)):                     # floor ledges
        if y < split - 2:
            p.box(X(-0.3), X(0.1), y - 0.12, y + 0.12, z0, z1, "Concrete")
    p.box(X(-0.35), X(w), split, split + 0.5, z0 - 0.2, z1 + 0.2, "DarkMetal")
    p.box(X(-0.4), X(-0.35), split + 0.12, split + 0.36, z0 - 0.2, z1 + 0.2, neon)
    p.box(X(-0.35), X(w), split + 0.12, split + 0.36, z0 - 0.25, z0 - 0.2, neon)
    top = split + 0.5
    if h > 25:
        p.box(X(2.5), X(w), top, h, z0 + 2.5, z1 - 2.5, fac, "d")
        p.box(X(2.2), X(w), h, h + 0.4, z0 + 2.2, z1 - 2.2, "DarkMetal")
        p.box(X(2.15), X(2.2), h + 0.1, h + 0.3, z0 + 2.2, z1 - 2.2, neon)
        p.box(X(2.2), X(w), h + 0.1, h + 0.3, z0 + 2.15, z0 + 2.2, neon)
        top = h + 0.4
    for _ in range(4):                                                       # roof plant
        a, z = rnd.uniform(3.2, w - 3), rnd.uniform(4, d - 6)
        s = rnd.uniform(1.2, 2.4)
        p.box(X(a), X(a + s), top, top + rnd.uniform(0.8, 1.8), z, z + s, "Concrete", "d")
    p.box(X(5), X(5.15), top, top + 7, d / 2, d / 2 + 0.15, "DarkMetal", "d")
    p.box(X(4.95), X(5.2), top + 7, top + 7.3, d / 2 - 0.05, d / 2 + 0.2, "NeonMagenta")
    # projecting vertical sign, readable by the oncoming player
    n = vsign.count("\n") + 1
    sh, zc = n * 1.35 + 0.5, 3.2
    y0 = base + 1.6
    cx = X(-1.25)
    p.box(cx - 0.85, cx + 0.85, y0, y0 + sh, zc, zc + 0.35, "SignBack")
    for a, b in ((-0.9, -0.82), (0.82, 0.9)):
        p.box(cx + a, cx + b, y0, y0 + sh, zc - 0.05, zc + 0.02, neon)
    p.box(X(-0.5), X(0), y0 + 0.6, y0 + 0.75, zc + 0.1, zc + 0.25, "DarkMetal")
    p.box(X(-0.5), X(0), y0 + sh - 0.75, y0 + sh - 0.6, zc + 0.1, zc + 0.25, "DarkMetal")
    other = "NeonYellow" if neon != "NeonYellow" else "NeonCyan"
    p.text(vsign, cx, y0 + sh / 2, zc - 0.05, 1.45, other, line=0.93)
    # shop name on a blade over the canopy
    p.box(X(-3.3), X(0), base + 0.45, base + 1.4, d - 5, d - 4.8, "SignBack")
    p.text(shop, X(-1.65), base + 0.92, d - 5.05, 0.42, "LampWhite", depth=0.06)
    return p.done()


# ---------------------------------------------------------------- overhead pieces
def gantry():
    p = Piece("Gantry")
    for s in (-1, 1):
        p.box(s * 4.75, s * 5.15, 1.0, 7.6, -0.2, 0.2, "DarkMetal", "d")
        p.box(s * 4.6, s * 5.3, 1.0, 1.4, -0.35, 0.35, "Concrete", "d")
    for y in (6.6, 7.6):
        p.box(-5.15, 5.15, y, y + 0.16, -0.16, 0.16, "DarkMetal")
    for i in range(8):
        x = -4.5 + i * 9 / 7
        p.box(x - 0.05, x + 0.05, 6.76, 7.6, -0.05, 0.05, "DarkMetal")
    for lane, t, m in ((-1, "LINE 1", "NeonCyan"), (0, "LINE 2", "NeonYellow"), (1, "LINE 3", "NeonMagenta")):
        x = lane * LANE
        p.box(x - 1.0, x + 1.0, 5.55, 6.5, -0.12, 0.12, "SignBack")
        p.box(x - 1.0, x + 1.0, 5.47, 5.55, -0.14, 0.14, m)
        p.text(t, x, 6.03, -0.15, 0.52, m, depth=0.05)
    return p.done()


def bridge():
    p = Piece("Bridge")
    p.box(-FACADE - 0.5, FACADE + 0.5, 8.2, 8.8, -2.5, 2.5, "Concrete")
    for z in (-2.5, 2.4):
        p.box(-FACADE - 0.5, FACADE + 0.5, 8.8, 9.0, z, z + 0.1, "DarkMetal")
        p.box(-FACADE - 0.5, FACADE + 0.5, 9.0, 10.9, z + 0.03, z + 0.07, "ShopGlass")
        p.box(-FACADE - 0.5, FACADE + 0.5, 10.9, 11.1, z, z + 0.1, "DarkMetal")
    p.box(-FACADE - 0.5, FACADE + 0.5, 11.1, 11.5, -2.8, 2.8, "DarkMetal")
    p.box(-FACADE - 0.5, FACADE + 0.5, 8.3, 8.42, -2.56, -2.5, "NeonMagenta")
    p.box(-FACADE - 0.5, FACADE + 0.5, 11.2, 11.32, -2.86, -2.8, "NeonCyan")
    for i in range(3):
        x = (i - 1) * 4.5
        p.box(x - 0.8, x + 0.8, 8.12, 8.2, -1.2, 1.2, "LampWhite")
    for s in (-1, 1):
        p.box(s * 6.0, s * 6.9, 1.0, 8.2, -1.0, 1.0, "Concrete", "du")
        p.box(s * 5.96, s * 6.0, 1.4, 7.8, -0.08, 0.08, "NeonCyan")
    return p.done()


def billboard():
    p = Piece("Billboard")
    for s in (-1, 1):
        p.box(s * 5.4, s * 5.9, 1.0, 10.0, -0.25, 0.25, "DarkMetal", "d")
    p.box(-6.2, 6.2, 9.2, 13.4, -0.35, 0.35, "SignBack")
    for a, b, c, d, m in ((-6.3, 6.3, 13.4, 13.52, "NeonCyan"), (-6.3, 6.3, 9.08, 9.2, "NeonMagenta"),
                          (-6.32, -6.2, 9.08, 13.52, "NeonMagenta"), (6.2, 6.32, 9.08, 13.52, "NeonCyan")):
        p.box(a, b, c, d, -0.42, 0.3, m)
    p.text("NEON", 0, 12.25, -0.42, 2.2, "NeonCyan", depth=0.2)
    p.text("DASH", 0, 10.4, -0.42, 2.2, "NeonMagenta", depth=0.2)
    return p.done()


# ---------------------------------------------------------------- runner (parts, pivot = joint)
def runner():
    parts = []

    def part(name, fn):
        p = Piece("R_" + name)
        fn(p)
        parts.append(p.done())

    J, T, S, N, V, K = "RunnerJacket", "RunnerPants", "RunnerShoe", "RunnerGlow", "RunnerVisor", "RunnerShell"

    def pelvis(p):
        p.loft([(-0.13, 0, 0, .09, .09), (-0.09, 0, 0, .15, .115), (0, 0, 0, .168, .125),
                (.08, 0, 0, .155, .115), (.14, 0, 0, .14, .105)], T, 20, 2.3)
        p.loft([(.085, 0, 0, .162, .122), (.125, 0, 0, .155, .118)], K, 20, 2.3)

    def torso(p):
        p.loft([(-0.02, 0, 0, .165, .125), (.03, 0, 0, .172, .13), (.10, 0, .004, .165, .125), (.20, 0, .008, .180, .135),
                (.30, 0, .010, .205, .142), (.38, 0, .004, .212, .135), (.44, 0, -.004, .180, .115), (.49, 0, -.01, .105, .092)], J, 24, 2.4)
        p.loft([(.44, 0, -.012, .118, .112), (.50, 0, -.015, .112, .108), (.545, 0, -.02, .108, .106)], K, 20)   # collar
        p.loft([(.215, 0, .008, .188, .143), (.235, 0, .009, .192, .145)], N, 24, 2.4)                          # chest light band
        # slim backpack
        p.loft([(.06, 0, -.165, .10, .04), (.08, 0, -.17, .125, .06), (.24, 0, -.18, .135, .075), (.40, 0, -.17, .125, .06), (.43, 0, -.16, .09, .035)], K, 20, 3.5)
        for x in (-.07, .07):
            p.box(x - .012, x + .012, .10, .38, -.262, -.245, N)

    def head(p):
        p.loft([(-.03, 0, -.005, .055, .058), (.06, 0, 0, .053, .056)], T, 14)
        rings = []
        for i in range(13):                                    # helmet shell
            a = math.pi * (0.10 + 0.90 * i / 12)
            r = max(.004, math.sin(a))
            rings.append((.16 - math.cos(a) * .148, 0, .004, .118 * r, .138 * r))
        p.loft(rings, K, 24)
        vis = []
        for i in range(7):                                     # wraparound visor
            t = i / 6
            a = math.pi * (0.34 + 0.27 * t)
            vis.append((.16 - math.cos(a) * .148, 0, .022, .112 * math.sin(a), .134 * math.sin(a)))
        p.loft(vis, V, 24)
        p.box(-.010, .010, .285, .315, -.09, .07, N)           # crest light
        for s in (-1, 1):
            p.box(s * .112, s * .132, .13, .19, -.045, .02, N)

    def upper(p):
        p.loft([(-.30, 0, 0, .040, .042), (-.26, 0, 0, .047, .050), (-.12, 0, 0, .056, .060), (-.02, 0, 0, .066, .068), (.035, 0, 0, .058, .060), (.062, 0, 0, .030, .032)], J, 16)

    def fore(p):
        p.loft([(-.245, 0, 0, .032, .036), (-.22, 0, 0, .038, .042), (-.08, 0, 0, .047, .050), (.0, 0, 0, .046, .048), (.04, 0, 0, .030, .032)], J, 16)
        p.loft([(-.205, 0, 0, .042, .046), (-.185, 0, 0, .043, .047)], N, 16)
        p.loft([(-.335, 0, .012, .016, .024), (-.315, 0, .012, .028, .040), (-.27, 0, .006, .032, .042), (-.235, 0, 0, .026, .032)], K, 12, 2.6)

    def thigh(p):
        p.loft([(-.44, 0, 0, .048, .052), (-.40, 0, 0, .058, .062), (-.22, 0, 0, .076, .082), (-.06, 0, 0, .090, .098), (.03, 0, 0, .082, .090), (.08, 0, 0, .045, .05)], T, 16)

    def shin(p):
        p.loft([(-.36, 0, -.004, .040, .044), (-.30, 0, -.004, .043, .048), (-.14, 0, -.012, .057, .064), (0, 0, 0, .056, .060), (.045, 0, 0, .035, .038)], T, 16)
        p.loft([(-.40, 0, -.004, .050, .056), (-.29, 0, -.004, .054, .060)], S, 16)
        p.loft([(-.300, 0, -.004, .057, .063), (-.285, 0, -.004, .057, .063)], N, 16)

    def foot(p):                                              # pivot = ankle
        p.loft([(-.072, 0, .055, .050, .138), (-.055, 0, .055, .053, .142), (-.02, 0, .045, .050, .122), (.02, 0, .012, .046, .075), (.05, 0, -.004, .044, .052)], S, 20, 2.4)
        p.loft([(-.090, 0, .055, .050, .138), (-.072, 0, .055, .055, .146)], N, 20, 2.4)

    for n, f in (("Pelvis", pelvis), ("Torso", torso), ("Head", head), ("UpperArm", upper),
                 ("Forearm", fore), ("Thigh", thigh), ("Shin", shin), ("Foot", foot)):
        part(n, f)
    return parts


bpy.ops.wm.read_factory_settings(use_empty=True)
city = [track(), gantry(), bridge(), billboard()]
for k in BUILDINGS:
    for s in (-1, 1):
        city.append(building(k, s))
export(city, "ND_CityKit.fbx")
export(runner(), "ND_Runner.fbx")
print("KIT done")
