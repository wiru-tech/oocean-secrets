# Control room console + chairs and hub corridor wall items (first-aid cabinets, extinguishers, hazard signs, backlit direction sign).
# Replaces the visuals of the old blocky objects; they keep colliders/scripts. Run: blender --background --factory-startup --python build_control.py
import sys, os
_dir = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(_dir, "build_lab.py")).read().split("# ---------------------------------------------------------------- cabinet")[0]
exec(_src)
OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\ResearchStation_NeptuneControl.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\control_report.json"
MATS.update({"MAT_LabRed": (1.0, 0.1, 0.05, 1), "MAT_LabGreen": (0.1, 1.0, 0.3, 1), "MAT_LabAmberLight": (1.0, 0.6, 0.1, 1), "MAT_LabHazard": (0.9, 0.7, 0.05, 1), "MAT_LabFabric": (0.1, 0.11, 0.13, 1), "MAT_LabCopper": (0.72, 0.45, 0.2, 1)})
random.seed(77)

def wedge(it, lx, ly, lz0, w, depth, hf, hb, mat):
    """Box whose top slopes: height hf at the front (+y), hb at the back."""
    x2, y2 = w / 2, depth / 2
    pts = [(-x2, -y2, 0), (x2, -y2, 0), (x2, y2, 0), (-x2, y2, 0), (-x2, -y2, hb), (x2, -y2, hb), (x2, y2, hf), (-x2, y2, hf)]
    vs = [it.mb.v(it.w(lx + p[0], ly + p[1], lz0 + p[2])) for p in pts]
    for idx in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
        f = it.mb.face([vs[i] for i in idx], mat); f and setattr(f, 'smooth', False)

def monitor(it, lx, ly, lz, w, h, mat, arm=True):
    it.box(lx, ly, lz, w, 0.035, h, "MAT_LabDark")
    it.box(lx, ly + 0.02, lz, w - 0.05, 0.01, h - 0.05, mat)
    for k in range(3):
        ln = random.uniform(0.3, 0.8) * (w - 0.15)
        it.box(lx - (w - 0.15) / 2 + ln / 2, ly + 0.027, lz + h * 0.28 - k * h * 0.2, ln, 0.004, 0.025, "MAT_LabWhite")
    if arm:
        it.box(lx, ly - 0.05, lz - h / 2 - 0.1, 0.05, 0.04, 0.22, "MAT_LabDark")
        it.box(lx, ly - 0.05, lz - h / 2 - 0.2, 0.22, 0.12, 0.02, "MAT_LabDark")

def bay(mb, cx, cy, yaw, w):
    it = Item(mb, cx, cy, yaw)
    it.box(0, 0, 0.06, w - 0.1, 1.1, 0.12, "MAT_LabDark")                                                # plinth
    it.box(0, 0, 0.45, w, 1.0, 0.66, "MAT_LabSteel")                                                      # lower body
    wedge(it, 0, 0, 0.78, w, 1.0, 0.1, 0.34, "MAT_LabWhite")                                              # sloped panel
    it.box(0, 0.5, 0.82, w + 0.04, 0.05, 0.06, "MAT_LabDark")                                             # front lip
    # button grid, toggle row, slider row and lights on the slope
    cols = int((w - 0.3) / 0.11)
    for r in range(3):
        for c in range(cols):
            x = -(cols - 1) * 0.055 + c * 0.11
            mat = random.choice(["MAT_LabDark", "MAT_LabDark", "MAT_LabScreenB", "MAT_LabGreen", "MAT_LabAmberLight", "MAT_LabDark"])
            y = 0.28 - r * 0.12
            it.box(x, y, 0.78 + 0.1 + 0.24 * ((0.5 - y) / 1.0) + 0.01, 0.07, 0.07, 0.025, mat)
    for c in range(5):
        it.box(-w / 2 + 0.3 + c * 0.16, -0.12, 1.2, 0.02, 0.1, 0.012, "MAT_LabDark")
        it.box(-w / 2 + 0.3 + c * 0.16, -0.12 + random.uniform(-0.03, 0.03), 1.21, 0.04, 0.03, 0.016, "MAT_LabWhite")
    for c in range(4):
        it.cyl(w / 2 - 0.2 - c * 0.07, -0.3, 1.18, 0.012, 0.03, random.choice(["MAT_LabRed", "MAT_LabGreen", "MAT_LabAmberLight"]), 8)
    it.box(0, -0.25, 1.21, w - 0.3, 0.06, 0.02, "MAT_LabDark")

