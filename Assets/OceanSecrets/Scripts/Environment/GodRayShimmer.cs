using UnityEngine;

namespace OceanSecrets.Environment
{
    /// <summary>Slow breathing of the light shafts under the surface: each shaft fades in and out on its own rhythm.</summary>
    public class GodRayShimmer : MonoBehaviour
    {
        public Color colour = new Color(0.55f, 0.95f, 1f, 1f);
        public float strength = 0.22f;
        MeshRenderer[] shafts;
        float[] phase, speed;
        MaterialPropertyBlock block;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Start()
        {
            shafts = GetComponentsInChildren<MeshRenderer>();
            phase = new float[shafts.Length]; speed = new float[shafts.Length];
            for (int i = 0; i < shafts.Length; i++) { phase[i] = Random.value * 6.28f; speed[i] = 0.2f + Random.value * 0.35f; }
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (shafts == null) return;
            for (int i = 0; i < shafts.Length; i++)
            {
                float k = 0.55f + 0.45f * Mathf.Sin(Time.time * speed[i] + phase[i]);
                shafts[i].GetPropertyBlock(block);
                block.SetColor(BaseColor, colour * (strength * k));
                shafts[i].SetPropertyBlock(block);
            }
        }
    }
}
