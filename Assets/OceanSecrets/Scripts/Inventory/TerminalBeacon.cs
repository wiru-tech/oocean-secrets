using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// A bright pulsing shaft of light over the research terminal until the player has checked it (the first objective),
    /// plus one hint message when the game hands control over. Without it the player has to guess where "the research terminal" is.
    /// </summary>
    [RequireComponent(typeof(ResearchTerminal))]
    public class TerminalBeacon : MonoBehaviour
    {
        public Material material;
        public float height = 3.4f;
        public float radius = 0.28f;

        ResearchTerminal terminal;
        MissionManager missions;
        GameObject shaft;
        MeshRenderer shaftRenderer;
        MaterialPropertyBlock block;
        bool told, wasPlaying;
        static readonly int StrengthId = Shader.PropertyToID("_Strength");
        public bool Lit => shaft != null && shaft.activeSelf;

        void Awake() { terminal = GetComponent<ResearchTerminal>(); block = new MaterialPropertyBlock(); }

        void Start()
        {
            missions = terminal.missions != null ? terminal.missions : FindFirstObjectByType<MissionManager>();
            shaft = new GameObject("TerminalBeacon");
            shaft.transform.SetParent(transform, false);
            shaft.transform.position = terminal.Point + Vector3.down * 1.1f;
            shaft.AddComponent<MeshFilter>().sharedMesh = ItemBeacon.Tube(radius, radius * 0.5f, height, 14);
            shaftRenderer = shaft.AddComponent<MeshRenderer>();
            shaftRenderer.sharedMaterial = material;
            shaftRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shaftRenderer.receiveShadows = false;
        }

        void Update()
        {
            if (shaft == null) return;
            bool pending = material != null && missions != null && !missions.HasFlag(ResearchTerminal.BriefingFlag);
            if (pending != shaft.activeSelf) shaft.SetActive(pending);
            if (!pending) return;

            var gm = GameManager.Instance;
            bool playing = gm == null || gm.State == GameState.Playing;
            if (playing && !wasPlaying && !told)
            {
                told = true;
                GameplayEvents.Notify("Go to the glowing beam - that is the research terminal. Press E next to it.", 7f);
            }
            wasPlaying = playing;

            shaftRenderer.GetPropertyBlock(block);
            block.SetFloat(StrengthId, 2.4f + 1.6f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)));
            shaftRenderer.SetPropertyBlock(block);
        }
    }
}
