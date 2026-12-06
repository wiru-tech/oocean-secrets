# Realistic lab furniture for the Neptune laboratory: replaces the visuals of the old blocky cabinets, benches, displays and specimen tanks.
# Same positions/sizes as the old objects (the old objects keep their colliders and scripts). Blender coords = world (x, z=up, y=Unity z).
# Run: blender --background --factory-startup --python build_lab.py
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())

OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\ResearchStation_NeptuneLab.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\lab_report.json"
random.seed(31)
MATS.update({"MAT_LabWhite": (0.85, 0.88, 0.9, 1), "MAT_LabSteel": (0.55, 0.58, 0.6, 1), "MAT_LabEpoxy": (0.05, 0.06, 0.07, 1), "MAT_LabGlass": (0.6, 0.9, 1.0, 1),
             "MAT_LabLiquid": (0.2, 0.9, 0.6, 1), "MAT_LabScreen": (0.2, 0.9, 1.0, 1), "MAT_LabScreenB": (0.4, 0.6, 1.0, 1), "MAT_LabDark": (0.12, 0.13, 0.15, 1),
             "MAT_LabPlastic": (0.9, 0.9, 0.92, 1), "MAT_LabCoral": (0.5, 1.0, 0.4, 1), "MAT_LabAmber": (0.8, 0.5, 0.1, 1)})
FLOOR = 0.5

class Item:
    """Builder in a local frame: x across, y toward the front (the way the item faces), z up. Origin on the floor under the centre."""
    def __init__(self, mb, cx, cy, yaw=0.0): self.mb, self.cx, self.cy, self.yaw = mb, cx, cy, yaw
    def w(self, lx, ly, lz):
        c, s = math.cos(self.yaw), math.sin(self.yaw)
        return (self.cx + lx * c - ly * s, self.cy + lx * s + ly * c, FLOOR + lz)
    def box(self, lx, ly, lz, sx, sy, sz, mat): self.mb.box(self.w(lx, ly, lz), (sx, sy, sz), mat, self.yaw)
    def cyl(self, lx, ly, lz0, r, h, mat, segs=14, cap=True): self.mb.lathe([(r, 0), (r, h)], segs, self.w(lx, ly, lz0), mat=mat, cap_start=cap, cap_end=cap)
    def prof(self, lx, ly, lz0, pts, mat, segs=14): self.mb.lathe(pts, segs, self.w(lx, ly, lz0), mat=mat, cap_start=True, cap_end=True)
    def tube(self, pts, r, mat, sides=6, caps=True): self.mb.tube([self.w(*p) for p in pts], r, sides, mat, False, caps)

def handle(it, lx, ly, lz, vertical=True, length=0.22):
    if vertical: it.box(lx, ly + 0.02, lz, 0.018, 0.03, length, "MAT_LabSteel")
    else: it.box(lx, ly + 0.02, lz, length, 0.03, 0.018, "MAT_LabSteel")

def bottle(it, lx, ly, lz, h, r, mat):
    it.prof(lx, ly, lz, [(r, 0), (r, h * 0.62), (r * 0.45, h * 0.8), (r * 0.4, h)], mat, 10)

def beaker(it, lx, ly, lz, r, h, level, liquid="MAT_LabLiquid"):
    it.cyl(lx, ly, lz, r, h, "MAT_LabGlass", 12, cap=False)
    it.cyl(lx, ly, lz + 0.01, r * 0.92, h * level, liquid, 12)

# ---------------------------------------------------------------- cabinet 1.6 x 0.7 x 1.8 (width, depth)
def cabinet(mb, cx, cy, yaw, width=1.6, depth=0.7):
    it = Item(mb, cx, cy, yaw); w2 = width / 2
    it.box(0, 0, 0.08, width - 0.06, depth - 0.1, 0.16, "MAT_LabDark")                                 # kick plate
    it.box(0, 0, 0.9, width, depth, 1.5, "MAT_LabWhite")                                                # carcass
    it.box(0, 0.01, 1.69, width + 0.06, depth + 0.06, 0.06, "MAT_LabSteel")                              # top / cornice
    # lower doors (two) with handles
    for s in (-1, 1):
        it.box(s * (w2 / 2 - 0.01), depth / 2 + 0.012, 0.58, w2 - 0.05, 0.03, 0.78, "MAT_LabPlastic")
        handle(it, s * 0.06, depth / 2 + 0.03, 0.58 + 0.15, True)
    it.box(0, depth / 2 + 0.01, 1.03, width - 0.02, 0.03, 0.04, "MAT_LabSteel")                          # rail between lower and upper
    # upper glass doors with shelves and bottles visible
    for s in (-1, 1):
        it.box(s * (w2 / 2 - 0.01), depth / 2 + 0.012, 1.4, w2 - 0.05, 0.03, 0.64, "MAT_LabGlass")
        for fx in (-1, 1):
            it.box(s * (w2 / 2 - 0.01) + fx * (w2 / 2 - 0.045), depth / 2 + 0.022, 1.4, 0.03, 0.04, 0.66, "MAT_LabSteel")
        handle(it, s * 0.06, depth / 2 + 0.035, 1.4, True, 0.16)
    for zs in (1.2, 1.5):
        it.box(0, 0.0, zs, width - 0.08, depth - 0.14, 0.015, "MAT_LabSteel")
        for k in range(7):
            x = -w2 + 0.14 + k * (width - 0.28) / 6
            mat = random.choice(["MAT_LabGlass", "MAT_LabAmber", "MAT_LabLiquid"])
            bottle(it, x, 0.0, zs + 0.01, random.uniform(0.15, 0.24), 0.04, mat)
    for sx in (-1, 1): it.box(sx * (w2 - 0.015), 0, 0.9, 0.03, depth + 0.02, 1.5, "MAT_LabSteel")       # side trim

