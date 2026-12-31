"""NEON DASH: KARACHI RUN - what makes a naka seen from far away (police mobile, board over the road, warning sign), and the small things of a tea stall (kettle, glass).
Run: blender --background --factory-startup --python Blender/naka_more.py -- <project dir> [preview folder]
Uses the modelling helpers of karachi_kit.py and writes ND_NakaMore.fbx."""
import os, sys
_args = sys.argv[sys.argv.index("--") + 1:]
_src = open(os.path.join(_args[0], "Blender/karachi_kit.py"), encoding="utf8").read()
exec(_src.split("def street(kind)")[0])
import bpy
for part in ("def rbox", "def bent", "def wheel", "def lamp", "def mirror"):
    exec(part + _src.split(part)[1].split("\n\n\n")[0])
exec("def export" + _src.split("def export")[1].split("\n\n")[0])
NAVY, PAINT, RUBBER, TARP = lin(0x15346B), lin(0xE9E9E4), lin(0x1A1A1C), lin(0x26407A)
G = "K_Gloss"


def board(p, x0, x1, y0, y1, z, u0=0.0, u1=1.0, v0=0.0, v1=1.0, back=True):
    """The painted board, read from the runner's side."""
    p.poly([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], "K_Naka", W_, (0, 0, -1), [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    if back:
        p.quad((x1, y0, z + .02), (x0, y0, z + .02), (x0, y1, z + .02), (x1, y1, z + .02), "K_Paint", NAVY, (0, 0, 1))


def mobile():
    """Police pickup of the Sindh police: white and navy, benches under a tarpaulin at the back, light bar on the roof. Front +z."""
    p = Piece("Mobile")
    X = .87
    # lower body in one skin from bumper to bumper: half width and height of the shoulder change along it
    prof = [(-2.42, .84, .98), (-2.30, .87, 1.02), (-.62, .87, 1.02), (-.55, .87, 1.06), (.95, .87, 1.06), (1.25, .86, 1.04), (2.02, .84, .96), (2.32, .78, .86), (2.42, .70, .74)]
    ring = lambda z, w, h: [(-w * .96, .42, z), (-w, .52, z), (-w, h - .10, z), (-w * .95, h - .02, z), (-w * .86, h, z), (w * .86, h, z), (w * .95, h - .02, z), (w, h - .10, z), (w, .52, z), (w * .96, .42, z)]
    p.loft([ring(*q) for q in prof], G, PAINT, True, close=True)
    p.box(-.78, .78, .34, .44, -2.3, 2.3, "K_Paint", DARK)
    for s in (-1, 1):
        o = s * (X + .004)
        p.quad((o, .60, -2.28), (o, .60, .92), (o, .80, .92), (o, .80, -2.28), G, NAVY, (s, 0, 0))                # stripe, with the word on the doors
        zz = (-.42, .86) if s > 0 else (.86, -.42)
        p.poly([(o * 1.003, .57, zz[0]), (o * 1.003, .57, zz[1]), (o * 1.003, .86, zz[1]), (o * 1.003, .86, zz[0])], "K_Naka", W_, (s, 0, 0), [(.03, .24), (.53, .24), (.53, .92), (.03, .92)])
        for z in (.20, .88, -.48):                                                                              # door gaps and handles
            p.box(o - s * .004, o + s * .002, .48, 1.0, z - .006, z + .006, "K_Paint", BLACK)
        for z in (.02, .70):
            rbox(p, min(o, o + s * .03), max(o, o + s * .03), .90, .93, z, z + .13, .01, G, STEEL)
        for z in (-1.52, 1.50):
            arch = [[(s * w, .38 + r * math.sin(a), z + r * math.cos(a)) for w, r in ((.80, .40), (.915, .43), (.93, .47), (.88, .50), (.80, .50))] for a in [math.radians(d) for d in range(-6, 187, 16)]]
            p.loft(arch, "K_Paint", RUBBER, True)
            wheel(p, (s * .80, .37, z), .37, .12, 20)
        rbox(p, min(s * .92, s * 1.10), max(s * .92, s * 1.10), 1.10, 1.28, .92, 1.0, .03, G, BLACK)               # mirrors
        p.box(s * .84, s * .93, 1.13, 1.17, .94, .98, "K_Paint", BLACK)
        lamp(p, s * .62, .74, 2.32, .10, 1, (1, .95, .8))
        p.box(s * .80 - .05, s * .80 + .05, .70, .96, -2.445, -2.41, "K_Glow", (1, .05, .03))                      # tail lamps
    p.box(-.45, .45, .62, .80, 2.40, 2.432, "K_Paint", BLACK)
    rbox(p, -.88, .88, .42, .58, 2.36, 2.52, .05, "K_Paint", BLACK)
    rbox(p, -.86, .86, .42, .55, -2.54, -2.40, .04, "K_Paint", BLACK)
    # cabin
    lo = [(-.80, 1.04, -.55), (.80, 1.04, -.55), (.80, 1.04, 1.12), (-.80, 1.04, 1.12)]
    hi = [(-.68, 1.60, -.46), (.68, 1.60, -.46), (.68, 1.60, .52), (-.68, 1.60, .52)]
    for i, n in ((0, (0, .2, -1)), (1, (1, .2, 0)), (2, (0, .5, 1)), (3, (-1, .2, 0))):
        j = (i + 1) % 4
        p.poly([lo[i], lo[j], hi[j], hi[i]], "K_Glass", lin(0x2E3C44), n)
        p.tube(lo[i], hi[i], .035, G, PAINT, 6)
    for s in (-1, 1):
        p.tube((s * .805, 1.04, .22), (s * .685, 1.60, .10), .03, G, BLACK, 6)
    rbox(p, -.72, .72, 1.58, 1.66, -.52, .58, .04, G, PAINT)
    rbox(p, -.62, .62, 1.67, 1.71, -.06, .16, .02, "K_Paint", BLACK)                                              # light bar
    for x0, x1, c in ((-.60, -.08, (1, .03, .03)), (.08, .60, (.03, .14, 1))):
        rbox(p, x0, x1, 1.71, 1.83, -.05, .15, .04, "K_Glow", c)
    rbox(p, -.07, .07, 1.71, 1.80, -.04, .14, .03, "K_Paint", DARK)
    # the back: open bed, hoops and a tarpaulin with rolled-up sides
    for x in (-.72, .72):
        rbox(p, x - .15, x + .15, 1.03, 1.12, -2.25, -.70, .03, "K_Paint", lin(0x4A3A2C))
    hoop = lambda z, k=1.0: [(x * k, y, z) for x, y in ((-.82, 1.02), (-.82, 1.62), (-.74, 1.80), (-.45, 1.90), (0, 1.93), (.45, 1.90), (.74, 1.80), (.82, 1.62), (.82, 1.02))]
    for z in (-2.34, -1.5, -.66):
        bent(p, hoop(z), .022, G, STEEL, 6)
    skin = [hoop(-2.38 + i * .22, 1.03)[1:-1] for i in range(9)]
    for a, b in zip(skin, skin[1:]):
        for i in range(len(a) - 1):
            m = [(a[i][q] + b[i + 1][q]) / 2 for q in range(3)]
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], "K_Paint", TARP, (m[0], m[1] - 1.45, 0), smooth=True)
            p.poly([a[i], a[i + 1], b[i + 1], b[i]], "K_Paint", tuple(v * .35 for v in TARP), (-m[0], 1.45 - m[1], 0), smooth=True)
    for s in (-1, 1):
        p.tube((s * .86, 1.60, -2.36), (s * .86, 1.60, -.64), .05, "K_Paint", TARP, 8)
    board(p, -.70, .70, .60, .94, -2.47, .03, .53, .20, .95, back=False)                                           # POLICE on the tailgate
    p.box(-.26, .26, .46, .55, -2.56, -2.545, "K_Paint", YEL)
    return p.done()


