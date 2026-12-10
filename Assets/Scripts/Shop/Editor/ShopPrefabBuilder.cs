using System.IO;
using KoiGame.Subrooms;
using UnityEditor;
using UnityEngine;

namespace KoiGame.Shop.Editor
{
    /// <summary>Creates the authored shop assets without changing the open scene.</summary>
    public static class ShopPrefabBuilder
    {
        public const string ConfigPath = "Assets/Data/Shop/ShopConfig_Default.asset";
        public const string MenuPath = "Assets/Prefabs/Shop/ShopMenu.prefab";
        public const string ShopPath = "Assets/Prefabs/Shop/Shop.prefab";
        private static Font Font => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private static readonly Color Gold = new Color(1f, 0.80f, 0.38f);
        private static readonly Color Ink = new Color(0.025f, 0.065f, 0.09f, 0.97f);

        [MenuItem("Koi/Shop/Build Shop Prefabs")]
        public static void Build()
        {
            if (Application.isPlaying) { Debug.LogWarning("Build shop prefabs outside Play mode."); return; }
            Directory.CreateDirectory("Assets/Data/Shop");
            Directory.CreateDirectory("Assets/Prefabs/Shop");
            AssetDatabase.Refresh();
            var config = AssetDatabase.LoadAssetAtPath<ShopConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ShopConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            var menu = BuildMenu();
            var shop = BuildShop(config, menu);
            AddToRoom("Assets/Prefabs/Subrooms/Subroom_Shop_Left.prefab", shop);
            AddToRoom("Assets/Prefabs/Subrooms/Subroom_Shop_Right.prefab", shop);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = shop;
            Debug.Log("[Shop] Created/configured ShopConfig_Default, ShopMenu and Shop prefabs; both Shop room variants contain a preloaded coordinator. Open ShopConfig_Default to edit prices and pools.");
        }

