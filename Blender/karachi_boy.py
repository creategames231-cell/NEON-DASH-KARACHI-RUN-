"""NEON DASH: KARACHI RUN - the hero (young Pakistani man, white shalwar kameez, sneakers) and the light pedestrian.
Body, face, hair and shoes: MPFB / MakeHuman CC0 assets. Shalwar and kameez are built here around that body.
Run (needs the MPFB extension, so no --factory-startup):
  blender --background --python Blender/karachi_boy.py -- <project dir> [preview prefix]
Blender frame: faces -Y, his left is +X, Z up, metres."""
import math, os, sys, importlib, shutil, faulthandler, functools
faulthandler.enable()
print = functools.partial(print, flush=True)
import bpy, bmesh, addon_utils
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
PROJECT, PREVIEW = ARGS[0], ARGS[1] if len(ARGS) > 1 else None
HAIR = os.environ.get("HAIR", "short02")
OUT = os.path.join(PROJECT, "Assets", "NeonDash", "Art", "Characters", "Hero")
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)

MPFB = next(m.__name__ for m in addon_utils.modules() if m.__name__.endswith(".mpfb"))
bpy.ops.preferences.addon_enable(module=MPFB)
HS = importlib.import_module(MPFB + ".services.humanservice").HumanService
LS = importlib.import_module(MPFB + ".services.locationservice").LocationService
DATA = os.path.dirname(LS.get_user_data("clothes"))
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

# ------------------------------------------------------------------ body
macro = {'gender': 1.0, 'age': 0.48, 'muscle': 0.52, 'weight': 0.40, 'proportions': 0.72, 'height': 0.56,
         'cupsize': 0.5, 'firmness': 0.5, 'race': {'asian': 0.27, 'caucasian': 0.60, 'african': 0.13}}
body = HS.create_human(macro_detail_dict=macro)
rig = HS.add_builtin_rig(body, "mixamo_unity")


def add(rel, kind):
    before = set(bpy.data.objects)
    HS.add_mhclo_asset(os.path.join(DATA, rel), body, asset_type=kind, subdiv_levels=0, material_type="MAKESKIN")
    return [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]


parts = {"Eyes": add("eyes/low-poly/low-poly.mhclo", "Eyes"),
         "Brows": add("eyebrows/eyebrow001/eyebrow001.mhclo", "Eyebrows"),
         "Lashes": add("eyelashes/eyelashes01/eyelashes01.mhclo", "Eyelashes"),
         "Hair": add(f"hair/{HAIR}/{HAIR}.mhclo", "Hair"),
         "Shoes": add("clothes/shoes05/shoes05.mhclo", "Clothes")}


def activate(ob):
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob


def bake(ob):
    activate(ob)
    if ob.data.shape_keys:
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
    for m in list(ob.modifiers):
        if m.type != 'ARMATURE':
            bpy.ops.object.modifier_apply(modifier=m.name)


for ob in [body] + list(parts.values()):
    bake(ob)
P = "mixamorig:"


def head(n):
    return rig.matrix_world @ rig.data.bones[P + n].head_local


def tail(n):
    return rig.matrix_world @ rig.data.bones[P + n].tail_local


# ------------------------------------------------------------------ rest the mouth closed
pb = rig.pose.bones[P + "Jaw"]
pb.rotation_mode = 'XYZ'
pb.rotation_euler.x = math.radians(-5)
bpy.context.view_layer.update()
for ob in [body] + list(parts.values()):
    mods = [m.name for m in ob.modifiers if m.type == 'ARMATURE']
    if mods:
        activate(ob)
        bpy.ops.object.modifier_copy(modifier=mods[0])
        bpy.ops.object.modifier_apply(modifier=mods[0])
activate(rig)
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')

hv = parts["Hair"].data.vertices                       # a fuller, swept-up front and top
hz = [v.co.z for v in hv]
hy = [v.co.y for v in hv]
for v in hv:
    up = max(0.0, (v.co.z - (max(hz) - 0.085)) / 0.085)
    fr = max(0.0, min(1.0, ((min(hy) + max(hy)) / 2 - v.co.y) / 0.09))
    v.co.z += up * (0.010 + 0.024 * fr)
    v.co.y += up * fr * 0.004
V = np.array([body.matrix_world @ v.co for v in body.data.vertices])
FLOOR, TOP = min((parts["Shoes"].matrix_world @ v.co).z for v in parts["Shoes"].data.vertices), V[:, 2].max()
neck, hips = head("Neck"), head("Hips")
centre = (np.abs(V[:, 0]) < 0.012) & (V[:, 2] > head("Head").z)
nose = V[centre][np.argmin(V[centre][:, 1])]
knee_z, ankle_z, hip_z = head("LeftLeg").z, head("LeftFoot").z, head("LeftUpLeg").z
print("BOY height", TOP - FLOOR, "neck", neck, "hips", hips, "knee", knee_z, "ankle", ankle_z, "hipjoint", head("LeftUpLeg"))

