using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>What every creature is told each frame.</summary>
    public struct SeaContext
    {
        public float dt, time;
        public bool hasPlayer;
        public Vector3 player;          // middle of the player's body
        public Transform playerRoot;
        public Camera camera;
        public bool playing;
    }

    /// <summary>
    /// One animal. Not a MonoBehaviour on purpose: FishManager ticks them all from one Update, which makes the
    /// distance culling (freeze far away, hide further still) a single loop.
    /// </summary>
    public abstract class Creature
    {
        public Transform root;
        public FishLod lod;                 // fish only
        public Vector3 Position => root.position;
        public abstract void Tick(in SeaContext c);

        public static Transform Node(string name, Transform parent, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        public static Transform Part(string name, Transform parent, Vector3 localPosition, Mesh mesh, Material material, bool shadows = false)
        {
            var t = Node(name, parent, localPosition);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }

    public static class Sea
    {
        static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Nearest solid thing along a ray, ignoring triggers and the player.</summary>
        public static bool Cast(Vector3 from, Vector3 direction, float distance, Transform ignore, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(from, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (ignore != null && hits[i].collider.transform.IsChildOf(ignore)) continue;
                if (hits[i].distance < nearest) { nearest = hits[i].distance; best = hits[i]; }
            }
            return nearest < float.MaxValue;
        }

        public static float Ground(Vector3 position, Transform ignore, float fallback, float above = 1.5f)
        {
            return Cast(position + Vector3.up * above, Vector3.down, 80f, ignore, out var hit) ? hit.point.y : fallback;
        }

        // places open-water animals must stay out of: the station and the cave (x, z rectangles)
        static readonly Rect Station = Rect.MinMaxRect(-30f, -32f, 30f, 28f);
        static readonly Rect Cave = Rect.MinMaxRect(-122f, -2f, -44f, 56f);
        static readonly Rect[] Forbidden = { Station, Cave };

        /// <summary>Direction that leads out of a forbidden area, zero when outside all of them.</summary>
        public static Vector3 KeepOut(Vector3 p)
        {
            Vector3 push = Vector3.zero;
            foreach (var r in Forbidden)
                if (r.Contains(new Vector2(p.x, p.z)))
                    push += new Vector3(p.x - r.center.x, 0f, p.z - r.center.y).normalized;
            return push;
        }

        /// <summary>The same point moved to the nearest edge if it lies inside a forbidden area.</summary>
        public static Vector3 Outside(Vector3 p)
        {
            foreach (var r in Forbidden)
            {
                if (!r.Contains(new Vector2(p.x, p.z))) continue;
                float left = p.x - r.xMin, right = r.xMax - p.x, back = p.z - r.yMin, front = r.yMax - p.z;
                float least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
                if (least == left) p.x = r.xMin - 0.01f;
                else if (least == right) p.x = r.xMax + 0.01f;
                else if (least == back) p.z = r.yMin - 0.01f;
                else p.z = r.yMax + 0.01f;
            }
            return p;
        }

        public static Vector3 Spline(Vector3[] points, float u)
        {
            int n = points.Length;
            int i = Mathf.FloorToInt(u);
            float t = u - i;
            Vector3 a = points[((i - 1) % n + n) % n], b = points[(i % n + n) % n], c = points[((i + 1) % n + n) % n], d = points[((i + 2) % n + n) % n];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        }
    }
}
