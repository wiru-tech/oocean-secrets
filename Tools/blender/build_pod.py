# Hanging observation pod for the Neptune station: gantry mast + boom on the north roof edge, four cables, glazed sphere pod,
# ballast tanks, hatch, umbilical tube back to the station wall. Station-local Blender coords (same frame as ResearchStation_Neptune.fbx).
# Run: blender --background --factory-startup --python build_pod.py
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())
OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\ResearchStation_NeptunePod.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\pod_report.json"
random.seed(31)
MATS.update({"MAT_PodGlow": (0.4, 0.8, 0.9, 1)})

PX, PY, CZ, R = -6.0, 26.5, 3.6, 2.8       # pod centre and radius (bottom ~1.5 m above the seabed at z -0.8)
MX, MY0, ROOF, BOOMZ = PX, 16.9, 4.9, 10.4  # mast on the roof edge, boom height

def bez(p0, p1, p2, p3, n=10):
    out = []
    for i in range(n + 1):
        t = i / n; u = 1 - t
        out.append(tuple(u ** 3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t ** 3 * d for a, b, c, d in zip(p0, p1, p2, p3)))
    return out

hull = MB("Pod_Hull"); glass = MB("Pod_Glass"); gantry = MB("Pod_Gantry"); lights = MB("Pod_Lights"); stripe = MB("Pod_Stripes")
def sph(th0, th1, steps, mb, mat):
    prof = [(R * math.sin(math.radians(a)), CZ + R * math.cos(math.radians(a))) for a in [th0 + (th1 - th0) * i / steps for i in range(steps + 1)]][::-1]
    mb.lathe(prof, 32, (PX, PY, 0), "Z", mat)
# shell: hull cap, glazed band, hull belly
sph(0.01, 58, 8, hull, "MAT_HullMetal"); sph(58, 122, 6, glass, "MAT_WindowGlass"); sph(122, 179.99, 8, hull, "MAT_HullMetal")
# frame rings and window mullions
for a in (58, 122, 90):
    r = R * math.sin(math.radians(a)) * 1.015; z = CZ + R * math.cos(math.radians(a))
    gantry.tube([(PX + r * math.cos(2 * math.pi * k / 32), PY + r * math.sin(2 * math.pi * k / 32), z) for k in range(32)], 0.06 if a == 90 else 0.1, 6, "MAT_Pipes", closed=True)
for k in range(12):
    ang = 2 * math.pi * k / 12
    pts = [(PX + R * math.sin(math.radians(a)) * 1.02 * math.cos(ang), PY + R * math.sin(math.radians(a)) * 1.02 * math.sin(ang), CZ + R * math.cos(math.radians(a))) for a in (58, 75, 90, 105, 122)]
    gantry.tube(pts, 0.05, 4, "MAT_Pipes")
# structural ribs on the caps
for a in (20, 38, 142, 160):
    r = R * math.sin(math.radians(a)) * 1.012; z = CZ + R * math.cos(math.radians(a))
    gantry.tube([(PX + r * math.cos(2 * math.pi * k / 28), PY + r * math.sin(2 * math.pi * k / 28), z) for k in range(28)], 0.04, 5, "MAT_Pipes", closed=True)
# lit interior seen through the glass band: a slightly smaller emissive band plus a floor disc
iprof = [(R * 0.93 * math.sin(math.radians(a)), CZ + R * 0.93 * math.cos(math.radians(a))) for a in (118, 104, 90, 76, 62)]
lights.lathe(iprof, 28, (PX, PY, 0), "Z", "MAT_PodGlow")
lights.lathe([(0.0, CZ - 0.9), (R * 0.8, CZ - 0.9)], 28, (PX, PY, 0), "Z", "MAT_PodGlow", cap_end=False)
# crown collar with 4 lugs, top beacon
hull.lathe([(0.55, CZ + R - 0.02), (0.55, CZ + R + 0.28), (0.3, CZ + R + 0.4), (0.0, CZ + R + 0.4)], 16, (PX, PY, 0), "Z", "MAT_HullMetal", cap_start=False)
lights.lathe([(0.09, CZ + R + 0.4), (0.09, CZ + R + 0.62), (0.0, CZ + R + 0.7)], 8, (PX, PY, 0), "Z", "MAT_Lights")
# belly hatch (cylinder, hazard ring) and thruster pods
hull.lathe([(0.95, CZ - R + 0.15), (0.95, CZ - R - 0.18), (0.8, CZ - R - 0.3), (0.0, CZ - R - 0.3)], 20, (PX, PY, 0), "Z", "MAT_HullMetal")
stripe.lathe([(0.97, CZ - R + 0.02), (0.97, CZ - R - 0.1)], 20, (PX, PY, 0), "Z", "MAT_WarningStripe")
for s in (-1, 1):
    hull.lathe([(0.0, -1.2), (0.42, -1.2), (0.46, -0.9), (0.46, 0.9), (0.42, 1.2), (0.0, 1.2)], 14, (PX + s * (R + 0.55), PY, CZ - 0.5), "Y", "MAT_HullMetal")
    gantry.box((PX + s * (R * 0.82), PY, CZ - 0.35), (0.9, 0.18, 0.12), "MAT_Pipes")
    lights.lathe([(0.0, 1.22), (0.2, 1.22), (0.2, 1.3), (0.0, 1.3)], 10, (PX + s * (R + 0.55), PY, CZ - 0.5), "Y", "MAT_Lights")
