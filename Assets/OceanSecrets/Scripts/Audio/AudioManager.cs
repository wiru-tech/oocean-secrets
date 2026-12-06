using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace OceanSecrets.Audio
{
    /// <summary>
    /// The one place that plays sound. Survives scene loads.
    ///  - 8 pooled AudioSources for one-shot effects and loops (PlaySFX / PlayLoop / StopLoop)
    ///  - 2 sources for music (2 s crossfade), 2 for ambience (2 s crossfade)
    ///  - Master / Music / SFX volumes saved in PlayerPrefs; Master drives AudioListener.volume
    /// Everything works on unscaled time, so fades and sounds continue while the game is paused.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public const string MasterKey = "audio.master", MusicKey = "audio.music", SfxKey = "audio.sfx";
        public const string GameplayScene = "OceanSecrets_Gameplay";
        public const float FadeSeconds = 1f, CrossfadeSeconds = 2f;
        const int PoolSize = 8;

        public static AudioManager Instance { get; private set; }

        public float Master { get; private set; } = 1f;
        public float MusicVolume { get; private set; } = 0.7f;
        public float SfxVolume { get; private set; } = 0.9f;
        public string CurrentMusic { get; private set; }
        public string CurrentAmbient { get; private set; }
        public AudioLibrary Library { get; private set; }

        /// <summary>One looping/fading voice.</summary>
        class Voice
        {
            public AudioSource source;
            public float gain, baseVolume = 1f, extra = 1f;     // gain = fade 0..1, extra = caller's own level (distance etc.)
            public bool isMusic;
            public string id;
            public Coroutine fade;
            public bool loop;
        }

        readonly List<Voice> pool = new List<Voice>();
        readonly Dictionary<string, Voice> loops = new Dictionary<string, Voice>();
        readonly Voice[] music = new Voice[2];
        readonly Voice[] ambient = new Voice[2];
        int musicIndex, ambientIndex;
        AudioDirector director;

        // ------------------------------------------------------------------ boot
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("OceanSecrets_Audio");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Library = Resources.Load<AudioLibrary>(AudioLibrary.ResourceName);
            if (Library == null) Debug.LogWarning("[Audio] AudioLibrary not found in Resources - run OceanSecrets/Art/Step 19 - Audio. The game stays silent.");

            Master = PlayerPrefs.GetFloat(MasterKey, 1f);
            MusicVolume = PlayerPrefs.GetFloat(MusicKey, 0.7f);
            SfxVolume = PlayerPrefs.GetFloat(SfxKey, 0.9f);
            AudioListener.volume = Master;

            for (int i = 0; i < PoolSize; i++) pool.Add(new Voice { source = NewSource("SFX_" + i, false) });
            for (int i = 0; i < 2; i++)
            {
                music[i] = new Voice { source = NewSource("Music_" + i, true), isMusic = true, loop = true };
                ambient[i] = new Voice { source = NewSource("Ambient_" + i, true), loop = true };
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        AudioSource NewSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.volume = 0f;
            return s;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // a new scene: drop every loop, ambience and the old director
            foreach (var v in new List<Voice>(loops.Values)) Release(v);
            loops.Clear();
            if (director != null) { Destroy(director); director = null; }
            SetAmbient(null);
            if (scene.name == GameplayScene) director = gameObject.AddComponent<AudioDirector>();
        }

        // ------------------------------------------------------------------ one-shots and loops
        /// <summary>Plays a sound once. Returns false if there is no such sound.</summary>
        public bool PlaySFX(string id, float volumeScale = 1f)
        {
            var entry = Library != null ? Library.Get(id) : null;
            if (entry == null || entry.clip == null) return false;
            var voice = FreeVoice();
            voice.id = id; voice.loop = false;
            voice.source.loop = false; voice.source.clip = entry.clip;
            voice.baseVolume = entry.volume; voice.extra = volumeScale; voice.gain = 1f;
            Apply(voice);
            voice.source.Play();
            return true;
        }

        /// <summary>Starts a looping sound (fades in over 1 s). Safe to call every frame: a running loop is left alone.</summary>
        public void PlayLoop(string id, float volumeScale = 1f)
        {
            if (loops.TryGetValue(id, out var running))
            {
                running.extra = volumeScale;
                if (running.fade != null && running.gain < 1f) return;     // still fading in
                if (running.fade != null) { StopCoroutine(running.fade); running.fade = null; }   // was fading out: bring it back
                running.fade = StartCoroutine(Fade(running, 1f, FadeSeconds, false));
                return;
            }
            var entry = Library != null ? Library.Get(id) : null;
            if (entry == null || entry.clip == null) return;
            var voice = FreeVoice();
            voice.id = id; voice.loop = true;
            voice.source.loop = true; voice.source.clip = entry.clip;
            voice.baseVolume = entry.volume; voice.extra = volumeScale; voice.gain = 0f;
            loops[id] = voice;
            Apply(voice);
            voice.source.Play();
            voice.fade = StartCoroutine(Fade(voice, 1f, FadeSeconds, false));
        }

        /// <summary>Changes the level of a running loop (distance based sounds).</summary>
        public void SetLoopLevel(string id, float level) { if (loops.TryGetValue(id, out var v)) v.extra = Mathf.Clamp01(level); }

        public bool IsLooping(string id) => loops.ContainsKey(id);

        /// <summary>Fades a loop out over 1 s and frees its source.</summary>
        public void StopLoop(string id)
        {
            if (!loops.TryGetValue(id, out var voice)) return;
            loops.Remove(id);
            if (voice.fade != null) StopCoroutine(voice.fade);
            voice.fade = StartCoroutine(Fade(voice, 0f, FadeSeconds, true));
        }

        Voice FreeVoice()
        {
            Voice best = null; float bestLeft = float.MaxValue;
            foreach (var v in pool)
            {
                if (loops.ContainsValue(v) || v.fade != null) continue;
                if (!v.source.isPlaying) return v;
                float left = v.source.clip != null ? v.source.clip.length - v.source.time : 0f;
                if (left < bestLeft) { bestLeft = left; best = v; }
            }
            if (best == null) best = pool[0];      // all eight are loops: take the first (never happens in normal play)
            best.source.Stop();
            return best;
        }

        void Release(Voice v)
        {
            if (v.fade != null) StopCoroutine(v.fade);
            v.fade = null; v.source.Stop(); v.source.volume = 0f; v.gain = 0f;
        }

        // ------------------------------------------------------------------ music and ambience (crossfaded)
        public void PlayMusic(string id)
        {
            if (id == CurrentMusic) return;
            CrossfadeTo(music, ref musicIndex, id);
            CurrentMusic = id;
        }

        /// <summary>Background bed for a place. Pass null for silence.</summary>
        public void SetAmbient(string id)
        {
            if (id == CurrentAmbient) return;
            CrossfadeTo(ambient, ref ambientIndex, id);
            CurrentAmbient = id;
        }

        void CrossfadeTo(Voice[] pair, ref int index, string id)
        {
            var old = pair[index];
            if (old.source.isPlaying) FadeAndStop(old);
            index = 1 - index;
            if (string.IsNullOrEmpty(id)) return;
            var entry = Library != null ? Library.Get(id) : null;
            if (entry == null || entry.clip == null) return;
            var next = pair[index];
            if (next.fade != null) StopCoroutine(next.fade);
            next.id = id; next.source.clip = entry.clip; next.source.loop = true;
            next.baseVolume = entry.volume; next.extra = 1f; next.gain = 0f;
            Apply(next);
            next.source.Play();
            next.fade = StartCoroutine(Fade(next, 1f, CrossfadeSeconds, false));
        }

        void FadeAndStop(Voice v)
        {
            if (v.fade != null) StopCoroutine(v.fade);
            v.fade = StartCoroutine(Fade(v, 0f, CrossfadeSeconds, true));
        }

        IEnumerator Fade(Voice v, float target, float seconds, bool stopAtEnd)
        {
            float start = v.gain, t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                v.gain = Mathf.Lerp(start, target, Mathf.Clamp01(t / seconds));
                yield return null;
            }
            v.gain = target;
            v.fade = null;
            if (stopAtEnd) { v.source.Stop(); v.source.volume = 0f; }
        }

        // ------------------------------------------------------------------ volumes
        void Apply(Voice v)
        {
            float bus = v.isMusic ? MusicVolume : SfxVolume;
            v.source.volume = v.gain * v.baseVolume * v.extra * bus;
        }

        void Update()
        {
            foreach (var v in pool) if (v.source.isPlaying) Apply(v);
            for (int i = 0; i < 2; i++) { if (music[i].source.isPlaying) Apply(music[i]); if (ambient[i].source.isPlaying) Apply(ambient[i]); }

            // every button click in the game gets a click sound
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                PlaySFX("ui_click");
            }
        }

        /// <summary>Sets the three volumes (0..1). Master is applied to AudioListener.volume. Save = write to PlayerPrefs (Apply button).</summary>
        public void SetVolumes(float master, float musicVolume, float sfxVolume, bool save)
        {
            Master = Mathf.Clamp01(master); MusicVolume = Mathf.Clamp01(musicVolume); SfxVolume = Mathf.Clamp01(sfxVolume);
            AudioListener.volume = Master;
            if (!save) return;
            PlayerPrefs.SetFloat(MasterKey, Master); PlayerPrefs.SetFloat(MusicKey, MusicVolume); PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ static helpers (safe to call when audio is missing)
        public static void Sfx(string id) { if (Instance != null) Instance.PlaySFX(id); }
    }
}
