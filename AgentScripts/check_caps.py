import bpy, sys
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=sys.argv[-1])
for n in ("Billboard", "Gantry", "Building_A_L", "Building_B_R"):
    o = bpy.data.objects[n]; r = {}
    for p in o.data.polygons:
        v = o.matrix_world.to_3x3() @ p.normal
        m = o.data.materials[p.material_index].name
        if abs(v.y) > .9 and m in ("NeonYellow", "NeonCyan", "LampWhite", "NeonMagenta"):
            k = (m, "to_player" if v.y > 0 else "away"); a = r.setdefault(k, [0, 0.0]); a[0] += 1; a[1] += p.area
    print("CAP", n, {k: (a[0], round(a[1], 2)) for k, a in r.items()})
for n in ("Billboard", "Building_B_R"):
    o = bpy.data.objects[n]
    for want in ("NeonCyan", "NeonYellow", "LampWhite"):
        fr = {}
        for p in o.data.polygons:
            if o.data.materials[p.material_index].name != want or len(p.vertices) < 3: continue
            v = o.matrix_world.to_3x3() @ p.normal; c = o.matrix_world @ p.center
            if abs(v.y) > .9: k = (round(c.y, 2), "to_player" if v.y > 0 else "away"); fr[k] = fr.get(k, 0) + 1
        print("CAP", n, want, sorted(fr.items())[:8])
