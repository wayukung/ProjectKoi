using UnityEngine;
using UnityEngine.Serialization;
using KoiGame.Player;
using KoiGame.Core;

namespace KoiGame.Camera
{
    /// <summary>
    /// Lightweight camera shake driven by accumulated trauma. Attach to the
    /// camera after KoiCameraController so the offset is applied after tracking.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class KoiCameraShake : MonoBehaviour
    {
        [Header("Shake")]
        [SerializeField, Min(0f)] private float traumaDecay = 2.8f;
        [SerializeField, Min(0f)] private float maxPositionOffset = 0.16f;
        [SerializeField, Min(0.01f)] private float noiseFrequency = 24f;

        [Header("Automatic Player Feedback")]
        [SerializeField] private KoiMovement playerMovement;
        [SerializeField] private KoiHealth playerHealth;
        [FormerlySerializedAs("stompTrauma")]
        [SerializeField, Range(0f, 1f)] private float hitTrauma = 0.12f;
        [SerializeField, Range(0f, 1f)] private float damageTrauma = 0.2f;
        [SerializeField, Range(0f, 1f)] private float dartExplosionTrauma = 0.16f;

        private float trauma;
        private float noiseSeed;
        private Vector3 appliedPositionOffset;

        public float Trauma => trauma;

        private void Awake()
        {
            noiseSeed = Random.Range(0f, 1000f);
            if (playerMovement == null)
                playerMovement = FindAnyObjectByType<KoiMovement>();
            if (playerHealth == null && playerMovement != null)
                playerHealth = playerMovement.GetComponent<KoiHealth>();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            appliedPositionOffset = Vector3.zero;
        }

        private void OnDisable()
        {
            Unsubscribe();
            trauma = 0f;
            RemoveAppliedOffset();
        }

        private void Subscribe()
        {
            if (playerMovement != null)
            {
                playerMovement.OnAttackHit += HandleAttackHit;
                playerMovement.OnDartExplosion += HandleDartExplosion;
            }
            if (playerHealth != null)
                playerHealth.OnDamageTaken += HandleDamageTaken;
        }

        private void Unsubscribe()
        {
            if (playerMovement != null)
            {
                playerMovement.OnAttackHit -= HandleAttackHit;
                playerMovement.OnDartExplosion -= HandleDartExplosion;
            }
            if (playerHealth != null)
                playerHealth.OnDamageTaken -= HandleDamageTaken;
        }

        private void HandleAttackHit() => AddTrauma(hitTrauma);
        private void HandleDartExplosion() => AddTrauma(dartExplosionTrauma);
        private void HandleDamageTaken(DamageInfo _) => AddTrauma(damageTrauma);

        private void Update()
        {
            // KoiCameraController computes its next follow position in LateUpdate.
            // Remove our previous frame's offset first so its smoothing state never
            // treats shake as real camera movement.
            RemoveAppliedOffset();
        }

        /// <summary>Applies a normalized shake impulse. Multiple impulses accumulate.</summary>
        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));
        }

        /// <summary>Applies a shake amount using a 0..1 normalized duration-independent impulse.</summary>
        public void Shake(float amount) => AddTrauma(amount);

        public void ClearShake()
        {
            RemoveAppliedOffset();
            trauma = 0f;
        }

        private void LateUpdate()
        {
            trauma = Mathf.MoveTowards(trauma, 0f, traumaDecay * Time.unscaledDeltaTime);
            float strength = trauma * trauma;
            float t = Time.unscaledTime * noiseFrequency + noiseSeed;
            float x = (Mathf.PerlinNoise(t, 0.13f) * 2f - 1f) * maxPositionOffset * strength;
            float y = (Mathf.PerlinNoise(0.37f, t) * 2f - 1f) * maxPositionOffset * strength;

            appliedPositionOffset = new Vector3(x, y, 0f);
            transform.localPosition += appliedPositionOffset;
        }

        private void RemoveAppliedOffset()
        {
            if (appliedPositionOffset.sqrMagnitude > 0f)
                transform.localPosition -= appliedPositionOffset;
            appliedPositionOffset = Vector3.zero;
        }
    }
}
