"""NEON DASH: KARACHI RUN - the user's own character (ShalwarKameez_Male_v8.blend) as the hero.
Keeps his shape, face and textures. Gives him the bone names of ND_Hero.blend, so every clip, coat and tool of the game fits,
hangs the kameez on the swinging panels (Kameez.cs), parts cloth from skin for the shop's colours, and fits both coats to his build.
  blender --background --factory-startup Blender/ND_Hero.blend --python Blender/real_hero.py -- <character.blend> <project>
Neither blend file is changed."""
import bpy, bmesh, os, shutil, sys
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

SRC, PROJECT = sys.argv[sys.argv.index("--") + 1:][:2]
CHAR = os.path.join(PROJECT, "Assets/NeonDash/Art/Characters/Hero")
TEX = os.path.join(CHAR, "Textures")
P = "mixamorig:"
rig = bpy.data.objects["Hero"]
for o in list(bpy.data.objects):
    if o != rig:
        bpy.data.objects.remove(o)

with bpy.data.libraries.load(SRC) as (src, dst):
    dst.objects = ["Bip01", "Character", "Hair", "Shoes"]
bip, char, hair, shoes = dst.objects
for o in dst.objects:
    bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.update()

# ------------------------------------------------------------------ bones
NAMES = {"Pelvis": "Hips", "Spine": "Spine", "Spine1": "Spine1", "Spine2": "Spine2", "Neck": "Neck", "Head": "Head", "MJaw": "Jaw"}
for s, S in (("L", "Left"), ("R", "Right")):
    for a, b in (("Clavicle", "Shoulder"), ("UpperArm", "Arm"), ("Forearm", "ForeArm"), ("Hand", "Hand"), ("Thigh", "UpLeg"), ("Calf", "Leg"), ("Foot", "Foot"), ("Toe0", "ToeBase")):
        NAMES[f"{s} {a}"] = S + b
    for i, f in enumerate(("Thumb", "Index", "Middle", "Ring", "Pinky")):
        for k, j in enumerate(("", "1", "2")):
            NAMES[f"{s} Finger{i}{j}"] = f"{S}Hand{f}{k + 1}"
    NAMES[f"{s}Eye"] = S + "Eye"
    NAMES[f"{s}EyeBlinkTop"] = S + "OrbicularisTop"
    NAMES[f"{s}EyeBlinkBottom"] = S + "OrbicularisBottom"
JAW = ("MBottomLip", "MTongue", "LMouthBottom", "RMouthBottom")      # everything else on the face stays with the head


def game_name(g):
    n = g.replace("Bip01 ", "")
    return P + (NAMES.get(n) or ("Jaw" if n in JAW else "Head"))


raw = lambda n: bip.matrix_world @ bip.data.bones["Bip01 " + n].head_local


# ------------------------------------------------------------------ build: taller, broad in the shoulders, strong arms
TALL = 1.055            # the head keeps its size, so he looks taller and not just bigger
BROAD, DEEP, WAIST_IN = .10, .10, .11
BICEPS, FOREARM, ELBOW = .42, .20, .17      # the elbow is drawn in, or strong arms look like wide sleeves
NECK, SPINE_Y = raw("Neck"), raw("Spine2").y
LIMB = {s: (raw(s + " UpperArm"), raw(s + " Forearm"), raw(s + " Hand")) for s in "LR"}


def bump(x, a, b, c):
    """0 at a, 1 at b, 0 at c."""
    t = max(0.0, min(1.0, (x - a) / (b - a) if x < b else (c - x) / (c - b)))
    return t * t * (3 - 2 * t)


