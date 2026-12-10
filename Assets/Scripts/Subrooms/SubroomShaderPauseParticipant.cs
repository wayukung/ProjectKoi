using UnityEngine;

namespace KoiGame.Subrooms
{
    [RequireComponent(typeof(Renderer))]
    public sealed class SubroomShaderPauseParticipant : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;
        [SerializeField] private string speedProperty = "_RippleSpeed";
        [SerializeField] private Vector4 pausedValue = Vector4.zero;

        private MaterialPropertyBlock block;
        private Vector4 originalValue;
        private bool captured;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<Renderer>();
            if (block == null) block = new MaterialPropertyBlock();
        }

        public void SetPaused(bool paused)
        {
            EnsureInitialized();
            if (targetRenderer == null || targetRenderer.sharedMaterial == null ||
                string.IsNullOrEmpty(speedProperty) || !targetRenderer.sharedMaterial.HasProperty(speedProperty))
                return;

            if (paused)
            {
                if (captured) return;
                originalValue = targetRenderer.sharedMaterial.GetVector(speedProperty);
                captured = true;
                targetRenderer.GetPropertyBlock(block);
                block.SetVector(speedProperty, pausedValue);
                targetRenderer.SetPropertyBlock(block);
            }
            else if (captured)
            {
                targetRenderer.GetPropertyBlock(block);
                block.SetVector(speedProperty, originalValue);
                targetRenderer.SetPropertyBlock(block);
                captured = false;
            }
        }

        private void OnDisable()
        {
            SetPaused(false);
        }
    }
}
