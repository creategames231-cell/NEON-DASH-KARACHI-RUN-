"""Shop interiors, shutters and counter fronts, modelled and rendered here, on one 4 x 4 sheet.
Run: blender --background --factory-startup --python Blender/shop_interiors.py -- <project dir> <folder for the cells> <cell px> [cell name ...]
Each run renders the named cells (all without names); a run without names, or with the name 'sheet', joins the sheet.
Writes Assets/NeonDash/Art/Karachi/Textures/KarachiShops.jpg. The cell order is NAMES; karachi_kit.py reads it from here."""
NAMES = ["cloth", "grocery", "gadget", "books", "medicine", "food", "crockery", "tyres", "shoes", "sweets", "salon", "office", "shutterA", "shutterB", "shutterC", "counters"]
if __name__ == "__main__":
    import bpy, math, os, random, sys
    import numpy as np
    A = sys.argv[sys.argv.index("--") + 1:]
    ROOT, DIR, PX, ONLY = A[0], A[1], int(A[2]), A[3:]
    os.makedirs(DIR, exist_ok=True)
    R = random.Random(5)

    def lin(h):
        return tuple((v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in (((h >> s) & 255) / 255 for s in (16, 8, 0))) + (1,)

    def material(name, rough, metal=0.0, weave=0.0):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        t = m.node_tree
        b = t.nodes["Principled BSDF"]
        o = t.nodes.new("ShaderNodeObjectInfo")
        n = t.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = 7
        n.inputs["Detail"].default_value = 6
        c = t.nodes.new("ShaderNodeTexCoord")
        t.links.new(c.outputs["Object"], n.inputs["Vector"])
        r = t.nodes.new("ShaderNodeMapRange")
        r.inputs["To Min"].default_value, r.inputs["To Max"].default_value = .62, 1.22
        t.links.new(n.outputs[0], r.inputs["Value"])
        v = t.nodes.new("ShaderNodeVectorMath")
        v.operation = 'SCALE'
        t.links.new(o.outputs["Color"], v.inputs[0])
        t.links.new(r.outputs[0], v.inputs["Scale"])
        t.links.new(v.outputs[0], b.inputs["Base Color"])
        b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = rough, metal
        return m

    def fresh():
        global M, MESH, L
        bpy.ops.wm.read_factory_settings(use_empty=True)
        M = {"matt": material("matt", .75), "gloss": material("gloss", .22), "metal": material("metal", .28, 1.0), "wood": material("wood", .6)}
        MESH, sc = {}, bpy.context.scene
        L = sc.collection.objects
        sc.render.engine = 'CYCLES'
        sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.max_bounces = 40, True, 4
        sc.render.resolution_x = sc.render.resolution_y = PX
        sc.view_settings.view_transform = 'AgX'
        sc.render.image_settings.file_format = 'PNG'
        w = bpy.data.worlds.new("w")
        w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (.75, .85, 1, 1)
        w.node_tree.nodes["Background"].inputs[1].default_value = .55
        sc.world = w
        for x, y, z, e, s, c in ((1.5, -1.6, 3.6, 75, 1.6, (1, .93, .8)), (.6, -2.6, 1.6, 22, 1.2, (.85, .93, 1))):
            l = bpy.data.lights.new("l", 'AREA')
            l.energy, l.size, l.color = e, s, c
            o = bpy.data.objects.new("l", l)
            o.location = (x, y, z)
            o.rotation_euler = ((1.5 - x) * 0 + math.atan2(-y, max(.01, z - 1.3)) if z > 2 else math.pi / 2, 0, 0)
            L.link(o)
        c = bpy.data.cameras.new("c")
        c.type, c.ortho_scale = 'ORTHO', 3.0
        o = bpy.data.objects.new("c", c)
        o.location, o.rotation_euler = (1.5, -6, 1.5), (math.pi / 2, 0, 0)
        L.link(o)
        sc.camera = o

    def mesh(kind):
        if kind not in MESH:
            if kind == "box":
                bpy.ops.mesh.primitive_cube_add(size=1)
                b = bpy.context.object.modifiers.new("b", 'BEVEL')
                b.width, b.segments = .035, 2
                bpy.ops.object.modifier_apply(modifier="b")
            elif kind == "cyl":
                bpy.ops.mesh.primitive_cylinder_add(radius=.5, depth=1, vertices=24)
                b = bpy.context.object.modifiers.new("b", 'BEVEL')
                b.width, b.segments = .03, 2
                bpy.ops.object.modifier_apply(modifier="b")
            elif kind == "ball":
                bpy.ops.mesh.primitive_uv_sphere_add(radius=.5, segments=20, ring_count=12)
            elif kind == "tyre":
                bpy.ops.mesh.primitive_torus_add(major_radius=.36, minor_radius=.14, major_segments=36, minor_segments=12)
            elif kind == "cone":
                bpy.ops.mesh.primitive_cone_add(radius1=.5, radius2=.32, depth=1, vertices=28)
            o = bpy.context.object
            for p in o.data.polygons:
                p.use_smooth = kind not in ("box",)
            MESH[kind] = o.data
            bpy.data.objects.remove(o)
        return MESH[kind]

    def put(kind, x, y, z, sx, sy, sz, col, m="matt", rot=(0, 0, 0)):
        """Centre x and y, z is the underside."""
        me = mesh(kind)
        key = kind + m
        if key not in MESH:
            MESH[key] = me.copy()
            MESH[key].materials.clear()
            MESH[key].materials.append(M[m])
        o = bpy.data.objects.new(kind, MESH[key])
        o.location, o.scale, o.rotation_euler = (x, y, z + sz / 2), (sx, sy, sz), rot
        o.color = lin(col) if isinstance(col, int) else col
        L.link(o)
        return o

    P = lambda *a: R.choice(a)
    CLOTH = (0x7B1E2B, 0x1F4E5F, 0xC9A227, 0x2F5D3A, 0xE6DCC6, 0x54356B, 0xB5542C, 0x22304F, 0xD8B7A0, 0x8C2F4B, 0xEFEAE0, 0x5F7F8C, 0x3C2A21, 0xA9B08A)
    PACK = (0xC8281E, 0xE0A81C, 0x1E5AA8, 0x23793F, 0xEDE6D6, 0xD9661F, 0x6A2C70, 0x2B2B30, 0xF0C9B0, 0x0F7C86)

    def room(wall=0xB9B09C, floor=0x6E675C):
        put("box", 1.5, .25, -.1, 3.4, .1, 3.4, wall)
        put("box", 1.5, -.5, -.1, 3.4, 1.6, .1, floor)

    def shelves(n=5, z0=.35, dz=.52, col=0x5B4129, depth=.36, posts=True):
        for i in range(n + 1):
            if z0 + i * dz < 3.05:
                put("box", 1.5, .02, z0 + i * dz - .035, 3.1, depth, .035, col, "wood")
        if posts:
            for x in (.02, 1.0, 2.0, 2.98):
                put("box", x, .02, 0, .04, depth, 3.1, col, "wood")
        return [z0 + i * dz for i in range(n + 1) if z0 + i * dz < 2.95]

    def packet(x, y, z, w, h, c, m="gloss", d=.12):
        put("box", x, y, z, w, d, h, c, m)
        put("box", x, y - d / 2, z + h * .28, w * .82, .012, h * .34, P(0xF3EEDF, 0xF3EEDF, 0xE9C33B, 0x1C1C22), "gloss")
        if h > .16:
            put("box", x, y - d / 2, z + h * .74, w * .6, .012, h * .1, P(0xF3EEDF, 0xC8281E, 0x1E5AA8), "gloss")

    def row(z, fn, x0=.08, x1=2.94, gap=.012):
        x = x0
        while x < x1 - .05:
            w = fn(x, z)
            x += w + gap

    def jar(x, z, r, h, c):
        put("cyl", x + r, -.03, z, r * 2, r * 2, h, c, "gloss")
        put("cyl", x + r, -.03, z + h, r * 1.7, r * 1.7, .035, P(0xB92A20, 0x2A5CA8, 0xDADADA, 0xE2B02B), "gloss")
        return r * 2

    def cloth():
        room()
        for z in shelves(5, .3, .53):
            if R.random() < .55:                            # folded lengths in piles
                def pile(x, z):
                    w, y = R.uniform(.27, .36), z
                    while y < z + R.uniform(.3, .46):
                        h = R.uniform(.028, .05)
                        put("box", x + w / 2, -.03 + R.uniform(-.015, .015), y, w * R.uniform(.94, 1), .3, h, P(*CLOTH))
                        y += h
                    return w
                row(z, pile)
            else:                                           # bolts standing up
                def bolt(x, z):
                    w = R.uniform(.075, .12)
                    put("cyl", x + w / 2, -.04, z, w, w * 1.5, R.uniform(.4, .47), P(*CLOTH))
                    return w
                row(z, bolt, gap=.004)

    def grocery():
        room()
        for i, z in enumerate(shelves(5, .3, .53)):
            k = (i + 1) % 3
            def f(x, z):
                if k == 0:
                    return jar(x, z, R.uniform(.07, .1), R.uniform(.2, .32), P(0xB8742A, 0x7C2F14, 0xD9BC6A, 0x59702F, 0xB4402A, 0xE4D8BC, 0x3F2A1C))
                w, h, c = R.uniform(.13, .24), R.uniform(.24, .4), P(*PACK)
                n = R.choice((1, 2, 3))
                for j in range(n):
                    packet(x + w * (j + .5), -.03 + R.uniform(-.02, .02), z, w * .97, h, c)
                return w * n
            row(z, f)
        for k in range(9):                                  # sachet strips hanging in front
            x, c = .25 + k * .31, P(*PACK)
            for j in range(R.randint(4, 8)):
                put("box", x, -.42, 2.86 - j * .115, .1, .012, .105, c, "gloss", (R.uniform(-.1, .1), 0, 0))

    def gadget():
        room(0xD8DADB, 0x8A8780)
        for i, z in enumerate(shelves(5, .3, .53, 0xD5D8DA)):
            def f(x, z):
                if i % 2:
                    w, h = R.uniform(.11, .15), R.uniform(.2, .26)
                    put("box", x + w / 2, -.02, z, w, .1, h, P(0xF1F1EE, 0xF1F1EE, 0x1A1B20, 0x20407A, 0xD8D2C4), "gloss")
                    put("box", x + w / 2, -.075, z + h * .2, w * .5, .012, h * .62, P(0x14161C, 0x203A66, 0x7A2740, 0x1F6A66), "gloss")
                    return w + .02
                w = R.uniform(.26, .44)
                packet(x + w / 2, -.02, z, w, R.uniform(.24, .4), P(0xC9A477, 0xF0EEE8, 0x1E4E96, 0xC23A20, 0x2A2C31), "matt", .26)
                return w
            row(z, f)

    def books():
        room()
        for z in shelves(6, .25, .45):
            def f(x, z):
                if R.random() < .12:
                    y, w = z, .26
                    for _ in range(R.randint(4, 8)):
                        put("box", x + w / 2, -.03, y, w, .2, .035, P(0xEDE8DA, 0xC9C2AE, *PACK))
                        y += .036
                    return w
                w, h, c = R.uniform(.022, .06), R.uniform(.24, .36), P(0x7B1E2B, 0x1F3F68, 0x2F5D3A, 0xE6DCC6, 0xC9A227, 0x3C2A21, 0xB5542C, 0x22304F, 0xEFEAE0, 0x6B6B6B)
                put("box", x + w / 2, -.04, z, w, .2, h, c)
                put("box", x + w / 2, -.14, z + h * .7, w * .9, .008, h * .1, P(0xE7C565, 0xF3EEDF, c))
                return w
            row(z, f, gap=.002)

    def medicine():
        room(0xDDE3E2, 0x8D8D88)
        for z in shelves(8, .22, .335, 0xE4E8E8):
            def f(x, z):
                w, h = R.uniform(.09, .17), R.uniform(.1, .24)
                if R.random() < .22:
                    return jar(x, z, .035, R.uniform(.12, .17), P(0x5A2A12, 0xF1F1EE, 0x1F6B4A))
                n = R.randint(1, 3)
                a = P(0xC8281E, 0x1E5AA8, 0x23793F, 0x0F7C86, 0xD9661F, 0x6A2C70)
                for j in range(n):
                    y = z
                    while y < z + .22:
                        put("box", x + w * (j + .5), -.02, y, w * .96, .18, h * .45, 0xEFF1EF, "gloss")
                        put("box", x + w * (j + .3), -.112, y + h * .06, w * .45, .008, h * .3, a, "gloss")
                        y += h * .46
                return w * n
            row(z, f)

    def deg(x, y, z, r, m="metal", c=0xC9CCCF):             # the big cooking pot
        put("ball", x, y, z, r * 2, r * 2, r * 1.5, c, m)
        put("cyl", x, y, z + r * 1.2, r * 1.5, r * 1.5, r * .28, c, m)
        put("cyl", x, y, z + r * 1.44, r * 1.72, r * 1.72, r * .09, c, m)
        put("ball", x, y, z + r * 1.42, r * 1.5, r * 1.5, r * .35, c, m)

    def food():
        room(0xC9B58F, 0x5F5A52)
        for i in range(11):                                 # glazed tiles half way up
            for j in range(6):
                put("box", .13 + i * .275, .18, .02 + j * .275, .268, .02, .268, P(0xE8E4D6, 0xE8E4D6, 0xDFE5DF, 0x7FA9A6) if (i + j) % 2 else 0x2F7F83, "gloss")
        put("box", 1.5, -.22, 0, 3.1, .5, .62, 0x8C4A32)
        put("box", 1.5, -.24, .62, 3.2, .58, .05, 0xBFC3C5, "metal")
        for x, r in ((.45, .3), (1.15, .34), (1.88, .3), (2.55, .27)):
            deg(x, -.22, .67, r)
        for z in (1.72, 2.2):
            put("box", 1.5, .03, z, 3.1, .3, .035, 0x5B4129, "wood")
        for k in range(8):
            x = .22 + k * .37
            for j in range(R.randint(4, 9)):
                put("cyl", x, -.02, 1.755 + j * .022, .27, .27, .018, P(0xF0EFEA, 0xF0EFEA, 0xBFD9D4), "gloss")
        row(2.235, lambda x, z: jar(x, z, R.uniform(.07, .1), R.uniform(.2, .3), P(0xB4402A, 0xC98A28, 0x7C2F14, 0x59702F, 0xE4D8BC)))
        for k in range(6):
            put("cyl", .4 + k * .44, -.3, 2.62, .02, .02, .3, 0x555555, "metal")
            put("cyl", .4 + k * .44, -.3, 2.55, .13, .05, .13, 0xC9CCCF, "metal", (math.pi / 2, 0, 0))

    def crockery():
        room()
        for i, z in enumerate(shelves(5, .3, .53)):
            def f(x, z):
                k = (i + int(x * 1.4)) % 4
                if k == 0:
                    r = R.uniform(.14, .19)
                    put("cyl", x + r, .08, z, r * 2, r * 2, .02, P(0xF1F0EB, 0x2E5F9E, 0xE9E2CF), "gloss", (math.pi / 2 - .16, 0, 0)).location.z = z + r
                    put("cyl", x + r, .06, z, r * 1.2, r * 1.2, .02, P(0xF1F0EB, 0xB5542C, 0x2F7F83), "gloss", (math.pi / 2 - .16, 0, 0)).location.z = z + r
                    return r * 2
                if k == 1:
                    r = R.uniform(.12, .17)
                    deg(x + r, -.04, z, r, "metal", P(0xD2D4D6, 0xD2D4D6, 0xB98A4A))
                    return r * 2
                if k == 2:
                    for j in range(R.randint(4, 8)):
                        put("cone", x + .1, -.05, z + j * .035, .2, .2, .06, P(0xF1F0EB, 0xDDE8E8), "gloss", (math.pi, 0, 0))
                    return .21
                r = R.uniform(.07, .09)
                put("cone", x + r, -.05, z, r * 2, r * 2, .3, P(0xC4392B, 0x2A6FA8, 0xD2D4D6, 0x2F7F4F), "gloss")
                put("cyl", x + r, -.05, z + .3, r, r, .07, 0x22242A, "gloss")
                return r * 2 + .03
            row(z, f)
        for k in range(5):
            put("cyl", .4 + k * .55, -.42, 2.45, .3, .05, .3, 0xC9CCCF, "metal", (math.pi / 2, 0, 0))

    def tyres():
        room(0x9A9284, 0x4B4843)
        for c in range(4):
            x, z = .42 + c * .73, 0
            while z < 1.25:
                put("tyre", x + R.uniform(-.02, .02), -.25, z, .68, .68, .72, 0x17181A, "matt")
                z += .2
        for j in range(2):
            for c in range(4):
                put("tyre", .42 + c * .73, .02, 1.72 + j * .66, .64, .64, .6, 0x1C1D20, "matt", (math.pi / 2, 0, 0)).location.z = 1.86 + j * .66
                put("cyl", .42 + c * .73, .06, 1.7, .36, .36, .05, P(0x33353A, 0xB9BDC1), "metal", (math.pi / 2, 0, 0)).location.z = 1.86 + j * .66
        put("box", 1.5, .1, 1.52, 3.1, .12, .05, 0x55585C, "metal")

    def shoes():
        room(0xCDC3AE, 0x6E675C)
        for i, z in enumerate(shelves(6, .3, .44, 0x7A5A3A)):
            def f(x, z):
                if i in (0, 5):
                    w, y, c = .33, z, P(0xC23A20, 0xF0EEE8, 0x23437A, 0x2A2C31, 0xD8A53A)
                    for _ in range(3):
                        put("box", x + w / 2, -.02, y, w * .97, .26, .115, c)
                        put("box", x + w / 2, -.155, y + .03, w * .5, .008, .05, 0xF3EEDF)
                        y += .12
                    return w
                c = P(0x2A1A12, 0x17171A, 0x6B3F1F, 0xE9E6DD, 0x8A5A2B, 0x7B1E2B)
                for s in (0, .1):
                    put("ball", x + .05 + s, -.1, z + .012, .085, .27, .09, c, "gloss")
                    put("ball", x + .05 + s, .0, z + .03, .08, .13, .15, c, "gloss")
                    put("box", x + .05 + s, -.06, z, .08, .29, .018, P(0xE9E6DD, 0x17171A, 0x8A5A2B))
                return .21
            row(z, f, gap=.03)

    def sweets():
        room(0xE0D3B6, 0x7A6E5C)
        put("box", 1.5, -.05, 0, 3.1, .6, .3, 0x7A2E14, "wood")
        for t in range(3):                                  # trays of mithai, tipped to the customer
            z, y = .36 + t * .36, -.28 + t * .13
            for c in range(4):
                x = .4 + c * .74
                put("box", x, y, z, .7, .3, .03, 0xC9CCCF, "metal", (.55, 0, 0))
                col, k = P(0xE8D9A8, 0xD9822B, 0xE6B422, 0x8C4A22, 0xF1E9D6, 0x7FA35A, 0xE2A3A0), P("box", "ball")
                for i in range(8):
                    for j in range(4):
                        u = -.105 + j * .07
                        put(k, x - .29 + i * .083, y + u * math.cos(.55), z + .03 + u * math.sin(.55), .07, .062, .055, col, "matt", (.55, 0, 0))
        for z in (1.62, 2.08, 2.54):
            put("box", 1.5, .04, z, 3.1, .3, .03, 0x7A5A3A, "wood")
            def f(x, z):
                if R.random() < .3:
                    return jar(x, z, .08, R.uniform(.22, .3), P(0xD9A35A, 0xB8742A, 0xE4D8BC))
                w = R.uniform(.24, .34)
                y, c = z, P(0xC8281E, 0xE0A81C, 0x1F6B3F, 0xF0D9C0, 0xB23468)
                for _ in range(R.randint(2, 4)):
                    put("box", x + w / 2, -.02, y, w, .24, .085, c, "gloss")
                    put("box", x + w / 2, -.145, y + .02, w * .6, .008, .045, 0xF6E9B8, "gloss")
                    y += .088
                return w
            row(z + .03, f)

    def salon():
        room(0xB7CCCB, 0x77736A)
        for x in (.75, 2.25):
            put("box", x, .16, 1.05, 1.1, .05, 1.25, 0x3B2A1E, "wood")
            put("box", x, .13, 1.11, .98, .03, 1.13, 0xB8C4CA, "metal")
            put("box", x, -.02, .92, 1.25, .34, .05, 0xE4E0D6, "gloss")
            for k in range(7):
                jar(x - .5 + k * .14, .97, R.uniform(.025, .04), R.uniform(.12, .22), P(*PACK))
            put("cyl", x, -.6, 0, .5, .5, .05, 0xB9BDC1, "metal")
            put("cyl", x, -.6, .05, .1, .1, .35, 0xB9BDC1, "metal")
            put("box", x, -.6, .4, .58, .5, .14, 0x8C1D22, "gloss")
            put("box", x, -.82, .54, .54, .12, .62, 0x8C1D22, "gloss")
            put("box", x, -.84, 1.2, .3, .1, .18, 0x8C1D22, "gloss")
            for s in (-.3, .3):
                put("box", x + s, -.6, .72, .07, .42, .05, 0xD2D4D6, "metal")
        put("box", 1.5, .1, 2.55, 2.4, .05, .06, 0xF6F6F0, "gloss")

    def office():
        room(0xD6D0BF, 0x7A756B)
        for k in range(4):
            c = P(0x2A6FA8, 0x2F7F63, 0xC4722B, 0x7B1E2B)
            put("box", .45 + k * .7, .18, 1.55, .56, .02, .8, 0xF1EEE4)
            put("box", .45 + k * .7, .165, 1.85, .5, .012, .45, c, "gloss")
            for j in range(3):
                put("box", .45 + k * .7, .165, 1.6 + j * .07, .42, .012, .025, 0x4A4A4A)
        for x in (.8, 2.2):
            put("box", x, -.35, .72, 1.2, .6, .05, 0x7A5434, "wood")
            put("box", x, -.62, .05, 1.12, .04, .67, 0x6A4629, "wood")
            put("box", x - .1, -.25, .84, .56, .05, .36, 0x17181C, "gloss")
            put("box", x - .1, -.28, .87, .51, .02, .3, 0x4F86B5, "gloss")
            put("cyl", x - .1, -.25, .77, .06, .06, .1, 0x17181C)
            for j in range(6):
                put("box", x + .42, -.35, .77 + j * .03, .24, .3, .027, P(0xF1EEE4, 0xF1EEE4, 0xC9A477))
            put("box", x - .1, -.05, .95, .5, .1, .55, 0x23252B)
        put("cyl", 2.86, -.2, 0, .28, .28, .5, 0x9A5A3A)
        for k in range(16):
            put("ball", 2.86 + R.uniform(-.16, .16), -.2 + R.uniform(-.1, .1), .5 + R.uniform(0, .5), .13, .05, .3, 0x3F6B35, "gloss", (R.uniform(-.6, .6), R.uniform(-.7, .7), 0))

    def shutter(col, seed):
        def f():
            r = random.Random(seed)
            for k in range(30):                             # curved steel slats
                put("cyl", 1.5, 0, 0, .115, .07, 3.3, col, "gloss", (0, math.pi / 2, 0)).location = (1.5, r.uniform(-.003, .003), .16 + k * .098)
            put("box", 1.5, -.05, 0, 3.2, .07, .13, 0x4A4C50, "metal")
            for x in (.5, 2.5):
                put("box", x, -.1, .03, .13, .05, .05, 0xB9A66A, "metal")
            put("box", 1.5, -.045, 1.0, .24, .05, .09, 0x3A3C40, "metal")
            for k in range(r.randint(3, 6)):                # old bills pasted on
                x, z, w = r.uniform(.3, 2.7), r.uniform(.9, 1.9), r.uniform(.2, .34)
                put("box", x, -.058, z, w, .006, w * 1.35, r.choice((0xD9D0B4, 0xC9BE9C, 0xD0B45A, 0xBFC6C2)), "matt", (0, r.uniform(-.06, .06), 0))
                put("box", x, -.063, z + w * .9, w * .8, .004, w * .22, r.choice((0x8C2A20, 0x234A7A, 0x2B2B2B)))
        return f

    def counters():
        """Four counter fronts, 3 m x 0.75 m each: sweets, gadgets, medicine behind glass; painted boards below a cloth."""
        for b in range(4):
            z = b * .75
            if b == 3:
                for k in range(12):
                    put("box", .125 + k * .25, 0, z, .243, .05, .75, 0x6E4A2C, "wood")
                put("box", 1.5, -.02, z + .68, 3.1, .05, .06, 0x54371F, "wood")
                continue
            put("box", 1.5, .3, z, 3.1, .04, .75, (0xEDE3C8, 0xD5DADF, 0xE4ECEA)[b])
            put("box", 1.5, -.05, z, 3.1, .1, .16, (0x7A2E14, 0x2B3A4E, 0x2F7F63)[b], "wood")
            for s in (.17, .44):
                put("box", 1.5, .1, z + s - .012, 3.1, .3, .014, 0xBFD0D2, "gloss")
                x = .06
                while x < 2.9:
                    if b == 0:
                        c, k = P(0xE8D9A8, 0xD9822B, 0xE6B422, 0x8C4A22, 0xF1E9D6, 0x7FA35A), P("box", "ball")
                        for i in range(5):
                            for j in range(2):
                                put(k, x + .04 + i * .078, .02 + (i % 2) * .05, z + s + j * .062, .072, .1, .066, c)
                        x += .43
                    elif b == 1:
                        put("box", x + .05, .05, z + s, .085, .02, .17, P(0x14161C, 0x14161C, 0xE9E9E6, 0x203A66), "gloss", (-.25, 0, 0))
                        put("box", x + .05, .034, z + s + .02, .07, .01, .13, P(0x4F86B5, 0x7A2740, 0x2F7F83, 0x222), "gloss", (-.25, 0, 0))
                        x += .125
                    else:
                        w = R.uniform(.1, .2)
                        put("box", x + w / 2, .06, z + s, w * .95, .1, R.uniform(.08, .2), 0xEFF1EF, "gloss")
                        put("box", x + w / 2, .0, z + s + .02, w * .6, .02, .04, P(0xC8281E, 0x1E5AA8, 0x23793F, 0xD9661F), "gloss")
                        x += w + .01
            put("box", 1.5, -.05, z + .7, 3.1, .12, .05, 0xC9CCCF, "metal")
            for x in (.02, 1.0, 2.0, 2.98):
                put("box", x, -.06, z + .14, .03, .04, .58, 0xC9CCCF, "metal")

    MAKE = dict(cloth=cloth, grocery=grocery, gadget=gadget, books=books, medicine=medicine, food=food, crockery=crockery, tyres=tyres, shoes=shoes, sweets=sweets, salon=salon, office=office,
                shutterA=shutter(0x8E959B, 1), shutterB=shutter(0x3C6E93, 2), shutterC=shutter(0x4E7A5C, 3), counters=counters)
    for n in ([x for x in ONLY if x in MAKE] if ONLY else NAMES):
        R.seed(NAMES.index(n) * 13 + 5)
        fresh()
        MAKE[n]()
        bpy.context.scene.render.filepath = f"{DIR}/{n}.png"
        bpy.ops.render.render(write_still=True)
        print("CELL", n, len(bpy.data.objects), flush=True)
    if not ONLY or "sheet" in ONLY:
        S = PX * 4
        out = np.ones((S, S, 4), np.float32)
        for i, n in enumerate(NAMES):
            im = bpy.data.images.load(f"{DIR}/{n}.png")
            a = np.empty(PX * PX * 4, np.float32)
            im.pixels.foreach_get(a)
            r, c = 3 - i // 4, i % 4
            out[r * PX:(r + 1) * PX, c * PX:(c + 1) * PX] = a.reshape(PX, PX, 4)
        im = bpy.data.images.new("sheet", S, S)
        im.pixels.foreach_set(out.ravel())
        im.filepath_raw, im.file_format = os.path.join(ROOT, "Assets/NeonDash/Art/Karachi/Textures/KarachiShops.jpg"), 'JPEG'
        im.save(quality=93)
        print("SHEET", S, flush=True)
