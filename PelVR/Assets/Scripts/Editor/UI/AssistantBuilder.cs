using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI.Editor
{
    public static class AssistantBuilder
    {
        public const string ButtonPrefabPath = "Assets/Prefabs/UI/PelVR_AssistantButton.prefab";
        public const string PanelPrefabPath = "Assets/Prefabs/UI/PelVR_AssistantPanel.prefab";

        [MenuItem("PelVR/Lobby/Build AI Assistant Prefabs", priority = 42)]
        public static void BuildPrefabs()
        {
            Save(BuildButton(), ButtonPrefabPath);
            Save(BuildPanel(), PanelPrefabPath);
            AssetDatabase.SaveAssets();
        }

        public static void EnsurePrefabs()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ButtonPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefabPath) == null)
                BuildPrefabs();
        }

        static GameObject BuildButton()
        {
            var theme = UITheme.Current;
            var root = UIKitBuilder.NewUI("PelVR_AssistantButton", null);
            ((RectTransform)root.transform).sizeDelta = new Vector2(240f, 300f);
            root.transform.localScale = Vector3.one * theme.worldCanvasScale;
            root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            root.AddComponent<CanvasGroup>();
            root.AddComponent<UIPanel>();
            LobbyBuilder.ConfigurePanel(root, "AssistantButton", startOpen: true, group: null);
            root.AddComponent<PanelPlacement>().Configure(0.9f, 38f, -0.32f, true, true, true, 40f);

            var visual = UIKitBuilder.NewUI("Visual", root.transform);
            var visualRect = (RectTransform)visual.transform;
            visualRect.anchorMin = visualRect.anchorMax = new Vector2(0.5f, 1f);
            visualRect.pivot = new Vector2(0.5f, 1f);
            visualRect.sizeDelta = new Vector2(180f, 180f);
            visualRect.anchoredPosition = new Vector2(0f, -20f);

            var ring = UIKitBuilder.NewUI("Ring", visual.transform);
            UIKitBuilder.Stretch(ring);
            var ringImage = UIKitBuilder.AddImage(ring, theme.circleSprite, ThemeColor.Accent, 0.55f);
            ringImage.raycastTarget = false;

            var glow = UIKitBuilder.NewUI("Glow", visual.transform);
            UIKitBuilder.Stretch(glow, 8f, 8f, 8f, 8f);
            UIKitBuilder.AddImage(glow, theme.circleSprite, ThemeColor.PanelBackgroundStrong).raycastTarget = false;

            var orb = UIKitBuilder.BuildButton(theme, "Orb", SelectableVariant.Primary, "AI", 148f, 148f);
            orb.transform.SetParent(visual.transform, false);
            Object.DestroyImmediate(orb.GetComponent<LayoutElement>());
            var orbRect = (RectTransform)orb.transform;
            orbRect.anchorMin = orbRect.anchorMax = new Vector2(0.5f, 0.5f);
            orbRect.anchoredPosition = Vector2.zero;
            orb.GetComponent<Image>().sprite = theme.circleSprite;
            orb.GetComponent<Image>().type = Image.Type.Simple;
            var orbLabel = orb.transform.Find("Label").GetComponent<TMP_Text>();
            orbLabel.GetComponent<ThemedGraphic>().Style = TextStyle.Title;
            orbLabel.fontStyle = FontStyles.Bold;
            UIKitBuilder.Stretch(orbLabel.gameObject);
            orb.AddComponent<PanelButton>().Configure(PanelButton.PanelAction.Toggle, null, AssistantPanelController.PanelId);

            var caption = UIKitBuilder.NewUI("Caption", root.transform);
            var captionRect = (RectTransform)caption.transform;
            captionRect.anchorMin = captionRect.anchorMax = new Vector2(0.5f, 0f);
            captionRect.pivot = new Vector2(0.5f, 0f);
            captionRect.sizeDelta = new Vector2(200f, 52f);
            captionRect.anchoredPosition = new Vector2(0f, 20f);
            UIKitBuilder.AddImage(caption, theme.pillSprite, ThemeColor.PanelBackground).raycastTarget = false;
            var captionLabel = UIKitBuilder.Label(caption.transform, "Label", "Ask AI", TextStyle.Caption,
                ThemeColor.TextPrimary, TextAlignmentOptions.Center);
            captionLabel.fontStyle = FontStyles.Bold;
            UIKitBuilder.Stretch(captionLabel.gameObject);

            root.AddComponent<AssistantOrb>().Configure(visualRect, ringImage, caption);
            return root;
        }

        static GameObject BuildPanel()
        {
            var theme = UITheme.Current;
            var root = UIKitBuilder.BuildPanel(theme, "PelVR_AssistantPanel", "AI Assistant", new Vector2(900f, 780f));
            LobbyBuilder.ConfigurePanel(root, AssistantPanelController.PanelId, startOpen: false, group: "overlay");
            root.GetComponent<PanelPlacement>().Configure(1.1f, 0f, -0.02f, false);
            root.transform.Find("Background").GetComponent<ThemedGraphic>().Configure(ThemeColor.Primary);
            var content = root.transform.Find("Content");

            var status = LobbyBuilder.Text(content, "", TextStyle.Caption, ThemeColor.TextMuted);

            var scroll = LobbyBuilder.Prefab(UIKitBuilder.ScrollViewPath, content, "Conversation");
            var scrollContent = scroll.transform.Find("Viewport/Content");
            var echo = LobbyBuilder.Text(scrollContent, "", TextStyle.Body, ThemeColor.AccentSoft);
            echo.fontStyle = FontStyles.Bold;
            var answer = LobbyBuilder.Text(scrollContent, "", TextStyle.Body, ThemeColor.TextPrimary);

            LobbyBuilder.Text(content, "YOUR QUESTION", TextStyle.Caption, ThemeColor.AccentSoft).fontStyle = FontStyles.Bold;
            var row = LobbyBuilder.Row(content, "AskRow");
            var field = LobbyBuilder.Prefab(UIKitBuilder.InputFieldPath, row, "QuestionField").GetComponent<TMP_InputField>();
            ((TMP_Text)field.placeholder).text = "Type your question";
            field.characterLimit = 300;
            field.GetComponent<LayoutElement>().flexibleWidth = 1f;
            field.gameObject.AddComponent<KeyboardInputBinder>();
            var ask = LobbyBuilder.Prefab(UIKitBuilder.PrimaryButtonPath, row, "AskButton");
            LobbyBuilder.SetLabel(ask, "Ask");
            LobbyBuilder.SetWidth(ask, 170f);

            root.AddComponent<AssistantPanelController>().Configure(field, ask.GetComponent<Button>(), echo, answer, status);
            return root;
        }

        static void Save(GameObject go, string path)
        {
            UIKitBuilder.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
    }
}