def gate():
    """A light steel frame over the whole road with the board in the middle."""
    p = Piece("NakaGate")
    for s in (-1, 1):
        for z in (-.22, .22):
            p.tube((s * 4.6, .12, z), (s * 4.6, 4.9, z), .045, col=STEEL, seg=7)
        for k in range(8):
            y = .25 + k * .58
            p.tube((s * 4.6, y, -.22 if k % 2 else .22), (s * 4.6, y + .58, .22 if k % 2 else -.22), .02, col=STEEL, seg=5)
        p.box(s * 4.6 - .3, s * 4.6 + .3, .05, .16, -.5, .5, "K_Paint", DARK)
        for x, z in ((-.18, -.3), (.18, -.28), (0, .3)):
            p.ball((s * 4.6 + x, .26, z), .2, col=lin(0xB39A6B), seg=8, rows=5, sy=.5)
        for k in range(6):                                                                                        # striped feet, seen at the kerb
            p.box(s * 4.6 - .055, s * 4.6 + .055, .3 + k * .22, .52 + k * .22, -.275, -.265, "K_Paint", (YEL, BLACK)[k % 2])
    for y in (4.45, 4.9):
        for z in (-.22, .22):
            p.tube((-4.6, y, z), (4.6, y, z), .04, col=STEEL, seg=6)
    for k in range(20):
        a, b = -4.6 + k * .46, -4.6 + (k + 1) * .46
        p.tube((a, 4.45 if k % 2 else 4.9, -.22), (b, 4.9 if k % 2 else 4.45, -.22), .018, col=STEEL, seg=4)
    p.box(-2.75, 2.75, 3.78, 5.45, -.30, -.26, "K_Paint", NAVY, skip="b")
    board(p, -2.7, 2.7, 3.8, 5.43, -.305, back=False)
    for x, c in ((-3.3, (1, .03, .03)), (3.3, (.03, .14, 1)), (-4.6, (.03, .14, 1)), (4.6, (1, .03, .03))):
        rbox(p, x - .24, x + .24, 4.95, 5.0, -.12, .12, .02, "K_Paint", BLACK)
        p.tube((x, 5.0, 0), (x, 5.24, 0), .13, "K_Glow", c, 10, r2=.10)
    return p.done()


