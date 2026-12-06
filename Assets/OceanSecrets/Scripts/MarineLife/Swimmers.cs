using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>A reef fish loitering near its coral: short swims, a pause of 2-3 s, and a dart away from the player.</summary>
    public class TropicalFish : Creature
    {
        readonly Vector3 home;
        readonly float radius, speed, phase;
        Vector3 spot, target;
        float pause, fleeing;
        Vector3 fleeDirection;
        public bool IsFleeing => fleeing > 0f;

        public TropicalFish(Transform body, Vector3 home)
        {
            root = body; this.home = home;
            radius = Random.Range(3f, 5f);
            speed = Random.Range(0.45f, 0.75f);
            phase = Random.value * 10f;
            spot = target = home;
            root.position = home;
            root.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
        }

        void PickTarget(in SeaContext c)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 flat = Random.insideUnitCircle * radius * 0.8f;
                Vector3 t = home + new Vector3(flat.x, Random.Range(-0.6f, 0.9f), flat.y);
                t.y = Mathf.Max(t.y, Sea.Ground(t, c.playerRoot, t.y - 1f) + 0.45f);
                Vector3 way = t - spot;
                if (!Sea.Cast(spot, way.normalized, way.magnitude, c.playerRoot, out _)) { target = t; return; }
            }
            target = home;
        }

        public override void Tick(in SeaContext c)
        {
            float dt = c.dt;
            if (c.hasPlayer)
            {
                Vector3 away = spot - c.player;
                if (away.sqrMagnitude < 4f)
                {
                    fleeing = 0.9f;
                    fleeDirection = (away.normalized + Vector3.up * 0.25f).normalized;
                    pause = 0f;
                }
            }

            Vector3 direction; float move;
            if (fleeing > 0f)
            {
                fleeing -= dt;
                direction = fleeDirection; move = 3.2f;
                if (fleeing <= 0f) PickTarget(c);
            }
            else
            {
                Vector3 to = target - spot;
                if (pause > 0f) { pause -= dt; if (pause <= 0f) PickTarget(c); direction = root.forward; move = 0.05f; }
                else if (to.magnitude < 0.35f) { pause = Random.Range(2f, 3f); direction = root.forward; move = 0.05f; }
                else { direction = to.normalized; move = speed; }
            }

            var want = Quaternion.LookRotation(new Vector3(direction.x, Mathf.Clamp(direction.y, -0.5f, 0.5f), direction.z), Vector3.up);
            root.rotation = Quaternion.Slerp(root.rotation, want, 1f - Mathf.Exp(-(fleeing > 0f ? 9f : 2.8f) * dt));
            Vector3 step = (fleeing > 0f ? direction : root.forward) * move * dt;
            if (step.sqrMagnitude > 0f && !Sea.Cast(spot, step.normalized, step.magnitude + 0.25f, c.playerRoot, out _)) spot += step;
            else if (fleeing <= 0f && pause <= 0f) PickTarget(c);

            root.position = spot + Vector3.up * Mathf.Sin(c.time * 2.1f + phase) * 0.12f;      // gentle dip while swimming
        }
    }

    /// <summary>Large animals following a long curved path: turns are eased with Slerp. Used for tuna and groupers.</summary>
    public class Cruiser : Creature
    {
        protected readonly Vector3[] path;
        protected float u, speed, turn, floor;
        float floorTimer;
        protected Quaternion heading;
        public bool AvoidsPlayer = true;
        public bool IsAvoiding { get; private set; }

        public Cruiser(Transform body, Vector3[] path, float start, float speed, float turn)
        {
            root = body; this.path = path; u = start; this.speed = speed; this.turn = turn;
            root.position = Sea.Spline(path, u);
            heading = Quaternion.LookRotation(Sea.Spline(path, u + 0.05f) - root.position);
            root.rotation = heading;
            floor = root.position.y - 10f;
        }

        protected virtual float Height(float pathHeight, in SeaContext c) => Mathf.Max(pathHeight, floor + 2f);

        public override void Tick(in SeaContext c)
        {
            float dt = c.dt;
            floorTimer -= dt;
            if (floorTimer <= 0f) { floorTimer = 0.4f; floor = Sea.Ground(root.position, c.playerRoot, floor, 0.3f); }

            Vector3 ahead = Sea.Spline(path, u);
            Vector2 flat = new Vector2(ahead.x - root.position.x, ahead.z - root.position.z);
            if (flat.magnitude < 6f) u += speed * dt * 1.6f / Mathf.Max(8f, Vector3.Distance(Sea.Spline(path, u), Sea.Spline(path, u + 1f)));
            ahead.y = Height(ahead.y, c);

            Vector3 desired = (ahead - root.position).normalized;
            float pace = speed;
            IsAvoiding = false;
            if (AvoidsPlayer && c.hasPlayer)
            {
                Vector3 away = root.position - c.player;
                float d = away.magnitude;
                if (d < 5f) { desired = (desired * 0.3f + away.normalized * 1.5f).normalized; pace = speed * 1.35f; IsAvoiding = true; }
            }
            desired += Sea.KeepOut(root.position + root.forward * 4f) * 2f;
            desired.y = Mathf.Clamp(desired.y, -0.35f, 0.35f);
            if (desired.sqrMagnitude < 0.0001f) desired = root.forward;            // standing exactly on the path point

            var previous = heading;
            heading = Quaternion.Slerp(heading, Quaternion.LookRotation(desired, Vector3.up), 1f - Mathf.Exp(-turn * dt));
            float yawRate = dt > 0f ? Mathf.DeltaAngle(previous.eulerAngles.y, heading.eulerAngles.y) / dt : 0f;
            Animate(yawRate, c);
            root.position = Sea.Outside(root.position + heading * Vector3.forward * pace * dt);      // hard limit
        }

        protected virtual void Animate(float yawRate, in SeaContext c) => root.rotation = heading;
    }

    /// <summary>Green sea turtle: waypoint path, banks into turns, now and then glides down to the sand. Ignores the player.</summary>
    public class SeaTurtle : Cruiser
    {
        readonly Transform[] flippers;
        readonly float phase;
        float timer, bank;
        bool diving;
        public bool IsDiving => diving;

        public SeaTurtle(Transform body, Transform[] flippers, Vector3[] path, float start) : base(body, path, start, 0.65f, 0.7f)
        {
            this.flippers = flippers;
            AvoidsPlayer = false;
            phase = Random.value * 6f;
            timer = Random.Range(8f, 30f);
        }

        protected override float Height(float pathHeight, in SeaContext c)
        {
            timer -= c.dt;
            if (timer <= 0f) { diving = !diving; timer = diving ? Random.Range(11f, 15f) : Random.Range(22f, 40f); }
            return diving ? floor + 0.28f : Mathf.Max(pathHeight, floor + 2.5f);
        }

        protected override void Animate(float yawRate, in SeaContext c)
        {
            bank = Mathf.Lerp(bank, Mathf.Clamp(-yawRate * 1.6f, -28f, 28f), 1f - Mathf.Exp(-2f * c.dt));
            root.rotation = heading * Quaternion.Euler(0f, 0f, bank);
            if (root.position.y < floor + 0.28f) { var p = root.position; p.y = floor + 0.28f; root.position = p; }
            float stroke = Mathf.Sin(c.time * 1.9f + phase);
            float sweep = Mathf.Cos(c.time * 1.9f + phase);
            for (int i = 0; i < flippers.Length; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                bool front = i < 2;
                float lift = (front ? 32f : 12f) * stroke;
                float back = front ? 18f + 14f * sweep : 55f;
                flippers[i].localRotation = Quaternion.Euler(0f, side * back, side * lift);
            }
        }
    }
}
