using UnityEngine;
using UnityEngine.Rendering;
using OceanSecrets.Gameplay;

namespace OceanSecrets.Environment
{
    /// <summary>
    /// Marine snow: a fixed pool of tiny flecks in a box around the player. They rise slowly and drift sideways;
    /// one that leaves the box re-enters on the opposite side, so the count never grows and nothing is ever spawned
    /// far away. A fleck is only visible where there is water (not in the dry station, not above the surface).
    /// </summary>
    public class MarineSnow : MonoBehaviour
    {
        [Tooltip("What the snow surrounds. Found automatically (the player) when empty.")]
        public Transform follow;
        public Material material;
        public UnderwaterAtmosphereController atmosphere;

        [Range(0, 200)] public int count = 200;
        [Tooltip("Size of the box around the player (m). Its corners stay well within 15 m.")]
        public Vector3 area = new Vector3(18f, 10f, 18f);
        public float size = 0.02f;
        public Vector2 riseSpeed = new Vector2(0.03f, 0.12f);
        public float sideDrift = 0.1f;
        [Range(0f, 1f)] public float opacity = 0.9f;

        ParticleSystem system;
        ParticleSystem.Particle[] flecks;
        Vector4[] motion;                 // x: rise speed, y: drift phase, z: drift rate, w: brightness

        /// <summary>Flecks currently in water, for checks.</summary>
        public int VisibleCount { get; private set; }

        void Awake()
        {
            var child = new GameObject("MarineSnowParticles");
            child.transform.SetParent(transform, false);
            system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var drawer = child.GetComponent<ParticleSystemRenderer>();
            drawer.sharedMaterial = material;
            drawer.renderMode = ParticleSystemRenderMode.Billboard;
            drawer.shadowCastingMode = ShadowCastingMode.Off;
            drawer.receiveShadows = false;
            drawer.minParticleSize = 0f;
            drawer.maxParticleSize = 0.012f;      // a fleck right in front of the lens must not become a blob
        }

        void Start()
        {
            if (follow == null)
            {
                var player = FindFirstObjectByType<PlayerController>();
                if (player != null) follow = player.transform;
                else if (Camera.main != null) follow = Camera.main.transform;
            }
            if (atmosphere == null) atmosphere = FindFirstObjectByType<UnderwaterAtmosphereController>();
            if (follow == null || material == null) { enabled = false; return; }

            flecks = new ParticleSystem.Particle[count];
            motion = new Vector4[count];
            Vector3 centre = Centre();
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector3(Random.value - 0.5f, Random.value - 0.5f, Random.value - 0.5f);
                flecks[i].position = centre + Vector3.Scale(offset, area);
                flecks[i].startSize = size * Random.Range(0.7f, 1.4f);
                flecks[i].startLifetime = 1000f;
                motion[i] = new Vector4(Random.Range(riseSpeed.x, riseSpeed.y), Random.Range(0f, 6.283f),
                                        Random.Range(0.25f, 0.8f), Random.Range(0.45f, 1f));
            }
            system.Play();
        }

        Vector3 Centre() => follow.position + Vector3.up * 1.8f;

        void LateUpdate()
        {
            if (flecks == null || follow == null) return;
            float dt = Time.deltaTime;
            float time = Time.time;
            float waterLevel = atmosphere != null ? atmosphere.waterLevel : 30f;
            Vector3 centre = Centre();
            Vector3 half = area * 0.5f;
            int visible = 0;

            for (int i = 0; i < flecks.Length; i++)
            {
                Vector4 m = motion[i];
                float angle = m.y + time * m.z;
                Vector3 p = flecks[i].position;
                p.x += Mathf.Sin(angle) * sideDrift * dt;
                p.z += Mathf.Cos(angle * 0.73f + m.y) * sideDrift * dt;
                p.y += m.x * dt;

                Vector3 local = p - centre;
                local.x = Mathf.Repeat(local.x + half.x, area.x) - half.x;
                local.y = Mathf.Repeat(local.y + half.y, area.y) - half.y;
                local.z = Mathf.Repeat(local.z + half.z, area.z) - half.z;
                p = centre + local;

                // fade out near the faces of the box so re-entering flecks do not pop
                float edge = Mathf.Max(Mathf.Abs(local.x) / half.x, Mathf.Max(Mathf.Abs(local.y) / half.y, Mathf.Abs(local.z) / half.z));
                float alpha = Mathf.Clamp01((1f - edge) * 5f) * m.w * opacity;
                if (alpha > 0f && EnvironmentZone.Evaluate(p, waterLevel) != EnvironmentState.Underwater) alpha = 0f;
                if (alpha > 0f) visible++;

                flecks[i].position = p;
                flecks[i].remainingLifetime = 1000f;
                flecks[i].startColor = new Color(1f, 1f, 1f, alpha);
            }
            VisibleCount = visible;
            system.SetParticles(flecks, flecks.Length);
        }
    }
}
