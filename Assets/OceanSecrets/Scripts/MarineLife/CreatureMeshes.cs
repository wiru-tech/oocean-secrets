using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>Small mesh builder with vertex colours. Colour alpha = how much of the species pattern applies.</summary>
    public class MeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<int> triangles = new List<int>();

        int Add(Vector3 p, Color c)
        {
            var linear = c.linear; linear.a = c.a;
            vertices.Add(p); colours.Add(linear);
            return vertices.Count - 1;
        }

        void Grid(int start, int columns, int rows, bool wrapRows)
        {
            int span = wrapRows ? rows : rows - 1;
            for (int i = 0; i < columns - 1; i++)
            for (int j = 0; j < span; j++)
            {
                int a = start + i * rows + j, b = start + i * rows + (j + 1) % rows;
                int c = a + rows, d = b + rows;
                triangles.Add(a); triangles.Add(b); triangles.Add(d);
                triangles.Add(a); triangles.Add(d); triangles.Add(c);
            }
        }

        /// <summary>Tube along +z. section(t) returns half width, half height and centre height at t = 0 (back) .. 1 (front).</summary>
        public void Loft(int segments, int sides, float zFrom, float zTo, Func<float, Vector3> section, Func<float, float, Color> colour)
        {
            int start = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 s = section(t);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Add(new Vector3(Mathf.Cos(a) * s.x, s.z + Mathf.Sin(a) * s.y, Mathf.Lerp(zFrom, zTo, t)), colour(t, Mathf.Sin(a)));
                }
            }
            Grid(start, segments + 1, sides, true);
        }

        public void Ellipsoid(Vector3 centre, Vector3 radii, int around, int up, Func<Vector3, Color> colour, float fromLatitude = -90f)
        {
            int start = vertices.Count;
            for (int i = 0; i <= around; i++)
            for (int j = 0; j <= up; j++)
            {
                float lon = i * Mathf.PI * 2f / around;
                float lat = Mathf.Lerp(fromLatitude, 90f, (float)j / up) * Mathf.Deg2Rad;
                var n = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                Add(centre + Vector3.Scale(n, radii), colour(n));
            }
            Grid(start, around + 1, up + 1, false);
        }

        /// <summary>A slightly domed round patch facing +x or -x (an eye), much cheaper than a ball.</summary>
        public void Disc(Vector3 centre, float radius, float dome, int side, int corners, Color colour)
        {
            int start = Add(centre + Vector3.right * (side * dome), colour);
            for (int i = 0; i < corners; i++)
            {
                float a = i * Mathf.PI * 2f / corners;
                Add(centre + new Vector3(0f, Mathf.Sin(a) * radius, Mathf.Cos(a) * radius), colour);
            }
            for (int i = 0; i < corners; i++)
            {
                int a = start + 1 + i, b = start + 1 + (i + 1) % corners;
                triangles.Add(start); triangles.Add(side > 0 ? b : a); triangles.Add(side > 0 ? a : b);
            }
        }

        public void Tube(Vector3[] path, float[] radius, int sides, Color colour)
        {
            int start = vertices.Count;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 tangent = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 reference = Mathf.Abs(tangent.y) > 0.95f ? Vector3.forward : Vector3.up;
                Vector3 side = Vector3.Cross(reference, tangent).normalized;
                Vector3 other = Vector3.Cross(tangent, side);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Add(path[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * radius[i], colour);
                }
            }
            Grid(start, path.Length, sides, true);
        }

        /// <summary>A flat polygon (fin or flipper), fanned from its first point.</summary>
        public void Fin(Color colour, params Vector3[] points)
        {
            int start = vertices.Count;
            foreach (var p in points) Add(p, colour);
            for (int i = 1; i < points.Length - 1; i++) { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
        }

        public void Quad(Vector3 a, Color ca, Vector3 b, Color cb, Vector3 c, Color cc, Vector3 d, Color cd)
        {
            int start = Add(a, ca); Add(b, cb); Add(c, cc); Add(d, cd);
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        /// <summary>A vertical strip for a tentacle; colour channels carry across / along / strip number.</summary>
        public void Strip(Vector3 root, Vector3 side, float length, int segments, float number)
        {
            int start = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 p = root + Vector3.down * (length * t);
                vertices.Add(p - side); colours.Add(new Color(0f, t, number, 1f));
                vertices.Add(p + side); colours.Add(new Color(1f, t, number, 1f));
            }
            Grid(start, segments + 1, 2, false);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(bounds.size.magnitude * 0.25f);       // room for the wiggle done in the shader
            mesh.bounds = bounds;
            return mesh;
        }

        public int TriangleCount => triangles.Count / 3;
    }

    /// <summary>Outline and colouring of one kind of fish. All proportions are in body lengths.</summary>
    public struct FishShape
    {
        public float length, height, width, peak, nose;
        public float tailHeight, tailFork, dorsalHeight, dorsalFrom, dorsalTo, analHeight, pectoral;
        public Color back, belly, fin;
        public int segments, sides;
        public float eye;               // eye size multiplier, 0 = normal
        public bool darkEye;
    }

    public static class CreatureMeshes
    {
        static Color Solid(Color c) { c.a = 0f; return c; }
        static Color Patterned(Color c) { c.a = 1f; return c; }

        /// <summary>Triangle budget of the closest fish mesh.</summary>
        public const int MaxFishTriangles = 500;
        public const int Full = 0, Half = 1, Billboard = 2;

        /// <summary>The three meshes of one kind of fish: full (near), about half (middle) and a flat silhouette (far).</summary>
        public static Mesh[] FishLods(FishShape f, string name)
        {
            return new[] { Fish(f, name), Fish(f, name + "_Half", Half), Fish(f, name + "_Billboard", Billboard) };
        }

        public static Mesh Fish(FishShape f, string name, int level = Full)
        {
            var m = new MeshBuilder();
            float l = f.length, back = -0.34f * l, front = 0.5f * l;

            float Profile(float t)
            {
                if (t < f.peak) return Mathf.Lerp(0.17f, 1f, Mathf.SmoothStep(0f, 1f, t / f.peak));
                float u = (t - f.peak) / (1f - f.peak);
                return Mathf.Max(0.03f, Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 2f)), f.nose));
            }
            float TopAt(float z) => Profile(Mathf.InverseLerp(back, front, z * l)) * f.height * 0.5f;
            Color Skin(float vertical) => Patterned(Color.Lerp(f.belly, f.back, Mathf.SmoothStep(0f, 1f, vertical * 0.8f + 0.5f)));

            if (level == Billboard)
            {
                // side outline only, in the x = 0 plane; the creature shader rolls it round the body axis to face the camera
                const int steps = 6;
                for (int i = 0; i < steps; i++)
                {
                    float t0 = (float)i / steps, t1 = (float)(i + 1) / steps;
                    float z0 = Mathf.Lerp(back, front, t0), z1 = Mathf.Lerp(back, front, t1);
                    float h0 = Profile(t0) * f.height * 0.5f * l, h1 = Profile(t1) * f.height * 0.5f * l;
                    m.Quad(new Vector3(0, -h0, z0), Skin(-1f), new Vector3(0, h0, z0), Skin(1f),
                           new Vector3(0, h1, z1), Skin(1f), new Vector3(0, -h1, z1), Skin(-1f));
                }
            }
            else
            {
                int segments = f.segments, sides = f.sides;
                if (level == Half) { segments = Mathf.Max(6, Mathf.RoundToInt(f.segments * 0.64f)); sides = Mathf.Max(6, Mathf.RoundToInt(f.sides * 0.7f)); }
                m.Loft(segments, sides, back, front,
                    t => new Vector3(Profile(t) * f.width * 0.5f * l * (t < 0.2f ? 0.6f + 2f * t : 1f), Profile(t) * f.height * 0.5f * l, 0f),
                    (t, vertical) => Skin(vertical));
            }

            Color fin = Solid(f.fin);
            float th = f.tailHeight * 0.5f;
            // forked tail: upper and lower lobe
            m.Fin(fin, new Vector3(0, 0, -0.31f) * l, new Vector3(0, th, -0.52f) * l, new Vector3(0, th * 0.35f, -0.5f + f.tailFork) * l, new Vector3(0, 0, -0.5f + f.tailFork) * l);
            m.Fin(fin, new Vector3(0, 0, -0.31f) * l, new Vector3(0, 0, -0.5f + f.tailFork) * l, new Vector3(0, -th * 0.3f, -0.49f + f.tailFork) * l, new Vector3(0, -th * 0.82f, -0.5f) * l);
            // dorsal and anal fins
            float mid = Mathf.Lerp(f.dorsalFrom, f.dorsalTo, 0.45f);
            m.Fin(fin, new Vector3(0, TopAt(f.dorsalTo) * 0.9f, f.dorsalTo) * l, new Vector3(0, TopAt(mid) * 0.9f, mid) * l,
                       new Vector3(0, TopAt(f.dorsalFrom) * 0.85f, f.dorsalFrom) * l, new Vector3(0, TopAt(mid) + f.dorsalHeight, f.dorsalFrom - 0.02f) * l);
            m.Fin(fin, new Vector3(0, -TopAt(-0.02f) * 0.9f, -0.02f) * l, new Vector3(0, -TopAt(-0.2f) * 0.85f, -0.2f) * l,
                       new Vector3(0, -TopAt(-0.15f) - f.analHeight, -0.22f) * l);
            if (level != Billboard)
            for (int s = -1; s <= 1; s += 2)
            {
                float w = f.width * 0.46f * s;
                m.Fin(fin, new Vector3(w, -f.height * 0.1f, 0.18f) * l, new Vector3(w + s * f.pectoral * 0.8f, -f.height * 0.18f - f.pectoral * 0.55f, 0.02f) * l,
                           new Vector3(w, -f.height * 0.2f, 0.08f) * l);
                // eye: pale ring and black pupil, two domed discs
                float eyeZ = 0.37f, eyeY = f.height * 0.08f;
                float skin = Profile(Mathf.InverseLerp(back, front, eyeZ * l)) * f.width * 0.5f;
                float r = Mathf.Min(0.035f, f.height * 0.13f) * l * (f.eye > 0f ? f.eye : 1f);
                Color ring = f.darkEye ? new Color(0.12f, 0.15f, 0.17f) : new Color(0.9f, 0.88f, 0.7f);
                var eye = new Vector3(s * skin * 0.98f * l, eyeY * l, eyeZ * l);
                if (level == Full) m.Disc(eye, r, r * 0.5f, s, 10, Solid(ring));
                m.Disc(eye + Vector3.right * (s * r * 0.55f), r * 0.55f, r * 0.2f, s, level == Full ? 8 : 6, Solid(Color.black));
            }
            return m.Build(name);
        }

        public static Mesh TurtleBody()
        {
            var m = new MeshBuilder();
            var shell = new Color(0.30f, 0.34f, 0.16f);
            var under = new Color(0.74f, 0.68f, 0.45f);
            var skin = new Color(0.36f, 0.47f, 0.28f);
            m.Ellipsoid(new Vector3(0, 0.04f, 0), new Vector3(0.34f, 0.19f, 0.45f), 20, 7, _ => Patterned(shell), 0f);
            m.Ellipsoid(new Vector3(0, 0.045f, 0), new Vector3(0.31f, 0.08f, 0.41f), 16, 6, _ => Solid(under));
            m.Ellipsoid(new Vector3(0, 0.08f, 0.56f), new Vector3(0.11f, 0.095f, 0.15f), 12, 8, n => Solid(n.y > 0.15f ? skin * 0.8f : skin));
            m.Tube(new[] { new Vector3(0, 0.05f, 0.36f), new Vector3(0, 0.07f, 0.5f) }, new[] { 0.085f, 0.07f }, 8, Solid(skin));
            for (int s = -1; s <= 1; s += 2)
                m.Ellipsoid(new Vector3(s * 0.085f, 0.12f, 0.62f), Vector3.one * 0.022f, 6, 4, _ => Solid(Color.black));
            m.Fin(Solid(skin), new Vector3(0, 0.04f, -0.42f), new Vector3(0.04f, 0.04f, -0.4f), new Vector3(0, 0.03f, -0.55f), new Vector3(-0.04f, 0.04f, -0.4f));
            return m.Build("TurtleBody");
        }

        /// <summary>Paddle reaching towards +x from its pivot; length 1, scaled by the caller.</summary>
        public static Mesh Flipper(int side)
        {
            var m = new MeshBuilder();
            var skin = Solid(new Color(0.33f, 0.43f, 0.25f));
            var edge = Solid(new Color(0.56f, 0.6f, 0.4f));
            float s = side;
            m.Fin(skin, new Vector3(0, 0, 0.1f), new Vector3(s * 0.45f, 0.01f, 0.17f), new Vector3(s * 0.85f, 0.01f, 0.02f), new Vector3(s * 1f, 0, -0.22f),
                        new Vector3(s * 0.55f, 0, -0.16f), new Vector3(0, 0, -0.12f));
            m.Fin(edge, new Vector3(0, 0.012f, 0.11f), new Vector3(s * 0.45f, 0.022f, 0.18f), new Vector3(s * 0.85f, 0.022f, 0.03f), new Vector3(s * 0.45f, 0.022f, 0.11f));
            return m.Build("Flipper");
        }

        // crab, 0.2 m shell; legs and claws are separate so they can move
        static readonly Color CrabRed = new Color(0.62f, 0.2f, 0.1f);
        static readonly Color CrabDark = new Color(0.36f, 0.13f, 0.08f);

        public static Mesh CrabBody()
        {
            var m = new MeshBuilder();
            m.Ellipsoid(new Vector3(0, 0.075f, 0), new Vector3(0.1f, 0.042f, 0.07f), 16, 9, n => Solid(n.y > 0.3f ? CrabRed : n.y < -0.2f ? new Color(0.8f, 0.6f, 0.45f) : CrabDark));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Tube(new[] { new Vector3(s * 0.03f, 0.09f, 0.055f), new Vector3(s * 0.035f, 0.125f, 0.068f) }, new[] { 0.008f, 0.006f }, 5, Solid(CrabDark));
                m.Ellipsoid(new Vector3(s * 0.035f, 0.13f, 0.07f), Vector3.one * 0.012f, 6, 4, _ => Solid(Color.black));
            }
            return m.Build("CrabBody");
        }

        public static Mesh CrabLegs(int side)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                float z = 0.045f - i * 0.03f, reach = 0.17f - Mathf.Abs(i - 1.2f) * 0.012f;
                m.Tube(new[] { new Vector3(side * 0.075f, 0.065f, z), new Vector3(side * 0.13f, 0.1f, z * 1.35f), new Vector3(side * reach, 0.003f, z * 1.8f) },
                       new[] { 0.012f, 0.01f, 0.002f }, 5, Solid(i % 2 == 0 ? CrabRed : CrabDark));
            }
            return m.Build("CrabLegs");
        }

        public static Mesh CrabClaw(int side)
        {
            var m = new MeshBuilder();
            float s = side;
            m.Tube(new[] { Vector3.zero, new Vector3(s * 0.05f, 0.01f, 0.03f), new Vector3(s * 0.045f, 0.015f, 0.075f) }, new[] { 0.013f, 0.012f, 0.013f }, 6, Solid(CrabDark));
            m.Ellipsoid(new Vector3(s * 0.042f, 0.017f, 0.098f), new Vector3(0.027f, 0.02f, 0.032f), 10, 6, _ => Solid(CrabRed));
            m.Tube(new[] { new Vector3(s * 0.058f, 0.02f, 0.115f), new Vector3(s * 0.045f, 0.02f, 0.155f) }, new[] { 0.01f, 0.002f }, 5, Solid(CrabRed));
            m.Tube(new[] { new Vector3(s * 0.025f, 0.015f, 0.115f), new Vector3(s * 0.033f, 0.015f, 0.15f) }, new[] { 0.008f, 0.002f }, 5, Solid(CrabRed));
            return m.Build("CrabClaw");
        }

        static readonly Color OctoSkin = new Color(0.85f, 0.2f, 0.08f);

        /// <summary>Head and eyes; local up points away from the surface the octopus clings to.</summary>
        public static Mesh OctopusHead()
        {
            var m = new MeshBuilder();
            m.Ellipsoid(new Vector3(0, 0.17f, -0.06f), new Vector3(0.14f, 0.16f, 0.19f), 18, 12, n => Solid(Color.Lerp(OctoSkin, new Color(1f, 0.5f, 0.18f), Mathf.PerlinNoise(n.x * 3.1f + 5f, n.z * 3.7f + n.y * 2f))));
            m.Ellipsoid(new Vector3(0, 0.07f, 0.04f), new Vector3(0.13f, 0.09f, 0.13f), 14, 8, _ => Solid(OctoSkin));
            for (int s = -1; s <= 1; s += 2)
            {
                m.Ellipsoid(new Vector3(s * 0.095f, 0.15f, 0.085f), Vector3.one * 0.042f, 10, 7, _ => Solid(new Color(1f, 0.8f, 0.3f)));
                m.Ellipsoid(new Vector3(s * 0.11f, 0.155f, 0.118f), new Vector3(0.022f, 0.009f, 0.012f), 8, 5, _ => Solid(Color.black));
            }
            return m.Build("OctopusHead");
        }

        /// <summary>One half of an arm along +z, with a row of pale suckers underneath.</summary>
        public static Mesh OctopusArm(float length, float from, float to)
        {
            var m = new MeshBuilder();
            const int points = 7;
            var path = new Vector3[points]; var radius = new float[points];
            for (int i = 0; i < points; i++)
            {
                float t = (float)i / (points - 1);
                path[i] = new Vector3(0, 0, length * t);
                radius[i] = Mathf.Lerp(from, to, t);
            }
            m.Tube(path, radius, 8, Solid(OctoSkin));
            for (int i = 0; i < points - 1; i++)
                m.Ellipsoid(new Vector3(0, -radius[i] * 0.85f, path[i].z + length * 0.08f), Vector3.one * radius[i] * 0.38f, 4, 2, _ => Solid(new Color(1f, 0.72f, 0.55f)));
            return m.Build("OctopusArm");
        }

        public static Mesh JellyBell()
        {
            var m = new MeshBuilder();
            // vertex colour r marks the denser inner organs
            m.Ellipsoid(Vector3.zero, new Vector3(0.36f, 0.27f, 0.36f), 28, 9, n => new Color(n.y < 0.08f ? 0.55f : 0f, 0f, 0f, 0f), -8f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                m.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.09f, 0.11f, Mathf.Sin(a) * 0.09f), new Vector3(0.07f, 0.035f, 0.07f), 10, 6, _ => new Color(0.65f, 0f, 0f, 0f));
            }
            return m.Build("JellyBell");
        }

        public static Mesh JellyTentacles()
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Strip(dir * 0.31f, new Vector3(-dir.z, 0, dir.x) * 0.014f, 0.75f + 0.45f * ((i * 7) % 5) / 4f, 9, i / 14f);
            }
            for (int i = 0; i < 4; i++)                              // broad frilled arms in the middle
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Strip(dir * 0.07f + Vector3.up * 0.03f, dir * 0.05f, 0.62f, 9, 0.5f + i * 0.1f);
            }
            return m.Build("JellyTentacles");
        }
    }
}
