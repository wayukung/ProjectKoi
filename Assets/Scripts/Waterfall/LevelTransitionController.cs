using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using KoiGame.Camera;
using KoiGame.Player;
using KoiGame.UI;
using KoiGame.Subrooms;
using KoiGame.Cards;

namespace KoiGame.Waterfall
{
    public sealed class LevelTransitionController : MonoBehaviour
    {
        [Header("Run")]
        [SerializeField] private RunConfigSO runConfig;
        [SerializeField] private WaterfallGenerator generator;
        [SerializeField] private KoiMovement player;
        [SerializeField] private KoiHealth health;
        [SerializeField] private KoiStamina stamina;
        [SerializeField] private KoiCameraController cameraController;
        [SerializeField] private KoiCameraShake cameraShake;
        [SerializeField] private StageTransitionView transitionView;
        [SerializeField] private SubroomController subroomController;
        [SerializeField] private CardUpgradeManager cardUpgradeManager;
        [Header("Transition Motion")]
        [SerializeField] private float ascentDuration = 0.4f;
        [SerializeField] private float ascentDistance = 1.25f;
        [Header("Death")]
        [SerializeField] private AudioClip deathSfx;
        [SerializeField, Range(0f, 1f)] private float deathSfxVolume = 1f;
        [SerializeField, Range(0.1f, 3f)] private float deathSfxPitch = 1f;
        [SerializeField, Min(0f)] private float deathScreenDelay = 2f;
        [Header("Level Countdown")]
        [FormerlySerializedAs("stageTimeLimit")]
        [SerializeField, Min(1f)] private float levelTimeLimit = 180f;
        private float remainingLevelTime;

        private StageExitTrigger activeExit;
        private int currentStageIndex;
        private int generationId;
        private bool transitioning;
        private bool completed;
        private bool gameOver;
        private Coroutine deathScreenCoroutine;
        private RunConfigSO runtimeFallbackConfig;

        public int CurrentLevel => currentStageIndex / 3 + 1;
        public int CurrentStage => currentStageIndex % 3 + 1;
        public bool IsTransitioning => transitioning;
        public bool IsCompleted => completed;
        public bool IsGameOver => gameOver;
        public float RemainingLevelTime => remainingLevelTime;
        public event Action<int, int> OnStageStarted;
        public event Action OnRunCompleted;

        private void Awake()
        {
            remainingLevelTime = Mathf.Max(1f, levelTimeLimit);
            if (generator == null) generator = GetComponent<WaterfallGenerator>();
            if (player == null) player = FindAnyObjectByType<KoiMovement>();
            if (health == null && player != null) health = player.GetComponent<KoiHealth>();
            if (stamina == null && player != null) stamina = player.GetComponent<KoiStamina>();
            if (cameraController == null) cameraController = FindAnyObjectByType<KoiCameraController>();
            if (cameraShake == null) cameraShake = FindAnyObjectByType<KoiCameraShake>();
            if (transitionView == null) transitionView = FindAnyObjectByType<StageTransitionView>();
            if (subroomController == null) subroomController = FindAnyObjectByType<SubroomController>();
            if (cardUpgradeManager == null) cardUpgradeManager = GetComponent<CardUpgradeManager>();
            if (cardUpgradeManager == null) cardUpgradeManager = gameObject.AddComponent<CardUpgradeManager>();
            if (generator != null) generator.GenerateOnStart = false;
        }

        private void Start()
        {
            if (runConfig == null && generator != null && generator.StageConfig != null)
                runConfig = BuildFallbackConfig(generator.StageConfig);
            string error = null;
            bool valid = runConfig != null && runConfig.Validate(out error);
            if (!valid)
            {
                Debug.LogError($"[LevelTransitionController] Invalid run configuration: {error}", this);
                return;
            }
            BeginStage(0, true);
        }

        private void OnEnable()
        {
            if (health != null) health.OnDeath += HandlePlayerDeath;
        }

        private void Update()
        {
            if (transitioning || completed || gameOver || activeExit == null || player == null) return;
            if (!player.IsTransitionSuspended && (subroomController == null || !subroomController.IsMainWorldPaused))
            {
                remainingLevelTime = Mathf.Max(0f, remainingLevelTime - Time.deltaTime);
                if (remainingLevelTime <= 0f)
                {
                    gameOver = true;
                    activeExit = null;
                    var combo = player.GetComponent<KoiComboCounter>();
                    if (combo != null) combo.ResetCombo();
                    player.SetTransitionSuspended(true);
                    if (cameraShake != null) cameraShake.ClearShake();
                    cameraController?.LockPosition();
                    if (transitionView != null) transitionView.ShowGameOver(RestartRun);
                    return;
                }
            }
            if (activeExit.ContainsPlayer(player)) RequestStageClear(activeExit, player);
        }

