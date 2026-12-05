using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using OceanSecrets.Environment;

namespace OceanSecrets.CameraTour
{
    /// <summary>
    /// Fully automatic cinematic tour. Put on the "Trailer Camera" GameObject.
    /// - Starts by itself when Play begins (no key presses).
    /// - Flies a centripetal Catmull-Rom spline through all TourWaypoint children of <see cref="waypointsRoot"/>.
    /// - Speed along the path is C1-continuous (cubic Hermite in distance/time), so there are no jerks.
    /// - Rotation looks at optional per-waypoint targets (blended smoothly) or along the path, then is damped.
    /// - Optional collision avoidance (sphere push-out against colliders) and optional auto-fit to a target duration.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrailerCameraTour : MonoBehaviour
    {
        [Header("Scene links")]
        public Transform waypointsRoot;
        public Camera tourCamera;

        [Header("Tour speed")]
        [Tooltip("When on, base speed is computed so the whole tour lasts 'targetDurationSeconds'. When off, 'baseSpeed' x 'tourSpeed' is used.")]
        public bool autoFitDuration = true;
        [Min(30f)] public float targetDurationSeconds = 270f;
        [Tooltip("Metres per second at multiplier 1 (only used when autoFitDuration is off).")]
        [Min(0.1f)] public float baseSpeed = 4f;
        [Tooltip("Global speed multiplier (applies on top of everything: 0.5 = half speed, 2 = twice as fast).")]
        [Range(0.1f, 4f)] public float tourSpeed = 1f;

        [Header("Look / smoothness")]
        [Tooltip("Seconds the camera rotation needs to catch up with the desired look direction (bigger = smoother, lazier).")]
        [Min(0.01f)] public float rotationSmoothness = 0.7f;
        [Tooltip("When a waypoint has no look target, look this many metres ahead along the path.")]
        [Min(1f)] public float lookAheadDistance = 14f;
        [Range(-80f, 0f)] public float minPitch = -55f;
        [Range(0f, 80f)] public float maxPitch = 45f;

        [Header("Camera")]
        [Range(20f, 100f)] public float fieldOfView = 62f;
        [Min(0.01f)] public float nearClip = 0.1f;
        public float farClip = 500f;

        [Header("Behaviour")]
        public bool autoStartOnPlay = true;
        public bool loop = true;
        [Min(0f)] public float startDelaySeconds = 0.5f;
        [Tooltip("At runtime, disable every other Camera/AudioListener (and lights/volumes from other loaded scenes) so Trailer Camera is the only active view.")]
        public bool takeOverView = true;

        [Header("Collision avoidance")]
        public bool collisionAvoidance = true;
        [Min(0.05f)] public float collisionRadius = 0.45f;
        public LayerMask collisionMask = ~0;
        [Min(0.01f)] public float collisionSmoothTime = 0.25f;

        [Header("Debug")]
        public bool drawPathGizmos = true;
        public bool logWaypointArrivals = false;

        // ------- built data -------
        struct Seg
        {
            public float len, dur, tStart, hold;   // hold = pause after arriving at the segment END waypoint
            public float v0, v1;
            public Vector3 p0, p1, p2, p3;         // catmull-rom control points (p1->p2 is the segment)
            public float[] cum;                    // arc length table (sampled)
        }
        List<TourWaypoint> m_Wps = new List<TourWaypoint>();
        List<Vector3> m_Pos = new List<Vector3>();
        Seg[] m_Segs = new Seg[0];
        float m_Total;
        bool m_Closed;
        const int kSamples = 32;

        float m_Time;
        float m_Delay;
        bool m_Running;
        Vector3 m_CollOffset, m_CollVel;
        Quaternion m_Rot;
        bool m_RotInit;
        int m_LastWp = -1;
        UnderwaterAtmosphereController m_Atmos;

        public float TotalDuration { get { return m_Total; } }
        public int WaypointCount { get { return m_Wps.Count; } }
        public float CurrentTime { get { return m_Time; } }
        public IReadOnlyList<TourWaypoint> Waypoints { get { return m_Wps; } }

        // =====================================================================
        // Build
        // =====================================================================
        public void Rebuild()
        {
            m_Wps.Clear(); m_Pos.Clear();
            if (waypointsRoot != null)
            {
                foreach (var w in waypointsRoot.GetComponentsInChildren<TourWaypoint>(false))
                { m_Wps.Add(w); m_Pos.Add(w.transform.position); }
            }
            int n = m_Wps.Count;
            m_Closed = loop && n >= 3;
            // for a loop the last waypoint may repeat the first one: drop the duplicate from the ring
            int ring = n;
            if (m_Closed && Vector3.Distance(m_Pos[n - 1], m_Pos[0]) < 0.5f) ring = n - 1;
            int segCount = m_Closed ? ring : n - 1;
            if (segCount < 1) { m_Segs = new Seg[0]; m_Total = 0; return; }
            m_Segs = new Seg[segCount];

            Vector3 P(int i)
            {
                if (m_Closed) return m_Pos[((i % ring) + ring) % ring];
                return m_Pos[Mathf.Clamp(i, 0, n - 1)];
            }
            // end-point extrapolation for open paths (avoids a kink at the ends)
            Vector3 PE(int i)
            {
                if (m_Closed) return P(i);
                if (i < 0) return m_Pos[0] + (m_Pos[0] - m_Pos[1]);
                if (i > n - 1) return m_Pos[n - 1] + (m_Pos[n - 1] - m_Pos[n - 2]);
                return m_Pos[i];
            }

            // arc lengths at base speed 1
            for (int k = 0; k < segCount; k++)
            {
                var s = new Seg();
                s.p0 = PE(k - 1); s.p1 = PE(k); s.p2 = PE(k + 1); s.p3 = PE(k + 2);
                s.cum = new float[kSamples + 1];
                Vector3 prev = s.p1; float acc = 0f;
                for (int i = 1; i <= kSamples; i++)
                {
                    var pt = CatmullRom(s.p0, s.p1, s.p2, s.p3, i / (float)kSamples);
                    acc += Vector3.Distance(prev, pt); s.cum[i] = acc; prev = pt;
                }
                s.len = Mathf.Max(0.01f, acc);
                m_Segs[k] = s;
            }

            float pauses = 0f;
            for (int k = 0; k < segCount; k++)
            {
                int endIdx = (k + 1) % (m_Closed ? ring : n);
                if (!m_Closed && k + 1 >= n) endIdx = n - 1;
                pauses += m_Wps[endIdx].pauseSeconds;
            }
            if (m_Closed) { /* hold at waypoint 0 counted once via last segment end */ }
            if (!m_Closed) pauses += m_Wps[0].pauseSeconds;

            float baseSp = baseSpeed;
            if (autoFitDuration)
            {
                // time at speed 1 m/s
                float a = Mathf.Max(1f, BuildTimes(1f, ring, n, false) - pauses);
                float free = Mathf.Max(10f, targetDurationSeconds - pauses);
                baseSp = a / free;               // because time ~ 1/speed
            }
            baseSp = Mathf.Max(0.05f, baseSp) * tourSpeed;
            m_Total = BuildTimes(baseSp, ring, n, true);
        }

        // Fills v0/v1/dur/hold/tStart for all segments at the given base speed; returns total time (incl. holds).
        float BuildTimes(float baseSp, int ring, int n, bool store)
        {
            int segCount = m_Segs.Length; float t = 0f;
            float WpV(int i)
            {
                var w = m_Wps[i];
                if (w.pauseSeconds > 0.01f) return 0f;
                return baseSp * Mathf.Max(0.05f, w.speedMultiplier);
            }
            // optional initial hold (open path / loop start)
            t += m_Wps[0].pauseSeconds;
            for (int k = 0; k < segCount; k++)
            {
                int a = k, b = m_Closed ? (k + 1) % ring : k + 1;
                float v0 = WpV(a), v1 = WpV(b);
                var s = m_Segs[k];
                float d;
                if (v0 + v1 < 1e-3f) d = s.len / Mathf.Max(0.05f, baseSp * 0.5f) * 1.0f;
                else d = 2f * s.len / (v0 + v1);
                d = Mathf.Max(0.3f, d);
                float hold = (m_Closed && b == 0) ? 0f : m_Wps[b].pauseSeconds;
                if (m_Closed && b == 0) hold = 0f; // the loop start hold was already added at t=0
                if (store) { s.v0 = v0; s.v1 = v1; s.dur = d; s.hold = hold; s.tStart = t; m_Segs[k] = s; }
                t += d + hold;
            }
            return t;
        }

        // =====================================================================
        // Evaluate (pure function of time: used by Play Mode and by editor simulations)
        // =====================================================================
        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            // centripetal (alpha = 0.5) Barry-Goldman
            float t0 = 0f;
            float t1 = t0 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p0, p1)), 0.5f);
            float t2 = t1 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p1, p2)), 0.5f);
            float t3 = t2 + Mathf.Pow(Mathf.Max(1e-4f, Vector3.Distance(p2, p3)), 0.5f);
            float tt = Mathf.Lerp(t1, t2, t);
            Vector3 A1 = (t1 - tt) / (t1 - t0) * p0 + (tt - t0) / (t1 - t0) * p1;
            Vector3 A2 = (t2 - tt) / (t2 - t1) * p1 + (tt - t1) / (t2 - t1) * p2;
            Vector3 A3 = (t3 - tt) / (t3 - t2) * p2 + (tt - t2) / (t3 - t2) * p3;
            Vector3 B1 = (t2 - tt) / (t2 - t0) * A1 + (tt - t0) / (t2 - t0) * A2;
            Vector3 B2 = (t3 - tt) / (t3 - t1) * A2 + (tt - t1) / (t3 - t1) * A3;
            return (t2 - tt) / (t2 - t1) * B1 + (tt - t1) / (t2 - t1) * B2;
        }

        // arc-length (0..len) -> curve parameter (0..1)
        static float ArcToParam(Seg s, float dist)
        {
            dist = Mathf.Clamp(dist, 0f, s.len);
            int lo = 0, hi = kSamples;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (s.cum[mid] < dist) lo = mid; else hi = mid; }
            float span = Mathf.Max(1e-5f, s.cum[hi] - s.cum[lo]);
            return (lo + (dist - s.cum[lo]) / span) / kSamples;
        }

        int FindSegment(float t, out float local, out bool holding)
        {
            holding = false; local = 0f;
            if (m_Segs.Length == 0) return -1;
            float firstHold = m_Wps[0].pauseSeconds;
            if (t < firstHold) { holding = true; local = 0f; return 0; }
            for (int k = 0; k < m_Segs.Length; k++)
            {
                var s = m_Segs[k];
                if (t < s.tStart + s.dur) { local = Mathf.Clamp01((t - s.tStart) / s.dur); return k; }
                if (t < s.tStart + s.dur + s.hold) { holding = true; local = 1f; return k; }
            }
            holding = true; local = 1f; return m_Segs.Length - 1;
        }

        /// <summary>Camera pose at tour time t (seconds). No smoothing: desired pose only.</summary>
        public void Evaluate(float t, out Vector3 pos, out Quaternion rot, out float fov, out float fog)
        {
            pos = transform.position; rot = transform.rotation; fov = fieldOfView; fog = 1f;
            if (m_Segs.Length == 0) return;
            float local; bool holding;
            int k = FindSegment(t, out local, out holding);
            var s = m_Segs[k];
            // Hermite distance profile
            float tau = local;
            float h10 = tau * tau * tau - 2f * tau * tau + tau;
            float h01 = -2f * tau * tau * tau + 3f * tau * tau;
            float h11 = tau * tau * tau - tau * tau;
            float dist = h10 * s.dur * s.v0 + h01 * s.len + h11 * s.dur * s.v1;
            dist = Mathf.Clamp(dist, 0f, s.len);
            float u = ArcToParam(s, dist);
            pos = CatmullRom(s.p0, s.p1, s.p2, s.p3, u);
            float frac = Mathf.Clamp01(dist / s.len);

            int ring = m_Closed ? m_Segs.Length : m_Wps.Count;
            int a = k, b = m_Closed ? (k + 1) % ring : Mathf.Min(k + 1, m_Wps.Count - 1);
            var wa = m_Wps[a]; var wb = m_Wps[b];

            // tangent at this point (finite difference)
            Vector3 ahead = CatmullRom(s.p0, s.p1, s.p2, s.p3, Mathf.Min(1f, u + 0.02f));
            Vector3 behind = CatmullRom(s.p0, s.p1, s.p2, s.p3, Mathf.Max(0f, u - 0.02f));
            Vector3 tan = (ahead - behind); tan = tan.sqrMagnitude > 1e-6f ? tan.normalized : (s.p2 - s.p1).normalized;
            Vector3 pathLook = pos + tan * lookAheadDistance;
            Vector3 la = wa.lookAt != null ? wa.lookAt.position : pathLook;
            Vector3 lb = wb.lookAt != null ? wb.lookAt.position : pathLook;
            float sm = frac * frac * (3f - 2f * frac);
            Vector3 look = Vector3.Lerp(la, lb, sm);
            Vector3 dir = look - pos;
            if (dir.sqrMagnitude < 0.01f) dir = tan;
            rot = LookRot(dir);

            float fa = wa.fieldOfView > 0.5f ? wa.fieldOfView : fieldOfView;
            float fb = wb.fieldOfView > 0.5f ? wb.fieldOfView : fieldOfView;
            fov = Mathf.Lerp(fa, fb, sm);
            fog = Mathf.Lerp(wa.fogScale, wb.fogScale, sm);
        }

        Quaternion LookRot(Vector3 dir)
        {
            dir.Normalize();
            float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float clamped = Mathf.Clamp(pitch, minPitch, maxPitch);
            if (!Mathf.Approximately(pitch, clamped))
            {
                float yaw = Mathf.Atan2(dir.x, dir.z);
                float cp = Mathf.Cos(clamped * Mathf.Deg2Rad), sp = Mathf.Sin(clamped * Mathf.Deg2Rad);
                dir = new Vector3(Mathf.Sin(yaw) * cp, sp, Mathf.Cos(yaw) * cp);
            }
            return Quaternion.LookRotation(dir, Vector3.up);
        }

        /// <summary>Tour time (seconds) at which waypoint i is reached (arrival).</summary>
        public float WaypointArrivalTime(int i)
        {
            if (m_Segs.Length == 0) return 0f;
            if (i <= 0) return m_Wps.Count > 0 ? 0f : 0f;
            int k = Mathf.Min(i - 1, m_Segs.Length - 1);
            return m_Segs[k].tStart + m_Segs[k].dur;
        }

        /// <summary>Positions along the whole path for debugging (editor tools).</summary>
        public Vector3 SamplePosition(float t)
        {
            Vector3 p; Quaternion r; float f, g; Evaluate(t, out p, out r, out f, out g); return p;
        }

        // =====================================================================
        // Runtime
        // =====================================================================
        void Reset()
        {
            tourCamera = GetComponent<Camera>();
        }

        void Awake()
        {
            if (tourCamera == null) tourCamera = GetComponent<Camera>();
        }

        void OnEnable()
        {
            if (Application.isPlaying) return;
            if (tourCamera == null) tourCamera = GetComponent<Camera>();
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            Rebuild();
            if (tourCamera == null) tourCamera = GetComponent<Camera>();
            if (takeOverView) TakeOverView();
            tourCamera.enabled = true;
            tourCamera.fieldOfView = fieldOfView; tourCamera.nearClipPlane = nearClip; tourCamera.farClipPlane = farClip;
            m_Atmos = FindAnyObjectByType<UnderwaterAtmosphereController>();
            Vector3 p; Quaternion r; float fv, fg;
            if (m_Segs.Length > 0) { Evaluate(0f, out p, out r, out fv, out fg); transform.SetPositionAndRotation(p, r); m_Rot = r; m_RotInit = true; }
            m_Time = 0f; m_Delay = startDelaySeconds; m_Running = autoStartOnPlay;
            Debug.Log("[TrailerCameraTour] " + m_Wps.Count + " waypoints, duration " + m_Total.ToString("F0") + " s, loop=" + loop);
        }

        void TakeOverView()
        {
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c != tourCamera) c.enabled = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.gameObject != gameObject) l.enabled = false;
            var myScene = gameObject.scene;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.gameObject.scene != myScene) l.gameObject.SetActive(false);
            foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (v.gameObject.scene != myScene) v.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || !m_Running || m_Segs.Length == 0) return;
            if (m_Delay > 0f) { m_Delay -= Time.deltaTime; return; }
            m_Time += Time.deltaTime;
            if (m_Time >= m_Total)
            {
                if (loop) m_Time -= m_Total; else { m_Time = m_Total; }
            }
            Vector3 pos; Quaternion rot; float fov, fog;
            Evaluate(m_Time, out pos, out rot, out fov, out fog);

            if (collisionAvoidance) pos = AvoidCollisions(pos);

            if (!m_RotInit) { m_Rot = rot; m_RotInit = true; }
            float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, rotationSmoothness));
            m_Rot = Quaternion.Slerp(m_Rot, rot, k);
            transform.SetPositionAndRotation(pos, m_Rot);
            tourCamera.fieldOfView = Mathf.Lerp(tourCamera.fieldOfView, fov, 1f - Mathf.Exp(-Time.deltaTime * 2f));
            if (m_Atmos != null) m_Atmos.densityMultiplier = Mathf.Lerp(m_Atmos.densityMultiplier, fog, 1f - Mathf.Exp(-Time.deltaTime * 1.5f));

            if (logWaypointArrivals)
            {
                int idx = CurrentWaypointIndex();
                if (idx != m_LastWp) { m_LastWp = idx; if (idx >= 0 && idx < m_Wps.Count && !string.IsNullOrEmpty(m_Wps[idx].label)) Debug.Log("[Tour] " + m_Wps[idx].label); }
            }
        }

        int CurrentWaypointIndex()
        {
            float local; bool hold; int k = FindSegment(m_Time, out local, out hold);
            return k < 0 ? -1 : (local > 0.5f ? k + 1 : k);
        }

        Vector3 AvoidCollisions(Vector3 desired)
        {
            // push the desired position out of any overlapping collider, then smooth the correction
            Vector3 corrected = desired;
            var hits = Physics.OverlapSphere(desired, collisionRadius, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Vector3 dir; float dist;
                var col = hits[i];
                if (Physics.ComputePenetration(HelperSphere, corrected, Quaternion.identity, col, col.transform.position, col.transform.rotation, out dir, out dist))
                    corrected += dir * (dist + 0.02f);
            }
            Vector3 target = corrected - desired;
            m_CollOffset = Vector3.SmoothDamp(m_CollOffset, target, ref m_CollVel, collisionSmoothTime);
            return desired + m_CollOffset;
        }

        SphereCollider m_Helper;
        SphereCollider HelperSphere
        {
            get
            {
                if (m_Helper == null)
                {
                    var go = new GameObject("~CollisionProbe") { hideFlags = HideFlags.HideAndDontSave };
                    go.layer = 2;
                    m_Helper = go.AddComponent<SphereCollider>();
                    m_Helper.isTrigger = true;
                    go.transform.SetParent(transform, false);
                }
                m_Helper.radius = collisionRadius;
                return m_Helper;
            }
        }

        void OnDestroy()
        {
            if (m_Helper != null) { if (Application.isPlaying) Destroy(m_Helper.gameObject); else DestroyImmediate(m_Helper.gameObject); }
        }

        // =====================================================================
        // Gizmos
        // =====================================================================
        void OnDrawGizmos()
        {
            if (!drawPathGizmos || waypointsRoot == null) return;
            var wps = waypointsRoot.GetComponentsInChildren<TourWaypoint>(false);
            if (wps.Length < 2) return;
            Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);
            Vector3 prev = wps[0].transform.position;
            for (int i = 1; i < wps.Length; i++)
            {
                Vector3 p0 = wps[Mathf.Max(0, i - 2)].transform.position, p1 = wps[i - 1].transform.position, p2 = wps[i].transform.position, p3 = wps[Mathf.Min(wps.Length - 1, i + 1)].transform.position;
                Vector3 last = p1;
                for (int k = 1; k <= 10; k++) { var pt = CatmullRom(p0, p1, p2, p3, k / 10f); Gizmos.DrawLine(last, pt); last = pt; }
                prev = p2;
            }
            Gizmos.color = new Color(0.2f, 1f, 0.6f, 0.9f);
            foreach (var w in wps) Gizmos.DrawWireSphere(w.transform.position, 0.35f);
        }
    }
}
