using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KoiGame.Cards.Editor
{
    public static class CardPrefabBuilder
    {
        private const string Folder = "Assets/Prefabs/Cards";
        private const string CardPath = Folder + "/UpgradeCard.prefab";
        private const string CanvasPath = Folder + "/CardSelectionCanvas.prefab";

        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(Folder);
            var frame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Arts/empty_card_pixel.png");
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Arts/StarPixel.png");
            var cardPrefab = BuildCard(frame, icon);
            var canvasPrefab = BuildCanvas(cardPrefab);
            AssignToActiveScene(canvasPrefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Card prefabs created and assigned to CardUpgradeManager.");
        }

        private static CardView BuildCard(Sprite frame, Sprite iconSprite)
        {
            var root = new GameObject("UpgradeCard", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CardView), typeof(LayoutElement));
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(310f, 430f);
            var image = root.GetComponent<Image>();
            image.sprite = frame;
            image.color = Color.white;
            image.preserveAspect = false;
            image.raycastTarget = true;
            var button = root.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = new ColorBlock { normalColor = Color.white, highlightedColor = new Color(1.15f, 1.15f, 1.15f), pressedColor = new Color(0.85f, 0.85f, 0.85f), selectedColor = Color.white, disabledColor = Color.gray, colorMultiplier = 1f, fadeDuration = 0.1f };
            var layout = root.GetComponent<LayoutElement>();
            layout.preferredWidth = 310f;
            layout.preferredHeight = 430f;
            layout.flexibleWidth = 0f;
            layout.flexibleHeight = 0f;

            Text heading = CreateText(root.transform, "Heading", "CARD NAME", 24, FontStyle.Bold, Color.white,
                new Vector2(0.08f, 0.78f), new Vector2(0.92f, 0.96f));
            var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(root.transform, false);
            var iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.58f);
            iconRect.sizeDelta = new Vector2(116f, 116f);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = iconSprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Text description = CreateText(root.transform, "Description", "Card description goes here.", 19, FontStyle.Normal, Color.black,
                new Vector2(0.11f, 0.08f), new Vector2(0.89f, 0.38f));

            var view = root.GetComponent<CardView>();
            view.Configure(button, icon, heading, description);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, CardPath);
            Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<CardView>(CardPath);
        }

        private static CardCanvasView BuildCanvas(CardView cardPrefab)
        {
            var root = new GameObject("CardSelectionCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CardCanvasView));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(root.transform, false);
            var backRect = backdrop.GetComponent<RectTransform>();
            backRect.anchorMin = Vector2.zero;
            backRect.anchorMax = Vector2.one;
            backRect.offsetMin = backRect.offsetMax = Vector2.zero;
            var backImage = backdrop.GetComponent<Image>();
            backImage.color = new Color(0.015f, 0.025f, 0.06f, 0.5f);
            backImage.raycastTarget = true;

            var containerObject = new GameObject("CardContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            containerObject.transform.SetParent(root.transform, false);
            var container = containerObject.GetComponent<RectTransform>();
            container.anchorMin = container.anchorMax = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(1840f, 900f);
            var layout = containerObject.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 28f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var view = root.GetComponent<CardCanvasView>();
            view.Configure(container, cardPrefab);
            PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
            Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<CardCanvasView>(CanvasPath);
        }

        private static Text CreateText(Transform parent, string objectName, string value, int size, FontStyle style, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void AssignToActiveScene(CardCanvasView canvasPrefab)
        {
            var manager = Object.FindAnyObjectByType<CardUpgradeManager>();
            if (manager == null) return;
            var serialized = new SerializedObject(manager);
            serialized.FindProperty("cardCanvasPrefab").objectReferenceValue = canvasPrefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            EditorSceneManager.SaveScene(manager.gameObject.scene);
        }
    }
}