def sign():
    """Warning on the pavement before the naka: a tripod with the board and a triangle."""
    p = Piece("NakaSign")
    for a, b in (((-.45, 0, 0), (-.40, 1.95, .1)), ((.45, 0, 0), (.40, 1.95, .1)), ((0, 0, .7), (0, 1.9, .12))):
        p.tube(a, b, .025, col=STEEL, seg=6)
    p.box(-.62, .62, .85, 1.25, .02, .04, "K_Paint", NAVY)
    board(p, -.60, .60, .87, 1.23, .015, back=False)
    c, r = (0, 1.72), .42
    tri = lambda k, z: [(c[0] + k * r * math.sin(math.radians(d)), c[1] + k * r * math.cos(math.radians(d)), z) for d in (0, 120, 240)]
    p.poly(tri(1, .04), "K_Paint", lin(0xC0201A), (0, 0, -1)); p.poly(tri(.72, .035), "K_Paint", WHITE, (0, 0, -1)); p.poly(tri(1, .06), "K_Paint", DARK, (0, 0, 1))
    p.box(-.03, .03, 1.66, 1.86, .028, .034, "K_Paint", BLACK); p.box(-.03, .03, 1.58, 1.63, .028, .034, "K_Paint", BLACK)
    p.tube((0, 2.14, .05), (0, 2.28, .05), .06, "K_Glow", (1, .4, .03), 9, r2=.05)
    return p.done()


def kettle():
    """The aluminium kettle, held at its handle: the origin is in the hand, the spout points along +z and down."""
    p = Piece("Kettle")
    A = lin(0xB9BDC0)
    prof = [(.055, -.30), (.105, -.285), (.12, -.22), (.105, -.15), (.07, -.11), (.055, -.10), (.02, -.075)]
    R = [[(r * math.cos(2 * math.pi * i / 14), y, r * math.sin(2 * math.pi * i / 14)) for i in range(14)] for r, y in prof]
    p.loft(R, G, A, True, close=True)
    p.ball((0, -.068, 0), .016, G, DARK, 6, 4)
    bent(p, [(0, -.24, .10), (0, -.21, .17), (0, -.14, .205), (0, -.115, .235)], .017, G, A, 7)
    bent(p, [(0, -.13, -.095), (0, -.03, -.08), (0, 0, 0), (0, -.03, .08), (0, -.13, .095)], .009, G, DARK, 6)
    return p.done()


def glass():
    """A small glass of tea; the origin is where the fingers hold it."""
    p = Piece("TeaGlass")
    ring = lambda r, y: [(r * math.cos(2 * math.pi * i / 10), y, r * math.sin(2 * math.pi * i / 10)) for i in range(10)]
    p.loft([ring(.024, -.045), ring(.030, .02)], "K_Paint", lin(0xB06A34), True)
    p.poly(ring(.029, .018), "K_Paint", lin(0xC58148), (0, 1, 0)); p.loft([ring(.030, .02), ring(.033, .05)], G, lin(0xDDE6E6), True); p.poly(ring(.024, -.045), "K_Paint", lin(0x7A4420), (0, -1, 0))
    return p.done()


bpy.ops.wm.read_factory_settings(use_empty=True)
objs = [mobile(), gate(), sign(), kettle(), glass()]
export(objs, "ND_NakaMore.fbx")
for o in objs:
    print("PIECE", o.name, "tris", sum(len(f.vertices) - 2 for f in o.data.polygons), [m.name for m in o.data.materials], [round(v, 2) for v in o.dimensions])
