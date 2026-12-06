# Neptune interior: dresses every room of the existing station with pipes, neon, ribs, windows, tanks, ring lights.
# Visual only (no colliders). Run: blender --background --factory-startup --python build_interior.py
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())

OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\ResearchStation_NeptuneInterior.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\interior_report.json"
WALLS = json.load(open(r"E:\ocean-secrets\Tools\blender\out\wall_ok.json"))
random.seed(11)
MATS.update({"MAT_IntHull": (0.2, 0.26, 0.3, 1), "MAT_IntPipe": (0.3, 0.36, 0.4, 1), "MAT_Neon": (0.3, 1.0, 1.0, 1), "MAT_Screen": (0.1, 0.5, 1.0, 1),
             "MAT_Aquarium": (0.4, 1.0, 0.3, 1), "MAT_AquariumBlue": (0.1, 0.5, 1.0, 1), "MAT_IntGlass": (0.5, 0.9, 1.0, 1),
             "MAT_Hazard": (0.9, 0.7, 0.05, 1), "MAT_Coral": (0.5, 1.0, 0.4, 1)})

FLOOR, CEIL = 0.5, 4.2
ROOMS = {"Hub": (-17.4, 17.4, -9.4, -5.7), "Lab": (-17.4, -8.1, -5.3, 4.8), "Control": (-7.8, 7.8, -5.3, 4.9), "Oxygen": (8.1, 17.4, -5.3, 4.8),
         "Generator": (-17.4, -0.1, 5.2, 17.4), "Storage": (0.1, 17.4, 5.2, 17.4), "DivePrep": (-17.4, -4.2, -17.4, -9.6), "Electrical": (4.2, 17.4, -17.4, -9.6)}
EDGES = ["S", "N", "W", "E"]

def runs(room, edge, min_len=1.2):
    """Free wall stretches [(a0, a1)] along the edge (a = x for S/N, y for W/E)."""
    x0, x1, y0, y1 = ROOMS[room]
    a0 = x0 if edge in "SN" else y0
    bits = WALLS[room][edge]
    out = []; start = None
    for i, b in enumerate(bits + "0"):
        if b == "1" and start is None: start = i
        if b == "0" and start is not None:
            lo, hi = a0 + start * 0.25 + 0.1, a0 + i * 0.25 - 0.1
            if hi - lo >= min_len: out.append((lo, hi))
            start = None
    return out

def at(room, edge, a, off, z):
    """Point on the wall line (offset inward) and the inward normal."""
    x0, x1, y0, y1 = ROOMS[room]
    if edge == "S": return Vector((a, y0 + off, z)), Vector((0, 1, 0))
    if edge == "N": return Vector((a, y1 - off, z)), Vector((0, -1, 0))
    if edge == "W": return Vector((x0 + off, a, z)), Vector((1, 0, 0))
    return Vector((x1 - off, a, z)), Vector((-1, 0, 0))

def seg_box(mb, room, edge, a0, a1, off, z0, z1, depth, mat):
    """Box along a wall stretch."""
    p0, n = at(room, edge, a0, off, 0); p1, _ = at(room, edge, a1, off, 0)
    c = (p0 + p1) / 2; c.z = (z0 + z1) / 2
    length = abs(a1 - a0)
    if edge in "SN": mb.box(c, (length, depth, z1 - z0), mat)
    else: mb.box(c, (depth, length, z1 - z0), mat)

def seg_tube(mb, room, edge, a0, a1, off, z, r, mat, sides=6):
    p0, _ = at(room, edge, a0, off, z); p1, _ = at(room, edge, a1, off, z)
    mb.tube([p0, p1], r, sides, mat)

def rib(mb, room, edge, a, off, mat="MAT_IntHull"):
    p, _ = at(room, edge, a, off, (FLOOR + CEIL) / 2)
    if edge in "SN": mb.box(p, (0.16, 0.14, CEIL - FLOOR), mat)
    else: mb.box(p, (0.14, 0.16, CEIL - FLOOR), mat)

