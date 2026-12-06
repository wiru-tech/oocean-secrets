using UnityEngine;

namespace OceanSecrets.Environment
{
    /// <summary>Blinking red beacon on the station corners.</summary>
    [RequireComponent(typeof(Light))]
    public class StationWarningLight : MonoBehaviour
    {
        public float onIntensity = 1.5f, speed = 2f, phase;
        Light redLight;
        void Awake() { redLight = GetComponent<Light>(); }
        void Update() { redLight.intensity = Mathf.PingPong(Time.time * speed + phase, 1f) > 0.5f ? onIntensity : 0f; }
    }
}
