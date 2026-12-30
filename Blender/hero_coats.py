"""NEON DASH: KARACHI RUN - what the hero wears over his shalwar kameez: a raincoat with a hood, and a quilted winter jacket.
Both grow out of the kameez in Blender/ND_Hero.blend (written by karachi_boy.py), so they follow the same bones.
  blender --background Blender/ND_Hero.blend --factory-startup --python Blender/hero_coats.py -- <out dir> [preview prefix]"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

args = sys.argv[sys.argv.index("--") + 1:]
OUT, PREVIEW = args[0], args[1] if len(args) > 1 else None
scene = bpy.context.scene
rig = bpy.data.objects["Hero"]
clothes = bpy.data.objects["Hero_Clothes"]
P = "mixamorig:"


def head(n):
    return rig.matrix_world @ rig.data.bones[n if n.startswith("Skirt") else P + n].head_local


neck, hips = head("Neck"), head("Hips")
ARM = {s: (head(s + "Arm"), head(s + "ForeArm"), head(s + "Hand")) for s in ("Left", "Right")}
arm_x = abs(ARM["Left"][0].x)
CY = 0.0


def on_line(p, a, b):
    d = b - a
    t = max(0.0, min(1.0, (p - a).dot(d) / d.length_squared))
    return a + d * t, t


def axis_point(p):
    """The middle of the limb or trunk that a point of the cloth goes round."""
    if abs(p.x) > arm_x + .02 and p.z > ARM["Left"][2].z - .1:
        a, b, c = ARM["Left" if p.x > 0 else "Right"]
        q, r = on_line(p, a, b)[0], on_line(p, b, c)[0]
        return q if (p - q).length < (p - r).length else r
    return Vector((0, CY, p.z))


def along_arm(p):
    """0 at the shoulder, 1 at the elbow, 2 at the wrist; below 0 on the trunk."""
    if abs(p.x) <= arm_x - .01:
        return -1.0
    a, b, c = ARM["Left" if p.x > 0 else "Right"]
    q, t = on_line(p, a, b)
    r, u = on_line(p, b, c)
    return t if (p - q).length < (p - r).length else 1 + u


# ------------------------------------------------------------------ the outside of the kameez
def shell():
    b = bmesh.new()
    b.from_mesh(clothes.data)
    b.transform(clothes.matrix_world)
    slot = [m.name for m in clothes.data.materials].index("Hero_Cloth")
    bmesh.ops.delete(b, geom=[f for f in b.faces if f.material_index != slot], context='FACES')
    bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context='VERTS')
    keep_island(b, lambda vs: max(v.co.z for v in vs))
    b.normal_update()
    bad = []
    for f in b.faces:
        c = f.calc_center_median()
        if f.normal.dot(c - axis_point(c)) <= 0.12 * (c - axis_point(c)).length:
            bad.append(f)
    bmesh.ops.delete(b, geom=bad, context='FACES')
    bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context='VERTS')
    keep_island(b, len)
    mend(b)
    return b


def mend(b):
    """Closes the small tears that the collar and the placket left; the neck, the wrists and the hem stay open."""
    rim, seen = [e for e in b.edges if e.is_boundary], set()
    for e in rim:
        if e in seen:
            continue
        stack, loop = [e], []
        seen.add(e)
        while stack:
            x = stack.pop()
            loop.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y.is_boundary and y not in seen:
                        seen.add(y)
                        stack.append(y)
        mid = sum((v.co for x in loop for v in x.verts), Vector()) / (2 * len(loop))
        size = sum(x.calc_length() for x in loop)
        print("COAT opening", len(loop), "long", round(size, 3), "at", [round(c, 2) for c in mid])
        if not (abs(mid.x) < .05 and mid.z > 1.52 or abs(mid.x) > .4 or mid.z < .8):
            bmesh.ops.holes_fill(b, edges=loop, sides=0)
    bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 4], quad_method='BEAUTY', ngon_method='BEAUTY')
    for _ in range(8):                                 # the borders run in clean lines
        to = {}
        for v in b.verts:
            n = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
            if len(n) == 2:
                to[v] = v.co * .5 + (n[0] + n[1]) * .25
        for v, c in to.items():
            v.co = c


def keep_island(b, score):
    seen, best, top = set(), None, None
    for v in b.verts:
        if v in seen:
            continue
        stack, isl = [v], []
        seen.add(v)
        while stack:
            x = stack.pop()
            isl.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen:
                    seen.add(y)
                    stack.append(y)
        s = score(isl)
        if top is None or s > top:
            best, top = isl, s
    best = set(best)
    bmesh.ops.delete(b, geom=[v for v in b.verts if v not in best], context='VERTS')


base = shell()
CY = float(np.mean([v.co.y for v in base.verts if abs(v.co.z - 1.1) < .05 and abs(v.co.x) < arm_x]))
print("COAT shell", len(base.verts), "z", min(v.co.z for v in base.verts), max(v.co.z for v in base.verts), "open edges", sum(e.is_boundary for e in base.edges), "middle", round(CY, 3))


def material(name, rgb, rough):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.roughness = rough
    return m


MATS = {"Coat_Rain": material("Coat_Rain", (.95, .55, .02), .25), "Coat_RainTrim": material("Coat_RainTrim", (.02, .035, .08), .4),
        "Coat_Warm": material("Coat_Warm", (.50, .10, .02), .6), "Coat_WarmTrim": material("Coat_WarmTrim", (.03, .025, .025), .8), "Coat_Metal": material("Coat_Metal", (.6, .6, .62), .3)}


def solidify(b, t):
    """Gives the cloth an edge: the open borders are folded in by its thickness."""
    b.normal_update()
    rim = [e for e in b.edges if e.is_boundary]
    n = {v: v.normal.copy() for e in rim for v in e.verts}
    new = {v: b.verts.new(v.co - n[v] * t, v) for v in n}
    in2 = {}
    for e in rim:
        f = e.link_faces[0]
        a, c = e.verts
        for l in f.loops:
            if l.edge == e:
                a, c = l.vert, l.link_loop_next.vert
        q = b.faces.new((c, a, new[a], new[c]))
        q.material_index, q.smooth = f.material_index, True


def smooth_ring(a, n, closed=True):
    for _ in range(n):
        a = [(a[i - 1 if i or closed else 0] + 2 * a[i] + a[(i + 1) % len(a) if closed else min(i + 1, len(a) - 1)]) / 4 for i in range(len(a))]
    return a


class Coat:
    def __init__(self, name, mats, b):
        self.name, self.mats, self.b = name, mats, b
        self.dl = b.verts.layers.deform.verify()
        self.freeze()

    def freeze(self):
        """What new parts are laid on, and take their weights from."""
        self.b.verts.ensure_lookup_table()
        self.b.faces.ensure_lookup_table()
        self.bvh = BVHTree.FromBMesh(self.b)
        self.kd = KDTree(len(self.b.verts))
        self.w = []
        for i, v in enumerate(self.b.verts):
            self.kd.insert(v.co, i)
            self.w.append(dict(v[self.dl]))
        self.kd.balance()

    def front(self, x, z, off):
        h = self.bvh.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))[0]
        return h + Vector((0, -off, 0)) if h else None

    def vert(self, co):
        v = self.b.verts.new(co)
        near = self.kd.find_n(co, 4)
        tot = sum(1 / (d + 1e-4) for _, _, d in near)
        acc = {}
        for _, i, d in near:
            for g, w in self.w[i].items():
                acc[g] = acc.get(g, 0) + w / (d + 1e-4) / tot
        top = sorted(acc.items(), key=lambda t: -t[1])[:4]
        s = sum(w for _, w in top)
        for g, w in top:
            v[self.dl][g] = w / s
        return v

    def loft(self, rows, mat, close=False):
        vs = [[self.vert(p) for p in r] for r in rows]
        n = len(rows[0])
        for r in range(len(rows) - 1):
            for i in range(n if close else n - 1):
                j = (i + 1) % n
                f = self.b.faces.new((vs[r][i], vs[r + 1][i], vs[r + 1][j], vs[r][j]))
                f.material_index, f.smooth = self.mats.index(mat), True
        return vs

    def strip(self, x0, x1, z0, z1, n, off, mat, m=3):
        """A flap on the front, laid on the cloth, with its edges turned down to it."""
        rows = []
        for i in range(n + 1):
            z = z0 + (z1 - z0) * i / n
            row = []
            for k in range(m + 1):
                p = self.front(x0 + (x1 - x0) * k / m, z, off)
                if p is None:
                    break
                row.append(p)
            if len(row) == m + 1:
                rows.append([row[0] + Vector((0, off + .002, 0))] + row + [row[-1] + Vector((0, off + .002, 0))])
        rows.insert(0, [p + Vector((0, off + .002, 0)) for p in rows[0]])
        rows.append([p + Vector((0, off + .002, 0)) for p in rows[-1]])
        self.loft(rows, mat)

    def button(self, x, z, r, off, mat):
        c = self.front(x, z, off)
        ring = lambda R, y: [c + Vector((math.cos(a) * R, -y, math.sin(a) * R)) for a in (2 * math.pi * i / 10 for i in range(10))]
        self.loft([ring(r, 0), ring(r * .95, .003), ring(r * .1, .0035)], mat, True)

    def cuff(self, side, back, out, lift, end, mat, ribs=0):
        """A band round the mouth of the sleeve: starts on the cloth, ends close to the wrist."""
        a, w = ARM[side][1], ARM[side][2]
        ax = (w - a).normalized()
        u = ax.cross(Vector((0, 1, 0))).normalized()
        v = ax.cross(u)
        N = 28
        mouth = max((x.co - w).dot(ax) for x in self.b.verts if along_arm(x.co) > 1.5 and x.co.x * w.x > 0 and (x.co - w).length < .14)
        base = w + ax * (mouth - back)
        rad = []
        for j in range(N):
            d = u * math.cos(2 * math.pi * j / N) + v * math.sin(2 * math.pi * j / N)
            for step in range(12):                     # the mouth is not cut square: look further up the sleeve
                c = base - ax * .005 * step
                h = self.bvh.ray_cast(c + d * .16, -d, .16)[0]
                if h:
                    break
            rad.append((h - c).length if h else .055)
        rad = smooth_ring(rad, 4)
        rows = []
        for q, mix, k in ((-.002, 0, -.004), (.002, 0, lift), (back * .6, .1, lift), (back + out * .3, .6, lift * .5), (back + out, 1, 0), (back + out, 1, -.006), (back - .004, 1, -.004)):
            rows.append([base + ax * q + (u * math.cos(2 * math.pi * j / N) + v * math.sin(2 * math.pi * j / N)) * (rad[j] * (1 - mix) + end * mix + k + (ribs if j % 2 else 0)) for j in range(N)])
        self.loft(rows, mat, True)

    def collar(self, z0, height, grow, lean, mat, open_=.25, thick=.007, tilt=.026):
        """Stands round the neck, open in front, lower at the throat."""
        NC, rows, rs = 32, [[] for _ in range(5)], []
        for i in range(NC + 1):
            a = -math.pi / 2 + open_ + (2 * math.pi - 2 * open_) * i / NC
            d = Vector((math.cos(a), math.sin(a), 0))
            c = Vector((0, neck.y - .005, z0 + tilt * math.sin(a)))
            rs.append((self.neck.ray_cast(c + d * .4, -d)[0] - c).length)
        rs = smooth_ring(rs, 10, False)
        for i in range(NC + 1):
            a = -math.pi / 2 + open_ + (2 * math.pi - 2 * open_) * i / NC
            d = Vector((math.cos(a), math.sin(a), 0))
            zb = z0 + tilt * math.sin(a)
            c = Vector((0, neck.y - .005, zb))
            r = rs[i] + grow
            hh = height * (.72 + .28 * (math.sin(a) * .5 + .5))
            for k, (dr, dz) in enumerate(((.004, -.012), (.002, .3 * hh), (lean, hh), (lean - thick, hh - .001), (-thick, .15 * hh))):
                rows[k].append(c + d * (r + dr) + Vector((0, 0, dz)))
        self.loft(rows, mat)

    def finish(self):
        bmesh.ops.recalc_face_normals(self.b, faces=[]) if False else None
        me = bpy.data.meshes.new(self.name)
        self.b.to_mesh(me)
        for m in self.mats:
            me.materials.append(MATS[m])
        o = bpy.data.objects.new(self.name, me)
        for g in clothes.vertex_groups:
            o.vertex_groups.new(name=g.name)
        for p in me.polygons:
            p.use_smooth = True
        scene.collection.objects.link(o)
        o.parent = rig
        o.matrix_parent_inverse = rig.matrix_world.inverted()
        o.modifiers.new("Armature", 'ARMATURE').object = rig
        bad = sum(abs(sum(g.weight for g in v.groups) - 1) > .02 for v in me.vertices)
        print("COAT", self.name, "tris", sum(len(p.vertices) - 2 for p in me.polygons), "loose weights", bad)
        return o


neck_bvh = BVHTree.FromObject(clothes, bpy.context.evaluated_depsgraph_get())
Coat.neck = neck_bvh


def grow(b, amount):
    b.normal_update()
    to = {v: v.co + v.normal * amount(v.co) for v in b.verts}
    for v, c in to.items():
        v.co = c


def soften(b, n, f=.5):
    for _ in range(n):
        bmesh.ops.smooth_vert(b, verts=[v for v in b.verts if not v.is_boundary], factor=f, use_axis_x=True, use_axis_y=True, use_axis_z=True)


def smooth01(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------ raincoat: yellow, down to the knee, hood on the back
r = base.copy()
grow(r, lambda p: .012)
soften(r, 3, .4)
grow(r, lambda p: (.013 - .012 * smooth01(1.5, 2, along_arm(p)) if along_arm(p) >= 0 else .011) + .006 * smooth01(1.0, .6, p.z) - .010 * smooth01(neck.z - .05, neck.z, p.z))
for f in r.faces:
    f.material_index = 0
rain = Coat("Coat_Rain", ["Coat_Rain", "Coat_RainTrim", "Coat_Metal"], r)
solidify(r, .010)
zt, zb = neck.z - .045, min(v.co.z for v in base.verts) + .02
rain.strip(-.028, .028, zt, zb, 34, .006, "Coat_Rain")
for i in range(6):
    rain.button(0, zt - .035 - i * .125, .0095, .0075, "Coat_RainTrim")
for s in (-1, 1):
    rain.strip(s * .072, s * .165, .985, .945, 4, .008, "Coat_RainTrim", 6)
    rain.strip(s * .076, s * .161, .950, .840, 7, .005, "Coat_Rain", 6)
for s in ("Left", "Right"):
    rain.cuff(s, .030, .006, .004, .046, "Coat_RainTrim")
rain.collar(neck.z - .004, .052, .012, .010, "Coat_RainTrim", .30)


def hood(c, mat, wide=.132, top=.030, low=-.185, deep=.062):
    """Pushed back: a soft pouch that hangs from the collar over the shoulder blades, with a seam down its middle."""
    NU, NV = 24, 20
    mid, tall = neck.z + (top + low) / 2, (top - low) / 2

    def at(u, v):
        half = wide * max(0, 1 - abs(v) ** 3) ** (1 / 3) * (1 - .16 * max(0, -v))
        x, z = half * u, mid + tall * v
        h = [c.bvh.ray_cast(Vector((x + dx, 1, min(z, neck.z - .04) + dz)), Vector((0, -1, 0)))[0] for dx in (-.02, 0, .02) for dz in (-.02, 0)]
        h = [q.y for q in h if q]
        y = sum(h) / len(h) if h else .06
        rr = min(1, (abs(u) ** 2.6 + abs(v) ** 2.6) ** (1 / 2.6)) if abs(v) < 1 else 1
        t = max(0, 1 - rr ** 2.6) ** .55
        droop = v + .55 * u * u                        # folds hang in soft curves
        fold = .008 * math.sin(droop * 8.5) * t * (1 - abs(v))
        return Vector((x, y - .006 * (t == 0) + deep * t * (1 - .4 * v) + fold - .006 * math.exp(-(x / .006) ** 2) * t, z))
    c.loft([[at(-math.cos(math.pi * i / NU), math.cos(math.pi * k / NV)) for i in range(NU + 1)] for k in range(NV + 1)], mat)


hood(rain, "Coat_Rain")
rain_ob = rain.finish()

# ------------------------------------------------------------------ jacket: quilted, to the hip, ribbed edges, zip
j = base.copy()
HEM = .915
bmesh.ops.bisect_plane(j, geom=j.verts[:] + j.edges[:] + j.faces[:], plane_co=(0, 0, HEM), plane_no=(0, 0, 1), clear_inner=True, dist=1e-5)
bmesh.ops.subdivide_edges(j, edges=j.edges[:], cuts=1, use_grid_fill=True)
soften(j, 8)
grow(j, lambda p: .012)
soften(j, 4)


def puff(p):
    t = along_arm(p)
    q = (t * 3.4) if t >= .18 else (p.z - HEM) / .072
    k = abs(math.sin(math.pi * q)) ** .55
    end = smooth01(2.0, 1.85, t) if t >= 0 else smooth01(HEM - .001, HEM + .03, p.z)
    return (.007 + .021 * k * end) * (1 - .75 * smooth01(neck.z - .06, neck.z - .005, p.z))


grow(j, puff)
for f in j.faces:
    f.material_index = 0
warm = Coat("Coat_Warm", ["Coat_Warm", "Coat_WarmTrim", "Coat_Metal"], j)
solidify(j, .014)
warm.strip(-.016, .016, neck.z - .032, HEM + .004, 40, .004, "Coat_WarmTrim")
warm.strip(-.0035, .0035, neck.z - .032, HEM + .006, 40, .0065, "Coat_Metal", 1)
for s in (-1, 1):
    warm.strip(s * .085, s * .105, 1.075, .975, 6, .004, "Coat_WarmTrim", 2)
rows = [[] for _ in range(5)]                          # ribbed hem band
N = 72
ways = [Vector((math.cos(2 * math.pi * i / N), math.sin(2 * math.pi * i / N), 0)) for i in range(N)]
hits = [[warm.bvh.ray_cast(Vector((0, CY, HEM + dz)) + d * .4, -d, .33) for dz in (.006, .014, .024, .034)] for d in ways]
rr = [max([.4 - h[3] for h in hs if h[0]], default=0) for hs in hits]
print("COAT hem", round(min(rr), 3), round(max(rr), 3))
rr = smooth_ring([max(rr[i - 1], rr[i], rr[(i + 1) % N]) for i in range(N)], 3)
for i, d in enumerate(ways):
    for k, (dr, dz) in enumerate(((-.010, .024), (.004, .016), (.004, -.018), (0, -.036), (-.012, -.037))):
        rows[k].append(Vector((0, CY, HEM + dz)) + d * (rr[i] + dr + (.0025 if i % 2 else 0)))
warm.loft(rows, "Coat_WarmTrim", True)
for s in ("Left", "Right"):
    warm.cuff(s, .010, .026, .001, .040, "Coat_WarmTrim", .002)
warm.collar(neck.z - .008, .070, .016, .012, "Coat_Warm", .22, .016)
warm_ob = warm.finish()
for o in (rain_ob, warm_ob):
    b = bmesh.new()
    b.from_mesh(o.data)
    # parts were lofted in both directions: every one has to look away from the body
    seen = set()
    flips = 0
    for f in b.faces:
        if f in seen:
            continue
        stack, isl = [f], []
        seen.add(f)
        while stack:
            x = stack.pop()
            isl.append(x)
            for e in x.edges:
                for y in e.link_faces:
                    if y not in seen:
                        seen.add(y)
                        stack.append(y)
        s = sum(q.normal.dot(q.calc_center_median() - axis_point(q.calc_center_median())) * q.calc_area() for q in isl)
        if s < 0:
            bmesh.ops.reverse_faces(b, faces=isl)
            flips += 1
    uv = b.loops.layers.uv.verify()
    for f in b.faces:
        for l in f.loops:
            p = l.vert.co
            l[uv].uv = (p.y if abs(f.normal.x) > .7 else p.x, p.z)
    b.to_mesh(o.data)
    b.free()
    print("COAT", o.name, "turned", flips)

if PREVIEW:
    for o in bpy.data.objects:
        o.hide_render = o.name not in ("Hero", "Hero_Body", "Hero_Clothes", "Hero_Hair", "Hero_Shoes", "Hero_Eyes", "Hero_Brows")
    for n, c in (("Hero_Cloth", (.9, .9, .88)), ("Hero_Skin", (.5, .3, .2)), ("Hero_Hair", (.02, .015, .01))):
        bpy.data.materials[n].diffuse_color = (*c, 1)
    scene.render.engine = 'BLENDER_WORKBENCH'
    sh = scene.display.shading
    sh.light, sh.color_type, sh.show_cavity, sh.cavity_type, sh.show_backface_culling = 'STUDIO', 'MATERIAL', True, 'BOTH', True
    scene.render.resolution_x, scene.render.resolution_y = 520, 800
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    n = 0
    for o in (rain_ob, warm_ob):
        rain_ob.hide_render, warm_ob.hide_render = o is not rain_ob, o is not warm_ob
        for loc, look, lens in (((.5, -.9, 1.75), (0, 0, 1.45), 50), ((.4, 1.5, 1.7), (0, 0, 1.35), 50), ((.75, -.9, 1.25), (.48, -.18, 1.1), 50), ((1.3, .9, 1.1), (0, 0, .95), 50)):
            cam.location, cam.data.lens = loc, lens
            cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
            scene.render.filepath = f"{PREVIEW}_{n}.png"
            bpy.ops.render.render(write_still=True)
            n += 1
bpy.ops.object.select_all(action='DESELECT')
for o in (rig, rain_ob, warm_ob):
    o.hide_set(False)
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "ND_Coats.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                         armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP')
print("COAT done")