# ------------------------------------------------------------------ builders
walls = MB("Interior_WallDetails"); neon = MB("Interior_Neon"); ceil = MB("Interior_Ceiling")
pipes = MB("Interior_Pipes"); special = MB("Interior_Props"); glass = MB("Interior_Glass"); screens = MB("Interior_Screens")

def dress_walls(room, posters=False, windows=False):
    for e in EDGES:
        for (a0, a1) in runs(room, e):
            # baseboard + neon strip + upper tray + ceiling edge strip
            seg_box(walls, room, e, a0, a1, 0.05, FLOOR, FLOOR + 0.4, 0.1, "MAT_IntHull")
            seg_box(neon, room, e, a0, a1, 0.07, FLOOR + 0.44, FLOOR + 0.5, 0.05, "MAT_Neon")
            seg_box(walls, room, e, a0, a1, 0.08, 3.65, 3.8, 0.2, "MAT_IntHull")
            seg_box(neon, room, e, a0, a1, 0.07, CEIL - 0.12, CEIL - 0.06, 0.05, "MAT_Neon")
            # horizontal pipe bundle (three pipes, two sizes)
            for z, r in ((1.35, 0.07), (1.62, 0.09), (3.3, 0.08)):
                seg_tube(pipes, room, e, a0, a1, 0.16, z, r, "MAT_IntPipe")
            # ribs with clamps
            a = a0
            while a <= a1:
                rib(walls, room, e, a, 0.08)
                for z in (1.35, 1.62, 3.3):
                    p, _ = at(room, e, a, 0.16, z)
                    walls.box(p, (0.22, 0.22, 0.14), "MAT_IntHull")
                a += 1.5
            # vertical drop pipe now and then
            if a1 - a0 > 3:
                am = (a0 + a1) / 2
                p, _ = at(room, e, am, 0.3, 0)
                pipes.tube([(p.x, p.y, FLOOR), (p.x, p.y, CEIL - 0.05)], 0.11, 8, "MAT_IntPipe")
            if posters and a1 - a0 > 3.0:
                p, n = at(room, e, (a0 + a1) / 2, 0.06, 2.1)
                if e in "SN": screens.box(p, (1.6, 0.05, 1.0), "MAT_Screen")
                else: screens.box(p, (0.05, 1.6, 1.0), "MAT_Screen")
            if windows and a1 - a0 >= 3.2:
                win(room, e, (a0 + a1) / 2)

def win(room, e, a, w=2.8, h=1.7, z0=1.2):
    p, n = at(room, e, a, 0.06, z0 + h / 2)
    horiz = e in "SN"
    sx, sy = (w, 0.06) if horiz else (0.06, w)
    screens.box(p, (sx, sy, h), "MAT_AquariumBlue")
    t = 0.14
    for dz in (-h / 2, h / 2):
        c = p.copy(); c.z += dz
        special.box(c, ((w + 0.3) if horiz else 0.2, 0.2 if horiz else (w + 0.3), t), "MAT_IntHull")
    for da in (-w / 2, w / 2):
        c = p.copy()
        if horiz: c.x += da
        else: c.y += da
        special.box(c, (t if horiz else 0.2, 0.2 if horiz else t, h + 0.14), "MAT_IntHull")
    # hazard corner marks
    for da in (-w / 2, w / 2):
        c = p.copy(); c.z += h / 2 - 0.12
        if horiz: c.x += da
        else: c.y += da
        special.box(c, (0.14 if horiz else 0.22, 0.22 if horiz else 0.14, 0.3), "MAT_Hazard")

