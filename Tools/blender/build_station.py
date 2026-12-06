# Builds the Neptune exterior add-ons (domes, tunnels, pipes, details) around the existing Station_Exterior.fbx.
# Run: blender --background --factory-startup --python build_station.py     (Blender 4.x / 5.x)
import bpy, bmesh, math, random, json, mathutils
from mathutils import Vector, Matrix

OUT_FBX = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\ResearchStation_Neptune.fbx"
EXISTING = r"E:\ocean-secrets\Assets\OceanSecrets\Models\ResearchStation\Station_Exterior.fbx"
REPORT = r"E:\ocean-secrets\Tools\blender\out\report.json"
random.seed(7)

# viewport colours only (Unity re-maps every slot by name)
MATS = {
    "MAT_HullMetal": (0.45, 0.5, 0.55, 1), "MAT_GlassDome": (0.4, 0.9, 1.0, 1), "MAT_RustLower": (0.5, 0.25, 0.12, 1),
    "MAT_Pipes": (0.25, 0.3, 0.33, 1), "MAT_WarningStripe": (0.9, 0.7, 0.05, 1), "MAT_WindowGlass": (0.2, 0.8, 0.9, 1),
    "MAT_Lights": (0.0, 1.0, 0.8, 1), "MAT_EntryRamp": (0.35, 0.35, 0.38, 1), "MAT_Coral": (0.4, 1.0, 0.5, 1),
}
mat_cache = {}
def material(name):
    if name not in mat_cache:
        m = bpy.data.materials.new(name); m.diffuse_color = MATS[name]; mat_cache[name] = m
    return mat_cache[name]

