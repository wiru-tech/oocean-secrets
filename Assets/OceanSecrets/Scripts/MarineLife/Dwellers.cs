using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>Drifts up 2 m and sinks back on a sine wave, turning very slowly; the bell squeezes as it rises.</summary>
    public class Jellyfish : Creature
    {
        readonly Vector3 home;
        readonly Transform bell;
        readonly float phase, scale, spin;

        public Jellyfish(Transform body, Transform bell, Vector3 home, float scale)
        {
            root = body; this.bell = bell; this.home = home; this.scale = scale;
            phase = Random.value * 6.28f;
            spin = Random.Range(4f, 9f) * (Random.value < 0.5f ? -1f : 1f);
            root.position = home;
            root.localScale = Vector3.one * scale;
        }

        public override void Tick(in SeaContext c)
        {
            float wave = c.time * 0.45f + phase;
            root.position = home + new Vector3(Mathf.Sin(wave * 0.31f) * 0.35f, Mathf.Sin(wave) * 1f, Mathf.Cos(wave * 0.23f) * 0.35f);
            root.Rotate(0f, spin * c.dt, 0f, Space.World);
            float squeeze = Mathf.Sin(c.time * 2.2f + phase) * (0.09f + 0.05f * Mathf.Max(0f, Mathf.Cos(wave)));
            bell.localScale = new Vector3(1f - squeeze, 1f + squeeze * 1.4f, 1f - squeeze);
        }
    }

    /// <summary>Sits on the floor waving its claws; when the player comes within 3 m it scuttles sideways 1-2 m.</summary>
    public class Crab : Creature
    {
        readonly Transform leftLegs, rightLegs, leftClaw, rightClaw;
        readonly float phase;
        Vector3 from, to, up = Vector3.up;
        float facing, progress = 1f, duration, rest;
        public bool IsScuttling => progress < 1f;
        public float FloorGap { get; private set; }

        public Crab(Transform body, Transform leftLegs, Transform rightLegs, Transform leftClaw, Transform rightClaw, Vector3 spot)
        {
            root = body; this.leftLegs = leftLegs; this.rightLegs = rightLegs; this.leftClaw = leftClaw; this.rightClaw = rightClaw;
            phase = Random.value * 10f;
            facing = Random.value * 360f;
            from = to = spot;
            root.position = spot;
        }

        public void Settle(Transform ignore) => Stand(from, ignore, 1f);

        void Stand(Vector3 p, Transform ignore, float blend)
        {
            if (Sea.Cast(p + Vector3.up * 0.8f, Vector3.down, 6f, ignore, out var hit))
            {
                p.y = hit.point.y;
                up = Vector3.Slerp(up, hit.normal, blend);
            }
            root.position = p;
            root.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, facing, 0f);
            FloorGap = 0f;
        }

        bool TryFlee(in SeaContext c)
        {
            Vector3 away = root.position - c.player; away.y = 0f;
            float distance = Random.Range(1f, 2f);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                // crabs walk sideways: turn so that one side points (roughly) away from the player
                Vector3 direction = Quaternion.Euler(0f, attempt * 70f * (attempt % 2 == 0 ? 1f : -1f) + Random.Range(-20f, 20f), 0f) * away.normalized;
                Vector3 start = root.position + Vector3.up * 0.15f;
                if (Sea.Cast(start, direction, distance + 0.15f, c.playerRoot, out _)) continue;
                Vector3 end = root.position + direction * distance;
                if (!Sea.Cast(end + Vector3.up * 0.8f, Vector3.down, 1.8f, c.playerRoot, out var hit) || hit.normal.y < 0.7f) continue;
                from = root.position; to = hit.point;
                facing = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg + (Random.value < 0.5f ? 90f : -90f);
                progress = 0f; duration = distance / 1.8f;
                return true;
            }
            return false;
        }

        public override void Tick(in SeaContext c)
        {
            float dt = c.dt;
            if (progress < 1f)
            {
                progress = Mathf.Min(1f, progress + dt / duration);
                Stand(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress)), c.playerRoot, 1f - Mathf.Exp(-10f * dt));
                if (progress >= 1f) rest = 0.5f;
            }
            else
            {
                rest -= dt;
                if (rest <= 0f && c.hasPlayer && (c.player - root.position).sqrMagnitude < 9f && !TryFlee(c)) rest = 0.5f;
            }

            bool walking = progress < 1f;
            float step = walking ? Mathf.Sin(c.time * 28f + phase) * 13f : 0f;
            leftLegs.localRotation = Quaternion.Euler(0f, 0f, step);
            rightLegs.localRotation = Quaternion.Euler(0f, 0f, step);
            // idle claw loop: raise, snap, lower
            float lift = Mathf.Max(0f, Mathf.Sin(c.time * 1.3f + phase)) * 28f;
            float other = Mathf.Max(0f, Mathf.Sin(c.time * 1.3f + phase + 2.4f)) * 28f;
            leftClaw.localRotation = Quaternion.Euler(-lift, Mathf.Sin(c.time * 5f + phase) * 5f, 0f);
            rightClaw.localRotation = Quaternion.Euler(-other, -Mathf.Sin(c.time * 4.3f + phase) * 5f, 0f);
        }
    }

    /// <summary>
    /// Reef shark circling the shipwreck. Within 4 m of the player it turns to look, speeds up and a warning sounds.
    /// It never attacks: it holds off about 2 m and then returns to its circle.
    /// </summary>
    public class Shark : Creature
    {
        public const float AlertRange = 4f, WarnRange = 8f;
        readonly Vector3 centre;
        readonly float radius, cruise, direction;
        readonly AudioSource voice;
        float angle, alert, soundCooldown;
        public bool IsAlert => alert > 0f;
        public float PlayerDistance { get; private set; } = float.MaxValue;
        public int WarningsPlayed { get; private set; }

        public Shark(Transform body, Vector3 centre, float radius, float angle, AudioSource voice)
        {
            root = body; this.centre = centre; this.radius = radius; this.angle = angle; this.voice = voice;
            cruise = 1.25f; direction = 1f;
            root.position = Orbit(angle);
            root.rotation = Quaternion.LookRotation(Orbit(angle + 0.1f) - root.position);
        }

        Vector3 Orbit(float a) => centre + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 2f) * 0.5f, Mathf.Sin(a) * radius);

        public override void Tick(in SeaContext c)
        {
            float dt = c.dt;
            soundCooldown -= dt;
            PlayerDistance = c.hasPlayer ? Vector3.Distance(root.position, c.player) : float.MaxValue;
            if (PlayerDistance < AlertRange)
            {
                if (alert <= 0f && soundCooldown <= 0f && c.playing)
                {
                    if (voice != null) voice.Play();
                    WarningsPlayed++;
                    soundCooldown = 6f;
                }
                alert = 2.5f;
            }
            else alert -= dt;

            Vector3 desired; float speed;
            if (alert > 0f && c.hasPlayer)
            {
                Vector3 to = c.player - root.position;
                // close in, then slide past instead of touching
                desired = to.magnitude > 2.2f ? to.normalized : (Vector3.Cross(Vector3.up, to.normalized) - to.normalized * 0.35f).normalized;
                speed = cruise * 1.6f;
            }
            else
            {
                float here = Mathf.Atan2(root.position.z - centre.z, root.position.x - centre.x);
                angle = here + direction * 0.45f;
                desired = (Orbit(angle) - root.position).normalized;
                speed = cruise;
            }
            desired.y = Mathf.Clamp(desired.y, -0.45f, 0.45f);
            root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(desired, Vector3.up), 1f - Mathf.Exp(-(alert > 0f ? 3f : 1.8f) * dt));
            root.position += root.forward * speed * dt;
        }
    }
}
