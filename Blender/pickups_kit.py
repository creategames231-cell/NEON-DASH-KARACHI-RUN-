"""NEON DASH: KARACHI RUN - coin and power-up models.
Run: blender --background --factory-startup --python Blender/pickups_kit.py -- <project dir> [preview prefix]
Writes ND_Pickups.fbx. Uses the drawing helpers of karachi_kit.py. Everything is centred on its own middle and faces -z."""
import os, sys
_src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "karachi_kit.py"), encoding="utf8").read()
exec(_src[:_src.index("# ================================================================= street")])
exec(_src[_src.index("def simple(name, fn"):_src.index("def barrier(p)")])
exec(_src[_src.index("def export(objs, fname)"):_src.index("bpy.ops.wm.read_factory_settings")])
bpy.ops.wm.read_factory_settings(use_empty=True)
GOLD, GOLD2, PINK = lin(0xFFC52E), lin(0xD98A0B), lin(0xE11D74)
C = lambda n, r, z, x0=0, y0=0, off=0: [(x0 + r * math.cos(off + 2 * math.pi * i / n), y0 + r * math.sin(off + 2 * math.pi * i / n), z) for i in range(n)]


def disc(p, r, z0, z1, m, col, n=20, x0=0, y0=0, off=0, side=None):
    a, b = C(n, r, z0, x0, y0, off), C(n, r, z1, x0, y0, off)
    for i in range(n):
        j = (i + 1) % n
        q = [a[i], a[j], b[j], b[i]]
        p.poly(q, m, side or col, ((a[i][0] + a[j][0]) / 2 - x0, (a[i][1] + a[j][1]) / 2 - y0, 0), smooth=True)
    p.poly(a, m, col, (0, 0, z0 - z1))
    p.poly(b, m, col, (0, 0, z1 - z0))


def plate(p, pts, z, t, m, col, face):
    """A flat fan-shaped emblem (convex around its first point)."""
    for i in range(1, len(pts) - 1):
        p.poly([(*pts[0], z), (*pts[i], z), (*pts[i + 1], z)], m, col, (0, 0, face))


def coin(p):
    disc(p, .30, -.035, .035, "K_Gloss", GOLD, 18, side=GOLD2)
    for f in (-1, 1):
        z = f * .036
        ring = [C(18, .30, z), C(18, .245, z + f * .018)]
        for i in range(18):
            j = (i + 1) % 18
            p.poly([ring[0][i], ring[0][j], ring[1][j], ring[1][i]], "K_Gloss", GOLD, (0, 0, f))
        z2 = z + f * .004
        p.poly(C(18, .245, z2 + f * .0), "K_Gloss", GOLD2, (0, 0, f))
        # crescent and star
        out = [(.15 * math.cos(a) - .03, .15 * math.sin(a)) for a in [math.radians(50 + 280 * i / 12) for i in range(13)]]
        inn = [(.125 * math.cos(a) + .02, .125 * math.sin(a)) for a in [math.radians(56 + 268 * i / 12) for i in range(13)]]
        for i in range(12):
            p.poly([(*out[i], z2 + f * .012), (*out[i + 1], z2 + f * .012), (*inn[i + 1], z2 + f * .012), (*inn[i], z2 + f * .012)], "K_Gloss", lin(0xFFF0A0), (0, 0, f))
        star = [(.085 + (.062 if k % 2 == 0 else .026) * math.cos(math.pi / 2 + k * math.pi / 5), .03 + (.062 if k % 2 == 0 else .026) * math.sin(math.pi / 2 + k * math.pi / 5)) for k in range(10)]
        for k in range(10):
            p.poly([(.085, .03, z2 + f * .012), (*star[k], z2 + f * .012), (*star[(k + 1) % 10], z2 + f * .012)], "K_Gloss", lin(0xFFF0A0), (0, 0, f))


def magnet(p):
    pts = [(-.26, .36), (-.26, 0)] + [(-.26 * math.cos(math.pi * i / 8), -.26 * math.sin(math.pi * i / 8)) for i in range(1, 8)] + [(.26, 0), (.26, .36)]
    R = .105
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        p.tube((*a, 0), (*b, 0), R, "K_Gloss", RED if a[0] + b[0] < .01 else BLUE, 9, caps=False)
        p.ball((*b, 0), R, "K_Gloss", RED if b[0] < .01 else BLUE, 9, 4)
    for x in (-.26, .26):
        p.tube((x, .34, 0), (x, .48, 0), R * 1.04, "K_Gloss", WHITE, 9)


def shield(p):
    side = [(0, -.5), (.20, -.32), (.34, -.08), (.38, .2), (.36, .38), (.18, .4), (0, .48)]
    ring = side + [(-x, y) for x, y in side[-2:0:-1]]
    for k, (s, z, m, col) in enumerate(((1, 0, "K_Gloss", GOLD), (.84, .035, "K_Gloss", GRN), (.5, .06, "K_Gloss", WHITE))):
        for f in (-1, 1):
            zz = f * (.05 + z)
            q = [(x * s, y * s, zz) for x, y in ring]
            cen = (0, 0, zz + f * .03)
            for i in range(len(q)):
                p.poly([cen, q[i], q[(i + 1) % len(q)]], m, col, (0, 0, f))
            for i in range(len(q)):
                j = (i + 1) % len(q)
                p.poly([q[i], q[j], (q[j][0], q[j][1], 0), (q[i][0], q[i][1], 0)], m, col, (q[i][0] + q[j][0], q[i][1] + q[j][1], 0))
    for f in (-1, 1):
        for a in range(6):
            t = a * math.pi / 3
            disc(p, .062, f * .135, f * .15, "K_Gloss", (PINK, YEL)[a % 2], 8, .1 * math.cos(t), .1 * math.sin(t))
        disc(p, .055, f * .135, f * .16, "K_Gloss", RED, 8)


