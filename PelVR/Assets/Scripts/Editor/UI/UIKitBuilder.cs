using System.Linq;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Generates the PelVR base UI kit: theme asset, rounded sprites and base prefabs.
    /// Re-running it regenerates the sprites and prefabs in place (asset GUIDs are kept).
    /// Menu: PelVR > UI > Build Base UI Kit.
    /// </summary>
    public static class UIKitBuilder
    {
        public const string SpriteDir = "Assets/Art/UI/Sprites";
        public const string PrefabDir = "Assets/Prefabs/UI/Base";
        public const string ThemePath = "Assets/Resources/PelVR/UITheme.asset";
        const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        public static string PanelPrefabPath => $"{PrefabDir}/PelVR_Panel.prefab";
        public static string PrimaryButtonPath => $"{PrefabDir}/PelVR_Button_Primary.prefab";
        public static string SecondaryButtonPath => $"{PrefabDir}/PelVR_Button_Secondary.prefab";
        public static string GhostButtonPath => $"{PrefabDir}/PelVR_Button_Ghost.prefab";
        public static string IconButtonPath => $"{PrefabDir}/PelVR_Button_Icon.prefab";
        public static string TogglePath => $"{PrefabDir}/PelVR_Toggle.prefab";
        public static string SliderPath => $"{PrefabDir}/PelVR_Slider.prefab";
        public static string DropdownPath => $"{PrefabDir}/PelVR_Dropdown.prefab";
        public static string InputFieldPath => $"{PrefabDir}/PelVR_InputField.prefab";
        public static string ScrollViewPath => $"{PrefabDir}/PelVR_ScrollView.prefab";
        public static string TextPath => $"{PrefabDir}/PelVR_Text.prefab";
        public static string CardPath => $"{PrefabDir}/PelVR_Card.prefab";

        static Sprite chevronSprite;

        [MenuItem("PelVR/UI/Build Base UI Kit", priority = 1)]
        public static void BuildAll()
        {
            EnsureFolder(SpriteDir);
            EnsureFolder(PrefabDir);
            EnsureFolder(Path.GetDirectoryName(ThemePath).Replace('\\', '/'));

            var theme = EnsureTheme();
            GenerateSprites(theme);
            BuildPrefabs(theme);

            AssetDatabase.SaveAssets();
            Debug.Log("PelVR UI kit built: theme, sprites and base prefabs.");
        }

        // ------------------------------------------------------------------ theme + sprites

        static UITheme EnsureTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            if (theme.font == null) theme.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            EditorUtility.SetDirty(theme);
            return theme;
        }

        static void GenerateSprites(UITheme theme)
        {
            theme.panelSprite = RoundedSprite("UI_Rounded_Panel", 160, 40f, 48);
            theme.controlSprite = RoundedSprite("UI_Rounded_Control", 96, 20f, 28);
            theme.smallSprite = RoundedSprite("UI_Rounded_Small", 48, 10f, 14);
            theme.pillSprite = RoundedSprite("UI_Pill", 128, 63f, 63);
            theme.barSprite = BarSprite();
            theme.circleSprite = RoundedSprite("UI_Circle", 128, 63f, 0);
            theme.outlineSprite = RoundedSprite("UI_Rounded_Outline", 96, 20f, 28, 3f);
            chevronSprite = ChevronSprite("UI_Chevron_Down", 64);
            EditorUtility.SetDirty(theme);
        }

        static Sprite BarSprite() => RoundedSprite("UI_Rounded_Bar", 16, 2.5f, 4);

        /// <summary>
        /// Switches existing slider tracks, scrollbars and panel drag grips from the pill shape to the soft-cornered
        /// bar, in the prefabs themselves, so scenes built from them update without being rebuilt.
        /// </summary>
        [MenuItem("PelVR/UI/Update Bar Shapes", priority = 3)]
        public static void UpdateBarShapes()
        {
            var theme = UITheme.Current;
            var pill = theme.pillSprite;
            theme.barSprite = BarSprite();
            EditorUtility.SetDirty(theme);
            int changed = 0;
            // The settings panel and keyboard were built from unpacked panels, so they carry their own copies.
            var paths = new[]
            {
                PanelPrefabPath, SliderPath, ScrollViewPath, DropdownPath,
                LobbyBuilder.SettingsPrefabPath, LobbyBuilder.KeyboardPrefabPath
            };
            foreach (var path in paths)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                foreach (var image in root.GetComponentsInChildren<Image>(true))
                {
                    // Toggle switches, check marks and the round close button keep their round shape.
                    if (image.sprite != pill || image.name == "Checkmark" || image.name == "Track" ||
                        image.name == "CloseButton") continue;
                    image.sprite = theme.barSprite;
                    image.type = Image.Type.Sliced;
                    changed++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            // Toggle switches: soft-cornered track and knob instead of pill and circle.
            var toggle = PrefabUtility.LoadPrefabContents(TogglePath);
            foreach (var name in new[] { "Track", "Knob" })
            {
                var image = toggle.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == name);
                if (image == null || image.sprite == theme.smallSprite) continue;
                image.sprite = theme.smallSprite;
                image.type = Image.Type.Sliced;
                image.preserveAspect = false;
                changed++;
            }
            PrefabUtility.SaveAsPrefabAsset(toggle, TogglePath);
            PrefabUtility.UnloadPrefabContents(toggle);

            AssetDatabase.SaveAssets();
            Debug.Log($"PelVR UI: {changed} bars and switches changed to soft-cornered shapes.");
        }

        /// <summary>White anti-aliased rounded rectangle (or outline) for 9-slicing.</summary>
        static Sprite RoundedSprite(string name, int size, float radius, int border, float stroke = 0f)
        {
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float inner = half - 1f; // 1px transparent margin keeps edges anti-aliased
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                var q = new Vector2(Mathf.Abs(p.x) - (inner - radius), Mathf.Abs(p.y) - (inner - radius));
                float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
                float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
                float distance = outside + inside - radius;
                float alpha = stroke > 0f
                    ? Mathf.Clamp01(0.5f - (Mathf.Abs(distance + stroke * 0.5f) - stroke * 0.5f))
                    : Mathf.Clamp01(0.5f - distance);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            return SaveSprite(name, size, pixels, border);
        }

        /// <summary>Downward chevron (two thick strokes) used by dropdowns.</summary>
        static Sprite ChevronSprite(string name, int size)
        {
            var pixels = new Color32[size * size];
            var a = new Vector2(size * 0.25f, size * 0.62f);
            var b = new Vector2(size * 0.5f, size * 0.36f);
            var c = new Vector2(size * 0.75f, size * 0.62f);
            float thickness = size * 0.07f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(SegmentDistance(p, a, b), SegmentDistance(p, b, c)) - thickness;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
            }
            return SaveSprite(name, size, pixels, 0);
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static Sprite SaveSprite(string name, int size, Color32[] pixels, int border)
        {
            string path = $"{SpriteDir}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ------------------------------------------------------------------ prefabs

        static void BuildPrefabs(UITheme theme)
        {
            Save(BuildPanel(theme), PanelPrefabPath);
            Save(BuildButton(theme, "PelVR_Button_Primary", SelectableVariant.Primary, "Button", 320f), PrimaryButtonPath);
            Save(BuildButton(theme, "PelVR_Button_Secondary", SelectableVariant.Secondary, "Button", 320f), SecondaryButtonPath);
            Save(BuildButton(theme, "PelVR_Button_Ghost", SelectableVariant.Ghost, "Button", 320f), GhostButtonPath);
            Save(BuildIconButton(theme, "PelVR_Button_Icon", "×"), IconButtonPath);
            Save(BuildToggle(theme), TogglePath);
            Save(BuildSlider(theme), SliderPath);
            Save(BuildDropdown(theme), DropdownPath);
            Save(BuildInputField(theme), InputFieldPath);
            Save(BuildScrollView(theme), ScrollViewPath);
            Save(BuildText(), TextPath);
            Save(BuildCard(theme), CardPath);
        }

        static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        /// <summary>A floating world-space panel: own canvas, XR raycaster, draggable header, close button.</summary>
        public static GameObject BuildPanel(UITheme theme, string name = "PelVR_Panel", string title = "Panel",
            Vector2? size = null)
        {
            var root = NewUI(name, null);
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = size ?? new Vector2(900f, 640f);
            rect.localScale = Vector3.one * theme.worldCanvasScale;

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            scaler.referencePixelsPerUnit = 100f;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            root.AddComponent<CanvasGroup>();
            var panel = root.AddComponent<UIPanel>();
            root.AddComponent<PanelPlacement>();

            var background = NewUI("Background", root.transform);
            Stretch(background);
            AddImage(background, theme.panelSprite, ThemeColor.PanelBackground).raycastTarget = true;

            // Header doubles as the drag handle for repositioning the panel.
            var header = NewUI("Header", root.transform);
            TopBar(header, theme.headerHeight);
            AddImage(header, null, ThemeColor.Transparent).raycastTarget = true;
            header.AddComponent<PanelDragHandle>();

            var grip = NewUI("Grip", header.transform);
            var gripRect = (RectTransform)grip.transform;
            gripRect.anchorMin = gripRect.anchorMax = new Vector2(0.5f, 1f);
            gripRect.sizeDelta = new Vector2(72f, 6f);
            gripRect.anchoredPosition = new Vector2(0f, -12f);
            AddImage(grip, theme.barSprite, ThemeColor.SurfaceAlt, 0.35f).raycastTarget = false;

            var titleLabel = Label(header.transform, "Title", title, TextStyle.Heading, ThemeColor.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            Stretch(titleLabel.gameObject, theme.panelPadding, 112f, 8f, 0f);
            titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            // Not Ellipsis: the static LiberationSans atlas lacks "…" and TMP warns every rebuild.
            titleLabel.overflowMode = TextOverflowModes.Truncate;

            var close = BuildIconButton(theme, "CloseButton", "×");
            close.transform.SetParent(header.transform, false);
            var closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-theme.panelPadding - 32f, 0f);
            close.AddComponent<PanelButton>().Configure(PanelButton.PanelAction.Close, panel);
            Object.DestroyImmediate(close.GetComponent<LayoutElement>());

            var divider = NewUI("Divider", root.transform);
            var dividerRect = TopBar(divider, 2f);
            dividerRect.anchoredPosition = new Vector2(0f, -theme.headerHeight);
            dividerRect.offsetMin = new Vector2(theme.panelPadding, dividerRect.offsetMin.y);
            dividerRect.offsetMax = new Vector2(-theme.panelPadding, dividerRect.offsetMax.y);
            AddImage(divider, null, ThemeColor.Divider).raycastTarget = false;

            var content = NewUI("Content", root.transform);
            Stretch(content, theme.panelPadding, theme.panelPadding, theme.headerHeight + 24f, theme.panelPadding);
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = theme.spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var so = new SerializedObject(panel);
            so.FindProperty("titleLabel").objectReferenceValue = titleLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        public static GameObject BuildButton(UITheme theme, string name, SelectableVariant variant, string text,
            float width, float? height = null)
        {
            float h = height ?? theme.controlHeight;
            var go = NewUI(name, null);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, h);
            var image = AddImage(go, theme.controlSprite, null);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var label = Label(go.transform, "Label", text, TextStyle.Button, ThemeColor.TextPrimary,
                TextAlignmentOptions.Center, ownsColor: false);
            Stretch(label.gameObject, 20f, 20f, 0f, 0f);

            go.AddComponent<ThemedSelectable>().Configure(variant, label);
            go.AddComponent<UISelectableFeedback>();
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = h;
            element.preferredHeight = h;
            element.preferredWidth = width;
            return go;
        }

        public static GameObject BuildIconButton(UITheme theme, string name, string glyph)
        {
            var go = BuildButton(theme, name, SelectableVariant.Ghost, glyph, 64f, 64f);
            go.GetComponent<Image>().sprite = theme.pillSprite;
            var label = go.transform.Find("Label").GetComponent<TMP_Text>();
            label.GetComponent<ThemedGraphic>().Style = TextStyle.Heading;
            Stretch(label.gameObject);
            return go;
        }

        /// <summary>Full-row toggle (the whole row is the hit target) with an animated switch on the right.</summary>
        static GameObject BuildToggle(UITheme theme)
        {
            var go = NewUI("PelVR_Toggle", null);
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, theme.controlHeight);
            AddImage(go, null, ThemeColor.Transparent).raycastTarget = true;
            var toggle = go.AddComponent<Toggle>();
            toggle.navigation = new Navigation { mode = Navigation.Mode.None };

            var label = Label(go.transform, "Label", "Option", TextStyle.Body, ThemeColor.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            Stretch(label.gameObject, 0f, 120f, 0f, 0f);

            var track = NewUI("Track", go.transform);
            var trackRect = (RectTransform)track.transform;
            trackRect.anchorMin = trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.pivot = new Vector2(1f, 0.5f);
            trackRect.sizeDelta = new Vector2(96f, 48f);
            var trackImage = AddImage(track, theme.smallSprite, null); // soft-cornered, not a pill

            var knob = NewUI("Knob", track.transform);
            var knobRect = (RectTransform)knob.transform;
            knobRect.anchorMin = knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.sizeDelta = new Vector2(38f, 38f);
            AddImage(knob, theme.smallSprite, ThemeColor.Surface).raycastTarget = false;

            toggle.targetGraphic = trackImage;
            toggle.graphic = null;
            toggle.isOn = true;
            go.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Neutral, null, resetTarget: false);
            go.AddComponent<UISelectableFeedback>();
            go.AddComponent<ToggleSwitchVisual>().Configure(trackImage, knobRect, 24f);
            AddLayout(go, theme.controlHeight);
            return go;
        }

        /// <summary>Labelled slider row: name and live value above a pill track with a round handle.</summary>
        static GameObject BuildSlider(UITheme theme)
        {
            const float inset = 22f;
            var go = NewUI("PelVR_Slider", null);
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, 104f);

            var label = Label(go.transform, "Label", "Value", TextStyle.Body, ThemeColor.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            TopAnchored(label.gameObject, 44f, 0f, 140f);

            var value = Label(go.transform, "Value", "50 %", TextStyle.Body, ThemeColor.AccentSoft,
                TextAlignmentOptions.MidlineRight);
            TopAnchored(value.gameObject, 44f, 300f, 0f);

            var sliderGo = NewUI("Slider", go.transform);
            var sliderRect = (RectTransform)sliderGo.transform;
            sliderRect.anchorMin = new Vector2(0f, 0f);
            sliderRect.anchorMax = new Vector2(1f, 0f);
            sliderRect.pivot = new Vector2(0.5f, 0f);
            sliderRect.sizeDelta = new Vector2(0f, 56f);
            AddImage(sliderGo, null, ThemeColor.Transparent).raycastTarget = true; // fat hit area

            var background = NewUI("Background", sliderGo.transform);
            CenterBar(background, 12f, inset);
            AddImage(background, theme.barSprite, ThemeColor.SurfaceAlt, 0.25f).raycastTarget = false;

            var fillArea = NewUI("Fill Area", sliderGo.transform);
            CenterBar(fillArea, 12f, inset);
            var fill = NewUI("Fill", fillArea.transform);
            ((RectTransform)fill.transform).sizeDelta = Vector2.zero;
            AddImage(fill, theme.barSprite, ThemeColor.Accent).raycastTarget = false;

            var handleArea = NewUI("Handle Slide Area", sliderGo.transform);
            Stretch(handleArea, inset, inset, 0f, 0f);
            var handle = NewUI("Handle", handleArea.transform);
            ((RectTransform)handle.transform).sizeDelta = new Vector2(44f, 0f);
            var handleImage = AddImage(handle, theme.circleSprite, null);
            handleImage.preserveAspect = true;

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fill.transform;
            slider.handleRect = (RectTransform)handle.transform;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            sliderGo.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Neutral, null);
            sliderGo.AddComponent<UISelectableFeedback>();

            go.AddComponent<SliderValueLabel>().Configure(slider, value, 100f, "{0:0} %");
            AddLayout(go, 104f);
            return go;
        }

        static GameObject BuildDropdown(UITheme theme)
        {
            var resources = new TMP_DefaultControls.Resources
            {
                standard = theme.controlSprite,
                background = theme.controlSprite,
                inputField = theme.controlSprite,
                knob = theme.circleSprite,
                checkmark = theme.smallSprite,
                dropdown = chevronSprite,
                mask = theme.controlSprite
            };
            var go = TMP_DefaultControls.CreateDropdown(resources);
            go.name = "PelVR_Dropdown";
            SetLayerRecursive(go, LayerMask.NameToLayer("UI"));

            // Swap the stock dropdown for the XR-aware subclass, keeping its references.
            var stock = go.GetComponent<TMP_Dropdown>();
            var template = stock.template;
            var caption = stock.captionText;
            var itemText = stock.itemText;
            var options = stock.options;
            Object.DestroyImmediate(stock);
            var dropdown = go.AddComponent<XRDropdown>();
            dropdown.template = template;
            dropdown.captionText = caption;
            dropdown.itemText = itemText;
            dropdown.options = options;
            dropdown.targetGraphic = go.GetComponent<Image>();
            dropdown.navigation = new Navigation { mode = Navigation.Mode.None };
            dropdown.options.Clear();
            dropdown.options.Add(new TMP_Dropdown.OptionData("Option A"));
            dropdown.options.Add(new TMP_Dropdown.OptionData("Option B"));

            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, theme.controlHeight);
            go.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Secondary, null);
            go.AddComponent<UISelectableFeedback>();

            StyleText(caption, TextStyle.Body, ThemeColor.TextPrimary);
            Stretch(caption.gameObject, 24f, 72f, 0f, 0f);

            var arrow = (RectTransform)go.transform.Find("Arrow");
            arrow.anchorMin = arrow.anchorMax = new Vector2(1f, 0.5f);
            arrow.sizeDelta = new Vector2(36f, 36f);
            arrow.anchoredPosition = new Vector2(-36f, 0f);
            arrow.gameObject.AddComponent<ThemedGraphic>().Configure(ThemeColor.AccentSoft);

            // Pop-up list.
            var templateRect = template;
            templateRect.sizeDelta = new Vector2(0f, 320f);
            templateRect.anchoredPosition = new Vector2(0f, -8f);
            var templateImage = templateRect.GetComponent<Image>();
            templateImage.sprite = theme.controlSprite;
            templateImage.gameObject.AddComponent<ThemedGraphic>().Configure(ThemeColor.PanelBackgroundStrong);
            templateRect.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            var viewport = templateRect.Find("Viewport");
            Object.DestroyImmediate(viewport.GetComponent<Mask>());
            Object.DestroyImmediate(viewport.GetComponent<Image>());
            viewport.gameObject.AddComponent<RectMask2D>();

            var item = (RectTransform)viewport.Find("Content/Item");
            item.sizeDelta = new Vector2(0f, 64f);
            var content = (RectTransform)viewport.Find("Content");
            content.sizeDelta = new Vector2(0f, 64f);
            var itemToggle = item.GetComponent<Toggle>();
            itemToggle.navigation = new Navigation { mode = Navigation.Mode.None };
            var itemBackground = item.Find("Item Background").GetComponent<Image>();
            itemBackground.sprite = theme.controlSprite;
            itemBackground.type = Image.Type.Sliced;
            item.gameObject.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Ghost, null);

            var checkmark = (RectTransform)item.Find("Item Checkmark");
            checkmark.sizeDelta = new Vector2(10f, 32f);
            checkmark.anchoredPosition = new Vector2(16f, 0f);
            checkmark.GetComponent<Image>().sprite = theme.pillSprite;
            checkmark.gameObject.AddComponent<ThemedGraphic>().Configure(ThemeColor.Accent);

            StyleText(itemText, TextStyle.Body, ThemeColor.TextPrimary);
            var itemLabelRect = (RectTransform)itemText.transform;
            itemLabelRect.offsetMin = new Vector2(40f, 0f);
            itemLabelRect.offsetMax = new Vector2(-16f, 0f);

            var scrollbar = templateRect.Find("Scrollbar");
            scrollbar.GetComponent<Image>().sprite = theme.barSprite;
            scrollbar.gameObject.AddComponent<ThemedGraphic>().Configure(ThemeColor.SurfaceAlt, 0.12f);
            ((RectTransform)scrollbar).sizeDelta = new Vector2(12f, 0f);
            var scrollHandle = scrollbar.Find("Sliding Area/Handle").GetComponent<Image>();
            scrollHandle.sprite = theme.barSprite;
            scrollbar.gameObject.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Neutral, null);

            AddLayout(go, theme.controlHeight);
            return go;
        }

        static GameObject BuildInputField(UITheme theme)
        {
            var resources = new TMP_DefaultControls.Resources { inputField = theme.controlSprite };
            var go = TMP_DefaultControls.CreateInputField(resources);
            go.name = "PelVR_InputField";
            SetLayerRecursive(go, LayerMask.NameToLayer("UI"));
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, theme.controlHeight);

            var input = go.GetComponent<TMP_InputField>();
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            go.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Secondary, null);

            var textArea = (RectTransform)go.transform.Find("Text Area");
            textArea.offsetMin = new Vector2(24f, 8f);
            textArea.offsetMax = new Vector2(-24f, -8f);
            StyleText(input.textComponent, TextStyle.Body, ThemeColor.TextPrimary);
            input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            var placeholder = (TMP_Text)input.placeholder;
            placeholder.text = "Enter text…";
            StyleText(placeholder, TextStyle.Body, ThemeColor.TextMuted);
            placeholder.fontStyle = FontStyles.Italic;
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
            input.caretColor = theme.softCyan;
            input.customCaretColor = true;
            input.selectionColor = new Color(theme.teal.r, theme.teal.g, theme.teal.b, 0.4f);

            AddLayout(go, theme.controlHeight);
            return go;
        }

        /// <summary>Vertical scroll area. Uses RectMask2D (no stencil) for Quest performance.</summary>
        static GameObject BuildScrollView(UITheme theme)
        {
            var go = NewUI("PelVR_ScrollView", null);
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, 360f);

            var viewport = NewUI("Viewport", go.transform);
            Stretch(viewport, 0f, 28f, 0f, 0f);
            AddImage(viewport, null, ThemeColor.Transparent).raycastTarget = true; // drag anywhere to scroll
            viewport.AddComponent<RectMask2D>();

            var content = NewUI("Content", viewport.transform);
            var contentRect = (RectTransform)content.transform;
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbarGo = NewUI("Scrollbar", go.transform);
            var scrollbarRect = (RectTransform)scrollbarGo.transform;
            scrollbarRect.anchorMin = new Vector2(1f, 0f);
            scrollbarRect.anchorMax = new Vector2(1f, 1f);
            scrollbarRect.pivot = new Vector2(1f, 0.5f);
            scrollbarRect.sizeDelta = new Vector2(12f, 0f);
            AddImage(scrollbarGo, theme.barSprite, ThemeColor.SurfaceAlt, 0.12f);
            var slidingArea = NewUI("Sliding Area", scrollbarGo.transform);
            Stretch(slidingArea);
            var handle = NewUI("Handle", slidingArea.transform);
            ((RectTransform)handle.transform).sizeDelta = Vector2.zero;
            var handleImage = AddImage(handle, theme.barSprite, null);
            var scrollbar = scrollbarGo.AddComponent<Scrollbar>();
            scrollbar.handleRect = (RectTransform)handle.transform;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scrollbarGo.AddComponent<ThemedSelectable>().Configure(SelectableVariant.Neutral, null);

            var scroll = go.AddComponent<ScrollRect>();
            scroll.content = contentRect;
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped; // elastic overshoot feels floaty in VR
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 40f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            var element = go.AddComponent<LayoutElement>();
            element.minHeight = 200f;
            element.flexibleHeight = 1f;
            return go;
        }

        static GameObject BuildText()
        {
            var label = Label(null, "PelVR_Text", "Text", TextStyle.Body, ThemeColor.TextPrimary,
                TextAlignmentOptions.TopLeft);
            ((RectTransform)label.transform).sizeDelta = new Vector2(560f, 40f);
            return label.gameObject;
        }

        /// <summary>Light card for content blocks inside dark panels (e.g. anatomy facts).</summary>
        static GameObject BuildCard(UITheme theme)
        {
            var go = NewUI("PelVR_Card", null);
            ((RectTransform)go.transform).sizeDelta = new Vector2(560f, 160f);
            AddImage(go, theme.controlSprite, ThemeColor.Surface).raycastTarget = false;
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 20, 20);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var heading = Label(go.transform, "Heading", "Heading", TextStyle.Caption, ThemeColor.Accent,
                TextAlignmentOptions.TopLeft);
            heading.fontStyle = FontStyles.Bold;
            Label(go.transform, "Body", "Body text", TextStyle.Body, ThemeColor.TextOnSurface,
                TextAlignmentOptions.TopLeft);
            return go;
        }

        // ------------------------------------------------------------------ helpers

        public static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        public static RectTransform Stretch(GameObject go, float left = 0f, float right = 0f, float top = 0f,
            float bottom = 0f)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        static RectTransform TopBar(GameObject go, float height)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        static void TopAnchored(GameObject go, float height, float left, float right)
        {
            var rect = TopBar(go, height);
            rect.offsetMin = new Vector2(left, rect.offsetMin.y);
            rect.offsetMax = new Vector2(-right, rect.offsetMax.y);
        }

        static void CenterBar(GameObject go, float height, float inset)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(-inset * 2f, height);
            rect.anchoredPosition = Vector2.zero;
        }

        public static Image AddImage(GameObject go, Sprite sprite, ThemeColor? role, float alpha = 1f)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            if (role.HasValue) go.AddComponent<ThemedGraphic>().Configure(role.Value, alpha);
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, TextStyle style,
            ThemeColor role, TextAlignmentOptions alignment, bool ownsColor = true)
        {
            var go = NewUI(name, parent);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            go.AddComponent<ThemedGraphic>().ConfigureText(role, style, ownsColor);
            return label;
        }

        static void StyleText(TMP_Text text, TextStyle style, ThemeColor role)
        {
            // Not "??": Unity's fake-null components would bypass it.
            var themed = text.GetComponent<ThemedGraphic>();
            if (themed == null) themed = text.gameObject.AddComponent<ThemedGraphic>();
            themed.ConfigureText(role, style);
        }

        static void AddLayout(GameObject go, float height)
        {
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
