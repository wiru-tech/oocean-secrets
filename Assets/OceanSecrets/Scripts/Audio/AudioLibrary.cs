using System;
using System.Collections.Generic;
using UnityEngine;

namespace OceanSecrets.Audio
{
    /// <summary>All game sounds by name. Built by the editor step (OceanSecrets/Art/Step 19 - Audio). Replace a clip here to swap a sound.</summary>
    [CreateAssetMenu(menuName = "OceanSecrets/Audio Library")]
    public class AudioLibrary : ScriptableObject
    {
        public const string ResourceName = "OceanSecretsAudioLibrary";

        [Serializable]
        public class Entry
        {
            public string id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        public List<Entry> entries = new List<Entry>();
        Dictionary<string, Entry> lookup;

        public Entry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null)
            {
                lookup = new Dictionary<string, Entry>();
                foreach (var e in entries) if (e != null && !string.IsNullOrEmpty(e.id)) lookup[e.id] = e;
            }
            return lookup.TryGetValue(id, out var entry) ? entry : null;
        }

        void OnValidate() { lookup = null; }
    }
}