def double(p):
    for x, y, z in ((-.13, -.09, .07), (.13, .09, -.07)):
        disc(p, .33, z - .04, z + .04, "K_Gloss", GOLD, 18, x, y, side=GOLD2)
        for f in (-1, 1):
            disc(p, .26, z + f * .04, z + f * .05, "K_Gloss", GOLD2 if f > 0 else lin(0xFFE27A), 18, x, y)
    # "2x" in bars on the front coin, readable from behind the runner (-z side)
    z0, z1 = -.17, -.06
    def bar(ax, ay, bx, by, w=.032):
        d = Vector((bx - ax, by - ay, 0)).normalized() * w
        n = Vector((-d.y, d.x, 0))
        a, b = Vector((ax, ay, 0)) - d * .5, Vector((bx, by, 0)) + d * .5
        q = [a + n, b + n, b - n, a - n]
        p.poly([(v.x, v.y, z0) for v in q], "K_Paint", RED, (0, 0, -1))
        for i in range(4):
            u, v = q[i], q[(i + 1) % 4]
            m = (u + v) / 2 - (a + b) / 2
            p.poly([(u.x, u.y, z0), (v.x, v.y, z0), (v.x, v.y, z1), (u.x, u.y, z1)], "K_Paint", RED, tuple(m))
    ox, oy = .02, .09
    for s in ((0, .13, .13, .13), (.13, .13, .13, 0), (.13, 0, 0, -.13), (0, -.13, .13, -.13)):
        bar(ox + s[0] - .06, oy + s[1], ox + s[2] - .06, oy + s[3])
    bar(ox + .15, oy - .13, ox + .28, oy + .02)
    bar(ox + .15, oy + .02, ox + .28, oy - .13)


def boost(p):
    """Speed boost: a steaming glass of doodh patti chai with a bolt."""
    prof = ((-.42, .17), (-.40, .2), (-.1, .215), (.2, .26), (.24, .265))
    cols = [lin(0xC98A4B), lin(0xC98A4B), lin(0xC98A4B), lin(0xE9D2B0)]
    p.loft([[(r * math.cos(a * math.pi / 8), y, r * math.sin(a * math.pi / 8)) for a in range(16)] for y, r in prof], "K_Gloss", cols=cols)
    p.poly([(.2 * math.cos(a * math.pi / 8), -.42, .2 * math.sin(a * math.pi / 8)) for a in range(16)], "K_Gloss", WHITE, (0, -1, 0))
    p.poly([(.255 * math.cos(a * math.pi / 8), .2, .255 * math.sin(a * math.pi / 8)) for a in range(16)], "K_Paint", lin(0xB87333), (0, 1, 0))
    for f in (-1, 1):
        for tri in (((.07, .16), (-.12, -.08), (.03, -.05)), ((-.07, -.32), (.12, -.02), (-.03, -.06))):
            p.poly([(x, y, f * .285) for x, y in tri], "K_Glow", (1, .78, .05), (0, 0, f))
    for k, x in enumerate((-.1, .04, .13)):
        p.wire((x, .3, 0), (x + .05, .52 + .05 * (k % 2), 0), -.0, .02, WHITE, 3)


def jetpack(p):
    """Two painted cylinders like CNG tanks. Worn on the back: z- is outside."""
    for x in (-.15, .15):
        p.loft([[(x + r * math.cos(a * math.pi / 6), y, r * math.sin(a * math.pi / 6)) for a in range(12)] for y, r in ((-.3, .08), (-.24, .125), (.18, .125), (.27, .09), (.33, .03))], "K_Gloss",
               cols=[STEEL, RED if x < 0 else GRN, YEL, STEEL])
        p.loft([[(x + r * math.cos(a * math.pi / 5), y, r * math.sin(a * math.pi / 5)) for a in range(10)] for y, r in ((-.42, .11), (-.3, .06))], "K_Paint", DARK)
        for a in range(12):
            t = a * math.pi / 6
            t2 = t + math.pi / 6
            p.poly([(x + .128 * math.cos(t), -.02, .128 * math.sin(t)), (x + .128 * math.cos(t2), -.02, .128 * math.sin(t2)), (x + .128 * math.cos((t + t2) / 2), .08, .128 * math.sin((t + t2) / 2))], "K_Paint", (YEL, WHITE, PINK)[a % 3], (math.cos(t), 0, math.sin(t)))
    p.box(-.1, .1, -.16, .14, .02, .1, "K_Paint", DARK)
    p.box(-.05, .05, .02, .09, -.1, .02, "K_Glow", (1, .3, .05))


OBJ = [simple(n, f, False) for n, f in (("Coin", coin), ("Magnet", magnet), ("Shield", shield), ("DoubleCoins", double), ("SpeedBoost", boost), ("Jetpack", jetpack))]
export(OBJ, "ND_Pickups.fbx")
if PREVIEW:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    for m in bpy.data.materials:
        m.use_nodes = True
    sc.display.shading.color_type, sc.display.shading.light = 'VERTEX', 'STUDIO'
    cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
    for i, o in enumerate(OBJ):
        o.location = tob(((i - 2.5) * 1.05, 0, 0))
    cam.location, cd.lens = tob((1.2, .5, -7)), 38
    cam.rotation_euler = (tob((0, 0, 0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x, sc.render.resolution_y = 1400, 380
    sc.render.filepath = PREVIEW + ".png"
    bpy.ops.render.render(write_still=True)
print("PICKUPS done")
