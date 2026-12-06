using System.Collections.Generic;
using OceanSecrets.Gameplay;
using UnityEngine;

namespace OceanSecrets.Environment
{
    /// <summary>
    /// Stops drawing scenery that is too far away to be made out through the water: the smaller the object, the sooner.
    /// Uses Renderer.forceRenderingOff, so it never fights with gameplay that enables or disables objects.
    /// </summary>
    public class DistanceCulling : MonoBehaviour
    {
        [Tooltip("Largest side of the object (m) below which it counts as tiny / small / medium. Bigger things are always drawn.")]
        public Vector3 sizes = new Vector3(1f, 2.5f, 6f);
        [Tooltip("How far away (m) tiny / small / medium objects are still drawn.")]
        public Vector3 distances = new Vector3(40f, 60f, 85f);
        public float interval = 0.2f;

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<float> limits = new List<float>();
        float timer;

        public int Tracked => renderers.Count;
        public int Culled { get; private set; }

        void Start()
        {
            var player = FindAnyObjectByType<PlayerController>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (player != null && r.transform.IsChildOf(player.transform)) continue;
                Vector3 size = r.bounds.size;
                var filter = r.GetComponent<MeshFilter>();
                if (!r.gameObject.activeInHierarchy && filter != null && filter.sharedMesh != null)       // bounds are empty while switched off
                    size = Vector3.Scale(filter.sharedMesh.bounds.size, r.transform.lossyScale);
                float largest = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                float limit = largest < sizes.x ? distances.x : largest < sizes.y ? distances.y : largest < sizes.z ? distances.z : 0f;
                if (limit <= 0f) continue;
                renderers.Add(r); limits.Add(limit);
            }
        }

        void LateUpdate()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = interval;
            var camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            int culled = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                bool off = r.bounds.SqrDistance(eye) > limits[i] * limits[i];
                r.forceRenderingOff = off;
                if (off) culled++;
            }
            Culled = culled;
        }

        void OnDisable()
        {
            foreach (var r in renderers) if (r != null) r.forceRenderingOff = false;
            Culled = 0;
            timer = 0f;
        }
    }
}