# floodlights under the glass band
for k in range(6):
    ang = 2 * math.pi * k / 6 + 0.26; r = R * math.sin(math.radians(112)) * 1.03
    lights.box((PX + r * math.cos(ang), PY + r * math.sin(ang), CZ + R * math.cos(math.radians(112))), (0.34, 0.34, 0.16), "MAT_Lights", ang)
# gantry: mast on the roof, boom, braces, four cables to the crown, cable drum
gantry.box((MX, MY0, (ROOF + BOOMZ) / 2), (0.7, 0.7, BOOMZ - ROOF), "MAT_HullMetal")
gantry.box((MX, MY0 - 0.3, ROOF + 0.15), (2.0, 2.0, 0.3), "MAT_HullMetal")
gantry.box((MX, (MY0 + PY) / 2, BOOMZ), (0.55, PY - MY0 + 0.6, 0.55), "MAT_HullMetal")
for dy, dz in ((0.4, 0.2), (3.8, 0.0)):
    gantry.box((MX, MY0 + dy + 1.6, BOOMZ - 0.5), (0.18, 3.2, 0.18), "MAT_Pipes")
gantry.tube([(MX, MY0 + 0.3, ROOF + 0.5), (MX, MY0 + 3.8, BOOMZ - 0.35)], 0.11, 5, "MAT_Pipes")
gantry.tube([(MX + 0.0, MY0 - 0.3, ROOF + 0.5), (MX, MY0 + 0.3, BOOMZ - 0.5)], 0.08, 4, "MAT_Pipes")
for s in (-1, 1):
    gantry.tube([(MX + s * 0.9, MY0 - 0.5, ROOF + 0.3), (MX + s * 0.25, MY0 + 0.1, BOOMZ - 0.2)], 0.09, 4, "MAT_Pipes")
gantry.lathe([(0.0, -0.5), (0.65, -0.5), (0.65, 0.5), (0.0, 0.5)], 14, (MX, MY0 + 0.0, BOOMZ + 0.65), "X", "MAT_Pipes", cap_start=False)
end = (MX, PY, BOOMZ - 0.25)
for k in range(4):
    ang = math.pi / 4 + k * math.pi / 2
    top = (PX + 0.45 * math.cos(ang), PY + 0.45 * math.sin(ang), CZ + R + 0.25)
    gantry.tube([end, ((end[0] + top[0]) / 2, (end[1] + top[1]) / 2, (end[2] + top[2]) / 2), top], 0.045, 4, "MAT_Pipes")
gantry.box((MX, PY, BOOMZ - 0.1), (0.9, 0.9, 0.3), "MAT_HullMetal")
# umbilical tube from the pod's side hatch to the station wall (sags)
p0 = (PX + 0.2, PY - R * 0.98, CZ - 0.2); p1 = (PX + 0.2, PY - R - 2.5, CZ - 1.4); p2 = (PX + 0.2, MY0 + 2.0, CZ - 1.2); p3 = (PX + 0.2, 17.55, 2.6)
gantry.tube(bez(p0, p1, p2, p3, 14), 0.3, 8, "MAT_Pipes")
hull.lathe([(0.52, 0.0), (0.52, 0.18), (0.4, 0.3), (0.0, 0.3)], 14, (PX + 0.2, PY - R * 0.98, CZ - 0.2), "-Y", "MAT_HullMetal")
# warning stripes on the boom and the umbilical clamp
stripe.box((MX, PY - 0.1, BOOMZ + 0.29), (0.5, 0.9, 0.04), "MAT_WarningStripe")
for m in (hull, glass, gantry, lights, stripe): done(m)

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
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_NeptunePod.blend")
