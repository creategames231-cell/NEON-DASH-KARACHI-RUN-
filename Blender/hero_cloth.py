"""NEON DASH: KARACHI RUN - real folds for the hero's white shalwar kameez, and a warmer, less smooth skin for the policeman.
The cut and the colour of the clothes stay exactly as karachi_boy.py made them; only their picture layout and the relief are new.
Run after karachi_boy.py / karachi_police.py:
  blender --background --factory-startup Blender/ND_Hero.blend --python Blender/hero_cloth.py -- <project dir>
Writes ND_Hero.fbx, Hero_Folds.png, Hero_Folds_Normal.png and Police_Face*.png."""
import os, sys
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "pedestrians.py"), encoding="utf-8").read()
exec(_src[:_src.index("FACE_UV, HAND_UV")])                          # helpers: raster, bleed, step, bell, noise, read, shaded
POLICE = os.path.join(PROJECT, "Assets/NeonDash/Art/Characters/Police/Textures")
bone = lambda n: np.array(rig.matrix_world @ rig.data.bones[P + n].head_local)


def save(folder, name, img):
    h, w = img.shape[:2]
    im = bpy.data.images.new(name, w, h)
    im.colorspace_settings.name = 'Non-Color'                        # write the numbers as they are
    im.pixels.foreach_set(np.dstack([np.clip(img, 0, 1), np.ones((h, w))]).astype(np.float32).ravel())
    im.filepath_raw, im.file_format = os.path.join(folder, name + ".png"), 'PNG'
    im.save()


def relief(h, ok, mm):
    """Normal map of a height field; mm: size of a texel, same unit as h."""
    q = np.where(ok, h, np.nan)
    out = []
    for ax in (1, 0):
        a, b = np.roll(q, -1, ax) - q, q - np.roll(q, 1, ax)
        g = np.where(np.isnan(a), b, np.where(np.isnan(b), a, (a + b) / 2))
        out.append(-np.nan_to_num(g) / mm)
    n = np.dstack(out + [np.ones_like(h)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) * .5 + .5


# ------------------------------------------------------------------ the hero's clothes
S = 2048
o = D["Hero_Clothes"]
bpy.ops.object.select_all(action='DESELECT')
o.hide_set(False)
o.select_set(True)
bpy.context.view_layer.objects.active = o
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(75), island_margin=.003, area_weight=.3)
bpy.ops.object.mode_set(mode='OBJECT')
p = read(o)
arm = np.array([sum(w for n, w in ws if n.endswith(("Arm", "ForeArm", "Hand"))) for ws in p.w])
leg = np.array([sum(w for n, w in ws if "Leg" in n or "Foot" in n) for ws in p.w])
att, ok = raster(p.uv, np.concatenate([p.v, arm[:, None], leg[:, None]], 1)[p.f], S, S)
X, Y, Z, ARM, LEG = (att[..., i].astype(np.float64) for i in range(5))
s_, e_, w_ = bone("LeftArm"), bone("LeftForeArm"), bone("LeftHand")
ax = (w_ - s_) / np.linalg.norm(w_ - s_)
along = (np.stack([np.abs(X), Y, Z], -1) - s_) @ ax
elbow, wrist = float((e_ - s_) @ ax), float((w_ - s_) @ ax)
hip, knee, foot = bone("LeftUpLeg"), bone("LeftLeg"), bone("LeftFoot")
side = np.sign(X)
th = np.arctan2(X, -(Y + .02))
thl = np.arctan2(np.abs(X) - np.interp(Z, [foot[2], hip[2]], [foot[0], hip[0]]), -(Y + .01))


def folds(a, b, ks, seed):
    """Rounded ridges with narrow valleys, wandering as they run. a: across the folds, b: along them."""
    r = np.random.default_rng(seed)
    out = 0
    for k in ks:
        f = k * a + r.uniform(0, 6.3) + 1.1 * np.sin(b * r.uniform(4, 8) + r.uniform(0, 6.3)) + .5 * np.sin(b * r.uniform(12, 18) + r.uniform(0, 6.3))
        swell = .55 + .45 * np.sin(b * r.uniform(3, 9) + a * r.integers(1, 4) + r.uniform(0, 6.3))        # folds come and go
        out = out + (np.sqrt(np.abs(np.sin(f / 2)) + .02) - .75) * swell / k ** .5
    return out