def build(p, upper=0, fore=0, hand=0, head=0):
    """The source body's point p, with the weights of its arm and head, on the stronger build."""
    q, side = p.copy(), 1 if p.x > 0 else -1
    a, b, c = LIMB["L" if p.x > 0 else "R"]
    for w, s, e, k, prof in ((upper, a, b, BICEPS, (-.15, .48, .88)), (upper, a, b, -ELBOW, (.66, 1.0, 1.3)), (fore, b, c, -ELBOW, (-.3, .0, .34)), (fore, b, c, FOREARM, (.12, .42, .95))):
        d = e - s
        t = (p - s).dot(d) / d.length_squared
        q += w * k * bump(t, *prof) * (p - (s + d * t))
    arm_ = min(1, upper + fore + hand)
    chest, waist = bump(p.z, 1.06, 1.38, 1.53), bump(p.z, .74, 1.05, 1.27)
    trunk = (1 - arm_) * (1 - head)
    q.x += trunk * p.x * (BROAD * chest - WAIST_IN * waist) + arm_ * side * abs(a.x) * BROAD * bump(a.z, 1.06, 1.38, 1.53)
    q.y += trunk * (p.y - SPINE_Y) * DEEP * chest
    return NECK * TALL * head + (q - NECK) * head + q * TALL * (1 - head) if head else q * TALL


def joint_at(n):
    return build(raw(n), upper=n.endswith("UpperArm"), fore=n.endswith("Forearm"), hand=n[2:6] in ("Hand", "Fing"), head=NAMES.get(n, "") not in BELOW)


BELOW = {v for k, v in NAMES.items() if v not in ("Head", "Jaw") and "Eye" not in v and "Orbicularis" not in v}
at = joint_at
for o in (char, hair, shoes):
    names, world, back = [g.name for g in o.vertex_groups], o.matrix_world.copy(), o.matrix_world.inverted()
    for v in o.data.vertices:
        w = dict(upper=0, fore=0, hand=0, head=0)
        for g in v.groups:
            n = names[g.group].replace("Bip01 ", "")
            k = "upper" if "UpperArm" in n else "fore" if "Forearm" in n else "hand" if "Hand" in n or "Finger" in n else "head" if NAMES.get(n) not in BELOW else None
            if k:
                w[k] += g.weight
        v.co = back @ build(world @ v.co, **w)
    o.data.update()
joint = {P + g: at(b) for b, g in NAMES.items()}
for S in ("Left", "Right"):                       # lids turn round the middle of the eye
    joint[P + S + "OrbicularisTop"] = joint[P + S + "OrbicularisBottom"] = joint[P + S + "Eye"]
old = {b.name: b.head_local.copy() for b in rig.data.bones}
missing = [n for n in joint if n not in old]
assert not missing, missing

M = char.matrix_world
pos = np.array([M @ v.co for v in char.data.vertices])
shal = np.array([a.value for a in char.data.attributes["shal"].data]) > .5
gname = [g.name for g in char.vertex_groups]
arm = np.array([sum(g.weight for g in v.groups if any(k in gname[g.group] for k in ("Hand", "Finger", "arm", "Arm"))) for v in char.data.vertices])
kam = ~shal & (arm < .3) & (pos[:, 2] < 1.3)
HEM = pos[kam, 2].min()
WAIST = joint[P + "Hips"].z + .075
low = kam & (pos[:, 2] < WAIST)
CY = (pos[low, 1].min() + pos[low, 1].max()) / 2
print("REAL hem", round(HEM, 3), "waist", round(WAIST, 3), "middle", round(CY, 3))

bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = rig.data.edit_bones
for b in eb:
    b.use_connect = False
# moved only, never turned: the game measures his hips against their old directions
shift = {n: joint[n] - old[n] for n in joint}
for b in eb:
    if b.name in shift:
        b.head, b.tail = b.head + shift[b.name], b.tail + shift[b.name]
    elif "Breast" in b.name:
        b.head, b.tail = b.head + shift[P + "Spine2"], b.tail + shift[P + "Spine2"]
    elif "Buttock" in b.name:
        d = shift[P + ("Left" if "Left" in b.name else "Right") + "UpLeg"]
        b.head, b.tail = b.head + d, b.tail + d
