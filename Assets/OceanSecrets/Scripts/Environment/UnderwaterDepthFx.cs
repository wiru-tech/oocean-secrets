using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OceanSecrets.Environment
{
    /// <summary>
    /// Draws the height-coloured depth fog and the god rays over the main camera while it is in open water.
    /// Nothing is drawn in the dry station, the airlock or above the surface. Rays fade out under a roof (cave, wreck).
    /// </summary>
    public class UnderwaterDepthFx : MonoBehaviour
    {
        public Material material;
        public UnderwaterAtmosphereController atmosphere;
        [Tooltip("Roofed places without a ceiling collider (the cave): no god rays inside.")]
        public Bounds[] covered = { new Bounds(new Vector3(-87.5f, 18.5f, 26.5f), new Vector3(56f, 21f, 45f)) };

        static readonly int SunId = Shader.PropertyToID("_OceanSunDirection");
        static readonly int FadeId = Shader.PropertyToID("_OceanRayFade");

        Mesh triangle;
        Camera prepared;
        float openSky = 1f, roofTimer;
        bool underRoof;

        /// <summary>True when the effect was drawn this frame, for checks.</summary>
        public bool Drawing { get; private set; }
        public float RayFade => openSky;

        void Awake()
        {
            triangle = new Mesh { name = "ScreenTriangle" };
            triangle.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) };
            triangle.triangles = new[] { 0, 1, 2 };
            triangle.bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
        }

        void Start()
        {
            if (atmosphere == null) atmosphere = FindFirstObjectByType<UnderwaterAtmosphereController>();
        }

        void LateUpdate()
        {
            Drawing = false;
            var camera = Camera.main;
            if (camera == null || material == null) return;
            if (camera != prepared)
            {
                prepared = camera;
                camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            }
            Vector3 eye = camera.transform.position;
            float waterLevel = atmosphere != null ? atmosphere.waterLevel : 30f;
            if (EnvironmentZone.Evaluate(eye, waterLevel) != EnvironmentState.Underwater) return;

            roofTimer -= Time.unscaledDeltaTime;
            if (roofTimer <= 0f)
            {
                roofTimer = 0.25f;
                underRoof = Physics.Raycast(eye, Vector3.up, 22f, ~0, QueryTriggerInteraction.Ignore);
                foreach (var area in covered) underRoof |= area.Contains(eye);
            }
            openSky = Mathf.MoveTowards(openSky, underRoof ? 0f : 1f, Time.unscaledDeltaTime * 1.5f);

            Vector3 sun = atmosphere != null && atmosphere.sun != null ? -atmosphere.sun.transform.forward : Vector3.up;
            Shader.SetGlobalVector(SunId, sun);
            Shader.SetGlobalFloat(FadeId, openSky);

            var parameters = new RenderParams(material)
            {
                camera = camera,
                worldBounds = new Bounds(eye, Vector3.one * 20f),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false
            };
            Graphics.RenderMesh(parameters, triangle, 0, Matrix4x4.identity);
            Drawing = true;
        }

        void OnDestroy() { if (triangle != null) Destroy(triangle); }
    }
}