        private static GameObject BuildMenu()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPath);
            if (existing != null) return existing;
            var root = new GameObject("ShopMenu", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster), typeof(ShopMenu));
            try
            {
                root.layer = LayerMask.NameToLayer("UI");
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 200;
                var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                var shade = Box("Backdrop", root.transform, Vector2.zero, Vector2.zero, new Color(0f, 0.02f, 0.04f, 0.82f));
                Stretch(shade.rectTransform);
                shade.raycastTarget = true;
                var panel = Box("ShopPanel", root.transform, Vector2.zero, new Vector2(1360f, 670f), Ink);
                Label("Title", panel.transform, new Vector2(-430f, 265f), new Vector2(400f, 60f), "KOI SHOP", 44, Gold);
                Label("Subtitle", panel.transform, new Vector2(-410f, 210f), new Vector2(440f, 42f), "UPGRADES FOR THIS RUN", 20, Color.white);
                var balance = Label("PointBalance", panel.transform, new Vector2(440f, 260f), new Vector2(350f, 55f), "POINTS  0", 30, Gold);
                var views = new ShopMenu.OfferView[3];
                string[] sampleItems = { "+1 Max HP", "+2 Max Charge", "+1 Max HP and +1 Max Charge" };
                int[] samplePrices = { 10, 20, 30 };
                for (int i = 0; i < 3; i++)
                {
                    var card = Box("Tier" + (i + 1), panel.transform, new Vector2((i - 1) * 420f, 10f),
                        new Vector2(390f, 315f), new Color(0.08f, 0.18f, 0.22f));
                    var tier = Label("TierLabel", card.transform, new Vector2(0f, 115f), new Vector2(340f, 42f), samplePrices[i] + " Points", 24, Gold);
                    var item = Label("UpgradeLabel", card.transform, new Vector2(0f, 25f), new Vector2(335f, 115f), sampleItems[i], 31, Color.white);
                    var buy = Button("BuyButton", card.transform, new Vector2(0f, -100f), new Vector2(335f, 70f), "Buy");
                    views[i] = new ShopMenu.OfferView { buyButton = buy, tierText = tier, itemText = item,
                        priceText = buy.GetComponentInChildren<UnityEngine.UI.Text>() };
                }
                var status = Label("Status", panel.transform, new Vector2(0f, -205f), new Vector2(1160f, 48f),
                    "Each offer can be purchased once", 23, Gold);
                var close = Button("CloseButton", panel.transform, new Vector2(0f, -275f), new Vector2(270f, 56f), "Close");
                var serialized = new SerializedObject(root.GetComponent<ShopMenu>());
                serialized.FindProperty("balanceText").objectReferenceValue = balance;
                serialized.FindProperty("messageText").objectReferenceValue = status;
                serialized.FindProperty("closeButton").objectReferenceValue = close;
                var options = serialized.FindProperty("options");
                options.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    var view = options.GetArrayElementAtIndex(i);
                    view.FindPropertyRelative("buyButton").objectReferenceValue = views[i].buyButton;
                    view.FindPropertyRelative("tierText").objectReferenceValue = views[i].tierText;
                    view.FindPropertyRelative("itemText").objectReferenceValue = views[i].itemText;
                    view.FindPropertyRelative("priceText").objectReferenceValue = views[i].priceText;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, MenuPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject BuildShop(ShopConfig config, GameObject menuPrefab)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPath);
            if (existing != null) return existing;
            var root = new GameObject("Shop", typeof(BoxCollider2D), typeof(ShopCoordinator));
            try
            {
                var volume = root.GetComponent<BoxCollider2D>();
                volume.isTrigger = true;
                // The visual stall is about 1.8 units wide; leave a small auto-open margin around it.
                volume.size = new Vector2(2.2f, 2.2f);
                volume.offset = new Vector2(0f, 0.2f);
                var visual = new GameObject("ShopVisual");
                visual.transform.SetParent(root.transform, false);
                var renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = CreateStallSprite();
                renderer.sortingOrder = 2;
                visual.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
                var promptObject = new GameObject("InteractionPrompt", typeof(TextMesh));
                promptObject.transform.SetParent(visual.transform, false);
                promptObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                var prompt = promptObject.GetComponent<TextMesh>();
                prompt.text = "SHOP";
                prompt.font = Font;
                prompt.fontSize = 48;
                prompt.characterSize = 0.07f;
                prompt.anchor = TextAnchor.MiddleCenter;
                prompt.alignment = TextAlignment.Center;
                prompt.color = Gold;
                var promptRenderer = prompt.GetComponent<MeshRenderer>();
                promptRenderer.sharedMaterial = Font.material;
                promptRenderer.sortingOrder = 5;
                promptObject.SetActive(false);
                var menu = (GameObject)PrefabUtility.InstantiatePrefab(menuPrefab, root.transform);
                menu.SetActive(false);
                var serialized = new SerializedObject(root.GetComponent<ShopCoordinator>());
                serialized.FindProperty("config").objectReferenceValue = config;
                serialized.FindProperty("menu").objectReferenceValue = menu.GetComponent<ShopMenu>();
                serialized.FindProperty("visualRoot").objectReferenceValue = visual;
                serialized.FindProperty("interactionPrompt").objectReferenceValue = prompt;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, ShopPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Sprite CreateStallSprite()
        {
            const string path = "Assets/Arts/ShopStall_Placeholder.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory("Assets/Arts");
                var texture = new Texture2D(24, 24, TextureFormat.RGBA32, false);
                var pixels = new Color[24 * 24];
                for (int y = 0; y < 24; y++)
                    for (int x = 0; x < 24; x++)
                    {
                        Color color = Color.clear;
                        if (x >= 2 && x <= 21 && y >= 2 && y <= 10) color = new Color(0.32f, 0.17f, 0.08f);
                        if ((x == 3 || x == 20) && y >= 9 && y <= 18) color = new Color(0.55f, 0.32f, 0.13f);
                        if (x >= 1 && x <= 22 && y >= 18 && y <= 22)
                            color = (x / 4) % 2 == 0 ? Gold : new Color(0.90f, 0.35f, 0.15f);
                        if (x >= 1 && x <= 22 && y == 10) color = Gold;
                        pixels[y * 24 + x] = color;
                    }
                texture.SetPixels(pixels); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void AddToRoom(string path, GameObject shopPrefab)
        {
            var roomRoot = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (roomRoot.GetComponentInChildren<ShopCoordinator>(true) != null) return;
                // Metadata stays active when Content is hidden, so inventory is prepared with the chunk.
                var shop = (GameObject)PrefabUtility.InstantiatePrefab(shopPrefab, roomRoot.transform);
                shop.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                PrefabUtility.SaveAsPrefabAsset(roomRoot, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(roomRoot); }
        }

        private static UnityEngine.UI.Image Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var image = go.GetComponent<UnityEngine.UI.Image>();
            image.color = color; image.raycastTarget = false;
            return image;
        }

        private static UnityEngine.UI.Text Label(string name, Transform parent, Vector2 position, Vector2 size,
            string value, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var text = go.GetComponent<UnityEngine.UI.Text>();
            text.text = value; text.font = Font; text.fontSize = fontSize; text.fontStyle = FontStyle.Bold;
            text.color = color; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            return text;
        }

        private static UnityEngine.UI.Button Button(string name, Transform parent, Vector2 position, Vector2 size, string label)
        {
            var image = Box(name, parent, position, size, new Color(0.11f, 0.38f, 0.39f));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
            colors.selectedColor = new Color(1.35f, 1.3f, 0.95f);
            colors.disabledColor = new Color(0.48f, 0.48f, 0.48f, 0.8f);
            button.colors = colors;
            var text = Label("Label", image.transform, Vector2.zero, size - new Vector2(16f, 8f), label, 22, Color.white);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(8f, 4f);
            text.rectTransform.offsetMax = new Vector2(-8f, -4f);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        }
    }
}