def dress_ceiling(room, lights=True):
    x0, x1, y0, y1 = ROOMS[room]
    w, d = x1 - x0, y1 - y0
    along_x = w >= d
    L = w if along_x else d; S = d if along_x else w
    # cross ribs every 1.8 m
    t = 0.9
    while t < L:
        if along_x: ceil.box(((x0 + t), (y0 + y1) / 2, CEIL - 0.08), (0.18, S - 0.4, 0.16), "MAT_IntHull")
        else: ceil.box(((x0 + x1) / 2, (y0 + t), CEIL - 0.08), (S - 0.4, 0.18, 0.16), "MAT_IntHull")
        t += 1.8
    # two neon lines and two ceiling pipes along the room
    for f in (0.3, 0.7):
        if along_x:
            ceil.box(((x0 + x1) / 2, y0 + S * f, CEIL - 0.05), (L - 0.8, 0.14, 0.05), "MAT_Neon")
            pipes.tube([(x0 + 0.4, y0 + S * (f + (0.12 if f < 0.5 else -0.12)), CEIL - 0.35), (x1 - 0.4, y0 + S * (f + (0.12 if f < 0.5 else -0.12)), CEIL - 0.35)], 0.09, 6, "MAT_IntPipe")
        else:
            ceil.box((x0 + S * f, (y0 + y1) / 2, CEIL - 0.05), (0.14, L - 0.8, 0.05), "MAT_Neon")
            pipes.tube([(x0 + S * (f + (0.12 if f < 0.5 else -0.12)), y0 + 0.4, CEIL - 0.35), (x0 + S * (f + (0.12 if f < 0.5 else -0.12)), y1 - 0.4, CEIL - 0.35)], 0.09, 6, "MAT_IntPipe")
    # round recessed lights
    if lights:
        n = max(2, int(L // 3))
        for i in range(n):
            tt = L * (i + 0.5) / n
            c = ((x0 + tt, (y0 + y1) / 2) if along_x else ((x0 + x1) / 2, y0 + tt))
            ceil.lathe([(0.3, 0.0), (0.3, 0.05)], 12, (c[0], c[1], CEIL - 0.13), cap_start=True, cap_end=True, mat="MAT_Neon")

def floor_lines(room, step=2.0):
    x0, x1, y0, y1 = ROOMS[room]
    x = x0 + step
    while x < x1 - 0.1: special.box((x, (y0 + y1) / 2, FLOOR + 0.012), (0.03, y1 - y0 - 0.2, 0.02), "MAT_IntHull"); x += step
    y = y0 + step
    while y < y1 - 0.1: special.box(((x0 + x1) / 2, y, FLOOR + 0.012), (x1 - x0 - 0.2, 0.03, 0.02), "MAT_IntHull"); y += step

def ring_light(cx, cy, z, R, rotate=0.0):
    """Big round ceiling light like the lab reference: housing ring, 8 glowing panels, hanging rods."""
    special.tube([(cx + (R + 0.25) * math.cos(2 * math.pi * k / 28), cy + (R + 0.25) * math.sin(2 * math.pi * k / 28), z) for k in range(28)], 0.12, 6, "MAT_IntHull", closed=True)
    neon.tube([(cx + R * math.cos(2 * math.pi * k / 28), cy + R * math.sin(2 * math.pi * k / 28), z - 0.02) for k in range(28)], 0.06, 6, "MAT_Neon", closed=True)
    for k in range(8):
        a = 2 * math.pi * k / 8 + rotate
        c = (cx + R * 0.62 * math.cos(a), cy + R * 0.62 * math.sin(a), z - 0.05)
        neon.box(c, (R * 0.55, R * 0.30, 0.06), "MAT_Neon", a + math.pi / 2)
    special.lathe([(R * 0.2, z - 0.08), (R * 0.2, z + 0.08)], 12, (cx, cy, 0), cap_start=True, cap_end=True, mat="MAT_IntHull")
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        pipes.tube([(cx + (R + 0.25) * math.cos(a), cy + (R + 0.25) * math.sin(a), z + 0.1), (cx + (R + 0.25) * math.cos(a), cy + (R + 0.25) * math.sin(a), CEIL - 0.05)], 0.05, 6, "MAT_IntPipe")

def tank(cx, cy, R=0.85, H=2.3):
    special.lathe([(R + 0.1, FLOOR), (R + 0.1, FLOOR + 0.35), (R, FLOOR + 0.35)], 16, (cx, cy, 0), cap_start=True, mat="MAT_IntHull")
    glass.lathe([(R, FLOOR + 0.35), (R, FLOOR + 0.35 + H)], 16, (cx, cy, 0), mat="MAT_IntGlass", cap_end=True)
    special.lathe([(R + 0.08, FLOOR + 0.35 + H), (R + 0.08, FLOOR + 0.45 + H), (R - 0.2, FLOOR + 0.45 + H)], 16, (cx, cy, 0), cap_end=True, mat="MAT_IntHull")
    # glowing coral / water inside
    screens.lathe([(R - 0.08, FLOOR + 0.4), (R - 0.08, FLOOR + 0.4 + H - 0.2)], 12, (cx, cy, 0), mat="MAT_Aquarium", cap_end=True)
    for i in range(7):
        a = random.uniform(0, 2 * math.pi); r = random.uniform(0, R * 0.5); z = FLOOR + 0.45 + random.uniform(0, 0.8)
        special.lathe([(random.uniform(0.08, 0.16), 0.0), (0.02, random.uniform(0.4, 0.9))], 6, (cx + r * math.cos(a), cy + r * math.sin(a), z), mat="MAT_Coral", cap_start=True)

def pool(cx, cy, w, d):
    t = 0.12
    special.box((cx, cy, FLOOR + 0.02), (w, d, 0.04), "MAT_IntHull")
    screens.box((cx, cy, FLOOR + 0.045), (w - 0.5, d - 0.5, 0.02), "MAT_AquariumBlue")
    for dx, dy, sx, sy in ((0, d / 2, w + t, t), (0, -d / 2, w + t, t), (w / 2, 0, t, d + t), (-w / 2, 0, t, d + t)):
        special.box((cx + dx, cy + dy, FLOOR + 0.05), (sx, sy, 0.06), "MAT_Hazard")
    for i in range(6):
        a = 2 * math.pi * i / 6
        neon.box((cx + (w / 2 - 0.15) * (1 if i % 2 else -1), cy + (d / 2 - 0.1) * math.sin(a) * 0.9, FLOOR + 0.07), (0.07, 0.07, 0.03), "MAT_Neon")

# ------------------------------------------------------------------ rooms
for name in ROOMS:
    dress_walls(name, posters=(name in ("Hub", "Oxygen")), windows=(name in ("Control",)))
    dress_ceiling(name, lights=(name not in ("Lab",)))
    floor_lines(name, 2.0 if name != "Hub" else 1.4)

# lab: ring light, small ring, basin, tanks, two aquarium windows on the west wall
ring_light(-12.75, -0.25, 3.7, 3.0)
ring_light(-12.75, 3.1, 3.95, 1.3, 0.3)
special.tube([(-12.75 + 2.7 * math.cos(2 * math.pi * k / 36), -0.25 + 2.7 * math.sin(2 * math.pi * k / 36), FLOOR + 0.03) for k in range(36)], 0.06, 6, "MAT_IntHull", closed=True)
neon.tube([(-12.75 + 2.85 * math.cos(2 * math.pi * k / 36), -0.25 + 2.85 * math.sin(2 * math.pi * k / 36), FLOOR + 0.05) for k in range(36)], 0.035, 5, "MAT_Neon", closed=True)
tank(-13.1, 3.85); tank(-13.1, -4.4)
win("Lab", "W", -2.6, w=2.6, h=1.6, z0=1.2); win("Lab", "W", 2.2, w=2.6, h=1.6, z0=1.2)
# control room: floor pools like the observation-deck reference
pool(-3.4, -2.6, 3.6, 1.5); pool(3.4, -2.6, 3.6, 1.5)

for mb in (walls, neon, ceil, pipes, special, glass, screens):
    done(mb)

# ------------------------------------------------------------------ UV, stats, export
tris = {}
for o in objs:
    tris[o.name] = sum(len(p.vertices) - 2 for p in o.data.polygons)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT'); o.select_set(False)
json.dump({"tris": tris, "total": sum(tris.values())}, open(REPORT, "w"), indent=1)
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                         path_mode='COPY', embed_textures=False, bake_space_transform=True, add_leaf_bones=False)
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_NeptuneInterior.blend")