# ---------------------------------------------------------------- wall display 1.8 x 1.0
def display(mb, cx, cy, yaw, zc, accent):
    it = Item(mb, cx, cy, yaw)
    it.box(0, -0.02, zc - FLOOR, 1.9, 0.1, 1.1, "MAT_LabDark")                                          # back housing
    it.box(0, 0.035, zc - FLOOR, 1.8, 0.02, 1.0, "MAT_LabSteel")                                        # bezel
    it.box(0, 0.048, zc - FLOOR, 1.7, 0.012, 0.9, accent)                                                # glowing glass
    rows = [0.32, 0.18, 0.04, -0.1, -0.24, -0.34]
    for i, z in enumerate(rows):                                                                         # data bars
        ln = random.uniform(0.5, 1.1)
        it.box(-0.75 + ln / 2, 0.056, zc - FLOOR + z, ln, 0.006, 0.035, "MAT_LabWhite")
    it.tube([(0.1 + k * 0.05, 0.058, zc - FLOOR + 0.12 + 0.18 * math.sin(k * 0.9)) for k in range(14)], 0.008, "MAT_LabWhite", 4)
    it.prof(0.55, 0.056, zc - FLOOR - 0.05, [(0.0, 0), (0.2, 0), (0.2, 0.006), (0.17, 0.006), (0.17, 0.003), (0.0, 0.003)], "MAT_LabWhite", 20)
    for sx in (-1, 1): it.box(sx * 0.7, -0.09, zc - FLOOR - 0.4, 0.06, 0.1, 0.25, "MAT_LabDark")