# dominant bone of every body vertex
gname = {g.index: g.name.replace(P, "") for g in body.vertex_groups}
bones = {b.name.replace(P, "") for b in rig.data.bones}
dom = []
for v in body.data.vertices:
    ws = [(g.weight, gname[g.group]) for g in v.groups if gname[g.group] in bones]
    dom.append(max(ws)[1] if ws else "")
bvh_body = BVHTree.FromPolygons([Vector(p) for p in V], [list(p.vertices) for p in body.data.polygons])


# ------------------------------------------------------------------ kameez
WAIST_CUT = hip_z + 0.045           # torso shell above, skirt panels below
HEM = knee_z + 0.03
ARM = ("Shoulder", "Arm", "ForeArm")


def in_shirt(i):
    d = dom[i]
    if d.startswith(("Spine", "Hips")) or d.endswith(ARM) and "Fore" not in d:
        return True
    if d.endswith("ForeArm") or d.endswith("Hand"):
        s = "Left" if d.startswith("Left") else "Right"
        a, b = head(s + "ForeArm"), head(s + "Hand")
        t = (Vector(V[i]) - a).dot(b - a) / (b - a).length_squared
        return t < 0.97
    if d == "Neck":
        return V[i][2] < neck.z + 0.018 + max(0.0, V[i][1] - neck.y) * 0.55
    return d.endswith("UpLeg") and V[i][2] > WAIST_CUT - 0.04


bm = bmesh.new()
bm.from_mesh(body.data)
bm.transform(body.matrix_world)
bm.verts.ensure_lookup_table()
keep = {v.index for v in bm.verts if in_shirt(v.index)}
bmesh.ops.delete(bm, geom=[f for f in bm.faces if not all(v.index in keep for v in f.verts)], context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
# the torso only: drop loose helper islands by keeping the largest connected part
seen, best = set(), []
for v in bm.verts:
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
    if len(isl) > len(best):
        best = isl
best = set(best)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in best], context='VERTS')
geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, WAIST_CUT), plane_no=(0, 0, 1), clear_inner=True, dist=1e-5)
arm_x = abs(head("LeftArm").x)
waist = {v for v in bm.verts if v.is_boundary and abs(v.co.z - WAIST_CUT) < 1e-3}
for _ in range(14):                 # cloth spans the hollows of the body instead of following them
    bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.normal_update()
shift = {}
for v in bm.verts:
    x, z = abs(v.co.x), v.co.z
    along = max(0.0, (x - arm_x) / 0.45)
    torso = 0.021 + 0.013 * max(0.0, min(1.0, (neck.z - 0.12 - z) / 0.35))
    sleeve = 0.017 + 0.016 * math.sin(math.pi * min(1.0, along)) - 0.008 * along
    ease = torso if x < arm_x else sleeve
    if z > neck.z - 0.035 and x < 0.1:
        ease = 0.009                 # snug at the collar
    # soft creases: elbows and the small of the back
    crease = 0.0045 * math.sin(z * 95 + x * 30) * (1 if x > arm_x + 0.08 else 0) + 0.003 * math.sin(z * 60 + v.co.x * 40)
    shift[v] = v.normal * (ease + (crease if ease > 0.012 else 0))
for v, d in shift.items():
    v.co += d
for v in waist:                     # clean waist ring
    v.co.z = WAIST_CUT
ring = list(waist)
print("BOY waist ring", len(ring), "boundary", sum(v.is_boundary for v in ring))
cy = sum(v.co.y for v in ring) / len(ring)
prof = sorted((math.atan2(v.co.y - cy, v.co.x), math.hypot(v.co.x, v.co.y - cy)) for v in ring)
pa = np.array([p[0] for p in prof]); pr = np.array([p[1] for p in prof])


def ring_r(a):
    a = (a + math.pi) % (2 * math.pi) - math.pi
    return float(np.interp(a, np.r_[pa - 2 * math.pi, pa, pa + 2 * math.pi], np.r_[pr, pr, pr]))