def console(mb):
    cx, cy = 0.0, 2.5
    bay(mb, cx, cy, math.pi, 2.2)
    for s in (-1, 1): bay(mb, s * 1.62, cy + 0.28, math.pi + s * 0.32, 1.4)
    it = Item(mb, cx, cy, math.pi)
    # monitor wall behind the centre bay (faces -z): two big + three small
    it.box(0, -0.45, 1.9, 0.08, 0.08, 1.0, "MAT_LabDark")
    monitor(it, -0.55, -0.35, 1.7, 0.9, 0.52, "MAT_LabScreen"); monitor(it, 0.55, -0.35, 1.7, 0.9, 0.52, "MAT_LabScreenB")
    monitor(it, 0.0, -0.3, 1.35, 0.6, 0.38, "MAT_LabScreen")
    for s in (-1, 1):
        w = Item(mb, s * 1.62, cy + 0.28, math.pi + s * 0.32)
        monitor(w, 0, -0.1, 1.55, 0.62, 0.4, "MAT_LabScreenB" if s < 0 else "MAT_LabScreen")
    # keyboard + mic + mugs
    it.box(0, 0.12, 1.2, 0.5, 0.16, 0.02, "MAT_LabDark"); it.cyl(0.55, 0.15, 1.15, 0.035, 0.09, "MAT_LabWhite", 10); it.cyl(-0.6, 0.2, 1.15, 0.03, 0.07, "MAT_LabAmberLight", 10)
    it.tube([(0.9, 0.1, 1.15), (0.9, 0.12, 1.35), (0.88, 0.2, 1.42)], 0.012, "MAT_LabDark", 6)

def chair(mb, cx, cy, yaw):
    it = Item(mb, cx, cy, yaw)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        it.tube([(0, 0, 0.12), (0.18 * math.cos(a), 0.18 * math.sin(a), 0.1), (0.31 * math.cos(a), 0.31 * math.sin(a), 0.07)], 0.022, "MAT_LabDark", 5)
        it.cyl(0.33 * math.cos(a), 0.33 * math.sin(a), 0.0, 0.035, 0.06, "MAT_LabDark", 8)
    it.cyl(0, 0, 0.1, 0.035, 0.32, "MAT_LabSteel", 10)
    it.box(0, 0, 0.45, 0.28, 0.2, 0.05, "MAT_LabDark")
    it.prof(0, 0.02, 0.44, [(0.0, 0), (0.25, 0), (0.26, 0.03), (0.23, 0.08), (0.0, 0.09)], "MAT_LabFabric", 16)           # seat
    it.tube([(0, -0.2, 0.55), (0, -0.28, 0.75), (0, -0.28, 1.0)], 0.03, "MAT_LabDark", 6)                                    # back support
    it.box(0, -0.27, 0.82, 0.46, 0.07, 0.34, "MAT_LabFabric"); it.box(0, -0.27, 1.12, 0.4, 0.06, 0.24, "MAT_LabFabric")  # back + upper back
    it.box(0, -0.26, 1.34, 0.22, 0.07, 0.12, "MAT_LabFabric")                                                                # headrest
    for s in (-1, 1):
        it.box(s * 0.27, 0.0, 0.64, 0.04, 0.3, 0.025, "MAT_LabDark"); it.box(s * 0.27, -0.1, 0.57, 0.03, 0.03, 0.15, "MAT_LabDark")

def gauge(it, lx, ly, lz, r=0.085):
    it.cyl(lx, ly, lz, r + 0.012, 0.02, "MAT_LabDark", 18)
    it.cyl(lx, ly + 0.0, lz, r, 0.024, "MAT_LabWhite", 18) if False else None
    it.box(lx, ly + 0.0, lz, 0.001, 0.001, 0.001, "MAT_LabDark")