# ---------------------------------------------------------------- bench (long, along the local y axis) 1.5 x 3.0, top at 0.95
def bench(mb, cx, cy, kind):
    it = Item(mb, cx, cy, 0.0); w2, d2, H = 0.75, 1.5, 0.95
    for sx in (-1, 1):
        for sy in (-1, 1):
            it.box(sx * (w2 - 0.09), sy * (d2 - 0.09), (H - 0.05) / 2, 0.07, 0.07, H - 0.05, "MAT_LabSteel")    # legs
        it.box(sx * (w2 - 0.09), 0, 0.2, 0.05, 2 * d2 - 0.2, 0.05, "MAT_LabSteel")                              # side rails (low)
        it.box(sx * (w2 - 0.09), 0, H - 0.12, 0.05, 2 * d2 - 0.2, 0.08, "MAT_LabSteel")                         # side rails (high)
    for sy in (-1, 1):
        it.box(0, sy * (d2 - 0.09), 0.2, 2 * w2 - 0.2, 0.05, 0.05, "MAT_LabSteel")
        it.box(0, sy * (d2 - 0.09), H - 0.12, 2 * w2 - 0.2, 0.05, 0.08, "MAT_LabSteel")
    it.box(0, 0, 0.26, 2 * w2 - 0.14, 2 * d2 - 0.14, 0.03, "MAT_LabPlastic")                                    # lower shelf
    it.box(0, 0, H - 0.025, 2 * w2, 2 * d2, 0.05, "MAT_LabEpoxy")                                              # epoxy top
    it.box(0, 0, H + 0.005, 2 * w2 + 0.02, 2 * d2 + 0.02, 0.012, "MAT_LabSteel")                               # steel edge band (thin)
    # drawer block at the south end
    it.box(0.38, -d2 + 0.42, 0.6, 0.64, 0.7, 0.62, "MAT_LabWhite")
    for k in range(3):
        it.box(0.38, -d2 + 0.075, 0.38 + k * 0.2, 0.6, 0.02, 0.17, "MAT_LabPlastic")
        handle(it, 0.38, -d2 + 0.085, 0.38 + k * 0.2, False, 0.2)
    top = H + 0.012
    if kind == 1:
        # microscope
        it.box(-0.3, -0.7, top + 0.015, 0.22, 0.3, 0.03, "MAT_LabDark")
        it.tube([(-0.3, -0.78, top + 0.03), (-0.3, -0.82, top + 0.2), (-0.3, -0.74, top + 0.34), (-0.3, -0.62, top + 0.36)], 0.025, "MAT_LabWhite", 6)
        it.cyl(-0.3, -0.62, top + 0.30, 0.03, 0.12, "MAT_LabDark", 10)
        it.cyl(-0.3, -0.68, top + 0.43, 0.016, 0.1, "MAT_LabSteel", 8)
        it.box(-0.3, -0.62, top + 0.12, 0.12, 0.1, 0.012, "MAT_LabSteel")
        # test tube rack with 12 tubes
        it.box(0.15, 0.1, top + 0.03, 0.5, 0.16, 0.012, "MAT_LabPlastic")
        it.box(0.15, 0.1, top + 0.12, 0.5, 0.16, 0.012, "MAT_LabPlastic")
        for k in range(8):
            x = -0.07 + k * 0.065
            it.cyl(x, 0.1, top + 0.035, 0.014, 0.17, "MAT_LabGlass", 8, cap=False)
            it.cyl(x, 0.1, top + 0.038, 0.011, 0.1, random.choice(["MAT_LabLiquid", "MAT_LabAmber", "MAT_LabScreenB"]), 8)
        # flasks and beakers
        beaker(it, -0.2, 0.55, top, 0.06, 0.14, 0.6); beaker(it, -0.05, 0.62, top, 0.045, 0.1, 0.5, "MAT_LabAmber")
        it.prof(0.3, 0.6, top, [(0.07, 0), (0.07, 0.01), (0.03, 0.12), (0.03, 0.17), (0.034, 0.17)], "MAT_LabGlass", 12)
        # sink with gooseneck tap at the north end
        it.box(0.0, d2 - 0.35, top - 0.015, 0.56, 0.5, 0.03, "MAT_LabSteel")
        it.box(0.0, d2 - 0.35, top + 0.0, 0.44, 0.38, 0.012, "MAT_LabDark")
        it.tube([(0.0, d2 - 0.12, top), (0.0, d2 - 0.12, top + 0.28), (0.0, d2 - 0.2, top + 0.34), (0.0, d2 - 0.3, top + 0.28)], 0.014, "MAT_LabSteel", 6)
    else:
        # workstation: monitor on an arm, keyboard, mouse
        it.box(-0.25, -0.1, top + 0.01, 0.34, 0.12, 0.012, "MAT_LabDark")
        it.box(-0.25, -0.1, top + 0.14, 0.05, 0.03, 0.26, "MAT_LabDark")
        it.box(-0.25, -0.13, top + 0.38, 0.55, 0.025, 0.32, "MAT_LabDark")
        it.box(-0.25, -0.145, top + 0.38, 0.5, 0.008, 0.28, "MAT_LabScreen")
        it.box(-0.25, -0.33, top + 0.012, 0.36, 0.12, 0.016, "MAT_LabDark")
        it.box(-0.02, -0.33, top + 0.012, 0.06, 0.09, 0.02, "MAT_LabDark")
        # centrifuge
        it.cyl(0.2, 0.6, top, 0.2, 0.16, "MAT_LabWhite", 20)
        it.prof(0.2, 0.6, top + 0.16, [(0.2, 0), (0.18, 0.04), (0.1, 0.07), (0.0, 0.08)], "MAT_LabPlastic", 20)
        it.cyl(0.2, 0.45, top + 0.06, 0.035, 0.012, "MAT_LabScreen", 10)
        # petri dishes + sample trays
        for k in range(4): it.cyl(-0.3, 0.7 + 0.0, top + k * 0.014, 0.06, 0.012, "MAT_LabGlass", 14)
        it.box(0.25, -0.85, top + 0.012, 0.4, 0.28, 0.02, "MAT_LabSteel")
        for k in range(5): it.cyl(0.12 + k * 0.065, -0.85, top + 0.03, 0.02, 0.07, "MAT_LabLiquid", 8)