mid = (WAIST + HEM) / 2
for sd, y in (("F", pos[low, 1].min() + .05), ("B", pos[low, 1].max() - .05)):
    for lr, x in (("L", .075), ("R", -.075)):
        a, c = eb[f"Skirt{sd}{lr}1"], eb[f"Skirt{sd}{lr}2"]
        a.head, a.tail, c.head, c.tail = (x, y, WAIST), (x, y, mid), (x, y, mid), (x, y, HEM)
lips, brow = (at("MUpperLip") + at("MBottomLip")) / 2, at("MMiddleEyebrow")
for n, p in (("MarkMouth", (at("LMouthCorner") + at("RMouthCorner")) / 2), ("MarkBrow", brow)):
    b = eb.new(n)
    b.head, b.tail, b.parent = (0, lips.y if n == "MarkMouth" else p.y, p.z), (0, p.y - .05, p.z), eb[P + "Head"]
bpy.ops.object.mode_set(mode='OBJECT')


# ------------------------------------------------------------------ meshes
def smooth01(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def skirt(p):
    """How far a point of the kameez hangs free, and on which panels."""
    t = (WAIST - p.z) / (WAIST - HEM)
    free, lo = smooth01(.02, .30, t), smooth01(.36, .72, t)
    left = smooth01(-.085, .085, p.x)
    wide = .09 if p.z > SLIT else .004            # sewn together above the slit
    front = 1 - smooth01(-wide, wide, p.y - CY)
    return free, {f"Skirt{sd}{lr}{i}": f * l * k for sd, f in (("F", front), ("B", 1 - front)) for lr, l in (("L", left), ("R", 1 - left)) for i, k in ((1, 1 - lo), (2, lo))}


SLIT = HEM + .16


def close_uppers(b):
    """The model's shoe uppers are open tunnels: an arch-shaped gap at the toe and another at the heel,
    with the sole and the lining showing through. Each is closed with a slightly domed cap. Then the lower
    edge is tucked inside the rim of the sole: they lay within a millimetre and cut through each other."""
    uv, left, caps = b.loops.layers.uv.active, set(b.verts), 0
    uppers, soles = [], []
    dl = b.verts.layers.deform.verify()
    while left:
        isl, todo = set(), [left.pop()]
        while todo:
            v = todo.pop()
            isl.add(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w in left:
                    left.discard(w)
                    todo.append(w)
        if len(isl) == 231:
            soles += [v.co.copy() for v in isl]
        if len(isl) != 875:                       # an upper; the sole, sock and laces are whole
            continue
        uppers.append((isl, mid := sum((v.co for v in isl), Vector()) / len(isl)))
        u = {v: v.link_loops[0][uv].uv.x for v in isl}
        for end in (min(u.values()), max(u.values())):
            arch = sorted((v for v in u if abs(u[v] - end) < 1e-4), key=lambda v: v.link_loops[0][uv].uv.y)
            n = len(arch)
            assert n == 25 and all(v.is_boundary for v in arch), "the shoe has changed"
            tex = {v: v.link_loops[0][uv].uv.copy() for v in arch}
            out = sum((v.co for v in arch), Vector()) / n - mid
            out.z = 0
            out.normalize()
            wide = (arch[0].co - arch[-1].co).length
            rows = []
            for l, r in zip(arch[:n // 2], arch[:n // 2:-1]):
                gap = (l.co - r.co).length
                c = b.verts.new((l.co + r.co) / 2 + out * .16 * gap * min(1, gap / wide))
                for g, w in l[dl].items():
                    c[dl][g] = w
                tex[c] = (tex[l] + tex[r]) / 2
                isl.add(c)
                rows.append((l, c, r))
            top = arch[n // 2]
            quads = [q for (a, c, d), (e, f, g) in zip(rows, rows[1:]) for q in ((a, c, f, e), (c, d, g, f))]
            quads += [(rows[-1][0], rows[-1][1], top), (rows[-1][1], rows[-1][2], top)]
            for q in quads:
                for lp in b.faces.new(q).loops:
                    lp[uv].uv = tex[lp.vert]
            caps += 1
    assert caps == 4 and soles, caps
    for isl, mid in uppers:
        for v in isl:
            rim = max((s.z for s in soles if (s - v.co).xy.length < .025), default=-1)
            inward = (mid - v.co).xy.normalized() * .004 * min(1, max(0, (rim + .014 - v.co.z) / .012))
            v.co.xy += inward


def part(name, src, faces, mats, cloth=False, outward=False):
    """Faces of a source mesh as a new mesh in the room's own space, with the game's bones."""
    b = bmesh.new()
    b.from_mesh(src.data)
    b.faces.ensure_lookup_table()
    keep = set(faces)
    bmesh.ops.delete(b, geom=[f for f in b.faces if f.index not in keep], context='FACES')
    b.transform(src.matrix_world)
    if outward:
        close_uppers(b)
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
    dl = b.verts.layers.deform.verify()
    ls = b.verts.layers.float.get("shal")
    if cloth:
        es = {e for f in b.faces if all(v[ls] < .5 for v in f.verts) and min(v.co.z for v in f.verts) < WAIST + .02 and all(armw(src, dl, v) < .3 for v in f.verts) for e in f.edges}
        bmesh.ops.subdivide_edges(b, edges=list(es), cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 4])
    names = [g.name for g in src.vertex_groups]
    weights = []
    for v in b.verts:
        acc = {}
        for g, w in v[dl].items():
            n = game_name(names[g])
            acc[n] = acc.get(n, 0) + w
        if cloth and v[ls] < .5 and v.co.z < WAIST and armw(src, dl, v) < .3:
            free, panels = skirt(v.co)
            base = {}
            for n, w in acc.items():
                n = P + "Hips" if n.endswith(("UpLeg", "Leg")) else n
                base[n] = base.get(n, 0) + w
            acc = {n: w * (1 - free) for n, w in base.items()}
            for n, w in panels.items():
                acc[n] = w * free
        top = sorted(acc.items(), key=lambda t: -t[1])[:4]
        s = sum(w for _, w in top) or 1
        weights.append([(n, w / s) for n, w in top if w / s > .002])
    for f in b.faces:
        f.material_index, f.smooth = (f.material_index if len(mats) > 1 else 0), True
    b.verts.layers.deform.remove(dl)              # the old weights, under the old numbers
    me = bpy.data.meshes.new(name)
    b.to_mesh(me)
    b.free()
    for a in [a.name for a in me.attributes if a.name in ("shal", "orig", "Attribute")]:
        me.attributes.remove(me.attributes[a])
    if me.uv_layers:
        me.uv_layers[0].name = "UVMap"
    o = bpy.data.objects.new(name, me)
    for m in mats:
        me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    for i, ws in enumerate(weights):
        for n, w in ws:
            (o.vertex_groups.get(n) or o.vertex_groups.new(name=n)).add([i], w, 'REPLACE')
    bpy.context.scene.collection.objects.link(o)
    o.parent = rig
    o.modifiers.new("Armature", 'ARMATURE').object = rig
    print("REAL", name, len(me.vertices), "v", sum(len(p.vertices) - 2 for p in me.polygons), "tris, unweighted", sum(not w for w in weights))
    return o


def armw(src, dl, v):
    return sum(w for g, w in v[dl].items() if any(k in src.vertex_groups[g].name for k in ("Hand", "Finger", "arm", "Arm")))


def texture(image):
    w, h = image.size
    a = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(h, w, 4)


img = texture(bpy.data.images["v7_body_color"])
uv = char.data.uv_layers[0].data
cloth, skin, head, eyes, bridge = [], [], [], [], 0
for p in char.data.polygons:
    if p.material_index == 1:
        head.append(p.index)
    elif p.material_index == 2:
        eyes.append(p.index)
    else:
        s = {bool(shal[v]) for v in p.vertices}
        if len(s) == 2:                           # the lid between hem and shalwar would stretch when the kameez swings
            bridge += 1
            continue
        c = sum((Vector(uv[l].uv) for l in p.loop_indices), Vector((0, 0))) / len(p.loop_indices)
        r, g, b = img[int(c.y % 1 * img.shape[0]) % img.shape[0], int(c.x % 1 * img.shape[1]) % img.shape[1], :3]
        bare = arm[list(p.vertices)].mean() > .8 and (r > 1.42 * b or max(arm_hand := [sum(g_.weight for g_ in char.data.vertices[v].groups if any(k in gname[g_.group] for k in ("Hand", "Finger"))) for v in p.vertices]) > .5)
        (skin if bare else cloth).append(p.index)
print("REAL faces cloth", len(cloth), "skin", len(skin), "head", len(head), "eyes", len(eyes), "lid left out", bridge)

clothes = part("Hero_Clothes", char, cloth, ["Hero_ClothReal"], True)
hands = part("Hero_Hands", char, skin, ["Hero_HandsReal"])
body = part("Hero_Body", char, head, ["Hero_HeadReal"])
part("Hero_Eyes", char, eyes, ["Hero_EyesReal"])
part("Hero_Hair", hair, range(len(hair.data.polygons)), ["Hero_HairReal"])
part("Hero_Shoes", shoes, range(len(shoes.data.polygons)), ["Hero_ShoesReal"], outward=True)
hero = [o for o in bpy.data.objects if o.name.startswith("Hero_") and o.type == 'MESH']


def export(path, obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in [rig] + obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                             armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP', colors_type='LINEAR')


export(os.path.join(CHAR, "ND_Hero_Real.fbx"), hero)

# ------------------------------------------------------------------ coats: carried over bone by bone from the first hero
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=os.path.join(CHAR, "ND_Coats.fbx"))
new = [o for o in bpy.data.objects if o not in before]
now = {b.name: b.head_local.copy() for b in rig.data.bones}
# trunk and skirt by height, so that nothing overlaps at the waist; the arms turn and stretch with their bones
STEPS = [(old["SkirtFL2"].z * 2 - old["SkirtFL1"].z, HEM), (old["SkirtFL2"].z, mid), (old["SkirtFL1"].z, WAIST)] + [(old[P + n].z, now[P + n].z) for n in ("LeftArm", "Neck", "Head")]
BACK = [(old["SkirtFL1"].z, CY - (old["SkirtFL1"].y + old["SkirtBL1"].y) / 2), (old[P + "LeftArm"].z, now[P + "LeftArm"].y - old[P + "LeftArm"].y), (old[P + "Neck"].z, now[P + "Neck"].y - old[P + "Neck"].y)]
carry = {}
for S in ("Left", "Right"):
    for n, k in (("Arm", "ForeArm"), ("ForeArm", "Hand")):
        a, b = old[P + S + k] - old[P + S + n], now[P + S + k] - now[P + S + n]
        d = a.normalized()
        stretch = Matrix.Identity(3) + (b.length / a.length - 1) * Matrix([[d[i] * d[j] for j in range(3)] for i in range(3)])
        carry[P + S + n] = a.rotation_difference(b).to_matrix() @ stretch
    carry[P + S + "Hand"] = carry[P + S + "ForeArm"]


def carried(n, p):
    if n in carry:
        return now[n] + carry[n] @ (p - old[n])
    return Vector((p.x, p.y + float(np.interp(p.z, *zip(*BACK))), float(np.interp(p.z, *zip(*STEPS))) + min(0, p.z - STEPS[0][0])))


# the outside of the kameez only: the shalwar underneath would push the coat the wrong way
tree = BVHTree.FromPolygons([Vector(p) for p in pos], [tuple(char.data.polygons[i].vertices) for i in cloth if not shal[list(char.data.polygons[i].vertices)].any()])
coats = []
for o in new:
    if o.type != 'MESH':
        continue
    me, names = o.data, [g.name for g in o.vertex_groups]
    me.transform(o.matrix_world)
    me.update()
    moved = []
    for v in me.vertices:
        q, tot = Vector(), 0
        for g in v.groups:
            n = names[g.group]
            q += g.weight * carried(n, v.co)
            tot += g.weight
        moved.append(q / tot)
    for v, q in zip(me.vertices, moved):
        v.co = q
    me.update()
    # he is broader here and there: let the coat out until it clears his kameez, evenly with its neighbours
    near = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        near[a].append(b)
        near[b].append(a)
    worst = 0
    for turn in range(4):
        push = []
        for v in me.vertices:
            loc, n, _, dist = tree.find_nearest(v.co, .09)
            d = (v.co - loc).dot(n) if loc else 1
            need = max(0, .010 - d) if loc and dist < .09 and n.dot(v.normal) > -.2 else 0
            if turn == 0:
                worst = max(worst, need)
            push.append(n * need if need else Vector())
        for _ in range(5):
            push = [max((p, sum((push[j] for j in near[i]), Vector()) / max(1, len(near[i])) * .95), key=lambda t: t.length) for i, p in enumerate(push)]
        for v, p in zip(me.vertices, push):
            v.co += p
        me.update()
    o.name = o.name.split(".")[0]
    o.parent, o.matrix_world = None, Matrix.Identity(4)
    o.parent = rig
    o.matrix_parent_inverse = Matrix.Identity(4)
    for m in list(o.modifiers):
        o.modifiers.remove(m)
    o.modifiers.new("Armature", 'ARMATURE').object = rig
    for s in o.material_slots:
        s.material = bpy.data.materials.get(s.material.name.split(".")[0]) or s.material
    coats.append(o)
    print("REAL", o.name, len(me.vertices), [m.name for m in me.materials], "let out at most", round(worst, 3))
export(os.path.join(CHAR, "ND_Coats_Real.fbx"), coats)

# ------------------------------------------------------------------ textures
folder = os.path.dirname(bpy.path.abspath(bpy.data.images["v7_body_color"].filepath, library=None))


def save(name, a):
    h, w = a.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw, im.file_format = os.path.join(TEX, name + ".png"), 'PNG'
    im.save()


for a, b in (("v7_body_color", "Real_Body"), ("v7_body_normal", "Real_Body_Normal"), ("v8_head_normal", "Real_Head_Normal"),
             ("v6_hair_cards", "Real_Hair"), ("v7_shoe_color", "Real_Shoes"), ("v7_shoe_normal", "Real_Shoes_Normal")):
    shutil.copyfile(os.path.join(folder, a + ".png"), os.path.join(TEX, b + ".png"))
# from the game's distance single hairs melt into grey-brown: stronger hairs, a little deeper (the rough parts of the face are its hair)
def blur(a, r, n):
    for _ in range(n):
        a = (a + np.roll(a, r, 0) + np.roll(a, -r, 0) + np.roll(a, r, 1) + np.roll(a, -r, 1)) / 5
    return a


rough, face = texture(bpy.data.images["v8_head_rough"])[..., 0], texture(bpy.data.images["v8_head_color"]).copy()
hairy = blur(np.clip((rough - .655) / .05, 0, 1), 2, 3)[..., None]
rgb = face[..., :3]
soft = np.dstack([blur(rgb[..., i], 4, 4) for i in range(3)])
strong = np.clip(soft * .86 + (rgb - soft) * 1.7, .012, 1)
face[..., :3] = rgb * (1 - hairy) + strong * hairy
save("Real_Head", face)
r = rough[::2, ::2]
save("Real_Head_Mask", np.dstack([1 - r, np.ones_like(r), np.full_like(r, .25), np.ones_like(r)]))
save("Real_Hands_Mask", np.tile(np.array([.36, 1, .25, 1], np.float32), (8, 8, 1)))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Builds", "real_hero_check.blend"), copy=True)
print("REAL done")