        public bool RequestStageClear(StageExitTrigger source, KoiMovement requestPlayer)
        {
            if (transitioning || completed || gameOver || (player != null && player.IsTransitionSuspended) || (subroomController != null && (subroomController.IsDecisionActive || subroomController.IsTransitionRunning)) || source == null || source != activeExit || requestPlayer != player || health == null || !health.IsAlive)
                return false;
            transitioning = true;
            StartCoroutine(AdvanceStage());
            return true;
        }

        public void RestartRun()
        {
            if ((!completed && !gameOver) || transitioning) return;
            completed = false;
            gameOver = false;
            remainingLevelTime = Mathf.Max(1f, levelTimeLimit);
            if (deathScreenCoroutine != null)
            {
                StopCoroutine(deathScreenCoroutine);
                deathScreenCoroutine = null;
            }
            player?.ResetRunDartUpgrades();
            cardUpgradeManager?.ResetRun();
            if (health != null) health.ResetRunHealth();
            if (transitionView != null) transitionView.ResetView();
            SetTransitionAscentVisual(false);
            cameraController?.UnlockPosition();
            currentStageIndex = 0;
            BeginStage(0, true);
            if (player != null)
                player.SetTransitionSuspended(false);
        }

        private void OnDisable()
        {
            if (health != null) health.OnDeath -= HandlePlayerDeath;
            if (transitioning || deathScreenCoroutine != null)
                StopAllCoroutines();
            deathScreenCoroutine = null;
            if (player != null && player.IsTransitionSuspended)
                player.SetTransitionSuspended(false);
            if (transitionView != null)
                transitionView.ResetView();
            SetTransitionAscentVisual(false);
            cameraController?.UnlockPosition();
            transitioning = false;
            activeExit = null;
        }

        private void HandlePlayerDeath()
        {
            if (gameOver) return;
            gameOver = true;
            activeExit = null;
            if (cameraShake != null) cameraShake.ClearShake();
            cameraController?.LockPosition();
            PlayDeathSfx();
            if (deathScreenCoroutine != null) StopCoroutine(deathScreenCoroutine);
            deathScreenCoroutine = StartCoroutine(ShowDeathScreenAfterDelay());
        }

        private IEnumerator ShowDeathScreenAfterDelay()
        {
            if (deathScreenDelay > 0f)
                yield return new WaitForSecondsRealtime(deathScreenDelay);
            deathScreenCoroutine = null;
            if (gameOver && transitionView != null)
                transitionView.ShowGameOver(RestartRun);
        }

        private void PlayDeathSfx()
        {
            if (deathSfx == null) return;
            var soundObject = new GameObject("PlayerDeathSFX");
            var source = soundObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = deathSfxVolume;
            source.pitch = deathSfxPitch;
            source.PlayOneShot(deathSfx);
            Destroy(soundObject, deathSfx.length / Mathf.Max(0.1f, Mathf.Abs(deathSfxPitch)) + 0.1f);
        }

