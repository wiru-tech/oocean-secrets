# Player hair (short-medium, dark): ellipsoid cap + strand tubes. Origin = middle of the skull. Blender: x right, y forward (Unity +z), z up.
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())
OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\Player\Player_Hair.fbx"
random.seed(21)
MATS.update({"MAT_Hair": (0.12, 0.08, 0.05, 1)})
RX, RY, RZ = 0.118, 0.132, 0.12
def tmax(phi):                      # how far down the hair reaches (radians from the crown): short at the forehead, long at the nape
    c = math.cos(phi)               # 1 = front, -1 = back
    return math.radians(46 + 20 * min(1.0, max(0.0, (0.95 - c) / 0.45)) + max(0.0, 0.5 - c) * 40)
def P(theta, phi, push=1.0):
    return (RX * push * math.sin(theta) * math.sin(phi), RY * push * math.sin(theta) * math.cos(phi) * (1 + 0.0), RZ * push * math.cos(theta))
hair = MB("Player_Hair")
R, K = 7, 28
rings = []
for i in range(R + 1):
    ring = []
    for k in range(K):
        phi = 2 * math.pi * k / K
        th = tmax(phi) * i / R
        ring.append(hair.v(P(th, phi, 1.0 + 0.04 * math.sin(i * 1.2))))
    rings.append(ring)
for i in range(R):
    for k in range(K):
        k2 = (k + 1) % K
        f = hair.face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]], "MAT_Hair")
# strands over the cap
for n in range(46):
    phi = random.uniform(0, 2 * math.pi)
    if math.cos(phi) > 0.75 and random.random() < 0.6: continue
    t0 = math.radians(random.uniform(5, 25)); t1 = tmax(phi) + math.radians(random.uniform(8, 30)) * (1.3 if math.cos(phi) < -0.3 else 0.5)
    pts = []
    for s in range(6):
        th = t0 + (t1 - t0) * s / 5
        wob = random.uniform(-0.02, 0.02)
        push = 1.045 + 0.05 * (s / 5) ** 2
        pts.append(P(th, phi + wob * (s / 5), push))
    hair.tube(pts, 0.0065, 3, "MAT_Hair")
# fringe sweeping across the forehead
for n in range(9):
    phi = math.radians(random.uniform(-38, 38))
    pts = []
    for s in range(5):
        th = math.radians(6 + s * 8)
        pts.append(P(th, phi + 0.05 * s, 1.05 + 0.03 * s))
    hair.tube(pts, 0.007, 3, "MAT_Hair")
done(hair)
for o in objs:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')
tri = sum(len(p.vertices) - 2 for p in objs[0].data.polygons)
open(r"E:\ocean-secrets\Tools\blender\out\hair_tris.txt", "w").write(str(tri))
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                         path_mode='COPY', embed_textures=False, bake_space_transform=True, add_leaf_bones=False)