class MB:
    """Mesh builder: one bmesh, material slots by name."""
    def __init__(self, name): self.name = name; self.bm = bmesh.new(); self.slots = []
    def slot(self, mat):
        if mat not in self.slots: self.slots.append(mat)
        return self.slots.index(mat)
    def face(self, verts, mat):
        try: f = self.bm.faces.new(verts); f.material_index = self.slot(mat); f.smooth = True; return f
        except ValueError: return None
    def v(self, p): return self.bm.verts.new(p)

    def lathe(self, profile, segs, center=(0, 0, 0), axis='Z', mat="MAT_HullMetal", cap_start=False, cap_end=False, rust_below=None, flat=False):
        """Revolve [(radius, height)...] about local Z; axis rotates Z to X/Y; rust_below = local face-centre z fraction -> MAT_RustLower."""
        rot = Matrix.Identity(4)
        if axis == 'X': rot = Matrix.Rotation(math.radians(90), 4, 'Y')
        elif axis == 'Y': rot = Matrix.Rotation(-math.radians(90), 4, 'X')
        elif axis == '-X': rot = Matrix.Rotation(-math.radians(90), 4, 'Y')
        elif axis == '-Y': rot = Matrix.Rotation(math.radians(90), 4, 'X')
        T = Matrix.Translation(center) @ rot
        rings = []
        for (r, h) in profile:
            if r < 1e-5: rings.append([self.v(T @ Vector((0, 0, h)))] * segs); continue
            rings.append([self.v(T @ Vector((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), h))) for k in range(segs)])
        for i in range(len(rings) - 1):
            for k in range(segs):
                k2 = (k + 1) % segs
                a, b, c, d = rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]
                vs = [x for n, x in enumerate([a, b, c, d]) if x not in [a, b, c, d][:n]]
                if len(vs) < 3: continue
                m = mat
                if rust_below is not None:
                    zc = sum((T.inverted() @ x.co).z for x in vs) / len(vs)
                    # rust on the underside (face centre direction pointing down)
                    ang = math.atan2(sum((T.inverted() @ x.co).y for x in vs), sum((T.inverted() @ x.co).x for x in vs))
                    m = "MAT_RustLower" if False else mat
                f = self.face(vs, m)
                if f is not None and flat: f.smooth = False
        if cap_start and profile[0][0] > 1e-5:
            f = self.face(list(reversed(rings[0])), mat); f and setattr(f, 'smooth', False)
        if cap_end and profile[-1][0] > 1e-5:
            f = self.face(list(rings[-1]), mat); f and setattr(f, 'smooth', False)

    def box(self, center, size, mat="MAT_HullMetal", rotz=0.0):
        sx, sy, sz = size[0] / 2, size[1] / 2, size[2] / 2
        R = Matrix.Translation(center) @ Matrix.Rotation(rotz, 4, 'Z')
        pts = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz), (-sx, -sy, sz), (sx, -sy, sz), (sx, sy, sz), (-sx, sy, sz)]
        vs = [self.v(R @ Vector(p)) for p in pts]
        for idx in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
            f = self.face([vs[i] for i in idx], mat); f and setattr(f, 'smooth', False)

    def tube(self, pts, r, sides=5, mat="MAT_Pipes", closed=False, caps=True):
        pts = [Vector(p) for p in pts]; n = len(pts)
        tans = []
        for i in range(n):
            a = pts[(i - 1) % n] if closed else pts[max(i - 1, 0)]
            b = pts[(i + 1) % n] if closed else pts[min(i + 1, n - 1)]
            tans.append((b - a).normalized())
        ref = Vector((0, 0, 1)) if abs(tans[0].z) < 0.9 else Vector((1, 0, 0))
        nrm = tans[0].cross(ref).normalized()
        rings = []
        for i in range(n):
            t = tans[i]; nrm = (nrm - t * nrm.dot(t)).normalized(); b = t.cross(nrm)
            rings.append([self.v(pts[i] + (nrm * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)])
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            for k in range(sides):
                k2 = (k + 1) % sides
                f = self.face([rings[i][k], rings[i][k2], rings[j][k2], rings[j][k]], mat)
                if f is not None: f.smooth = True
        if caps and not closed:
            self.face(list(reversed(rings[0])), mat); self.face(list(rings[-1]), mat)

    def finish(self):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
        mesh = bpy.data.meshes.new(self.name); bm.to_mesh(mesh); bm.free()
        for s in self.slots: mesh.materials.append(material(s))
        obj = bpy.data.objects.new(self.name, mesh); bpy.context.scene.collection.objects.link(obj)
        # unwrap: box-style projection is enough for the tiling shaders; Smart UV for everything
        return obj

objs = []
def done(mb): o = mb.finish(); objs.append(o); return o

# ---------------------------------------------------------------- helpers
def arc(R, H, steps):
    return [(R * math.cos(math.radians(90 * i / steps)), H * math.sin(math.radians(90 * i / steps))) for i in range(steps + 1)]

lights = {}   # name -> list of positions (for the report)

def dome(name, cx, cy, base_z, R, H, rib_mb, segs=16, steps=6):
    mb = MB(name)
    mb.lathe(arc(R, H, steps), segs, (cx, cy, base_z), mat="MAT_GlassDome")
    o = done(mb)
    # frame: base collar, ring at mid height and 4 ribs
    rib_mb.lathe([(R + 0.18, -0.35), (R + 0.18, 0.15), (R + 0.05, 0.15)], segs, (cx, cy, base_z), cap_start=True, mat="MAT_HullMetal")
    ring_h = H * 0.6; ring_r = R * math.sqrt(max(0.0, 1 - 0.36)) * 1.01
    rib_mb.tube([(cx + ring_r * math.cos(2 * math.pi * k / segs), cy + ring_r * math.sin(2 * math.pi * k / segs), base_z + ring_h) for k in range(segs)], 0.05, 4, "MAT_HullMetal", closed=True)
    for a in range(4):
        ang = a * math.pi / 2 + math.pi / 4
        rib_mb.tube([(cx + R * 1.015 * math.cos(math.radians(t)) * math.cos(ang), cy + R * 1.015 * math.cos(math.radians(t)) * math.sin(ang), base_z + H * 1.015 * math.sin(math.radians(t))) for t in (0, 20, 40, 60, 80, 90)], 0.05, 4, "MAT_HullMetal")
    lights.setdefault("dome", []).append((name, cx, cy, base_z + H * 0.4))
    return o

# ---------------------------------------------------------------- load the existing exterior for reference (pillar positions)
bpy.ops.import_scene.fbx(filepath=EXISTING)
existing = list(bpy.data.objects)
pillars = []
for o in existing:
    if o.name.startswith("Pillar_Support_"):
        ws = [o.matrix_world @ Vector(c) for c in o.bound_box]
        pillars.append(((min(w.x for w in ws) + max(w.x for w in ws)) / 2, (min(w.y for w in ws) + max(w.y for w in ws)) / 2))
SEABED = -0.8

# ================================================================ TOWER (central building: drum, tier, window band, pilasters)
tower = MB("Station_Tower")
tower.lathe([(5.0, 6.0), (5.0, 8.2)], 24, (0, 0, 0), cap_end=False, mat="MAT_HullMetal")
tower.lathe([(5.2, 8.2), (5.2, 8.5), (4.2, 8.5), (4.2, 9.0), (4.0, 9.0)], 24, (0, 0, 0), cap_end=True, mat="MAT_HullMetal")
for zc in (6.4, 7.8):
    tower.tube([(5.06 * math.cos(2 * math.pi * k / 24), 5.06 * math.sin(2 * math.pi * k / 24), zc) for k in range(24)], 0.07, 4, "MAT_HullMetal", closed=True)
for k in range(8):
    a = 2 * math.pi * k / 8 + math.pi / 8
    tower.box((5.05 * math.cos(a), 5.05 * math.sin(a), 7.1), (0.35, 0.18, 2.2), "MAT_HullMetal", a + math.pi / 2)
tower_win = MB("Station_Windows")
for k in range(16):
    a = 2 * math.pi * (k + 0.5) / 16
    tower_win.box((5.02 * math.cos(a), 5.02 * math.sin(a), 7.1), (0.9, 0.1, 0.7), "MAT_WindowGlass", a + math.pi / 2)
# station name
done(tower)
# NEPTUNE text: built from boxes (block letters) on the front of the tower so no font data is needed
LET = {"N": ["X...X", "XX..X", "X.X.X", "X..XX", "X...X"], "E": ["XXXX", "X...", "XXX.", "X...", "XXXX"], "P": ["XXX.", "X..X", "XXX.", "X...", "X..."],
       "T": ["XXXXX", "..X..", "..X..", "..X..", "..X.."], "U": ["X...X", "X...X", "X...X", "X...X", ".XXX."]}
name_mb = MB("Station_NameText")
name_mb.box((0, -4.75, 7.85), (4.7, 0.8, 0.8), "MAT_HullMetal")
word = "NEPTUNE"; cell = 0.1; xcur = 0.0; letters = []
for ch in word:
    g = LET[ch]; letters.append((xcur, g)); xcur += (len(g[0]) + 1) * cell
total = xcur - cell
for (x0, g) in letters:
    for r, row in enumerate(g):
        for c, bit in enumerate(row):
            if bit == "X":
                name_mb.box((-total / 2 + x0 + c * cell + cell / 2, -5.15 - 0.04, 8.05 - r * cell), (cell, 0.07, cell), "MAT_Lights")
done(name_mb)

# ================================================================ DOMES
ribs = MB("Station_DomeFrames")
dome("Station_DomeLarge", 0, 0, 9.0, 3.6, 2.8, ribs)
dome("Station_DomeSmall_L", -11, -2, 5.0, 3.0, 2.2, ribs)
dome("Station_DomeSmall_R", 11, -2, 5.0, 3.0, 2.2, ribs)
dome("Station_DomeSmall_Back", 0, 12.5, 5.0, 2.0, 1.5, ribs)
dome("Station_DomeSmall_Front", 0, -11, 5.0, 2.4, 1.8, ribs)
done(ribs)
# interiors seen through the glass: floor disc, desks, glowing screens
inner = MB("Station_DomeInterior")
for (cx, cy, bz, R) in [(0, 0, 9.0, 3.6), (-11, -2, 5.0, 3.0), (11, -2, 5.0, 3.0), (0, 12.5, 5.0, 2.0), (0, -11, 5.0, 2.4)]:
    inner.lathe([(R - 0.3, 0.05), (R - 0.3, 0.12)], 14, (cx, cy, bz), cap_end=True, mat="MAT_HullMetal")
    for s in (-1, 1):
        inner.box((cx + s * R * 0.45, cy, bz + 0.55), (0.9, 0.5, 0.9), "MAT_HullMetal")
        inner.box((cx + s * R * 0.45, cy + 0.05, bz + 1.15), (0.7, 0.06, 0.4), "MAT_Lights")
    inner.lathe([(0.12, 0.1), (0.12, 1.1)], 8, (cx, cy, bz), cap_end=True, mat="MAT_Lights")
done(inner)

# ================================================================ TUNNELS (left / right), end modules, legs, hatches
legs = MB("Station_Legs")
details = MB("Station_Details")
def tunnel(side, name):
    s = side  # -1 left, +1 right
    mb = MB(name)
    z0 = 2.6
    # main tube: x from 17.5 to 24, hull on top, rust on the underside (two lathes: full tube + lower band overlay)
    x_in, x_out = 17.5, 24.0
    mb.lathe([(1.5, 0.0), (1.5, x_out - x_in)], 16, (s * x_in, 0, z0), axis='X' if s > 0 else '-X', mat="MAT_HullMetal")
    # end module (wider) with flat end cap and bevel ring
    mb.lathe([(1.5, 0.0), (2.1, 0.5), (2.1, 3.0), (1.9, 3.3)], 16, (s * x_out, 0, z0), axis='X' if s > 0 else '-X', cap_end=True, mat="MAT_HullMetal")
    # collar rings
    for xr in (19.5, 22.0, 24.0, 26.3):
        mb.tube([(s * xr, (1.55 if xr < 24 else 2.15) * math.cos(2 * math.pi * k / 16), z0 + (1.55 if xr < 24 else 2.15) * math.sin(2 * math.pi * k / 16)) for k in range(16)], 0.08, 4, "MAT_HullMetal", closed=True)
    # hatch on the end cap: ring + wheel
    xe = s * (x_out + 3.3)
    hz = z0
    mb.tube([(xe + s * 0.05, 1.0 * math.cos(2 * math.pi * k / 16), hz + 1.0 * math.sin(2 * math.pi * k / 16)) for k in range(16)], 0.1, 4, "MAT_HullMetal", closed=True)
    mb.lathe([(1.0, 0.0), (1.0, 0.06)], 16, (xe + s * 0.02, 0, hz), axis='X' if s > 0 else '-X', cap_end=True, mat="MAT_WarningStripe")
    for a in range(3):
        ang = a * math.pi / 3
        details.box((xe + s * 0.15, 0.0, hz), (0.06, 1.2, 0.08), "MAT_HullMetal", 0)
        mb.box((xe + s * 0.15, 0.55 * math.cos(ang), hz + 0.55 * math.sin(ang)), (0.06, 0.12, 0.12), "MAT_HullMetal")
    # warning-stripe bands near the end
    mb.lathe([(2.13, 0.55), (2.13, 0.95)], 16, (s * x_out, 0, z0), axis='X' if s > 0 else '-X', mat="MAT_WarningStripe")
    # port windows (round) on the front side
    for xp in (19.0, 21.0, 22.8):
        mb.lathe([(0.32, 0.0), (0.32, 0.12)], 10, (s * xp, -1.5 + 0.01, z0 + 0.2), axis='-Y', cap_end=True, mat="MAT_WindowGlass")
    # exterior lights
    for xp in (19.8, 22.6):
        for ys in (-1, 1):
            details.lathe([(0.1, 0.0), (0.1, 0.3)], 8, (s * xp, ys * 1.55, z0 - 0.1), axis='Y' if ys > 0 else '-Y', cap_end=True, mat="MAT_Lights")
            lights.setdefault("tunnel", []).append((name, s * xp, ys * 1.9, z0 - 0.1))
    # vent grid on top
    for i in range(5):
        details.box((s * 21.0, -0.5 + i * 0.25, z0 + 1.55), (1.4, 0.1, 0.1), "MAT_Pipes")
    details.box((s * 21.0, 0.0, z0 + 1.47), (1.6, 1.4, 0.06), "MAT_Pipes")
    # supports: two legs per tunnel down to the seabed + foot plates
    for xl in (19.2, 24.6):
        legs.box((s * xl, 0, (z0 - 1.4 + SEABED) / 2), (0.6, 2.6, (z0 - 1.4) - SEABED), "MAT_HullMetal")
        legs.box((s * xl, 0, SEABED + 0.1), (1.4, 3.2, 0.2), "MAT_RustLower")
    return done(mb)
tunnel(-1, "Station_TunnelLeft"); tunnel(1, "Station_TunnelRight")
done(legs); done(details)

# ================================================================ PIPES and CABLES
pipes = MB("Station_Pipes")
def bez(p0, p1, p2, p3, n=10):
    out = []
    for i in range(n + 1):
        t = i / n; u = 1 - t
        out.append(tuple(u ** 3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t ** 3 * d for a, b, c, d in zip(p0, p1, p2, p3)))
    return out
vents = MB("Station_BubbleVents")
for s in (-1, 1):
    for ys in (-0.9, 0.9):
        # pipe from the tunnel underside to the seabed, along the ground, up a short vent stack
        pts = bez((s * 19.8, ys, 1.2), (s * 19.8, ys * 1.6, 0.2), (s * 21.0, ys * 2.0, SEABED + 0.3), (s * 22.5, ys * 2.4, SEABED + 0.35))
        pipes.tube(pts, 0.17, 6, "MAT_Pipes")
        for p in (pts[3], pts[7]):
            pipes.tube([(p[0] - 0.18, p[1], p[2]), (p[0] + 0.18, p[1], p[2])], 0.24, 8, "MAT_Pipes")
        pipes.tube([(s * 22.5, ys * 2.4, SEABED + 0.35), (s * 23.6, ys * 2.6, SEABED + 0.35), (s * 23.9, ys * 2.7, SEABED + 1.4)], 0.17, 6, "MAT_Pipes", caps=False)
        vents.lathe([(0.3, 0.0), (0.18, 0.25)], 8, (s * 23.9, ys * 2.7, SEABED + 1.4), cap_end=True, mat="MAT_Pipes")
    # cables: sag between the roof edge and the tunnel roof; dangling bundles under the tunnel
    for ys in (-6.0, 6.0):
        a = (s * 17.7, ys, 4.9); b = (s * 20.5, ys * 0.15, 4.1)
        pipes.tube(bez(a, (a[0] + s * 0.5, a[1], 3.3), (b[0] - s * 0.4, b[1], 3.0), b, 8), 0.06, 4, "MAT_Pipes")
        pipes.tube(bez((a[0], a[1] + 0.2, a[2] - 0.05), (a[0] + s * 0.6, a[1] + 0.2, 3.1), (b[0] - s * 0.5, b[1] + 0.2, 2.8), (b[0], b[1] + 0.2, b[2] - 0.1), 8), 0.05, 4, "MAT_Pipes")
    for xd in (21.0, 23.0):
        top = (s * xd, 0.6, 1.1)
        pipes.tube(bez(top, (top[0], 0.9, 0.5), (top[0] + s * 0.4, 1.1, -0.2), (top[0] + s * 0.5, 1.0, SEABED + 0.2), 8), 0.07, 4, "MAT_Pipes")
        pipes.tube(bez((top[0], -0.6, 1.1), (top[0], -0.8, 0.4), (top[0] - s * 0.3, -1.0, -0.2), (top[0] - s * 0.2, -1.1, SEABED + 0.3), 8), 0.07, 4, "MAT_Pipes")
# pipes down the tower base to the roof and a few cable swags between the tower and the roof corners
for ang in (0.7, 2.4, 3.9, 5.3):
    a = (5.0 * math.cos(ang), 5.0 * math.sin(ang), 6.5)
    b = (11.0 * math.cos(ang) * 0.9, 11.0 * math.sin(ang) * 0.9, 5.1)
    pipes.tube(bez(a, (a[0] * 1.2, a[1] * 1.2, 5.4), (b[0] * 0.9, b[1] * 0.9, 5.1), b, 8), 0.09, 5, "MAT_Pipes")
done(pipes); done(vents)
for o in [x for x in objs if x.name == "Station_BubbleVents"]:
    pass

# ================================================================ ANTENNA (mast + dish) on the tower
ant = MB("Station_Antenna")
ant.lathe([(0.12, 9.0), (0.08, 14.6)], 8, (-2.6, -2.6, 0), cap_end=True, mat="MAT_HullMetal")
for z in (11.0, 12.6):
    ant.box((-2.6, -2.6, z), (1.6, 0.08, 0.08), "MAT_HullMetal")
    ant.box((-2.6, -2.6, z), (0.08, 1.6, 0.08), "MAT_HullMetal")
ant.lathe([(0.0, 0.0), (0.9, 0.35), (0.9, 0.4)], 14, (-1.6, -2.6, 13.4), axis='X', mat="MAT_HullMetal")
ant.lathe([(0.1, 14.6), (0.1, 14.8)], 8, (-2.6, -2.6, 0), cap_end=True, mat="MAT_Lights")
done(ant)

# ================================================================ ENTRANCE (frame, side strips, ramp guards)
ent = MB("Station_Entrance")
y_door = -19.0
for s in (-1, 1):
    ent.box((s * 3.5, y_door, 2.3), (0.4, 0.6, 3.8), "MAT_HullMetal")
    ent.box((s * 3.05, y_door - 0.2, 2.1), (0.1, 0.1, 2.6), "MAT_Lights")
    ent.box((s * 3.4, y_door - 2.4, 0.35), (0.14, 5.0, 0.5), "MAT_EntryRamp")
ent.box((0, y_door, 4.3), (7.4, 0.6, 0.5), "MAT_HullMetal")
ent.box((0, y_door - 0.32, 4.3), (7.4, 0.06, 0.28), "MAT_WarningStripe")
lights["entry"] = [("Station_Entrance", -3.0, y_door - 0.8, 3.6), ("Station_Entrance", 3.0, y_door - 0.8, 3.6)]
done(ent)

# ================================================================ V2: tiered tower, ribbed hull sections, roof glass pods, spires
hull = MB("Station_HullSections")
hull_win = MB("Station_HullWindows")
def hull_section(cx, cy, length, R=1.5, zc=6.4, ribs_n=6):
    x0 = cx - length / 2
    hull.lathe([(R, 0.0), (R, length)], 16, (x0, cy, zc), axis='X', mat="MAT_HullMetal")
    hull.lathe([(R, 0.0), (R * 0.8, 0.35), (0.0, 0.6)], 16, (x0, cy, zc), axis='-X', mat="MAT_HullMetal")
    hull.lathe([(R, 0.0), (R * 0.8, 0.35), (0.0, 0.6)], 16, (x0 + length, cy, zc), axis='X', mat="MAT_HullMetal")
    for i in range(ribs_n + 1):
        x = x0 + length * i / ribs_n
        hull.tube([(x, cy + (R + 0.04) * math.cos(2 * math.pi * k / 12), zc + (R + 0.04) * math.sin(2 * math.pi * k / 12)) for k in range(12)], 0.07, 4, "MAT_HullMetal", closed=True)
    # glowing window band along the outer side + a light strip on top
    side = -1 if cy < 0 else 1
    for i in range(ribs_n):
        x = x0 + length * (i + 0.5) / ribs_n
        hull_win.box((x, cy + side * (R + 0.03), zc + 0.1), (length / ribs_n * 0.6, 0.08, 0.5), "MAT_WindowGlass")
    hull_win.box((cx, cy, zc + R + 0.05), (length * 0.8, 0.12, 0.06), "MAT_Lights")
    # saddle feet down to the roof
    for x in (x0 + 0.6, x0 + length - 0.6):
        hull.box((x, cy, zc - R - 0.25), (0.5, 1.6, 0.8), "MAT_HullMetal")
for (cx, cy) in [(-12.6, 8.5), (12.6, 8.5), (-6.5, -9.0), (6.5, -9.0)]:
    hull_section(cx, cy, 8.0 if cy > 0 else 6.0)
done(hull); done(hull_win)

tier = MB("Station_Tiers")
# wide lower drum (stacked look), collar around the big dome, tall spire with rings and a beacon
tier.lathe([(6.4, 4.6), (6.4, 6.0), (5.4, 6.0)], 24, (0, 0, 0), mat="MAT_HullMetal")
for zc in (4.9, 5.6):
    tier.tube([(6.45 * math.cos(2 * math.pi * k / 24), 6.45 * math.sin(2 * math.pi * k / 24), zc) for k in range(24)], 0.06, 4, "MAT_HullMetal", closed=True)
tier.lathe([(4.4, 9.0), (4.4, 9.5), (3.7, 9.5)], 24, (0, 0, 0), mat="MAT_HullMetal")
tier.lathe([(0.2, 11.8), (0.1, 17.0)], 8, (0, 0, 0), cap_end=True, mat="MAT_HullMetal")
for z, rr in ((13.0, 0.7), (14.4, 0.5), (15.6, 0.35)):
    tier.tube([(rr * math.cos(2 * math.pi * k / 10), rr * math.sin(2 * math.pi * k / 10), z) for k in range(10)], 0.05, 4, "MAT_HullMetal", closed=True)
tier.lathe([(0.16, 17.0), (0.16, 17.25)], 8, (0, 0, 0), cap_end=True, mat="MAT_Lights")
tier_win = MB("Station_TierWindows")
for k in range(24):
    a = 2 * math.pi * (k + 0.5) / 24
    tier_win.box((6.43 * math.cos(a), 6.43 * math.sin(a), 5.3), (1.0, 0.1, 0.55), "MAT_WindowGlass", a + math.pi / 2)
done(tier); done(tier_win)

# ---- V3 (reference: stepped blocks behind the tower, more glass domes on the steps, long window panels)
blk = MB("Station_Blocks"); blk_win = MB("Station_BlockWindows"); ribs3 = MB("Station_DomeFrames2")
def block(cx, cy, sx, sy, z0, h, panels):
    blk.box((cx, cy, z0 + h / 2), (sx, sy, h), "MAT_HullMetal")
    blk.box((cx, cy, z0 + h + 0.06), (sx + 0.3, sy + 0.3, 0.12), "MAT_HullMetal")       # roof lip
    blk.box((cx, cy, z0 + 0.12), (sx + 0.2, sy + 0.2, 0.24), "MAT_RustLower")           # base skirt
    for side, ys in ((-1, cy - sy / 2 - 0.04), (1, cy + sy / 2 + 0.04)):
        w = sx / panels
        for i in range(panels):
            x = cx - sx / 2 + w * (i + 0.5)
            blk_win.box((x, ys, z0 + h * 0.55), (w * 0.7, 0.08, h * 0.45), "MAT_WindowGlass")
            blk.box((x - w / 2, ys, z0 + h * 0.5), (0.1, 0.1, h * 0.9), "MAT_Pipes")
        blk_win.box((cx, ys, z0 + h * 0.12), (sx * 0.9, 0.06, 0.06), "MAT_Lights")
block(0, 8.5, 16.0, 7.0, 5.0, 2.4, 8)       # step 1
block(0, 9.5, 9.0, 4.4, 7.5, 2.0, 5)        # step 2
dome("Station_DomeSmall_T1", -6.2, 8.5, 7.5, 1.5, 1.2, ribs3)
dome("Station_DomeSmall_T2", 6.2, 8.5, 7.5, 1.5, 1.2, ribs3)
dome("Station_DomeSmall_T3", 0, 9.5, 9.6, 1.9, 1.5, ribs3)
for sx in (-1, 1):                              # spires on the steps
    blk.lathe([(0.1, 9.5), (0.06, 12.8)], 6, (sx * 3.6, 10.5, 0), cap_end=True, mat="MAT_HullMetal")
    blk.lathe([(0.1, 12.8), (0.1, 13.0)], 6, (sx * 3.6, 10.5, 0), cap_end=True, mat="MAT_Lights")
done(blk); done(blk_win); done(ribs3)

# ---- V5: two ribbed silo towers with window bands, glass caps and spires (back corners, like the stacked towers in the reference)
silo = MB("Station_Silos"); silo_win = MB("Station_SiloWindows"); silo_rib = MB("Station_SiloFrames")
for s in (-1, 1):
    cx, cy, R = s * 14.2, 14.0, 2.3
    silo.lathe([(R + 0.3, 5.0), (R + 0.3, 5.6), (R, 5.6), (R, 10.4), (R + 0.25, 10.4), (R + 0.25, 10.8), (R - 0.2, 10.8)], 20, (cx, cy, 0), mat="MAT_HullMetal")
    for zr in (6.4, 7.4, 8.4, 9.4):
        silo.tube([(cx + (R + 0.04) * math.cos(2 * math.pi * k / 20), cy + (R + 0.04) * math.sin(2 * math.pi * k / 20), zr) for k in range(20)], 0.05, 4, "MAT_HullMetal", closed=True)
    for k in range(20):
        a = 2 * math.pi * (k + 0.5) / 20
        silo_win.box((cx + (R + 0.03) * math.cos(a), cy + (R + 0.03) * math.sin(a), 7.9), (0.7, 0.1, 0.5), "MAT_WindowGlass", a + math.pi / 2)
    silo_win.lathe([(R + 0.06, 5.7), (R + 0.06, 5.78)], 20, (cx, cy, 0), mat="MAT_Lights")
    dome("Station_SiloCap%d" % (1 if s < 0 else 2), cx, cy, 10.8, R - 0.3, 1.4, silo_rib)
    silo.lathe([(0.1, 12.0), (0.06, 15.0)], 6, (cx, cy, 0), cap_end=True, mat="MAT_HullMetal")
    silo.lathe([(0.1, 15.0), (0.1, 15.2)], 6, (cx, cy, 0), cap_end=True, mat="MAT_Lights")
done(silo); done(silo_win); done(silo_rib)

# ---- V4 detail: wall pilasters/rails, glowing coral clumps around the base
wallm = MB("Station_WallDetail"); coral = MB("Station_Coral")
for (axis, sgn) in (('x', -1), ('x', 1), ('y', -1), ('y', 1)):
    for i in range(-4, 5):
        t = i * 4.0
        if axis == 'y' and sgn == -1 and abs(t) < 4.5: continue       # entrance
        if axis == 'x' and abs(t) < 2.6: continue                     # tunnels
        p = (sgn * 17.62, t) if axis == 'x' else (t, sgn * 17.62)
        sz = (0.3, 0.5, 4.0) if axis == 'x' else (0.5, 0.3, 4.0)
        wallm.box((p[0], p[1], 2.35), sz, "MAT_HullMetal")
    for zr, mm in ((1.0, "MAT_Pipes"), (3.9, "MAT_Lights")):
        if axis == 'x':
            wallm.box((sgn * 17.58, 0, zr), (0.1, 34.0, 0.08), mm)
        else:
            wallm.box((0, sgn * 17.58, zr), (34.0, 0.1, 0.08), mm)
done(wallm)
for n in range(26):
    ang = random.uniform(0, 2 * math.pi)
    rr = random.uniform(19.5, 23.0)
    cx, cy = rr * math.cos(ang) * 0.95, rr * math.sin(ang) * 0.95
    if cy < -17 and abs(cx) < 6: continue
    if abs(cy) < 3.5 and abs(cx) > 16: continue
    for b in range(3):
        h = random.uniform(0.7, 1.6)
        bx, by = cx + random.uniform(-0.5, 0.5), cy + random.uniform(-0.5, 0.5)
        pts = [(bx, by, SEABED), (bx + random.uniform(-0.2, 0.2), by + random.uniform(-0.2, 0.2), SEABED + h * 0.5),
               (bx + random.uniform(-0.4, 0.4), by + random.uniform(-0.4, 0.4), SEABED + h)]
        coral.tube(pts, random.uniform(0.05, 0.09), 4, "MAT_Coral")
done(coral)

# ================================================================ BARNACLES + rust patches on the lower parts
bar = MB("Station_Barnacles")
def barnacles(cx, cy, r, z0, z1, count):
    for _ in range(count):
        a = random.uniform(0, 2 * math.pi); z = random.uniform(z0, z1)
        size = random.uniform(0.05, 0.13)
        p = (cx + (r + 0.02) * math.cos(a), cy + (r + 0.02) * math.sin(a), z)
        bar.lathe([(size, 0.0), (size * 0.55, size * 1.1)], 5, p, mat="MAT_RustLower", cap_end=True)
for (px, py) in pillars: barnacles(px, py, 0.6, SEABED, 1.4, 18)
for s in (-1, 1):
    for xl in (19.2, 24.6):
        for ys in (-1, 1): barnacles(s * xl, ys * 0.3, 0.0, SEABED, 0.6, 0)
    for _ in range(40):
        x = s * random.uniform(17.8, 27.0); a = random.uniform(math.pi * 1.0, math.pi * 1.9)   # underside of the tunnel
        r = 1.52 if abs(x) < 24 else 2.12
        p = (x, r * math.cos(a), 2.6 + r * math.sin(a))
        size = random.uniform(0.05, 0.12)
        bar.lathe([(size, 0.0), (size * 0.5, size * 1.0)], 5, p, mat="MAT_RustLower", cap_end=True)
done(bar)
done(tower_win)

# ================================================================ UV, shading, remove the reference objects, stats
for o in existing: bpy.data.objects.remove(o, do_unlink=True)
tris = {}
for o in objs:
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    tris[o.name] = sum(len(p.vertices) - 2 for p in o.data.polygons)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT'); o.select_set(False)
json.dump({"tris": tris, "total": sum(tris.values()), "lights": lights, "pillars": pillars}, open(REPORT, "w"), indent=1)

# ================================================================ EXPORT
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT_FBX, use_selection=True, global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
                         path_mode='COPY', embed_textures=False, bake_space_transform=True, add_leaf_bones=False)
bpy.ops.wm.save_as_mainfile(filepath=r"E:\ocean-secrets\Tools\blender\out\ResearchStation_Neptune.blend")