        private IEnumerator AdvanceStage()
        {
            int nextIndex = currentStageIndex + 1;
            bool finalStage = nextIndex >= runConfig.StageCount;
            player.SetTransitionSuspended(true);
            if (!finalStage && cardUpgradeManager != null)
                yield return StartCoroutine(cardUpgradeManager.SelectAndApply());
            cameraController?.LockPosition();
            SetTransitionAscentVisual(true);
            float ascentTime = transitionView != null ? transitionView.FadeDuration : ascentDuration;
            Coroutine ascent = StartCoroutine(RiseIntoTransition(ascentTime));
            if (transitionView != null)
            {
                yield return transitionView.FadeTo(1f);
                yield return ascent;
                yield return transitionView.HoldBlack();
            }
            else
            {
                yield return ascent;
            }

            if (finalStage)
            {
                completed = true;
                transitioning = false;
                activeExit = null;
                if (transitionView != null) transitionView.ShowCompletion(RestartRun);
                OnRunCompleted?.Invoke();
                yield break;
            }

            if (transitionView != null)
                yield return transitionView.ShowLevelCleared(CurrentLevel, CurrentStage);

            StageConfigSO nextConfig = runConfig.GetStage(nextIndex);
            string error = null;
            bool generated;
            if (generator == null) { error = "Waterfall generator is missing."; generated = false; }
            else generated = generator.TryGenerateStage(nextConfig, out error);
            if (!generated)
            {
                Debug.LogError($"[LevelTransitionController] Stage replacement failed: {error}", this);
                if (transitionView != null) yield return transitionView.FadeTo(0f);
                SetTransitionAscentVisual(false);
                cameraController?.UnlockPosition();
                player.SetTransitionSuspended(false);
                transitioning = false;
                yield break;
            }

            currentStageIndex = nextIndex;
            generationId++;
            BindExitToSummit();
            if (stamina != null) stamina.RefillInstantly();
            player.ResetForStage(generator.PlayerStartPosition);
            SetTransitionAscentVisual(false);
            if (cameraShake != null) cameraShake.ClearShake();
            cameraController?.UnlockPosition();
            cameraController?.SnapToTarget();
            OnStageStarted?.Invoke(CurrentLevel, CurrentStage);

            if (transitionView != null)
            {
                transitionView.HideLevelCleared();
                yield return transitionView.FadeTo(0f);
            }
            player.SetTransitionSuspended(false);
            transitioning = false;
        }

        private IEnumerator RiseIntoTransition(float duration)
        {
            if (player == null) yield break;
            Vector3 start = player.transform.position;
            float elapsed = 0f;
            duration = Mathf.Max(0.01f, duration);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                player.transform.position = start + Vector3.up * (ascentDistance * t);
                yield return null;
            }
        }

        private void SetTransitionAscentVisual(bool active)
        {
            if (player == null) return;
            KoiSpriteAnimator animator = player.GetComponentInChildren<KoiSpriteAnimator>();
            if (animator != null) animator.SetTransitionAscentVisual(active);
        }

        private void BeginStage(int index, bool initial)
        {
            currentStageIndex = index;
            string error = null;
            bool generated;
            if (generator == null) { error = "Waterfall generator is missing."; generated = false; }
            else generated = generator.TryGenerateStage(runConfig.GetStage(index), out error);
            if (!generated)
            {
                Debug.LogError($"[LevelTransitionController] Initial stage generation failed: {error}", this);
                return;
            }
            generationId++;
            BindExitToSummit();
            if (stamina != null) stamina.RefillInstantly();
            if (initial && player != null) player.ResetForStage(generator.PlayerStartPosition);
            if (cameraController != null) cameraController.SnapToTarget();
            OnStageStarted?.Invoke(CurrentLevel, CurrentStage);
        }

        private void BindExitToSummit()
        {
            activeExit = null;
            if (generator == null || generator.ActiveChunks.Count == 0) return;
            LevelChunk summit = generator.ActiveChunks[generator.ActiveChunks.Count - 1];
            Transform landing = summit.transform.Find("GrandSummitLanding");
            if (landing == null) landing = summit.transform;
            Transform exitTransform = landing.Find("StageExit");
            if (exitTransform == null)
            {
                var go = new GameObject("StageExit", typeof(BoxCollider2D), typeof(StageExitTrigger));
                exitTransform = go.transform;
                exitTransform.SetParent(landing, false);
                exitTransform.localPosition = new Vector3(0f, 1.1f, 0f);
                exitTransform.localScale = Vector3.one;
                var collider = go.GetComponent<BoxCollider2D>();
                collider.size = new Vector2(5.8f, 1f);
                collider.isTrigger = true;
            }
            activeExit = exitTransform.GetComponent<StageExitTrigger>();
            activeExit.Bind(this, generationId);
        }

        private RunConfigSO BuildFallbackConfig(StageConfigSO source)
        {
            runtimeFallbackConfig = ScriptableObject.CreateInstance<RunConfigSO>();
            for (int i = 0; i < runtimeFallbackConfig.Levels.Length; i++)
                for (int j = 0; j < runtimeFallbackConfig.Levels[i].stages.Length; j++)
                    runtimeFallbackConfig.Levels[i].stages[j] = source;
            return runtimeFallbackConfig;
        }

        private void OnDestroy()
        {
            if (runtimeFallbackConfig != null) Destroy(runtimeFallbackConfig);
        }
    }
}
