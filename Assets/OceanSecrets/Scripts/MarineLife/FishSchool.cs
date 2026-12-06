using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.MarineLife
{
    /// <summary>
    /// A school of small fish: boids (cohesion, separation, alignment) around a point that drifts across the reef,
    /// scattering from the player. No GameObjects per fish; the whole school is one instanced draw call.
    /// </summary>
    public class FishSchool
    {
        const float NeighbourRadius = 1.4f, SeparationRadius = 0.45f, PlayerRadius = 3f;

        readonly Vector3 home, range;
        readonly float phase;
        readonly Vector3[] position, velocity;
        readonly float[] size;
        readonly Matrix4x4[] matrices;
        readonly FishLook look;
        float floor, floorTimer;

        public Vector3 Centre { get; private set; }
        public int Count => position.Length;
        public Vector3 FishPosition(int i) => position[i];
        public Vector3 FishVelocity(int i) => velocity[i];

        public FishSchool(int count, Vector3 home, Vector3 range, float phase, FishLook look)
        {
            this.home = home; this.range = range; this.phase = phase; this.look = look;
            position = new Vector3[count]; velocity = new Vector3[count]; size = new float[count]; matrices = new Matrix4x4[count];
            Centre = home;
            floor = home.y - 3f;
            for (int i = 0; i < count; i++)
            {
                position[i] = home + Vector3.Scale(Random.insideUnitSphere, new Vector3(2f, 0.8f, 2f));
                velocity[i] = new Vector3(1f, 0f, 0.2f) + Random.insideUnitSphere * 0.2f;
                size[i] = Random.Range(0.8f, 1.2f);
                matrices[i] = Matrix4x4.TRS(position[i], Quaternion.LookRotation(velocity[i]), Vector3.one * size[i]);
            }
        }

        public void Tick(in SeaContext c)
        {
            float dt = Mathf.Min(c.dt, 0.05f);
            if (dt <= 0f) return;
            // the point the school follows wanders slowly over the reef
            Vector3 goal = home + new Vector3(Mathf.Sin(c.time * 0.055f + phase) * range.x,
                                              Mathf.Sin(c.time * 0.13f + phase * 2f) * range.y,
                                              Mathf.Sin(c.time * 0.083f + phase * 3f) * range.z);
            floorTimer -= dt;
            if (floorTimer <= 0f) { floorTimer = 0.5f; floor = Sea.Ground(Centre, c.playerRoot, floor, 0.5f); }

            Vector3 sum = Vector3.zero;
            for (int i = 0; i < position.Length; i++)
            {
                Vector3 p = position[i], centre = Vector3.zero, heading = Vector3.zero, apart = Vector3.zero;
                int near = 0;
                for (int j = 0; j < position.Length; j++)
                {
                    if (i == j) continue;
                    Vector3 d = position[j] - p;
                    float sq = d.sqrMagnitude;
                    if (sq > NeighbourRadius * NeighbourRadius) continue;
                    near++; centre += position[j]; heading += velocity[j];
                    if (sq < SeparationRadius * SeparationRadius) apart -= d / Mathf.Max(sq, 0.01f);
                }
                Vector3 force = (goal - p) * 0.35f + apart * 0.5f;
                if (near > 0)
                {
                    force += (centre / near - p) * 0.8f;                       // cohesion
                    force += (heading / near - velocity[i]) * 1.4f;            // alignment
                }
                float top = 1.5f;
                if (c.hasPlayer)
                {
                    Vector3 away = p - c.player;
                    float d = away.magnitude;
                    if (d < PlayerRadius) { force += away / Mathf.Max(d, 0.1f) * (PlayerRadius - d) * 9f; top = 3.2f; }
                }
                if (p.y < floor + 1.1f) force.y += (floor + 1.1f - p.y) * 4f;
                force.y -= velocity[i].y * 0.8f;                               // fish prefer to swim level

                velocity[i] += force * dt;
                float speed = velocity[i].magnitude;
                velocity[i] *= Mathf.Clamp(speed, 0.6f, top) / Mathf.Max(speed, 0.001f);
                position[i] = p + velocity[i] * dt;
                matrices[i] = Matrix4x4.TRS(position[i], Quaternion.LookRotation(velocity[i]), Vector3.one * size[i]);
                sum += position[i];
            }
            Centre = sum / position.Length;
        }

        /// <summary>Level of detail used for the whole school, so that it stays one draw call.</summary>
        public int Level { get; private set; }

        public void Draw(float distance, float half, float billboard)
        {
            Level = FishLook.Level(Level, distance, half, billboard);
            var parameters = new RenderParams(look.MaterialFor(Level))
            {
                worldBounds = new Bounds(Centre, Vector3.one * 16f),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMeshInstanced(parameters, look.meshes[Level], 0, matrices);
        }
    }
}