low = step(1.12, .90, Z)
drape = folds(th, Z, (6, 10, 15), 1)
chest = folds(Z * 26 - np.abs(X) * 34, X * 5, (1, 1.8), 2)                 # from the armpits down to the middle
waist = folds(Z * 40 + 2 * np.sin(th * 2), th, (1, 1.7), 3) * bell((Z - 1.07) ** 2, .07)
torso = drape * (.25 + .75 * low) * 2.2 + chest * .8 * (1 - low) * step(.05, .13, np.abs(X)) + waist * .55
sleeve = folds(along * 60 + side * .5, th * .6 + side, (1, 1.9), 4) * (.30 + bell((along - elbow) ** 2, .06) + .8 * bell((along - wrist + .05) ** 2, .035))
legs = folds(thl + side * 2, Z, (5, 8, 13), 5) * 1.7 + folds(Z * 48 + side, thl * .7, (1, 1.8), 6) * (.25 + .7 * bell((Z - knee[2]) ** 2, .07) + .9 * step(.32, .16, Z)) * .8
arm_, leg_ = step(.3, .7, ARM), step(.35, .65, LEG)
h = (arm_ * sleeve * 1.1 + (1 - arm_) * (leg_ * legs + (1 - leg_) * torso)) * 4.2                      # millimetres
h = np.where(ok, h, 0)
e = [np.linalg.norm(p.v[p.f[:, i]] - p.v[p.f[:, j]], axis=1) for i, j in ((0, 1), (1, 2))]
u = [np.linalg.norm(p.uv[:, i] - p.uv[:, j], axis=1) * S for i, j in ((0, 1), (1, 2))]
mm = float(np.median(np.concatenate(e) / np.maximum(np.concatenate(u), 1e-6)) * 1000)
print("CLOTH mm per texel %.2f  filled %.2f  height %.1f..%.1f" % (mm, ok.mean(), h.min(), h.max()))
nm = relief(h, ok, mm)
valley = np.clip((np.percentile(h[ok], 45) - h) / 4, 0, 1)
shade = 1 - .13 * valley + .010 * noise(S, S, 0, 1) + .010 * noise(S, S, 1, 0)
grey = np.repeat(np.clip(shade * .97, 0, 1)[..., None], 3, 2) * (1, 1, .992)
save(os.path.join(CHAR, "Textures"), "Hero_Folds", bleed(grey, ok, 6))
save(os.path.join(CHAR, "Textures"), "Hero_Folds_Normal", bleed(nm, ok, 6))
bpy.ops.object.select_all(action='DESELECT')
for n in ("Hero", "Hero_Body", "Hero_Clothes", "Hero_Eyes", "Hero_Brows", "Hero_Lashes", "Hero_Hair", "Hero_Shoes"):
    D[n].hide_set(False)
    D[n].select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=os.path.join(CHAR, "ND_Hero.fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='Z', axis_up='Y', mesh_smooth_type='OFF', use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
                         armature_nodetype='NULL', primary_bone_axis='Y', secondary_bone_axis='X', path_mode='STRIP', colors_type='LINEAR')

# ------------------------------------------------------------------ the policeman's skin: same face, sun-browned, with pores
im = bpy.data.images.load(os.path.join(POLICE, "Police_Skin.png"))
a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
im.pixels.foreach_get(a)
a = a.reshape(im.size[1], im.size[0], 4)[..., :3].astype(np.float64)
a = a.repeat(2, 0).repeat(2, 1)
a = smooth(a, 1)
lum = a @ (.3, .59, .11)
skin = step(.36, .56, lum)
calm = smooth(lum, 24)
detail = np.clip(lum - calm, -.2, .2) * skin
tone = a / np.array((.785, .706, .553))                              # the picture's own pale yellow becomes 1
tone = 1 + (tone - 1) * (1.15, 1.0, .75)
blot = .5 * noise(S, S, 40, 40) + .5 * noise(S, S, 14, 14)
rgb = tone * np.array((.690, .505, .390)) * (1 + .022 * blot[..., None] * (.4, 1, 1.1)) * (1 + .7 * detail[..., None]) * (1 + .014 * noise(S, S, 2, 2))[..., None]
rgb = a * .92 * (1 - skin[..., None]) + rgb * skin[..., None]
pore = np.clip(noise(S, S, 2, 2) - .9, 0, 2)
hmm = -.030 * pore * skin + .016 * noise(S, S, 5, 5) * skin + np.clip(detail * 2.2, -.16, .16) + (1 - skin) * .035 * noise(S, S, 0, 3)
save(POLICE, "Police_Face", rgb)
save(POLICE, "Police_Face_Normal", relief(hmm, np.ones((S, S), bool), .42))
warm = step(1.03, 1.18, tone[..., 0] / np.maximum(tone[..., 1], .01)) * skin
save(POLICE, "Police_Face_Mask", np.dstack([.42 - .16 * (1 - skin) + .02 * blot, np.clip(1 + detail * 1.5, .7, 1), np.clip(warm * .6, 0, .6)]))
print("CLOTH done")
