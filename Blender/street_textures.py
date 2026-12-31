"""Street textures from Poly Haven (CC0). Run: python street_textures.py <folder with the 1k jpg files> <project>  (needs pillow and numpy)
Writes the colour maps, and one detail map each: red and green = normal (OpenGL), blue = gloss (1 - roughness)."""
import sys
import numpy as np
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2] + "/Assets/NeonDash/Art/Karachi/Textures/"
# game name, Poly Haven name, how much of the texture's own hue goes: the models bring the colour in their vertex colours
SETS = (("Road", "asphalt_02", 0.0), ("Paver", "large_square_pattern_01", 0.35), ("Wall", "plastered_wall_03", 0.8), ("Stone", "sandstone_blocks_05", 0.45))
load = lambda n: np.asarray(Image.open(f"{SRC}/{n}.jpg").convert("RGB"), np.float32) / 255
for name, src, grey in SETS:
    c = load(src + "_diff")
    even = c.mean((0, 1)) / c.mean()
    c = c * (1 - grey) + (c / even) * grey if grey else c
    Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT + name + ".jpg", quality=92)
    n, r = load(src + "_nor_gl"), load(src + "_rough")[..., 0]
    d = np.dstack((n[..., 0], n[..., 1], 1 - r))
    Image.fromarray((d * 255 + .5).astype(np.uint8)).save(OUT + name + "_Detail.png")
    l = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    print(name, "linear mean", l.mean((0, 1)).round(3), "gain for mean 0.55:", round(.55 / float(l.mean()), 2))
