using OceanSecrets.Gameplay;
using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>
    /// The hidden find in the shipwreck engine room. Wall-coloured and flat until the player looks straight at it;
    /// then it flushes orange-red, spreads its arms, and the discovery is announced and added to the results.
    /// </summary>
    public class Octopus : Creature
    {
        public const string BonusName = "Octopus";
        const float SightRange = 9f, SightRadius = 0.55f;

        readonly Transform head;
        readonly Transform[] arms, tips;
        readonly Material skin;
        static readonly int CamoId = Shader.PropertyToID("_Camo");

        public float Reveal { get; private set; }
        public bool Discovered { get; private set; }
        public Vector3 Centre => root.position + root.up * 0.15f;

        public Octopus(Transform body, Transform head, Transform[] arms, Transform[] tips, Material skin)
        {
            root = body; this.head = head; this.arms = arms; this.tips = tips; this.skin = skin;
            Pose(0f);
        }

        /// <summary>True when the middle of the screen points at the octopus and nothing solid is in the way.</summary>
        public bool IsLookedAt(Camera camera, Transform ignore)
        {
            if (camera == null) return false;
            Vector3 to = Centre - camera.transform.position;
            float along = Vector3.Dot(to, camera.transform.forward);
            if (along <= 0f || to.magnitude > SightRange) return false;
            if ((to - camera.transform.forward * along).magnitude > SightRadius) return false;
            return !Sea.Cast(camera.transform.position, to.normalized, to.magnitude - 0.45f, ignore, out _);
        }

        public override void Tick(in SeaContext c)
        {
            bool seen = c.playing && IsLookedAt(c.camera, c.playerRoot);
            Reveal = Mathf.MoveTowards(Reveal, seen ? 1f : 0f, c.dt * (seen ? 2.5f : 0.3f));
            if (!Discovered && Reveal > 0.6f)
            {
                Discovered = true;
                GameplayEvents.Notify("Discovered: Octopus!", 4f);
                var score = Object.FindAnyObjectByType<ScoreManager>();
                if (score != null) score.AddBonus(BonusName);
            }
            Pose(c.time);
        }

        void Pose(float time)
        {
            float r = Mathf.SmoothStep(0f, 1f, Reveal);
            if (skin != null) skin.SetFloat(CamoId, 1f - r);
            float breathe = 1f + Mathf.Sin(time * 2f) * 0.04f;
            head.localScale = new Vector3(1f, Mathf.Lerp(0.4f, 1.1f, r), 1f) * breathe;
            for (int i = 0; i < arms.Length; i++)
            {
                float around = i * 360f / arms.Length + 22f;
                float wave = Mathf.Sin(time * Mathf.Lerp(0.7f, 3.5f, r) + i * 1.7f);
                // hidden: flat and curled against the surface; revealed: reaching out and waving
                arms[i].localRotation = Quaternion.Euler(0f, around + wave * Mathf.Lerp(2f, 9f, r), 0f) * Quaternion.Euler(Mathf.Lerp(3f, -12f + wave * 12f, r), 0f, 0f);
                tips[i].localRotation = Quaternion.Euler(Mathf.Lerp(1f, -18f - wave * 24f, r), Mathf.Lerp(105f, 16f * wave, r) * (i % 2 == 0 ? 1f : -1f), 0f);
            }
        }
    }
}