# skirt: front and back panels, open at the sides (chaak) from just under the hip
SEG, ROWS = 26, 15
dl = bm.verts.layers.deform.verify()
skirt = {}
edges_top = []
for side, a0 in (("F", -math.pi), ("B", 0.0)):       # F spans -pi..0 (y<0), B spans 0..pi
    grid = []
    for r in range(ROWS + 1):
        t = r / ROWS
        z = WAIST_CUT - 0.012 - (WAIST_CUT - 0.012 - HEM) * t
        row = []
        for s in range(SEG + 1):
            u = s / SEG
            a = a0 + math.pi * u
            tt = t ** 0.7
            hem = 1 / math.hypot(math.cos(a) / 0.262, math.sin(a) / 0.205)
            base = ring_r(a) * (1 - tt) + hem * tt
            flare = 0.010 * t + 0.012 * math.sin(math.pi * u) * t
            fold = (0.011 * math.sin(a * 9 + (1.3 if side == "B" else 0)) + 0.006 * math.sin(a * 17 + 2)) * t ** 0.8 * math.sin(math.pi * min(1, max(0, u)) ) ** 0.3
            rad = base + flare + fold
            sag = 0.012 * math.cos((u - 0.5) * math.pi) * t        # hem a little longer in the middle
            gap = 0.010 * max(0.0, t - 0.18) * (1 if side == "F" else -1)
            edge = max(0.0, 1 - 6 * min(u, 1 - u))
            v = bm.verts.new((rad * math.cos(a), cy + rad * math.sin(a) - gap * edge, z - sag))
            row.append(v)
            skirt[v] = (side, t, math.cos(a), u)
        grid.append(row)
    # the panels are sewn together above the slit
    for r in range(ROWS):
        for s in range(SEG):
            bm.faces.new((grid[r][s], grid[r + 1][s], grid[r + 1][s + 1], grid[r][s + 1]))
    skirt[side] = grid
F, B = skirt.pop("F"), skirt.pop("B")
weld = {}
for r in range(3):
    weld[B[r][0]] = F[r][SEG]
    weld[B[r][SEG]] = F[r][0]
for v in weld:
    skirt.pop(v, None)
bmesh.ops.weld_verts(bm, targetmap=weld)
top = [v for v in F[0]] + [v for v in B[0][1:SEG]]
topset = set(top)
bmesh.ops.bridge_loops(bm, edges=[e for e in bm.edges if e.is_boundary and (all(v in topset for v in e.verts) or all(abs(v.co.z - WAIST_CUT) < 1e-4 for v in e.verts))])
skirt_pos = {tuple(round(c, 5) for c in v.co): d for v, d in skirt.items() if v.is_valid}
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def outward(bm_):
    """Point the shell away from the body whatever recalc guessed."""
    s = sum(f.normal.dot(f.calc_center_median() - Vector((0, cy, f.calc_center_median().z))) * f.calc_area() for f in bm_.faces if abs(f.calc_center_median().x) < arm_x)
    if s < 0:
        bmesh.ops.reverse_faces(bm_, faces=bm_.faces[:])


outward(bm)
me = bpy.data.meshes.new("Kameez")
bm.to_mesh(me)
bm.free()
kameez = bpy.data.objects.new("Kameez", me)
scene.collection.objects.link(kameez)


def solid(ob, t):
    m = ob.modifiers.new("solid", 'SOLIDIFY')
    m.thickness, m.offset, m.use_rim = t, -1.0, True
    bake(ob)


def new_mesh(name, bm_, recalc=True):
    if recalc:
        bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces)
    m = bpy.data.meshes.new(name)
    bm_.to_mesh(m)
    bm_.free()
    o = bpy.data.objects.new(name, m)
    scene.collection.objects.link(o)
    return o


# ------------------------------------------------------------------ shalwar: full, gathered at the ankle
def leg(side):
    s = 1 if side == "Left" else -1
    a, k, f = head(side + "UpLeg"), head(side + "Leg"), head(side + "Foot")
    b = bmesh.new()
    N, rows, prev = 28, 22, None
    for r in range(rows + 1):
        t = r / rows
        z = (hip_z - 0.01) + (ankle_z + 0.005 - hip_z + 0.01) * t
        if z > k.z:
            q = (a.z - z) / (a.z - k.z)
            c = a + (k - a) * q
        else:
            q = (k.z - z) / (k.z - f.z)
            c = k + (f - k) * q
        rad = np.interp(t, [0, .12, .3, .5, .72, .86, .94, .975, 1], [.062, .078, .090, .094, .096, .090, .070, .053, .056])
        row = []
        for i in range(N):
            an = 2 * math.pi * i / N
            fold = (0.007 * math.sin(an * 7 + s) + 0.004 * math.sin(an * 12 + 2 * s)) * min(1, t * 2.2)
            slouch = 0.007 * math.sin(t * 58 + an * 2) * max(0, (t - 0.72) / 0.28) * (1 if t < 0.95 else 0)
            R = rad + fold + slouch
            x = c.x + R * math.cos(an) * (0.94 if t < 0.3 else 1)
            if t < 0.25:                      # both legs meet in the middle, under the kameez
                x = max(x, 0.0) if s > 0 else min(x, 0.0)
            row.append(b.verts.new((x, c.y + 0.008 + R * math.sin(an) * 1.04, z)))
        if prev:
            for i in range(N):
                b.faces.new((prev[i], prev[(i + 1) % N], row[(i + 1) % N], row[i]))
        prev = row
    o = new_mesh("Shalwar" + side, b)
    for v in o.data.vertices:
        z = v.co.z
        wk = min(1, max(0, (k.z + 0.07 - z) / 0.14))
        wh = min(1, max(0, (z - hip_z + 0.02) / 0.12))
        wf = min(1, max(0, (ankle_z + 0.05 - z) / 0.08)) * 0.35
        for n, w in (("Hips", wh), (side + "UpLeg", (1 - wh) * (1 - wk)), (side + "Leg", wk * (1 - wf)), (side + "Foot", wk * wf)):
            if w > 0:
                (o.vertex_groups.get(P + n) or o.vertex_groups.new(name=P + n)).add([v.index], w, 'REPLACE')
    return o


