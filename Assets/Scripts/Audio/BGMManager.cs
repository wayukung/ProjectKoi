using UnityEngine;

namespace KoiGame.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class BGMManager : MonoBehaviour
    {
        public static BGMManager Instance { get; private set; }

        [Header("BGM Settings")]
        [Tooltip("Background music audio clip to play")]
        [SerializeField] private AudioClip bgmClip;
        [Tooltip("Master BGM volume (0.0 to 1.0)")]
        [Range(0f, 1f)]
        [SerializeField] private float bgmVolume = 0.5f;
        [Tooltip("Master BGM pitch and playback speed (1.0 = normal, 1.2 = faster/higher, 0.8 = slower/lower)")]
        [Range(0.1f, 3f)]
        [SerializeField] private float bgmPitch = 1.0f;
        [Tooltip("Loop background music")]
        [SerializeField] private bool loop = true;
        [Tooltip("Persist music manager across scene reloads")]
        [SerializeField] private bool dontDestroyOnLoad = true;

        private AudioSource audioSource;

        public float Volume
        {
            get => bgmVolume;
            set
            {
                bgmVolume = Mathf.Clamp01(value);
                if (audioSource != null)
                {
                    audioSource.volume = bgmVolume;
                }
            }
        }

        public float Pitch
        {
            get => bgmPitch;
            set
            {
                bgmPitch = Mathf.Clamp(value, 0.1f, 3.0f);
                if (audioSource != null)
                {
                    audioSource.pitch = bgmPitch;
                }
            }
        }

        public bool IsPlaying => audioSource != null && audioSource.isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                var bgmObj = new GameObject("[BGMManager]");
                bgmObj.AddComponent<BGMManager>();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (dontDestroyOnLoad && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.loop = loop;
            audioSource.volume = bgmVolume;
            audioSource.pitch = bgmPitch;

            // Auto-load pixel song from Audio folder if unassigned
            if (bgmClip == null)
            {
#if UNITY_EDITOR
                bgmClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Scripts/Audio/pixel-song-16-31697.mp3");
#endif
            }

            if (bgmClip != null)
            {
                PlayBGM(bgmClip);
            }
        }

        public void PlayBGM(AudioClip clip)
        {
            if (clip == null || audioSource == null) return;

            if (audioSource.clip == clip && audioSource.isPlaying) return;

            bgmClip = clip;
            audioSource.clip = clip;
            audioSource.volume = bgmVolume;
            audioSource.pitch = bgmPitch;
            audioSource.loop = loop;
            audioSource.Play();
        }

        public void StopBGM()
        {
            if (audioSource != null)
            {
                audioSource.Stop();
            }
        }

        public void PauseBGM()
        {
            if (audioSource != null)
            {
                audioSource.Pause();
            }
        }

        public void ResumeBGM()
        {
            if (audioSource != null && !audioSource.isPlaying)
            {
                audioSource.UnPause();
            }
        }
    }
}
