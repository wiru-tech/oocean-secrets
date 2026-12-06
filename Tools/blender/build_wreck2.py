# Shipwreck dressing: tilted mast with yards and rigging, broken wooden ribs, bowsprit, tattered sail, kelp and hanging ropes.
# Built in the SAME coordinates as Shipwreck_Exterior.fbx so it sits on the existing wreck (hull x 79..99, y -18..19, bow +y).
# Run: blender --background --factory-startup --python build_wreck.py
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "kit.py")).read())

OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\Shipwreck\Shipwreck_Wooden.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\wreck2_report.json"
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

# ================================================================ planked hull, ribs, deck, castle, rails
EXT = [(-18.4, 85.4, 2.6, 3.4)] + PTS + [(16.5, 92.9, 6.0, 2.0), (19.4, 93.1, 6.5, 0.2)]
def hull_ext(y):
    y = max(-18.4, min(19.4, y))
    for a, b in zip(EXT, EXT[1:]):
        if a[0] <= y <= b[0]:
            t = (y - a[0]) / (b[0] - a[0]); t = t * t * (3 - 2 * t)
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return EXT[-1][1:]
DEPTH = 8.0
def keel_z(y, zd): return zd - DEPTH + 2.2 * max(0.0, (y - 6.0) / 13.4)
def sect(y, phi, inset=0.0, bump=0.0):
    cx, zd, hw = hull_ext(y)
    w = max(0.05, hw - inset + bump); zk = keel_z(y, zd)
    s = math.sin(phi) ** 0.62
    return (cx + w * s, y, zk + (zd - zk) * (1 - math.cos(phi)) ** 1.0 * 1.0 + 0.0)

def hsh(a, b):
    return (math.sin(a * 127.1 + b * 311.7) * 43758.5453) % 1.0

NS = 70; SB = 16
Y0, Y1 = -18.4, 19.4
hullmb = MB("Wreck_Hull")
bm = hullmb.bm; uvl = bm.loops.layers.uv.new("UVMap")
def quad(pts, uvs, mat="MAT_WreckWood", flip=False):
    vs = [bm.verts.new(p) for p in pts]
    if flip: vs = vs[::-1]; uvs = uvs[::-1]
    try: f = bm.faces.new(vs)
    except ValueError: return
    f.material_index = hullmb.slot(mat); f.smooth = False
    for l, uv in zip(f.loops, uvs): l[uvl].uv = uv
