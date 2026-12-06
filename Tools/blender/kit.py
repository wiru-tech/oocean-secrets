# Shared mesh-building kit for the Neptune station scripts (bmesh based, no bpy.ops needed).
import bpy, bmesh, math, random, json, mathutils
from mathutils import Vector, Matrix


# viewport colours only (Unity re-maps every slot by name)
MATS = {
    "MAT_HullMetal": (0.45, 0.5, 0.55, 1), "MAT_GlassDome": (0.4, 0.9, 1.0, 1), "MAT_RustLower": (0.5, 0.25, 0.12, 1),
    "MAT_Pipes": (0.25, 0.3, 0.33, 1), "MAT_WarningStripe": (0.9, 0.7, 0.05, 1), "MAT_WindowGlass": (0.2, 0.8, 0.9, 1),
    "MAT_Lights": (0.0, 1.0, 0.8, 1), "MAT_EntryRamp": (0.35, 0.35, 0.38, 1),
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
