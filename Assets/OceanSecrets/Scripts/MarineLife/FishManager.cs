using System.Collections.Generic;
using OceanSecrets.Gameplay;
using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>
    /// Spawns and drives all marine life. Meshes are built in code when the game starts. Animals further than
    /// freezeDistance from the camera stop updating, further than hideDistance they are switched off.
    /// </summary>
    public class FishManager : MonoBehaviour
    {
        [Header("Materials (made by OceanSecrets/Art/Step 5 - Marine life)")]
        public Material sardine;
        public Material clownfish, angelfish, parrotfish, tuna, grouper, shark, turtle, crab, octopus, jellyBell, jellyTentacle;

        [Header("Places")]
        public Vector3[] tropicalSpots = new Vector3[0];
        public Vector3[] jellySpots = new Vector3[0];
        public Vector3[] crabSpots = new Vector3[0];
        public Vector3 sharkCentre = new Vector3(88f, 15f, 0f);
        public float sharkRadius = 8f;
        public Vector3 octopusSearch = new Vector3(86f, -0.6f, -14.5f);
        [Tooltip("Wall spot chosen by the setup step; zero normal = search the colliders when the game starts.")]
        public Vector3 octopusPosition, octopusNormal;

        [Header("Numbers")]
        [Range(0, 8)] public int schools = 7;
        [Range(20, 40)] public int fishPerSchool = 40;
        [Range(0, 16)] public int largeFish = 16;
        [Range(0, 4)] public int sharks = 4;
        [Range(0, 5)] public int turtles = 4;

        [Header("Culling (m from the camera)")]
        public float freezeDistance = 40f;
        public float hideDistance = 60f;

        [Header("Fish detail (m from the camera)")]
        public float halfDetailDistance = 20f;
        public float billboardDistance = 40f;

        public readonly List<FishSchool> Schools = new List<FishSchool>();
        public readonly List<Creature> Creatures = new List<Creature>();
        public Octopus Octopus { get; private set; }
        public SharkWarning Warning { get; private set; }
        public int ActiveCount { get; private set; }
        public int AwakeCount { get; private set; }

        Transform player;
        AudioClip warningClip;
        Material octopusSkin;
        readonly List<Material> flatMaterials = new List<Material>();

        FishLook Look(FishShape shape, string name, Material material)
        {
            var flat = new Material(material) { name = material.name + "_Billboard", enableInstancing = true };
            flat.SetFloat("_Billboard", 1f);
            flatMaterials.Add(flat);
            return new FishLook(CreatureMeshes.FishLods(shape, name), material, flat);
        }

        /// <summary>One fish with its own GameObject and three levels of detail.</summary>
        Transform FishBody(string name, FishLook look, bool shadows)
        {
            return Creature.Part(name, transform, Vector3.zero, look.meshes[CreatureMeshes.Full], look.near, shadows);
        }

        static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        void Start()
        {
            var controller = FindAnyObjectByType<PlayerController>();
            if (controller != null) player = controller.transform;
            Random.State saved = Random.state;
            Random.InitState(2024);                       // the same sea every time
            SpawnSchools();
            SpawnTropical();
            SpawnLarge();
            SpawnSharks();
            SpawnJellyfish();
            SpawnTurtles();
            SpawnCrabs();
            SpawnOctopus();
            Random.state = saved;
        }

        // ------------------------------------------------------------ spawning
        void SpawnSchools()
        {
            var shape = new FishShape
            {
                length = 0.24f, height = 0.24f, width = 0.13f, peak = 0.58f, nose = 0.75f,
                tailHeight = 0.28f, tailFork = 0.07f, dorsalHeight = 0.08f, dorsalFrom = -0.08f, dorsalTo = 0.12f, analHeight = 0.05f, pectoral = 0.13f,
                back = Rgb(0x2A5C9C), belly = Rgb(0xDCEAF2), fin = Rgb(0x9FC4D8), segments = 9, sides = 8
            };
            var look = Look(shape, "Sardine", sardine);
            Vector3[] homes = { new Vector3(-8f, 6.5f, 70f), new Vector3(12f, 8f, 88f), new Vector3(-20f, 5.5f, 24f), new Vector3(24f, 6.5f, -22f), new Vector3(70f, 6f, -4f), new Vector3(-50f, 6f, -40f), new Vector3(34f, 7f, 40f) };
            for (int i = 0; i < Mathf.Min(schools, homes.Length); i++)
                Schools.Add(new FishSchool(fishPerSchool, homes[i], new Vector3(14f, 1.2f, 9f), i * 2.7f, look));
        }

        void SpawnTropical()
        {
            var clown = new FishShape
            {
                length = 0.28f, height = 0.45f, width = 0.2f, peak = 0.62f, nose = 0.55f,
                tailHeight = 0.34f, tailFork = 0.015f, dorsalHeight = 0.12f, dorsalFrom = -0.2f, dorsalTo = 0.22f, analHeight = 0.11f, pectoral = 0.2f,
                back = Rgb(0xE8610C), belly = Rgb(0xFF8A1F), fin = Rgb(0xE86A10), segments = 14, sides = 12
            };
            var angel = new FishShape
            {
                length = 0.36f, height = 0.72f, width = 0.13f, peak = 0.55f, nose = 0.65f,
                tailHeight = 0.38f, tailFork = 0.02f, dorsalHeight = 0.24f, dorsalFrom = -0.27f, dorsalTo = 0.15f, analHeight = 0.24f, pectoral = 0.15f,
                back = Rgb(0xF2C318), belly = Rgb(0xFFE14A), fin = Rgb(0x2D62C8), segments = 14, sides = 12
            };
            var parrot = new FishShape
            {
                length = 0.46f, height = 0.38f, width = 0.19f, peak = 0.66f, nose = 0.4f,
                tailHeight = 0.34f, tailFork = 0.04f, dorsalHeight = 0.08f, dorsalFrom = -0.24f, dorsalTo = 0.2f, analHeight = 0.07f, pectoral = 0.18f,
                back = Rgb(0x1B9C8C), belly = Rgb(0x5FD0B0), fin = Rgb(0xE0699C), segments = 14, sides = 12
            };
            FishLook[] looks = { Look(clown, "Clownfish", clownfish), Look(angel, "Angelfish", angelfish), Look(parrot, "Parrotfish", parrotfish) };
            string[] names = { "Clownfish", "Angelfish", "Parrotfish" };
            for (int i = 0; tropicalSpots.Length > 0 && i < Mathf.Min(30, tropicalSpots.Length * 2); i++)
            {
                int kind = i % 3;
                var body = FishBody(names[kind] + "_" + i, looks[kind], false);
                body.localScale = Vector3.one * Random.Range(0.9f, 1.15f);
                Creatures.Add(new TropicalFish(body, tropicalSpots[i % tropicalSpots.Length] + (i >= tropicalSpots.Length ? new Vector3(Random.Range(-2f, 2f), Random.Range(0.4f, 1.6f), Random.Range(-2f, 2f)) : Vector3.zero)) { lod = new FishLod(body, looks[kind]) });
            }
        }

        // long loops through open water, clear of the station and the cave
        static readonly Vector3[][] OceanLoops =
        {
            new[] { new Vector3(38, 9, 36), new Vector3(56, 11, 12), new Vector3(52, 8, -30), new Vector3(20, 10, -48), new Vector3(46, 12, -12) },
            new[] { new Vector3(-40, 9, -22), new Vector3(-22, 7, -48), new Vector3(24, 10, -54), new Vector3(-8, 13, -66), new Vector3(-52, 11, -46) },
            new[] { new Vector3(-30, 10, 38), new Vector3(8, 12, 40), new Vector3(42, 11, 58), new Vector3(46, 13, 34), new Vector3(-6, 9, 34) },
            // close to the station, so the first dive is not an empty sea
            new[] { new Vector3(-12, 6, 30), new Vector3(10, 8, 32), new Vector3(26, 7, 20), new Vector3(8, 9, 8), new Vector3(-16, 7, 14) },
            new[] { new Vector3(26, 6, -14), new Vector3(36, 8, -30), new Vector3(14, 7, -38), new Vector3(-2, 9, -26), new Vector3(16, 8, -12) },
            new[] { new Vector3(-26, 6, -10), new Vector3(-34, 8, -28), new Vector3(-14, 7, -36), new Vector3(-8, 9, -16), new Vector3(-22, 8, 2) },
            new[] { new Vector3(66, 10, 6), new Vector3(78, 12, -14), new Vector3(60, 9, -26), new Vector3(52, 11, -6) },
        };

        void SpawnLarge()
        {
            var tunaShape = new FishShape
            {
                length = 0.85f, height = 0.28f, width = 0.18f, peak = 0.62f, nose = 0.8f,
                tailHeight = 0.34f, tailFork = 0.12f, dorsalHeight = 0.13f, dorsalFrom = -0.02f, dorsalTo = 0.16f, analHeight = 0.09f, pectoral = 0.2f,
                back = Rgb(0x27394F), belly = Rgb(0xC8D2D8), fin = Rgb(0x8F8A52), segments = 16, sides = 14
            };
            var grouperShape = new FishShape
            {
                length = 0.95f, height = 0.38f, width = 0.25f, peak = 0.64f, nose = 0.45f,
                tailHeight = 0.3f, tailFork = -0.01f, dorsalHeight = 0.09f, dorsalFrom = -0.25f, dorsalTo = 0.18f, analHeight = 0.08f, pectoral = 0.2f,
                back = Rgb(0x5C5F58), belly = Rgb(0xA6A79B), fin = Rgb(0x55584F), segments = 16, sides = 14
            };
            FishLook tunaLook = Look(tunaShape, "Tuna", tuna), grouperLook = Look(grouperShape, "Grouper", grouper);
            for (int i = 0; i < largeFish; i++)
            {
                bool isTuna = i % 2 == 0;
                var look = isTuna ? tunaLook : grouperLook;
                var body = FishBody((isTuna ? "Tuna_" : "Grouper_") + i, look, true);
                body.localScale = Vector3.one * Random.Range(0.85f, 1.1f);
                Creatures.Add(new Cruiser(body, OceanLoops[i % OceanLoops.Length], i * 1.7f, isTuna ? 1.35f : 0.8f, isTuna ? 0.9f : 0.7f) { lod = new FishLod(body, look) });
            }
        }

        void SpawnSharks()
        {
            var shape = new FishShape
            {
                length = 1.5f, height = 0.2f, width = 0.17f, peak = 0.64f, nose = 0.85f,
                tailHeight = 0.34f, tailFork = 0.09f, dorsalHeight = 0.15f, dorsalFrom = -0.04f, dorsalTo = 0.16f, analHeight = 0.05f, pectoral = 0.28f,
                back = Rgb(0x5E6C76), belly = Rgb(0xD5DADC), fin = Rgb(0x4C5963), segments = 16, sides = 14, eye = 0.55f, darkEye = true
            };
            var look = Look(shape, "ReefShark", shark);
            warningClip = SharkWarning.Sound();
            Warning = new SharkWarning(transform);
            Vector3[] centres = { sharkCentre, new Vector3(-6f, 12f, -44f), new Vector3(40f, 13f, 44f), new Vector3(-48f, 12f, 44f) };
            for (int i = 0; i < sharks; i++)
            {
                var body = FishBody("ReefShark_" + i, look, true);
                var voice = body.gameObject.AddComponent<AudioSource>();
                voice.clip = warningClip; voice.playOnAwake = false; voice.spatialBlend = 0.5f; voice.minDistance = 4f; voice.maxDistance = 30f;
                Creatures.Add(new Shark(body, centres[i % centres.Length] + Vector3.down * (i < 2 ? i * 3f : 0f), sharkRadius + (i < 2 ? i * 1.5f : 3f), i * Mathf.PI, voice) { lod = new FishLod(body, look) });
            }
        }

        void SpawnJellyfish()
        {
            Mesh bellMesh = CreatureMeshes.JellyBell(), tentacleMesh = CreatureMeshes.JellyTentacles();
            for (int i = 0; i < Mathf.Min(10, jellySpots.Length); i++)
            {
                var body = Creature.Node("Jellyfish_" + i, transform, Vector3.zero);
                Creature.Part("Tentacles", body, Vector3.zero, tentacleMesh, jellyTentacle);
                var bell = Creature.Part("Bell", body, Vector3.zero, bellMesh, jellyBell);
                Creatures.Add(new Jellyfish(body, bell, jellySpots[i], Random.Range(0.75f, 1.3f)));
            }
        }

        static readonly Vector3[][] TurtleLoops =
        {
            new[] { new Vector3(-26, 5, 50), new Vector3(4, 6, 62), new Vector3(30, 5, 48), new Vector3(10, 7, 36), new Vector3(-18, 6, 38) },
            new[] { new Vector3(34, 4, -26), new Vector3(54, 5, -46), new Vector3(28, 6, -62), new Vector3(2, 4, -42) },
            new[] { new Vector3(-36, 4, -8), new Vector3(-50, 6, -38), new Vector3(-28, 5, -52), new Vector3(-34, 4, -30) },
        };

        void SpawnTurtles()
        {
            var bodyMesh = CreatureMeshes.TurtleBody();
            Mesh left = CreatureMeshes.Flipper(-1), right = CreatureMeshes.Flipper(1);
            for (int i = 0; i < turtles; i++)
            {
                var body = Creature.Node("SeaTurtle_" + i, transform, Vector3.zero);
                Creature.Part("Shell", body, Vector3.zero, bodyMesh, turtle, true);
                var flippers = new Transform[4];
                for (int f = 0; f < 4; f++)
                {
                    int side = f % 2 == 0 ? -1 : 1;
                    bool front = f < 2;
                    flippers[f] = Creature.Part("Flipper" + f, body, new Vector3(side * (front ? 0.26f : 0.2f), 0.04f, front ? 0.24f : -0.3f), side < 0 ? left : right, turtle);
                    flippers[f].localScale = Vector3.one * (front ? 0.52f : 0.28f);
                }
                body.localScale = Vector3.one * Random.Range(0.85f, 1.1f);
                Creatures.Add(new SeaTurtle(body, flippers, TurtleLoops[i % TurtleLoops.Length], i * 1.3f));
            }
        }

        void SpawnCrabs()
        {
            Mesh bodyMesh = CreatureMeshes.CrabBody(), legsL = CreatureMeshes.CrabLegs(-1), legsR = CreatureMeshes.CrabLegs(1);
            Mesh clawL = CreatureMeshes.CrabClaw(-1), clawR = CreatureMeshes.CrabClaw(1);
            for (int i = 0; i < Mathf.Min(15, crabSpots.Length); i++)
            {
                var body = Creature.Node("Crab_" + i, transform, Vector3.zero);
                Creature.Part("Shell", body, Vector3.zero, bodyMesh, crab, true);
                var ll = Creature.Part("LegsL", body, new Vector3(0f, 0f, 0f), legsL, crab);
                var lr = Creature.Part("LegsR", body, new Vector3(0f, 0f, 0f), legsR, crab);
                var cl = Creature.Part("ClawL", body, new Vector3(-0.06f, 0.065f, 0.045f), clawL, crab);
                var cr = Creature.Part("ClawR", body, new Vector3(0.06f, 0.065f, 0.045f), clawR, crab);
                body.localScale = Vector3.one * Random.Range(0.95f, 1.25f);
                var creature = new Crab(body, ll, lr, cl, cr, crabSpots[i]);
                creature.Settle(player);
                Creatures.Add(creature);
            }
        }

        void SpawnOctopus()
        {
            if (octopus == null) return;
            // cling to the closest wall around the search point, otherwise sit on the floor there
            Vector3 position = octopusSearch, up = Vector3.up;
            float nearest = float.MaxValue;
            if (octopusNormal.sqrMagnitude > 0.5f) { position = octopusPosition; up = octopusNormal.normalized; nearest = 0f; }
            else
            for (int i = 0; i < 16; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                if (!Sea.Cast(octopusSearch, direction, 6f, player, out var hit) || Mathf.Abs(hit.normal.y) > 0.5f || hit.distance >= nearest) continue;
                nearest = hit.distance; position = hit.point + hit.normal * 0.03f; up = hit.normal;
            }
            if (nearest == float.MaxValue && Sea.Cast(octopusSearch + Vector3.up, Vector3.down, 12f, player, out var floor))
            {
                position = floor.point; up = floor.normal;
            }

            octopusSkin = new Material(octopus);
            var body = Creature.Node("Octopus", transform, Vector3.zero);
            // eyes face along the wall, slightly towards the room
            Vector3 forward = Vector3.ProjectOnPlane(Mathf.Abs(up.y) > 0.7f ? Vector3.forward : Vector3.down, up).normalized;
            body.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
            var head = Creature.Part("Head", body, Vector3.zero, CreatureMeshes.OctopusHead(), octopusSkin);
            Mesh upper = CreatureMeshes.OctopusArm(0.28f, 0.045f, 0.028f), lower = CreatureMeshes.OctopusArm(0.26f, 0.028f, 0.005f);
            var arms = new Transform[8]; var tips = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                arms[i] = Creature.Part("Arm" + i, body, new Vector3(0f, 0.045f, 0f), upper, octopusSkin);
                tips[i] = Creature.Part("Tip" + i, arms[i], new Vector3(0f, 0f, 0.275f), lower, octopusSkin);
            }
            Octopus = new Octopus(body, head, arms, tips, octopusSkin);
            Creatures.Add(Octopus);
        }

        // ------------------------------------------------------------ one update for everything
        void Update()
        {
            var camera = Camera.main;
            var gm = GameManager.Instance;
            var context = new SeaContext
            {
                dt = Mathf.Min(Time.deltaTime, 0.1f), time = Time.time, camera = camera,
                hasPlayer = player != null, playerRoot = player, player = player != null ? player.position + Vector3.up : Vector3.zero,
                playing = gm == null || (gm.State == GameState.Playing && !gm.IsModalOpen)
            };
            Vector3 eye = camera != null ? camera.transform.position : context.player;
            float freeze = freezeDistance * freezeDistance, hide = hideDistance * hideDistance;

            int active = 0, awake = 0;
            bool danger = false;
            foreach (var creature in Creatures)
            {
                float d = (creature.Position - eye).sqrMagnitude;
                bool show = d <= hide;
                if (creature.root.gameObject.activeSelf != show) creature.root.gameObject.SetActive(show);
                if (!show) continue;
                active++;
                creature.lod?.Set(Mathf.Sqrt(d), halfDetailDistance, billboardDistance);
                if (d > freeze || context.dt <= 0f) continue;
                awake++;
                creature.Tick(context);
                if (creature is Shark s && s.PlayerDistance < Shark.WarnRange) danger = true;
            }
            foreach (var school in Schools)
            {
                float d = (school.Centre - eye).sqrMagnitude;
                if (d > hide) continue;
                active += school.Count;
                if (d <= freeze) { school.Tick(context); awake += school.Count; }
                school.Draw(Mathf.Sqrt(d), halfDetailDistance, billboardDistance);
            }
            ActiveCount = active; AwakeCount = awake;
            Warning?.Tick(danger, context.playing, Time.deltaTime);
        }

        void OnDestroy()
        {
            if (octopusSkin != null) Destroy(octopusSkin);
            if (warningClip != null) Destroy(warningClip);
            foreach (var m in flatMaterials) Destroy(m);
        }
    }
}
