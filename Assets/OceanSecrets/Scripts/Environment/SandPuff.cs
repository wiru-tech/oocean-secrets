using OceanSecrets.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.Environment
{
    /// <summary>
    /// Sand stirred up by the diver's feet: a short burst when they move close to the sea floor or touch down on it.
    /// One pooled particle system with never more than 10 particles alive.
    /// </summary>
    public class SandPuff : MonoBehaviour
    {
        public const int MaxParticles = 10;

        public Material material;
        public PlayerController player;
        [Tooltip("Feet closer to the floor than this (m) stir up sand.")]
        public float reach = 0.55f;
        public float interval = 0.5f;
        public float minSpeed = 0.5f;
        public int perBurst = 4;

        ParticleSystem system;
        Vector3 previous;
        float timer, speed;
        bool wasNear;

        public int AliveCount => system != null ? system.particleCount : 0;
        public int Bursts { get; private set; }

        void Awake()
        {
            var child = new GameObject("SandParticles");
            child.transform.SetParent(transform, false);
            system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.6f));
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.08f;
            drag.dampen = 0.06f;                       // water stops the grains quickly

            var drawer = child.GetComponent<ParticleSystemRenderer>();
            drawer.sharedMaterial = material;
            drawer.renderMode = ParticleSystemRenderMode.Billboard;
            drawer.shadowCastingMode = ShadowCastingMode.Off;
            drawer.receiveShadows = false;
            drawer.maxParticleSize = 0.5f;
        }

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null || material == null) { enabled = false; return; }
            previous = player.transform.position;
            system.Play();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 position = player.transform.position;
            float step = Vector3.Distance(position, previous);
            previous = position;
            bool teleported = step >= 2f;
            speed = teleported ? 0f : Mathf.Lerp(speed, step / dt, 1f - Mathf.Exp(-8f * dt));
            timer -= dt;

            Vector3 floor = default;
            bool near = player.Mode == PlayerMode.Diver
                        && EnvironmentZone.Evaluate(position + Vector3.up, 30f) == EnvironmentState.Underwater
                        && Floor(position, out floor);
            bool landed = near && !wasNear && !teleported;
            wasNear = near;
            if (!near || timer > 0f || !(landed || speed > minSpeed)) return;

            timer = interval * Random.Range(0.8f, 1.3f);
            int room = Mathf.Min(perBurst, MaxParticles - system.particleCount);
            for (int i = 0; i < room; i++)
            {
                Vector2 around = Random.insideUnitCircle;
                var grain = new ParticleSystem.EmitParams
                {
                    position = floor + new Vector3(around.x * 0.25f, 0.08f, around.y * 0.25f),
                    velocity = new Vector3(around.x * 0.45f, Random.Range(0.12f, 0.32f), around.y * 0.45f),
                    startSize = Random.Range(0.4f, 0.7f),
                    startLifetime = Random.Range(0.9f, 1.5f),
                    startColor = new Color(1f, 1f, 1f, 0.9f)
                };
                system.Emit(grain, 1);
            }
            if (room > 0) Bursts++;
        }

        // sand lies on the terrain; decks, floors and rocks give no puff
        bool Floor(Vector3 feet, out Vector3 point)
        {
            point = default;
            float best = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(feet + Vector3.up * 0.4f, Vector3.down, 0.4f + reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || hit.collider.transform.IsChildOf(player.transform)) continue;
                best = hit.distance;
                string n = hit.collider.name;
                point = n.Contains("Terrain") || n.Contains("Seabed") || n.Contains("Sediment") || n.Contains("Sand") ? hit.point : default;
            }
            return point != default;
        }
    }
}