shalwar = [leg("Left"), leg("Right")]

# ------------------------------------------------------------------ collar, placket, buttons, cuffs, pocket
KB = BVHTree.FromPolygons([v.co.copy() for v in kameez.data.vertices], [list(p.vertices) for p in kameez.data.polygons])


def surf(p, off):
    loc, n, _, _ = KB.find_nearest(Vector(p))
    if n.dot(loc - Vector((0, cy, loc.z))) < 0 and abs(loc.x) < arm_x:
        n = -n
    return loc + n * off


def front(x, z, off):
    hit = KB.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))
    return hit[0] + Vector((0, -off, 0))


trim = []
b = bmesh.new()                                        # band collar with a small opening
NC, prev = 36, None
for i in range(NC + 1):
    a = -math.pi / 2 + 0.16 + (2 * math.pi - 0.32) * i / NC
    d = Vector((math.cos(a), math.sin(a), 0))
    c0 = Vector((0, neck.y - 0.005, neck.z + 0.0))
    zb = neck.z + 0.0 + 0.026 * math.sin(a)
    hit = bvh_body.ray_cast(Vector((0, neck.y + 0.0, zb + 0.022)) + d * 0.3, -d)[0]
    r = (Vector((hit.x, hit.y, 0)) - Vector((0, neck.y, 0))).length + 0.0075
    row = [b.verts.new((r * 1.10 * d.x, neck.y + r * 1.10 * d.y, zb - 0.022)), b.verts.new((r * 1.03 * d.x, neck.y + r * 1.03 * d.y, zb + 0.008)), b.verts.new((r * d.x, neck.y + r * d.y, zb + 0.034))]
    if prev:
        for q in range(2):
            b.faces.new((prev[q], row[q], row[q + 1], prev[q + 1]))
    prev = row
collar = new_mesh("Collar", b)
solid(collar, 0.004)
trim.append(("Neck", collar))

b = bmesh.new()                                        # placket
prev = None
for i in range(15):
    z = neck.z - 0.035 - 0.26 * i / 14
    row = [b.verts.new(front(x, z, 0.0035)) for x in (-0.017, 0.0, 0.017)]
    if prev:
        for q in range(2):
            b.faces.new((prev[q], row[q], row[q + 1], prev[q + 1]))
    prev = row
trim.append(("Spine2", new_mesh("Placket", b)))
b = bmesh.new()                                        # pocket on his left chest
prev = None
for i in range(6):
    z = neck.z - 0.165 - 0.10 * i / 5
    row = [b.verts.new(front(x, z, 0.004)) for x in (0.058, 0.082, 0.106, 0.130)]
    if prev:
        for q in range(3):
            b.faces.new((prev[q], row[q], row[q + 1], prev[q + 1]))
    prev = row
trim.append(("Spine2", new_mesh("Pocket", b)))
buttons = bmesh.new()
for i in range(4):
    p = front(0, neck.z - 0.055 - i * 0.065, 0.006)
    r = bmesh.ops.create_cone(buttons, cap_ends=True, segments=10, radius1=0.0055, radius2=0.0048, depth=0.003)
    bmesh.ops.rotate(buttons, verts=r['verts'], cent=(0, 0, 0), matrix=Vector((0, 0, 1)).rotation_difference(Vector((0, -1, 0))).to_matrix())
    bmesh.ops.translate(buttons, verts=r['verts'], vec=p)
buttons = new_mesh("Buttons", buttons)
for s in ("Left", "Right"):                            # cuffs
    a, w = head(s + "ForeArm"), head(s + "Hand")
    ax = (w - a).normalized()
    u = ax.cross(Vector((0, 1, 0))).normalized()
    v2 = ax.cross(u)
    b = bmesh.new()
    prev = None
    for q, R in ((-0.064, .036), (-0.060, .0385), (-0.012, .0365), (-0.008, .033)):
        row = [b.verts.new(w + ax * q + (u * math.cos(2 * math.pi * i / 20) + v2 * math.sin(2 * math.pi * i / 20)) * R) for i in range(20)]
        if prev:
            for i in range(20):
                b.faces.new((prev[i], prev[(i + 1) % 20], row[(i + 1) % 20], row[i]))
        prev = row
    trim.append((s + "ForeArm", new_mesh("Cuff" + s, b)))

