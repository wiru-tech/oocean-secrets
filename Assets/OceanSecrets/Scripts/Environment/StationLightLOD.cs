using System.Collections.Generic;
using UnityEngine;

namespace OceanSecrets.Environment
{
    /// <summary>Switches the station's many small lights off when the camera is far away (they are only seen close up). Saves a lot on weak GPUs.</summary>
    public class StationLightLOD : MonoBehaviour
    {
        public float range = 70f;
        public float interval = 0.5f;
        readonly List<Light> lights = new List<Light>();
        float timer;
        public int OnCount { get; private set; }

        void Start() { GetComponentsInChildren(true, lights); }

        void Update()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = interval;
            var camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            int on = 0;
            foreach (var l in lights)
            {
                if (l == null) continue;
                bool near = (l.transform.position - eye).sqrMagnitude < range * range;
                if (l.enabled != near) l.enabled = near;
                if (near) on++;
            }
            OnCount = on;
        }
    }
}
