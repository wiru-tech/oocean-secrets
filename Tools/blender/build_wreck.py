# Shipwreck dressing: tilted mast with yards and rigging, broken wooden ribs, bowsprit, tattered sail, kelp and hanging ropes.
# Built in the SAME coordinates as Shipwreck_Exterior.fbx so it sits on the existing wreck (hull x 79..99, y -18..19, bow +y).
# Run: blender --background --factory-startup --python build_wreck.py
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())

OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\Shipwreck\Shipwreck_Aged.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\wreck_report.json"
random.seed(5)
MATS.update({"MAT_WreckWood": (0.28, 0.2, 0.12, 1), "MAT_WreckRope": (0.45, 0.38, 0.25, 1), "MAT_WreckKelp": (0.15, 0.4, 0.15, 1)})

CX, CY = 88.9, 0.5
PTS = [(-18, 85.5, 2.7, 4.6), (-14, 86.0, 2.7, 5.2), (-10, 86.65, 3.0, 4.85), (-6, 88.1, 3.3, 5.2), (-2, 90.5, 3.0, 3.9), (2, 90.25, 3.9, 5.25), (6, 91.25, 4.2, 5.15), (10, 91.85, 5.0, 4.65), (14, 92.5, 5.7, 3.35)]
def hull_at(y):
    y = max(-18, min(14, y))
    for a, b in zip(PTS, PTS[1:]):
        if a[0] <= y <= b[0]:
            t = (y - a[0]) / (b[0] - a[0]); return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return PTS[-1][1:]
def bez(p0, p1, p2, p3, n=8):
    out = []
    for i in range(n + 1):
        t = i / n; u = 1 - t
        out.append(tuple(u ** 3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t ** 3 * d for a, b, c, d in zip(p0, p1, p2, p3)))
    return out

wood = MB("Wreck_Wood"); rope = MB("Wreck_Rigging"); kelp = MB("Wreck_Kelp")
MY = 3.0
mx, mz, mhw = hull_at(MY)
# main mast (leaning), broken top, yards
wood.tube([(mx, MY, mz - 1.0), (mx + 0.3, MY + 0.3, mz + 4.0), (mx + 0.6, MY + 0.6, mz + 9.0), (mx + 0.9, MY + 0.9, mz + 13.5)], 0.26, 8, "MAT_WreckWood")
def yard(z, half, tilt):
    cxm = mx + 0.3 + (z - mz) * 0.065
    wood.tube([(cxm - half, MY + 0.5, z - tilt), (cxm, MY + 0.5, z), (cxm + half, MY + 0.5, z + tilt * 0.4)], 0.11, 6, "MAT_WreckWood")
    return cxm
y1 = yard(mz + 9.8, 3.2, 0.25); y2 = yard(mz + 6.6, 2.8, -0.2)
wood.tube([(mx + 0.62 + 0.8 * math.cos(2 * math.pi * k / 10), MY + 0.7 + 0.8 * math.sin(2 * math.pi * k / 10), mz + 11.2) for k in range(10)], 0.07, 4, "MAT_WreckWood", closed=True)
# rigging from the mast down to the rails on both sides
for s in (-1, 1):
    for (yy, zz) in ((MY - 3.5, 9.0), (MY + 3.5, 8.0), (MY + 8.0, 6.0)):
        a = (mx + 0.7, MY + 0.6, mz + zz); hx, hz, hw = hull_at(yy)
        b = (hx + s * hw * 0.95, yy, hz + 0.4)
        rope.tube(bez(a, (a[0] + s * 1.2, a[1], a[2] - 0.8), (b[0], b[1], b[2] + 1.6), b), 0.035, 3, "MAT_WreckRope")
# tattered sail strips on the lower yard
for i in range(7):
    x = y2 - 2.2 + i * 0.75
    h = random.uniform(1.4, 3.0)
    rope.box((x, MY + 0.55, mz + 6.6 - h / 2 - 0.1), (0.6, 0.05, h), "MAT_WreckRope", random.uniform(-0.1, 0.1))
# bowsprit and stern post
bx, bz, _ = hull_at(14); sx, sz, _ = hull_at(-18)
wood.tube([(bx, 13.8, bz - 0.2), (bx + 0.2, 17.5, bz + 1.2), (bx + 0.4, 21.0, bz + 2.6)], 0.2, 6, "MAT_WreckWood")
wood.tube([(sx, -17.6, sz - 0.3), (sx + 0.2, -18.1, sz + 3.2)], 0.22, 6, "MAT_WreckWood")
# broken ribs standing along both sides
for s in (-1, 1):
    for i in range(-7, 8):
        y = 0.5 + i * 2.0
        hx, hz, hw = hull_at(y)
        h = random.uniform(1.4, 3.6)
        x0 = hx + s * hw * 0.93
        wood.tube([(x0, y, hz - 0.2), (x0 - s * 0.1, y, hz + h * 0.4), (x0 - s * 0.45, y, hz + h * 0.75), (x0 - s * 1.0, y, hz + h)], 0.1, 4, "MAT_WreckWood")
# hanging ropes over the rails
for s in (-1, 1):
    for i in range(6):
        y = -12 + i * 4.8 + random.uniform(-1, 1)
        hx, hz, hw = hull_at(y)
        x = hx + s * hw * 1.0
        rope.tube([(x, y, hz + 0.8), (x + s * 0.25, y + 0.1, hz - 0.4), (x + s * 0.4, y, hz - 1.6), (x + s * 0.45, y + 0.2, hz - 2.6)], 0.04, 3, "MAT_WreckRope")
# kelp growing from the gunwale
for n in range(30):
    s = random.choice((-1, 1)); y = random.uniform(-15, 13)
    hx, hz, hw = hull_at(y)
    x = hx + s * hw * random.uniform(0.9, 1.0)
    h = random.uniform(1.8, 3.4)
    pts = [(x, y, hz - 0.2), (x + random.uniform(-.3, .3), y + random.uniform(-.3, .3), hz + h * 0.5), (x + random.uniform(-.6, .6), y + random.uniform(-.6, .6), hz + h)]
    kelp.tube(pts, random.uniform(0.05, 0.1), 3, "MAT_WreckKelp")
done(wood); done(rope); done(kelp)

tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs}
for o in objs:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT'); o.select_set(False)
json.dump({"tris": tris, "total": sum(tris.values())}, open(REPORT, "w"), indent=1)
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                         path_mode='COPY', embed_textures=False, bake_space_transform=True, add_leaf_bones=False)
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\Shipwreck_Aged.blend")