# ------------------------------------------------------------------ skirt bones
activate(rig)
bpy.ops.object.mode_set(mode='EDIT')
eb = rig.data.edit_bones
inv = rig.matrix_world.inverted()
mid = (WAIST_CUT + HEM) / 2
for sd, y in (("F", cy - 0.11), ("B", cy + 0.12)):
    for lr, x in (("L", 0.075), ("R", -0.075)):
        a = eb.new(f"Skirt{sd}{lr}1")
        a.head, a.tail, a.parent = inv @ Vector((x, y, WAIST_CUT)), inv @ Vector((x, y, mid)), eb[P + "Hips"]
        c = eb.new(f"Skirt{sd}{lr}2")
        c.head, c.tail, c.parent = a.tail, inv @ Vector((x, y, HEM)), a
bpy.ops.object.mode_set(mode='OBJECT')

# ------------------------------------------------------------------ weights
def copy_weights(ob):
    """Nearest body triangle's skin weights, so sleeves and shoulders bend exactly like the arm inside."""
    me_b = body.data
    vw = [[(gname[g.group], g.weight) for g in v.groups if gname[g.group] in bones] for v in me_b.vertices]
    for v in ob.data.vertices:
        loc, _, idx, _ = bvh_body.find_nearest(v.co)
        poly = me_b.polygons[idx].vertices
        acc = {}
        for i in poly:
            w = 1 / (1e-4 + (Vector(V[i]) - loc).length)
            for n, q in vw[i]:
                if n.endswith("UpLeg"):
                    n = "Hips"
                acc[n] = acc.get(n, 0) + q * w
        best4 = sorted(acc.items(), key=lambda k: -k[1])[:4]
        tot = sum(q for _, q in best4) or 1
        for n, q in best4:
            (ob.vertex_groups.get(P + n) or ob.vertex_groups.new(name=P + n)).add([v.index], q / tot, 'REPLACE')


# the shell was cut from the body mesh and still carries the body's weights under other group numbers: start clean
b = bmesh.new()
b.from_mesh(kameez.data)
while len(b.verts.layers.deform):
    b.verts.layers.deform.remove(b.verts.layers.deform[0])
b.to_mesh(kameez.data)
b.free()
kameez.vertex_groups.clear()
copy_weights(kameez)
for v in kameez.data.vertices:
    d = skirt_pos.get(tuple(round(c, 5) for c in v.co))
    if d is None:
        continue
    side, t, ca, u = d
    for g in list(v.groups):
        kameez.vertex_groups[g.group].remove([v.index])
    free = min(1, max(0, (t - 0.02) / 0.22))
    free = free * free * (3 - 2 * free)
    low = min(1, max(0, (t - 0.38) / 0.35))
    lft = min(1, max(0, 0.5 + ca * 0.9))
    for n, w in ((P + "Hips", 1 - free), (f"Skirt{side}L1", free * lft * (1 - low)), (f"Skirt{side}R1", free * (1 - lft) * (1 - low)),
                 (f"Skirt{side}L2", free * lft * low), (f"Skirt{side}R2", free * (1 - lft) * low)):
        if w > 0.001:
            (kameez.vertex_groups.get(n) or kameez.vertex_groups.new(name=n)).add([v.index], w, 'REPLACE')
for bone, ob in trim:
    if bone == "Neck":
        copy_weights(ob)
    elif bone.startswith("Spine"):
        copy_weights(ob)
    else:
        ob.vertex_groups.new(name=P + bone).add(range(len(ob.data.vertices)), 1.0, 'REPLACE')
copy_weights(buttons)


# ------------------------------------------------------------------ UVs in metres for the cloth weave
def planar_uv(ob):
    uv = ob.data.uv_layers.new(name="UVMap") if not ob.data.uv_layers else ob.data.uv_layers.active
    for p in ob.data.polygons:
        n = p.normal
        for li in p.loop_indices:
            c = ob.data.vertices[ob.data.loops[li].vertex_index].co
            uv.data[li].uv = (c.y, c.z) if abs(n.x) > abs(n.y) else (c.x, c.z)


for l in list(kameez.data.uv_layers):
    kameez.data.uv_layers.remove(l)
for ob in [kameez, buttons] + shalwar + [t[1] for t in trim]:
    planar_uv(ob)

# ------------------------------------------------------------------ hide the skin the clothes cover (saves about half the body)
bm = bmesh.new()
bm.from_mesh(body.data)
bm.verts.ensure_lookup_table()