# ---------------------------------------------------------------- island 2.2 x 1.2 (the cabinet block with doors on both long sides)
def island(mb, cx, cy):
    it = Item(mb, cx, cy, 0.0); w, d, H = 2.2, 1.2, 0.95
    it.box(0, 0, 0.07, w - 0.1, d - 0.1, 0.14, "MAT_LabDark")
    it.box(0, 0, H / 2 + 0.07, w - 0.08, d - 0.1, H - 0.12, "MAT_LabWhite")
    it.box(0, 0, H - 0.025, w + 0.06, d + 0.06, 0.05, "MAT_LabEpoxy")
    for sy in (-1, 1):
        for k in range(4):
            x = -w / 2 + 0.3 + k * 0.53
            it.box(x, sy * (d / 2 - 0.04), 0.5, 0.5, 0.02, 0.72, "MAT_LabPlastic")
            it.box(x, sy * (d / 2 - 0.028), 0.78, 0.48, 0.006, 0.02, "MAT_LabSteel")
            it.box(x, sy * (d / 2 - 0.025), 0.62, 0.2, 0.03, 0.018, "MAT_LabSteel")
    top = H + 0.0
    it.box(0.5, 0.15, top + 0.012, 0.5, 0.3, 0.025, "MAT_LabSteel")
    for k in range(6): it.cyl(0.32 + k * 0.07, 0.15, top + 0.03, 0.02, 0.06, random.choice(["MAT_LabLiquid", "MAT_LabAmber", "MAT_LabScreenB"]), 8)
    it.box(-0.5, -0.1, top + 0.01, 0.34, 0.24, 0.012, "MAT_LabDark")                                     # tablet
    it.box(-0.5, -0.1, top + 0.017, 0.31, 0.21, 0.004, "MAT_LabScreenB")
    beaker(it, 0.1, -0.2, top, 0.05, 0.12, 0.55)

# ---------------------------------------------------------------- specimen tank 0.8 dia
def tank(mb, cx, cy, coral=True):
    it = Item(mb, cx, cy, 0.0); R = 0.4
    it.prof(0, 0, 0, [(R, 0), (R, 0.12), (R - 0.03, 0.16), (R - 0.05, 0.2)], "MAT_LabDark", 24)
    it.cyl(0, 0, 0.2, R - 0.04, 0.012, "MAT_LabScreen", 24)
    it.cyl(0, 0, 0.2, R - 0.02, 1.25, "MAT_LabGlass", 24, cap=False)
    it.cyl(0, 0, 0.215, R - 0.045, 1.1, "MAT_LabLiquid", 24)
    it.prof(0, 0, 1.45, [(R, 0), (R, 0.08), (R - 0.06, 0.12), (R - 0.12, 0.2)], "MAT_LabDark", 24)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.4
        it.tube([(0.2 * math.cos(a), 0.2 * math.sin(a), 1.62), (0.2 * math.cos(a), 0.2 * math.sin(a), 2.0), (0.2 * math.cos(a) * 0.6, 0.2 * math.sin(a) * 0.6, 2.3)], 0.025, "MAT_LabSteel", 6)
    for k in range(4):
        a = 2 * math.pi * k / 4 + 0.78
        it.box(0.37 * math.cos(a), 0.37 * math.sin(a), 0.7, 0.03, 0.03, 1.1, "MAT_LabSteel")           # frame straps
    if coral:
        for k in range(6):
            a = random.uniform(0, 6.28); r0 = random.uniform(0.0, 0.2); x, y = r0 * math.cos(a), r0 * math.sin(a); h = random.uniform(0.3, 0.6)
            it.tube([(x, y, 0.22), (x + random.uniform(-.06, .06), y + random.uniform(-.06, .06), 0.22 + h * 0.5), (x + random.uniform(-.12, .12), y + random.uniform(-.12, .12), 0.22 + h)], 0.025, "MAT_LabCoral", 4)
    it.box(0, R - 0.015, 0.95, 0.12, 0.02, 0.4, "MAT_LabScreen")                                          # level gauge on the front

cab = MB("Lab_Cabinets"); dsp = MB("Lab_Displays"); ben = MB("Lab_Benches"); isl = MB("Lab_Island"); tnk = MB("Lab_Tanks")
cabinet(cab, -16.0, -5.0, 0.0); cabinet(cab, -10.2, -5.0, 0.0)
cabinet(cab, -16.0, 4.5, math.pi); cabinet(cab, -10.0, 4.5, math.pi, 2.2)
display(dsp, -16.0, 4.8, math.pi, 3.1, "MAT_LabScreen"); display(dsp, -10.0, 4.8, math.pi, 3.1, "MAT_LabScreenB")
bench(ben, -16.0, -2.8, 1); bench(ben, -16.0, 2.4, 2)
island(isl, -10.0, -3.2)
tank(tnk, -9.2, 2.6); tank(tnk, -9.2, 3.5)
for m in (cab, dsp, ben, isl, tnk): done(m)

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
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_NeptuneLab.blend")
