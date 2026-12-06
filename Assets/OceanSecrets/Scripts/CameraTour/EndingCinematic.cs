using System.Collections;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Ending sequence: when GameManager enters Ending, the main camera flies generator room -> laboratory -> out through the
    /// west laboratory window -> ocean along a smooth (Catmull-Rom) path, then the Results screen opens. Not skippable.
    /// Added automatically by GameManager. Edit 'shots' in the Inspector during Play mode to try other camera positions.
    /// </summary>
    public class EndingCinematic : MonoBehaviour
    {
        [System.Serializable]
        public struct Shot
        {
            public Vector3 position;
            public Vector3 lookAt;
            public Shot(Vector3 position, Vector3 lookAt) { this.position = position; this.lookAt = lookAt; }
        }

        public float duration = 8f;
        public Shot[] shots =
        {
            // generator room (looking at the repaired generator, passing behind it)
            new Shot(new Vector3(-3.5f, 3.1f, 15.8f),  new Vector3(-8.3f, 1.8f, 10.4f)),
            new Shot(new Vector3(-9.0f, 3.1f, 14.8f),  new Vector3(-8.3f, 1.8f, 10.4f)),
            new Shot(new Vector3(-13.0f, 2.8f, 9.5f),  new Vector3(-12.8f, 2.0f, 3.0f)),
            // through the doorway into the laboratory
            new Shot(new Vector3(-13.0f, 2.6f, 5.2f),  new Vector3(-10.0f, 1.5f, 2.5f)),
            new Shot(new Vector3(-12.8f, 2.55f, 2.2f), new Vector3(-18.0f, 2.4f, 1.5f)),
            // out through the right-hand pane of the west window
            new Shot(new Vector3(-17.5f, 2.5f, 1.5f),  new Vector3(-30.0f, 2.8f, 2.0f)),
            new Shot(new Vector3(-24.0f, 3.6f, 1.8f),  new Vector3(-50.0f, 3.5f, 8.0f)),
            new Shot(new Vector3(-36.0f, 7.0f, 4.0f),  new Vector3(-75.0f, 4.0f, 20.0f)),
        };

        public bool IsPlaying { get; private set; }
        public bool Finished { get; private set; }

        void OnEnable() { GameplayEvents.GameStateChanged += OnState; }
        void OnDisable() { GameplayEvents.GameStateChanged -= OnState; }

        void OnState(GameState from, GameState to)
        {
            if (to == GameState.Ending && !IsPlaying && !Finished) StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            IsPlaying = true;
            var follow = FindAnyObjectByType<ThirdPersonCamera>();
            var cam = follow != null ? follow.transform : (Camera.main != null ? Camera.main.transform : null);
            var hud = FindAnyObjectByType<GameplayHUD>();
            var hudCanvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
            if (follow != null) follow.enabled = false;      // the cinematic owns the camera from here on
            if (hudCanvas != null) hudCanvas.enabled = false;

            // sample the path once so the camera moves at an even speed whatever the spacing between shots
            const int steps = 200;
            var lengths = new float[steps + 1];
            var previous = PositionAt(0f);
            for (int i = 1; i <= steps; i++)
            {
                var point = PositionAt(i / (float)steps);
                lengths[i] = lengths[i - 1] + Vector3.Distance(previous, point);
                previous = point;
            }

            for (float time = 0f; cam != null && shots.Length > 1; time += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(time / Mathf.Max(0.1f, duration));
                float wanted = Mathf.SmoothStep(0f, 1f, progress) * lengths[steps];     // ease in and out
                int s = 1;
                while (s < steps && lengths[s] < wanted) s++;
                float t = (s - 1 + Mathf.InverseLerp(lengths[s - 1], lengths[s], wanted)) / steps;
                var position = PositionAt(t);
                cam.SetPositionAndRotation(position, Quaternion.LookRotation(LookAt(t) - position, Vector3.up));
                if (progress >= 1f) break;
                yield return null;
            }

            IsPlaying = false; Finished = true;
            var results = GetComponent<ResultsScreenUI>();
            if (results == null) results = gameObject.AddComponent<ResultsScreenUI>();
            results.Show();
        }

        /// <summary>Camera position at t (0..1) along the path.</summary>
        public Vector3 PositionAt(float t) => Spline(t, false);
        Vector3 LookAt(float t) => Spline(t, true);

        Vector3 Spline(float t, bool look)
        {
            int last = shots.Length - 1;
            float scaled = Mathf.Clamp01(t) * last;
            int i = Mathf.Min(Mathf.FloorToInt(scaled), last - 1);
            float u = scaled - i;
            Vector3 P(int k) { var shot = shots[Mathf.Clamp(k, 0, last)]; return look ? shot.lookAt : shot.position; }
            Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
            // Catmull-Rom with softened tangents, so the camera does not swing wide into walls near the doorway
            Vector3 m1 = (c - a) * 0.35f, m2 = (d - b) * 0.35f;
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * b + (u3 - 2f * u2 + u) * m1 + (-2f * u3 + 3f * u2) * c + (u3 - u2) * m2;
        }
    }
}