ycum = 0.0
for j in range(NS):
    ya = Y0 + (Y1 - Y0) * j / NS; yb = Y0 + (Y1 - Y0) * (j + 1) / NS
    ca = hsh(j // 2, 3.0)
    ramp = 0.0 if abs(ya) > 14 else 0.55 * hsh(j // 3, 9.0)
    ytop = SB - int(ramp * 5)
    for side in (-1, 1):
        for i in range(ytop):
            p0 = (i / SB) * (math.pi / 2); p1 = ((i + 1) / SB) * (math.pi / 2)
            hole = i >= 6 and abs(ya) < 13 and hsh(j // 2 + side * 5, i // 2 + 1.0) < 0.20
            # a big gash amidships on the port side
            if side < 0 and 22 <= j <= 30 and 6 <= i <= 12: hole = True
            if hole: continue
            off = 0.04 if i % 2 else 0.0
            A = sect(ya, p0, 0, off); B = sect(yb, p0, 0, off); C = sect(yb, p1, 0, off); D = sect(ya, p1, 0, off)
            if side < 0:
                A, B, C, D = [(2 * hull_ext(q[1])[0] - q[0], q[1], q[2]) for q in (A, B, C, D)]
            u0 = (ya - Y0) / 5.0; u1 = (yb - Y0) / 5.0
            quad([A, B, C, D], [(u0, i / 14.0), (u1, i / 14.0), (u1, (i + 1) / 14.0), (u0, (i + 1) / 14.0)], flip=(side < 0))
            # inner skin so holes show thickness
            A = sect(ya, p0, 0.2); B = sect(yb, p0, 0.2); C = sect(yb, p1, 0.2); D = sect(ya, p1, 0.2)
            if side < 0:
                A, B, C, D = [(2 * hull_ext(q[1])[0] - q[0], q[1], q[2]) for q in (A, B, C, D)]
            quad([A, B, C, D], [(u0, i / 14.0), (u1, i / 14.0), (u1, (i + 1) / 14.0), (u0, (i + 1) / 14.0)], flip=(side > 0))
done(hullmb)

# keel + stem + stern posts (wood), ribs along the inner skin, sticking up past the gunwale where the planks are gone
ribs = MB("Wreck_Ribs")
keel_pts = [(hull_ext(y)[0], y, keel_z(y, hull_ext(y)[1]) - 0.05) for y in [Y0 + (Y1 - Y0) * k / 14 for k in range(15)]]
ribs.tube(keel_pts, 0.22, 6, "MAT_WreckWood")
for j in range(2, NS - 2, 2):
    y = Y0 + (Y1 - Y0) * j / NS
    top = 0.80 + 0.70 * hsh(j, 4.0)
    for side in (-1, 1):
        pts = []
        for k in range(8):
            ph = (k / 7.0) * (math.pi / 2) * (0.78 + 0.22 * hsh(j + side, 2.0)) if abs(y) < 14 else (k / 7.0) * (math.pi / 2) * 0.95
            q = sect(y, ph, 0.14)
            if side < 0: q = (2 * hull_ext(y)[0] - q[0], q[1], q[2])
            pts.append(q)
        if abs(y) < 14:
            ex = pts[-1]
            pts.append((ex[0] - side * 0.1, ex[1], ex[2] + top * 0.8))
        ribs.tube(pts, 0.09, 4, "MAT_WreckWood")
done(ribs)

# deck planks (some missing), cross beams
deck = MB("Wreck_Deck")
for j in range(0, 17):
    ya = -17.8 + j * 2.2
    cx, zd, hw = hull_ext(ya + 1.1)
    n = int((hw * 2 - 0.5) / 0.9)
    for k in range(n):
        if hsh(j, k + 7.0) < 0.13: continue
        if 3 < j < 14 and abs(k - n / 2) < 1.3 and hsh(j, 5.0) < 0.5: continue    # open hatch
        x = cx - hw + 0.45 + k * 0.9 + 0.45
        deck.box((x + random.uniform(-.03, .03), ya + 1.1, zd - 0.1), (0.84, 2.1, 0.09), "MAT_WreckWood")
for j in range(0, 16):
    y = -17.0 + j * 2.3
    cx, zd, hw = hull_ext(y)
    deck.box((cx, y, zd - 0.35), (hw * 1.9, 0.22, 0.2), "MAT_WreckWood")
done(deck)

# stern castle: back wall with window gaps, side walls, broken roof beams
castle = MB("Wreck_Castle")
ycs, yce = -18.0, -11.0
for side in (-1, 1):
    for k in range(7):
        y = ycs + 0.5 + k * 1.0
        cx, zd, hw = hull_ext(y)
        for b in range(11):
            if k in (2, 3, 4) and 4 <= b <= 8: continue       # windows
            if hsh(k + side, b) < 0.1: continue
            castle.box((cx + side * (hw - 0.2), y, zd + 0.15 + b * 0.25), (0.16, 1.0, 0.23), "MAT_WreckWood")
cx, zd, hw = hull_ext(ycs + 0.1)
for b in range(11):
    for k in range(int((hw * 2 - 0.4) / 1.0)):
        if b in range(4, 9) and k in (1, 2, 4, 5, 6): continue
        if hsh(b, k) < 0.08: continue
        castle.box((cx - hw + 0.4 + k * 1.0 + 0.5, ycs + 0.1, zd + 0.15 + b * 0.25), (0.96, 0.16, 0.23), "MAT_WreckWood")
for k in range(5):
    cx, zd, hw = hull_ext(ycs + 1 + k * 1.5)
    if hsh(k, 8.0) < 0.35: continue
    castle.box((cx, ycs + 1 + k * 1.5, zd + 2.95), (hw * 1.9, 0.2, 0.2), "MAT_WreckWood")
done(castle)

# rails: posts and rails, many missing
rails = MB("Wreck_Rails")
for side in (-1, 1):
    prev = None
    for k in range(24):
        y = -17.0 + k * 1.5
        if hsh(k, side + 6.0) < 0.28: prev = None; continue
        cx, zd, hw = hull_ext(y)
        p = (cx + side * (hw * 0.97), y, zd)
        rails.box((p[0], y, zd + 0.5), (0.12, 0.12, 1.0), "MAT_WreckWood")
        if prev is not None: rails.box((p[0], (y + prev[1]) / 2, zd + 0.95), (0.1, 1.5, 0.1), "MAT_WreckWood")
        prev = (p[0], y)
done(rails)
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
    if o.name == "Wreck_Hull": continue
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
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\Shipwreck_Wooden.blend")
