"""NEON DASH: KARACHI RUN - the police naka: a steel barrier with a board, lamps, sandbags and cones, one lane wide.
Run: blender --background --factory-startup --python Blender/naka_kit.py -- <project dir> [preview png]
Uses the modelling helpers of karachi_kit.py (everything above its first street piece) and writes ND_Naka.fbx.
The board's picture is Blender/signs/naka_board.html (rendered with Edge to Textures/Naka.png)."""
import os, sys
_args = sys.argv[sys.argv.index("--") + 1:]
exec(open(os.path.join(_args[0], "Blender/karachi_kit.py"), encoding="utf8").read().split("def street(kind)")[0])
import bpy

NAVY, SAND = lin(0x15346B), lin(0xB39A6B)


def cone(p, x, z):
    p.box(x - .17, x + .17, 0, .035, z - .17, z + .17, "K_Paint", BLACK)
    for y0, y1, r0, r1, c in ((.035, .22, .125, .09, lin(0xE8501A)), (.22, .34, .09, .067, WHITE), (.34, .56, .067, .028, lin(0xE8501A))):
        p.tube((x, y0, z), (x, y1, z), r0, col=c, seg=9, r2=r1)


def naka(p):
    for x in (-1.0, 1.0):
        p.tube((x, .06, 0), (x, 1.66, 0), .035, col=STEEL, seg=7)
        p.tube((x, .07, -.42), (x, .07, .42), .035, col=STEEL, seg=6)
        for z in (-.42, .42):
            p.tube((x, .85, 0), (x, .09, z), .022, col=STEEL, seg=5)
            p.tube((x - .02, .06, z), (x + .02, .06, z), .06, col=BLACK, seg=8)
    for y in (.30, .62):                                   # striped rails
        for k in range(10):
            p.box(-1.05 + k * .21, -.84 + k * .21, y, y + .17, -.03, .03, "K_Paint", NAVY if k % 2 else WHITE)
    p.box(-1.08, 1.08, .93, 1.60, -.03, .03, "K_Paint", NAVY, skip="b")
    p.quad((-1.08, .93, -.031), (1.08, .93, -.031), (1.08, 1.60, -.031), (-1.08, 1.60, -.031), "K_Naka", W_, (0, 0, -1))
    i = p.f[-1]
    p.f[-1] = (i[0], i[1], i[2], UV(p, i[0]), i[4])
    for x, c in ((-.9, (1, .02, .02)), (.9, (.02, .12, 1))):  # red and blue lamp
        p.box(x - .09, x + .09, 1.62, 1.66, -.07, .07, "K_Paint", BLACK)
        p.tube((x, 1.66, 0), (x, 1.80, 0), .07, "K_Glow", c, 9, r2=.055)
    for x, z, y in ((-.78, -.12, 0), (-.42, .1, 0), (.42, .1, 0), (.78, -.12, 0), (-.6, 0, .14), (.6, 0, .14)):
        p.ball((x, y + .085, z), .2, col=SAND, seg=8, rows=5, sy=.45)
    cone(p, -.55, -.78)
    cone(p, .55, -.78)


def UV(p, idx):
    return [((p.v[i][0] + 1.08) / 2.16, (p.v[i][1] - .93) / .67) for i in idx]


pc = Piece("Naka")
naka(pc)
o = pc.done()
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True)
src = open(os.path.join(_args[0], "Blender/karachi_kit.py"), encoding="utf8").read()
exec("def export" + src.split("def export")[1].split("\n\n")[0])
export([o], "ND_Naka.fbx")
print("NAKA tris", sum(len(f.vertices) - 2 for f in o.data.polygons), [m.name for m in o.data.materials], "size", [round(v, 2) for v in o.dimensions])
