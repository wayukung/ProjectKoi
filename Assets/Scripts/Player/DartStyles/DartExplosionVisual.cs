using UnityEngine;

namespace KoiGame.Player.DartStyles
{
    /// <summary>Small code-generated ring used as a placeholder for an explosive dart blast.</summary>
    public sealed class DartExplosionVisual : MonoBehaviour
    {
        private const int TextureSize = 64;
        private const float Duration = 0.22f;
        private static Sprite sharedSprite;

        private SpriteRenderer spriteRenderer;
        private float elapsed;
        private float targetDiameter;

        public static void Spawn(Vector2 position, float radius)
        {
            var instance = new GameObject("Dart Explosion Placeholder");
            instance.transform.position = position;
            var renderer = instance.AddComponent<SpriteRenderer>();
            renderer.sprite = GetSharedSprite();
            renderer.color = new Color(1f, 0.48f, 0.08f, 1f);
            renderer.sortingOrder = 10;

            var visual = instance.AddComponent<DartExplosionVisual>();
            visual.spriteRenderer = renderer;
            visual.targetDiameter = Mathf.Max(0.01f, radius * 2f);
            instance.transform.localScale = Vector3.one * 0.1f;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.1f, targetDiameter, eased);

            Color color = spriteRenderer.color;
            color.a = 1f - t;
            spriteRenderer.color = color;

            if (elapsed >= Duration)
                Destroy(gameObject);
        }

        private static Sprite GetSharedSprite()
        {
            if (sharedSprite != null) return sharedSprite;

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "Dart Explosion Placeholder Texture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[TextureSize * TextureSize];
            Vector2 center = new Vector2((TextureSize - 1) * 0.5f, (TextureSize - 1) * 0.5f);
            float maxDistance = TextureSize * 0.5f;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center) / maxDistance;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(distance - 0.72f) / 0.2f);
                    float glow = (1f - Mathf.SmoothStep(0f, 0.62f, distance)) * 0.28f;
                    pixels[y * TextureSize + x] = new Color(1f, 1f, 1f, Mathf.Max(ring, glow));
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            sharedSprite = Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
            sharedSprite.name = "Dart Explosion Placeholder Ring";
            return sharedSprite;
        }
    }
}
