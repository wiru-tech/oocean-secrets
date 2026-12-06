using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// A glowing shaft of light above a collectable item, so it can be found from far away.
    /// It is only on while the current mission asks for that kind of item and the item is still there.
    /// </summary>
    [RequireComponent(typeof(CollectiblePickup))]
    public class ItemBeacon : MonoBehaviour
    {
        public Material material;
        public float height = 7f;
        public float radius = 0.32f;

        [Tooltip("Inside this distance (m) the shaft flashes and a message appears.")]
        public float flashRange = 9f;
        [Tooltip("E works inside this distance (m).")]
        public float reach = 4.5f;

        CollectiblePickup pickup;
        CollectibleItem item;
        GameObject shaft;
        MeshRenderer shaftRenderer;
        MaterialPropertyBlock block;
        Transform player;
        bool near;
        float timer;
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        public bool Flashing => near;
        public bool Lit => shaft != null && shaft.activeSelf;

        void Awake() { pickup = GetComponent<CollectiblePickup>(); item = pickup.Item; block = new MaterialPropertyBlock(); }

        void Start()
        {
            if (pickup != null) pickup.radius = Mathf.Max(pickup.radius, reach);   // easier to reach: E works from a bit further
            shaft = new GameObject("Beacon");
            shaft.transform.SetParent(transform, false);
            shaft.transform.localPosition = Vector3.zero;
            var filter = shaft.AddComponent<MeshFilter>();
            filter.sharedMesh = Tube(radius, radius * 0.45f, height, 14);
            var r = shaft.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            shaftRenderer = r;
            shaft.SetActive(true);
            timer = Random.value * 0.25f;
        }

        void Update()
        {
            if (shaft == null) return;
            if (player == null) { var pc = FindFirstObjectByType<PlayerController>(); if (pc != null) player = pc.transform; }
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = 0.2f;
                // lit for as long as the item is lying there, whatever the mission asks right now
                bool on = material != null && item != null && !item.IsCollected && (item.category != ItemCategory.RepairPart || pickup.CanInteract(null));
                if (on != shaft.activeSelf) shaft.SetActive(on);
                bool inside = on && player != null && (player.position - transform.position).sqrMagnitude < flashRange * flashRange;
                if (inside && !near)
                {
                    bool ready = pickup.CanInteract(null);
                    if (ready) GameplayEvents.Notify("Sample nearby - swim closer (about 4 m) and press E", 3f);
                    else
                    {
                        // tell the player what the mission wants first, instead of a silent "nothing happens"
                        var missions = pickup.missions != null ? pickup.missions : FindFirstObjectByType<MissionManager>();
                        var objective = missions != null ? missions.CurrentObjective : null;
                        GameplayEvents.Notify(item.displayName + " can not be taken yet. First: " + (objective != null ? objective.description : "follow the mission"), 5f);
                    }
                }
                near = inside;
            }
            if (!shaft.activeSelf) return;
            // far: calm glow; close: quick bright flashes
            bool inReach = player != null && (player.position - transform.position).sqrMagnitude < reach * reach;
            float strength = near ? (inReach ? 3.4f : 2.6f) + 2.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f)) : 1.9f;
            shaftRenderer.GetPropertyBlock(block);
            block.SetFloat(StrengthId, strength);
            shaftRenderer.SetPropertyBlock(block);
        }

        public static Mesh Tube(float bottom, float top, float h, int sides)
        {
            var vertices = new Vector3[(sides + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var tris = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = dir * bottom + Vector3.up * 0.1f;
                vertices[i * 2 + 1] = dir * top + Vector3.up * h;
                normals[i * 2] = normals[i * 2 + 1] = dir;
                uvs[i * 2] = new Vector2(i / (float)sides, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)sides, 1f);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3, t = i * 6;
                tris[t] = a; tris[t + 1] = b; tris[t + 2] = c; tris[t + 3] = c; tris[t + 4] = b; tris[t + 5] = d;
            }
            var mesh = new Mesh { name = "BeaconTube", vertices = vertices, normals = normals, uv = uvs, triangles = tris };
            mesh.bounds = new Bounds(Vector3.up * h * 0.5f, new Vector3(bottom * 2f, h, bottom * 2f));
            return mesh;
        }

        void OnDestroy() { if (shaft != null) { var f = shaft.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh); } }
    }
}
