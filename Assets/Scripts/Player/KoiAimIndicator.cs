using UnityEngine;

namespace KoiGame.Player
{
    [RequireComponent(typeof(KoiAim2D))]
    public sealed class KoiAimIndicator : MonoBehaviour
    {
        [SerializeField] private Sprite arrowSprite;
        [SerializeField, Min(0f)] private float distance = 0.6f;
        [SerializeField, Min(0.01f)] private float worldWidth = 0.22f;
        [SerializeField] private float spriteAngleOffset = 90f;
        private KoiAim2D aim;
        private SpriteRenderer arrow;

        private void Awake()
        {
            aim = GetComponent<KoiAim2D>();
            var visual = new GameObject("AimArrow");
            visual.transform.SetParent(transform, false);
            arrow = visual.AddComponent<SpriteRenderer>();
            arrow.sprite = arrowSprite;
            arrow.sortingOrder = 10;
        }

        private void LateUpdate()
        {
            if (arrow == null || aim == null) return;
            arrow.enabled = arrowSprite != null;
            if (arrowSprite == null) return;
            arrow.transform.position = transform.position + (Vector3)(aim.AimDirection * distance);
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, aim.AimAngle + spriteAngleOffset);
            float size = worldWidth / Mathf.Max(0.0001f, arrowSprite.bounds.size.x);
            Vector3 parentScale = transform.lossyScale;
            arrow.transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
        }
    }
}