def gauge_face(it, lx, ly, lz, r):
    # front-facing dial: lathe axis is vertical, so build it from boxes: ring of ticks and a needle
    it.box(lx, ly, lz, r * 2.2, 0.03, r * 2.2, "MAT_LabDark")
    it.box(lx, ly + 0.018, lz, r * 1.85, 0.008, r * 1.85, "MAT_LabWhite")
    for k in range(9):
        a = math.radians(-120 + k * 30)
        it.box(lx + math.sin(a) * r * 0.78, ly + 0.024, lz + math.cos(a) * r * 0.78, 0.008, 0.006, 0.02, "MAT_LabDark")
    a = math.radians(random.uniform(-60, 70))
    it.box(lx + math.sin(a) * r * 0.35, ly + 0.026, lz + math.cos(a) * r * 0.35, 0.008, 0.006, r * 0.8, "MAT_LabRed")

def power_console(mb, cx, cy):
    it = Item(mb, cx, cy, -math.pi / 2); W, D = 1.2, 0.8
    it.box(0, 0, 0.07, W + 0.06, D + 0.06, 0.14, "MAT_LabHazard")                                       # hazard plinth
    it.box(0, 0, 0.93, W, D, 1.62, "MAT_LabSteel")                                                          # body
    it.box(0, 0, 1.78, W + 0.06, D + 0.06, 0.05, "MAT_LabDark")                                             # roof
    it.box(0, D / 2 + 0.01, 1.52, W - 0.1, 0.03, 0.42, "MAT_LabDark")                                       # gauge panel
    for r in range(2):
        for c in range(3): gauge_face(it, -0.36 + c * 0.36, D / 2 + 0.035, 1.6 - r * 0.2, 0.075)
    it.box(0, D / 2 + 0.01, 1.06, W - 0.1, 0.03, 0.52, "MAT_LabWhite")                                      # breaker panel
    for r in range(3):
        for c in range(8):
            x = -0.46 + c * 0.13
            on = random.random() < 0.65
            it.box(x, D / 2 + 0.04, 1.2 - r * 0.15, 0.07, 0.03, 0.09, "MAT_LabDark")
            it.box(x, D / 2 + 0.06, 1.2 - r * 0.15 + (0.025 if on else -0.025), 0.03, 0.03, 0.05, "MAT_LabRed" if (r == 0 and not on) else "MAT_LabSteel")
            it.cyl(x, D / 2 + 0.03, 1.28 - r * 0.15, 0.0, 0.0, "MAT_LabDark", 4) if False else None
    it.box(0, D / 2 + 0.012, 0.52, W - 0.14, 0.03, 0.62, "MAT_LabPlastic")                                  # lower doors
    for s in (-1, 1): it.box(s * 0.04, D / 2 + 0.035, 0.52, 0.02, 0.025, 0.2, "MAT_LabSteel")
    it.box(0, D / 2 + 0.02, 0.52, 0.01, 0.03, 0.62, "MAT_LabDark")
    # status lamps on the roof bar, copper bus bars and conduits
    for k, m in enumerate(("MAT_LabRed", "MAT_LabAmberLight", "MAT_LabGreen")):
        it.cyl(-0.2 + k * 0.2, D / 2 - 0.08, 1.8, 0.05, 0.07, m, 12)
    for k in range(3):
        it.box(W / 2 + 0.03, -0.2 + k * 0.2, 1.3, 0.03, 0.05, 0.9, "MAT_LabCopper")
    for k in range(3):
        it.tube([(-0.25 + k * 0.25, -0.1, 1.8), (-0.25 + k * 0.25, -0.1, 2.0), (-0.25 + k * 0.25, -0.1, 2.3)], 0.045, "MAT_LabSteel", 8)
    for k in range(2):
        it.tube([(-0.3 + k * 0.6, -D / 2, 0.3), (-0.3 + k * 0.6, -D / 2 - 0.25, 0.2), (-0.3 + k * 0.6, -D / 2 - 0.6, 0.0)], 0.035, "MAT_LabDark", 6)

def first_aid(mb, cx, cy, yaw, lz):
    it = Item(mb, cx, cy, yaw)
    it.box(0, 0.09, lz, 0.6, 0.18, 0.5, "MAT_LabWhite"); it.box(0, 0.19, lz, 0.62, 0.02, 0.52, "MAT_LabSteel")
    it.box(0, 0.2, lz, 0.28, 0.01, 0.07, "MAT_LabRed"); it.box(0, 0.2, lz, 0.07, 0.01, 0.28, "MAT_LabRed")
    it.box(0.2, 0.205, lz - 0.17, 0.1, 0.02, 0.02, "MAT_LabSteel")
    it.cyl(0.46, 0.09, lz - 0.25, 0.07, 0.5, "MAT_LabWhite", 12); it.prof(0.46, 0.09, lz + 0.25, [(0.07, 0), (0.025, 0.07)], "MAT_LabSteel", 10)
    for dz in (-0.1, 0.12): it.box(0.46, 0.09, lz + dz, 0.16, 0.04, 0.03, "MAT_LabDark")

