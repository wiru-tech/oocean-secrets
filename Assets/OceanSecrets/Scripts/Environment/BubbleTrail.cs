using OceanSecrets.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.Environment
{
    /// <summary>
    /// Air bubbles from the diver's tank. They are released only while the diver is swimming and actually moving,
    /// never more than 20 at once, rise with a wobble and pop at the water surface.
    /// </summary>
    public class BubbleTrail : MonoBehaviour
    {
        public const int MaxBubbles = 20;

        public Material material;
        public PlayerController player;
        public float interval = 0.15f;
        public float minSpeed = 0.35f;

        ParticleSystem system;
        readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[MaxBubbles];
        Transform chest;
        Animator chestOwner;
        Vector3 previous;
        float timer, speed;

        public int AliveCount => system != null ? system.particleCount : 0;
        public bool Emitting { get; private set; }

        void Awake()
        {
            var child = new GameObject("BubbleParticles");
            child.transform.SetParent(transform, false);
            system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.maxParticles = MaxBubbles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.35f));   // pressure drops as they rise
            var wobble = system.noise;
            wobble.enabled = true;
            wobble.strength = 0.12f;
            wobble.frequency = 1.4f;
            wobble.quality = ParticleSystemNoiseQuality.Low;

            var drawer = child.GetComponent<ParticleSystemRenderer>();
            drawer.sharedMaterial = material;
            drawer.renderMode = ParticleSystemRenderMode.Billboard;
            drawer.shadowCastingMode = ShadowCastingMode.Off;
            drawer.receiveShadows = false;
            drawer.maxParticleSize = 0.05f;
        }

        void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (player == null || material == null) { enabled = false; return; }
            previous = player.transform.position;
            system.Play();
        }

        /// <summary>Roughly where the cylinder's valve is: behind the upper chest of the diver model.</summary>
        public Vector3 TankPosition()
        {
            var body = player.transform;
            var animator = player.diverVisual != null ? player.diverVisual.GetComponent<Animator>() : null;
            if (animator != chestOwner)
            {
                chestOwner = animator;
                chest = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Chest) : null;
            }
            if (chest != null) return chest.position - body.forward * 0.16f + Vector3.up * 0.2f;
            return body.TransformPoint(new Vector3(0f, 1.35f, -0.22f));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 position = player.transform.position;
            float step = Vector3.Distance(position, previous);
            previous = position;
            if (step < 2f) speed = Mathf.Lerp(speed, step / dt, 1f - Mathf.Exp(-8f * dt));       // a teleport is not swimming
            else speed = 0f;

            Emitting = player.Mode == PlayerMode.Diver && player.Movement == MovementMode.Swimming && speed > minSpeed;
            timer -= dt;
            if (Emitting && timer <= 0f)
            {
                timer = interval * Random.Range(0.7f, 1.4f);
                if (system.particleCount < MaxBubbles)
                {
                    var bubble = new ParticleSystem.EmitParams
                    {
                        position = TankPosition() + Random.insideUnitSphere * 0.05f,
                        velocity = new Vector3(Random.Range(-0.08f, 0.08f), Random.Range(0.45f, 0.75f), Random.Range(-0.08f, 0.08f)),
                        startSize = Random.Range(0.025f, 0.07f),
                        startLifetime = Random.Range(1.8f, 2.6f),
                        startColor = new Color(1f, 1f, 1f, 0.85f)
                    };
                    system.Emit(bubble, 1);
                }
            }

            // pop at the surface (the sea, or the water inside the airlock chamber)
            float surface = player.WaterSurfaceY;
            if (float.IsInfinity(surface) || system.particleCount == 0) return;
            int count = system.GetParticles(buffer);
            bool changed = false;
            for (int i = 0; i < count; i++)
                if (buffer[i].position.y > surface) { buffer[i].remainingLifetime = 0f; changed = true; }
            if (changed) system.SetParticles(buffer, count);
        }
    }
}