def covered(i):
    d, z = dom[i], V[i][2]
    if not d:
        return True
    if d.startswith(("Spine", "Hips")) or d.endswith(("Shoulder", "Arm")) and "Fore" not in d or d.endswith(("UpLeg", "Leg")):
        return z < neck.z - 0.02 or d.endswith("Leg")
    if d.endswith("ForeArm"):
        s = "Left" if d.startswith("Left") else "Right"
        a, b_ = head(s + "ForeArm"), head(s + "Hand")
        return (Vector(V[i]) - a).dot(b_ - a) / (b_ - a).length_squared < 0.80
    return d.endswith(("Foot", "ToeBase", "Toe_End")) or "Toe" in d


hide = {v.index for v in bm.verts if covered(v.index)}
bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.index in hide], context='VERTS')
bm.to_mesh(body.data)
bm.free()


# ------------------------------------------------------------------ textures
def img_np(path):
    im = bpy.data.images.load(path)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], im.channels)
    if a.shape[2] == 3:
        a = np.dstack([a, np.ones(a.shape[:2], np.float32)])
    bpy.data.images.remove(im)
    return a


def save_np(name, a, size=None):
    h, w = a.shape[:2]
    if size:
        k = max(1, w // size)
        a = a[:h // k * k, :w // k * k].reshape(h // k, k, w // k, k, -1).mean(axis=(1, 3))
        h, w = a.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(np.clip(a, 0, 1).astype(np.float32).ravel())
    im.filepath_raw, im.file_format = os.path.join(TEX, name + ".png"), 'PNG'
    im.save()


def tinted(src, base, spread, name, rgb=(1, 1, 1), size=1024):
    a = img_np(src)
    g = a[..., :3] @ np.array([.3, .59, .11], np.float32)
    m = a[..., 3] > 0.5
    lo, hi = np.percentile(g[m], [2, 98]) if m.any() else (0, 1)
    v = base + spread * np.clip((g - lo) / max(hi - lo, 1e-3), 0, 1)
    save_np(name, np.dstack([v * rgb[0], v * rgb[1], v * rgb[2], a[..., 3]]), size)


def blur(m, r):
    for ax in (0, 1):
        c = np.cumsum(np.pad(m, [(r + 1, r) if i == ax else (0, 0) for i in range(2)], mode='edge'), axis=ax)
        m = (np.take(c, range(2 * r + 1, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
    return m


def beard(p):
    """Light, trimmed stubble: moustache, chin and jaw line. Lips stay bare."""
    x, dy, dz = abs(p[0]), p[1] - nose[1], p[2] - nose[2]
    if -0.052 <= dz <= -0.036 and x < 0.027:
        return 0.0
    w = 0.0
    if -0.032 < dz < -0.022 and x < 0.028 and dy < 0.035:
        w = 0.5
    if -0.108 < dz < -0.052 and x < 0.036 and dy < 0.07:
        w = 0.55
    jaw = -0.085 + (x - 0.03) * 1.25
    if 0.03 <= x < 0.078 and jaw - 0.014 < dz < jaw + 0.014 and dy < 0.10:
        w = max(w, 0.45)
    if x >= 0.064 and -0.03 < dz < 0.02 and 0.075 < dy < 0.105:
        w = max(w, 0.5)
    return w


def skin():
    a = img_np(os.path.join(DATA, "skins/young_caucasian_male/young_lightskinned_male_diffuse.png"))
    H, W = a.shape[:2]
    lit = a[..., :3].max(axis=2) > 0.25
    mean = a[..., :3][lit].mean(axis=0)
    rgb = np.clip(a[..., :3] * (np.array([0.77, 0.575, 0.445], np.float32) / mean), 0, 1)
    me_b, mask = body.data, np.zeros((H, W), np.float32)
    uv = me_b.uv_layers.active.data
    for poly in me_b.polygons:
        ws = [beard(body.matrix_world @ me_b.vertices[i].co) for i in poly.vertices]
        if max(ws) <= 0:
            continue
        us = [uv[li].uv for li in poly.loop_indices]
        for t in range(1, len(us) - 1):
            tri = [(us[k][0] * W, us[k][1] * H, ws[k]) for k in (0, t, t + 1)]
            xs, ys = [q[0] for q in tri], [q[1] for q in tri]
            x0, x1, y0, y1 = int(max(0, min(xs))), int(min(W - 1, max(xs) + 1)), int(max(0, min(ys))), int(min(H - 1, max(ys) + 1))
            if x1 < x0 or y1 < y0:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            d = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
            if abs(d) < 1e-9:
                continue
            l1 = ((ys[1] - ys[2]) * (gx - xs[2]) + (xs[2] - xs[1]) * (gy - ys[2])) / d
            l2 = ((ys[2] - ys[0]) * (gx - xs[2]) + (xs[0] - xs[2]) * (gy - ys[2])) / d
            l3 = 1 - l1 - l2
            ins = (l1 >= -.01) & (l2 >= -.01) & (l3 >= -.01)
            val = l1 * tri[0][2] + l2 * tri[1][2] + l3 * tri[2][2]
            sub = mask[y0:y1 + 1, x0:x1 + 1]
            sub[ins] = np.maximum(sub[ins], val[ins])
    mask = blur(mask, max(2, W // 500))
    hairs = np.random.default_rng(7).random((H, W)).astype(np.float32)
    st = np.clip(mask * (0.45 + 0.8 * hairs), 0, 1)[..., None] * 0.85
    rgb = rgb * (1 - st) + np.array([.05, .038, .03], np.float32) * st
    save_np("Hero_Skin", np.dstack([rgb, np.ones((H, W), np.float32)]), 2048)


def weave():
    """Tiling cotton: soft wrinkles plus a fine weave, as colour and as a normal map (one tile = 0.5 m)."""
    N = 1024
    y, x = np.mgrid[0:N, 0:N] / N * 2 * math.pi
    rng = np.random.default_rng(3)
    h = np.zeros((N, N))
    for _ in range(60):
        fx, fy = rng.integers(-7, 8), rng.integers(-4, 5)
        h += rng.normal() / (2.5 + math.hypot(fx, fy)) * np.sin(fx * x + fy * y + rng.random() * 6.28 + 0.8 * np.sin(x * rng.integers(1, 3) + y))
    h /= np.abs(h).max()
    ridge = 0.5 + 0.5 * np.sin(h * 2.6)          # rounded folds; sharp ridges read as fish scales
    thread = np.sin(x * 128) * np.sin(y * 128)
    hh = ridge * 0.9 + thread * 0.018
    dx = (np.roll(hh, -1, 1) - np.roll(hh, 1, 1)) * N / 60
    dy = (np.roll(hh, -1, 0) - np.roll(hh, 1, 0)) * N / 60
    n = np.dstack([-dx, -dy, np.ones_like(dx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    save_np("Cloth_Normal", np.dstack([n * .5 + .5, np.ones((N, N))]).astype(np.float32))
    c = 0.955 + 0.03 * ridge + 0.012 * thread
    save_np("Cloth", np.dstack([c, c, c * 0.985, np.ones((N, N))]).astype(np.float32), 512)


skin()
weave()
tinted(os.path.join(DATA, "hair", HAIR, HAIR + "_diffuse.png"), 0.012, 0.10, "Hero_Hair", (1.0, 0.93, 0.88))
tinted(os.path.join(DATA, "eyebrows/eyebrow001/eyebrow001.png"), .02, .05, "Hero_Brows", size=512)
tinted(os.path.join(DATA, "eyelashes/eyelashes01/eyelashes01.png"), .01, .03, "Hero_Lashes", size=512)
save_np("Hero_Eyes", img_np(os.path.join(DATA, "eyes/materials/brown_eye.png")), 512)
tinted(os.path.join(DATA, "clothes/shoes05/shoes05_diffuse.png"), .16, .78, "Hero_Shoes")
hn = os.path.join(DATA, "hair", HAIR, HAIR + "_normal.png")
if os.path.exists(hn):
    shutil.copyfile(hn, os.path.join(TEX, "Hero_Hair_Normal.png"))


def material(name, tex=None, alpha=False, color=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree
    bsdf = n.nodes["Principled BSDF"]
    if tex:
        t = n.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(TEX, tex + ".png"), check_existing=True)
        n.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha:
            n.links.new(t.outputs["Alpha"], bsdf.inputs["Alpha"])
    if color:
        m.diffuse_color = (*color, 1)
        bsdf.inputs["Base Color"].default_value = (*color, 1)
    return m


def setmat(ob, m):
    ob.data.materials.clear()
    ob.data.materials.append(m)
    for p in ob.data.polygons:
        p.material_index = 0
        p.use_smooth = True


CLOTH, TRIM = material("Hero_Cloth", "Cloth"), material("Hero_Trim", "Cloth")
setmat(body, material("Hero_Skin", "Hero_Skin"))
for k in parts:
    setmat(parts[k], material("Hero_" + k, "Hero_" + k, k in ("Brows", "Lashes", "Hair")))
for ob in [kameez] + shalwar:
    setmat(ob, CLOTH)
for _, ob in trim:
    setmat(ob, TRIM)
setmat(buttons, material("Hero_Button", color=(.75, .74, .70)))
if parts["Shoes"]:
    print("SHOES tris", len(parts["Shoes"].data.polygons))
solid(kameez, 0.004)


def join(name, obs):
    activate(obs[0])
    for o in obs:
        o.select_set(True)
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    if o.parent != rig:
        o.parent = rig
        o.matrix_parent_inverse = rig.matrix_world.inverted()
    if not any(m.type == 'ARMATURE' for m in o.modifiers):
        o.modifiers.new("Armature", 'ARMATURE').object = rig
    return o


clothes = join("Hero_Clothes", [kameez] + shalwar + [t[1] for t in trim] + [buttons])
body.name = body.data.name = "Hero_Body"
for k, o in parts.items():
    o.name = o.data.name = "Hero_" + k
rig.name = rig.data.name = "Hero"


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def export(path, meshes):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [rig] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                             armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP', colors_type='LINEAR')


hero = [body, clothes] + list(parts.values())
print("BOY tris", {o.name: tris(o) for o in hero}, sum(map(tris, hero)))
export(os.path.join(OUT, "ND_Hero.fbx"), hero)


def preview(path, views):
    scene.render.engine = 'BLENDER_WORKBENCH'
    sh = scene.display.shading
    sh.light, sh.color_type, sh.show_cavity, sh.cavity_type = 'STUDIO', 'TEXTURE', True, 'BOTH'
    scene.render.resolution_x, scene.render.resolution_y = 560, 860
    cd = bpy.data.cameras.new("c")
    cam = bpy.data.objects.new("c", cd)
    scene.collection.objects.link(cam)
    scene.camera = cam
    for i, (loc, look, lens) in enumerate(views):
        cam.location, cd.lens = loc, lens
        cam.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = f"{path}_{i}.png"
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)


if PREVIEW:
    z = nose[2]
    preview(PREVIEW, [((0, -4.3, .95), (0, 0, .88), 50), ((2.6, 3.4, 1.4), (0, 0, .88), 50), ((0.28, -.8, z), (0, 0, z - .02), 60), ((-.75, .55, z + .1), (0, 0, z - .03), 50)])

# ------------------------------------------------------------------ pedestrian: one light mesh, colours in the vertices
def dup(o):
    n = o.copy()
    n.data = o.data.copy()
    scene.collection.objects.link(n)
    return n


npc = []
SK, HR = (.36, .19, .11), (.012, .010, .009)
fz = nose[2]
for o, ratio, fn in ((body, .045, lambda ob, p, c: HR if (abs(c.x) < .03 and -.034 < c.z - fz < -.020 and c.y < nose[1] + .035) else SK),
                     (clothes, .06, lambda ob, p, c: (1, 1, 1)), (parts["Hair"], .13, lambda ob, p, c: HR), (parts["Shoes"], .10, lambda ob, p, c: (.05, .035, .025))):
    n = dup(o)
    m = n.modifiers.new("dec", 'DECIMATE')
    m.ratio = ratio
    activate(n)
    bpy.ops.object.modifier_move_to_index(modifier="dec", index=0)
    bpy.ops.object.modifier_apply(modifier="dec")
    npc.append((n, fn))
VS, FS, CS, WS = [], [], [], []
for o, fn in npc:                                      # merged by hand: join() crashes on these attribute sets
    base, names = len(VS), {g.index: g.name for g in o.vertex_groups}
    VS += [o.matrix_world @ v.co for v in o.data.vertices]
    WS += [[(names[g.group], g.weight) for g in v.groups if (names.get(g.group) or "") in rig.data.bones] for v in o.data.vertices]
    for p in o.data.polygons:
        FS.append([base + i for i in p.vertices])
        CS += [(*fn(o, p, o.data.vertices[i].co), 1.0) for i in p.vertices]
me = bpy.data.meshes.new("Npc")
me.from_pydata(VS, [], FS)
ca = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
ca.data.foreach_set("color", [c for q in CS for c in q])
me.uv_layers.new(name="UVMap")
ped = bpy.data.objects.new("Npc", me)
scene.collection.objects.link(ped)
for i, ws in enumerate(WS):
    for n, w in ws:
        (ped.vertex_groups.get(n) or ped.vertex_groups.new(name=n)).add([i], w, 'REPLACE')
ped.parent = rig
ped.matrix_parent_inverse = rig.matrix_world.inverted()
ped.modifiers.new("Armature", 'ARMATURE').object = rig
setmat(ped, material("Npc"))
print("NPC tris", tris(ped))
export(os.path.join(OUT, "ND_Npc.fbx"), [ped])
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Blender", "ND_Hero.blend"), compress=True)
for o in (body, clothes, ped):                       # every weight must name a real bone
    bad = sum(g.group >= len(o.vertex_groups) for v in o.data.vertices for g in v.groups)
    loose = sum(abs(sum(g.weight for g in v.groups) - 1) > .02 for v in o.data.vertices)
    print("BOY weights", o.name, "bad", bad, "not summing to 1:", loose, "of", len(o.data.vertices))
print("BOY done")