def extinguisher(mb, cx, cy, yaw):
    it = Item(mb, cx, cy, yaw)
    it.box(0, 0.03, 0.9, 0.16, 0.05, 0.06, "MAT_LabDark")
    it.cyl(0, 0.13, 0.7, 0.085, 0.42, "MAT_LabRed", 14); it.prof(0, 0.13, 1.12, [(0.085, 0), (0.04, 0.06), (0.03, 0.1)], "MAT_LabRed", 14)
    it.box(0, 0.13, 1.25, 0.1, 0.04, 0.04, "MAT_LabSteel"); it.tube([(0.04, 0.13, 1.15), (0.14, 0.2, 0.95), (0.1, 0.22, 0.78)], 0.012, "MAT_LabDark", 6)
    it.cyl(0, 0.2, 1.0, 0.0, 0.0, "MAT_LabDark", 4) if False else None
    it.box(0, 0.13, 0.95, 0.19, 0.19, 0.04, "MAT_LabHazard")

def hazard_sign(mb, cx, cy, yaw, lz):
    it = Item(mb, cx, cy, yaw)
    it.box(0, 0.015, lz, 0.72, 0.03, 0.52, "MAT_LabDark"); it.box(0, 0.032, lz, 0.66, 0.01, 0.46, "MAT_LabHazard")
    for k in range(6): it.box(-0.28 + k * 0.112, 0.04, lz - 0.2, 0.05, 0.006, 0.05, "MAT_LabDark")
    it.box(0, 0.04, lz + 0.03, 0.06, 0.006, 0.2, "MAT_LabDark"); it.box(0, 0.04, lz - 0.1, 0.06, 0.006, 0.06, "MAT_LabDark")
    it.box(0, 0.05, lz + 0.215, 0.66, 0.012, 0.02, "MAT_LabRed")

def direction_sign(mb, cx, cy, yaw, lz):
    it = Item(mb, cx, cy, yaw)
    it.box(0, 0.05, lz, 2.4, 0.1, 0.5, "MAT_LabDark"); it.box(0, 0.105, lz, 2.3, 0.01, 0.4, "MAT_LabScreen")
    it.box(-0.95, 0.112, lz, 0.5, 0.006, 0.07, "MAT_LabDark"); it.box(-0.78, 0.112, lz + 0.07, 0.07, 0.006, 0.07, "MAT_LabDark"); it.box(-0.78, 0.112, lz - 0.07, 0.07, 0.006, 0.07, "MAT_LabDark")
    for k, ln in enumerate((0.9, 0.7, 0.5)): it.box(0.05 - (0.9 - ln) / 2 + 0.2, 0.112, lz + 0.1 - k * 0.1, ln, 0.006, 0.035, "MAT_LabDark")
    for sx in (-1, 1): it.box(sx * 0.9, 0.0, lz + 0.35, 0.03, 0.03, 0.3, "MAT_LabSteel")

con = MB("Control_Console"); chs = MB("Control_Chairs"); hub = MB("Hub_WallItems"); pwr = MB("Power_Console")
power_console(pwr, -6.9, 3.3)
console(con)
chair(chs, -1.2, 0.9, 0.0); chair(chs, 1.2, 0.9, 0.0)
first_aid(hub, -9.0, -9.35, 0.0, 1.4); first_aid(hub, 9.0, -5.65, math.pi, 1.4)
hazard_sign(hub, 2.0, -9.35, 0.0, 2.4); hazard_sign(hub, -2.0, -5.65, math.pi, 2.4)
direction_sign(hub, 6.0, -9.35, 0.0, 2.8)
for x in (-12.0, 12.0): extinguisher(hub, x, -9.35, 0.0)
extinguisher(hub, -5.0, -5.65, math.pi); extinguisher(hub, 14.0, -5.65, math.pi)
for m in (con, chs, hub, pwr): done(m)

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
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_NeptuneControl.blend")
