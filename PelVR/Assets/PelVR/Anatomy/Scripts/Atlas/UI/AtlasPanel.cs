using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// One floating atlas panel: its own world-space canvas, filled by a subclass. <see cref="Build"/> creates the content;
    /// anything that only changes colour or text later is registered with <see cref="Bind"/> and refreshed without rebuilding.
    /// </summary>
    public abstract class AtlasPanel
    {
        protected readonly AtlasUI UI;
        readonly string id;
        readonly List<(GameObject owner, Action refresh)> bindings = new List<(GameObject, Action)>();
        bool dirty = true;
        float fade;

        public RectTransform Root { get; private set; }
        public CanvasGroup Group { get; private set; }
        public string Id => id;

        protected ExplorerV34Controller Explorer => UI.Explorer;
        protected AtlasUIKit Kit => UI.Kit;
        protected static UITheme Theme => UITheme.Current;
        protected AnatomyLanguage Language => ExplorerLanguage.Current;

        protected AtlasPanel(AtlasUI ui, string panelId)
        {
            UI = ui;
            id = panelId;
        }

        /// <summary>Whether the panel should be seen in the current state of the atlas.</summary>
        public virtual bool Wanted => true;
        protected abstract void Build();
        protected virtual float Padding => Kit.padding;
        protected virtual bool Horizontal => false;

        public void Invalidate() => dirty = true;
        public bool IsShown => Root != null && Root.gameObject.activeSelf && Group.blocksRaycasts;

        /// <summary>Called once per frame by the UI: rebuilds if needed, refreshes and fades.</summary>
        public void Step(bool open, bool refresh)
        {
            bool show = open && Wanted;
            if (show && Root == null) Create();
            if (Root == null) return;
            if (show && !Root.gameObject.activeSelf) { Root.gameObject.SetActive(true); refresh = true; }
            if (show && dirty) Rebuild();
            else if (show && refresh) Refresh();

            float seconds = Mathf.Max(0.01f, Theme.panelFadeDuration);
            fade = Mathf.MoveTowards(fade, show ? 1f : 0f, Time.unscaledDeltaTime / seconds);
            Group.alpha = fade;
            Group.blocksRaycasts = Group.interactable = show;
            if (!show && fade <= 0f && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        }

        public void HideNow()
        {
            fade = 0f;
            aside = asideGoal = Vector2.zero;
            nearness = nearnessGoal = 1f;
            if (Root != null) Root.gameObject.SetActive(false);
        }

        void Create()
        {
            var go = NewObject("Atlas_" + id, UI.transform);
            Root = (RectTransform)go.transform;
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            Group = go.AddComponent<CanvasGroup>();
            Group.alpha = 0f;
        }

        void Rebuild()
        {
            dirty = false;
            bindings.Clear();
            for (int i = Root.childCount - 1; i >= 0; i--)
            {
                var child = Root.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Object.Destroy(child);
            }
            var pose = UI.Layout.Get(id);
            var background = NewObject("Background", Root);
            Stretch(background);
            Image(background, Theme.panelSprite, WithAlpha(Theme.panelBackground, Kit.panelAlpha), Kit.panelCorner);
            background.AddComponent<LayoutElement>().ignoreLayout = true;

            var fitter = Root.TryGetComponent<ContentSizeFitter>(out var f) ? f : Root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = pose.width > 0f ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
            if (pose.width > 0f) Root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, pose.width);
            if (!Root.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var group))
                group = Horizontal ? Root.gameObject.AddComponent<HorizontalLayoutGroup>() : (HorizontalOrVerticalLayoutGroup)Root.gameObject.AddComponent<VerticalLayoutGroup>();
            int pad = Mathf.RoundToInt(Padding);
            group.padding = new RectOffset(pad, pad, pad, pad);
            Setup(group, Horizontal ? Kit.spacing * 2f : Kit.spacing, !Horizontal);
            group.childAlignment = Horizontal ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;

            Build();
            Refresh();
            Place();
        }

        protected virtual void Refresh()
        {
            for (int i = bindings.Count - 1; i >= 0; i--)
            {
                if (bindings[i].owner == null) bindings.RemoveAt(i);
                else bindings[i].refresh();
            }
        }

        protected void Bind(Component owner, Action refresh)
        {
            bindings.Add((owner.gameObject, refresh));
            refresh();
        }

        /// <summary>Puts the panel where the layout asset wants it, clear of the table top for a seated user.</summary>
        public void Place()
        {
            if (Root == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
            var pose = UI.Layout.Get(id);
            float unit = Theme.worldCanvasScale;
            float height = Root.rect.height * unit;
            Root.pivot = new Vector2(0.5f, pose.fromTop ? 1f : 0.5f);
            Vector3 direction = Quaternion.AngleAxis(pose.yaw, Vector3.up) * UI.Facing;
            Vector3 position = UI.Eyes + direction * pose.distance + Vector3.up * pose.height;
            float lowest = UI.TableHeight + pose.aboveTable;
            float bottom = position.y - (pose.fromTop ? height : height * 0.5f);
            float raise = Mathf.Clamp(lowest - bottom, 0f, 0.3f);
            position.y += raise;
            float room = pose.fromTop ? position.y - lowest : height;
            float shrink = Mathf.Clamp(room / Mathf.Max(0.01f, height), 0.75f, 1f);
            Vector3 middle = position + (pose.fromTop ? Vector3.down * (height * shrink * 0.5f) : Vector3.zero);
            home = new Pose(position, Quaternion.LookRotation(middle - UI.Eyes, Vector3.up));
            homeScale = unit * shrink;
            Root.SetPositionAndRotation(home.position, home.rotation);
            Root.localScale = Vector3.one * homeScale;
            HomeArea = new AtlasSight(UI.Eyes, UI.Facing).Area(Root);
            HomeDistance = Vector3.Distance(middle, UI.Eyes);
            Give = pose.give;
            Apply();
        }

        // ------------------------------------------------------------------ making room for the model (see AtlasPanelArranger)

        Pose home;
        float homeScale;
        Vector2 aside, asideGoal;
        float nearness = 1f, nearnessGoal = 1f;

        public Rect HomeArea { get; private set; }
        public float HomeDistance { get; private set; }
        public Vector2 Give { get; private set; }

        /// <summary>Degrees to the side and up from its own place, and its distance as a share of the normal one.</summary>
        public void SetGoal(Vector2 degrees, float distance) { asideGoal = degrees; nearnessGoal = distance; }

        public void Follow(float share)
        {
            if (Root == null || ((asideGoal - aside).sqrMagnitude < 1e-4f && Mathf.Abs(nearnessGoal - nearness) < 1e-4f)) return;
            aside = Vector2.Lerp(aside, asideGoal, share);
            nearness = Mathf.Lerp(nearness, nearnessGoal, share);
            Apply();
        }

        // Turned around the eyes and moved along the line of sight, so the panel looks the same from there.
        void Apply()
        {
            var turn = Quaternion.AngleAxis(aside.x, Vector3.up) * Quaternion.AngleAxis(-aside.y, Vector3.Cross(Vector3.up, UI.Facing));
            Root.SetPositionAndRotation(UI.Eyes + turn * (home.position - UI.Eyes) * nearness, turn * home.rotation);
            Root.localScale = Vector3.one * (homeScale * nearness);
        }

        // ------------------------------------------------------------------ building blocks

        protected string Ui(string key) => UI.Text(key);

        protected static GameObject NewObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            go.transform.SetParent(parent, false);
            return go;
        }

        protected static void Stretch(GameObject go, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        protected static Image Image(GameObject go, Sprite sprite, Color color, float corner = 1f)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.pixelsPerUnitMultiplier = corner;
            image.color = color;
            return image;
        }

        protected static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        protected static LayoutElement Size(GameObject go, float width = -1f, float height = -1f, float flexible = -1f)
        {
            if (!go.TryGetComponent<LayoutElement>(out var e)) e = go.AddComponent<LayoutElement>();
            if (width >= 0f) e.minWidth = e.preferredWidth = width;
            if (height >= 0f) e.minHeight = e.preferredHeight = height;
            if (flexible >= 0f) e.flexibleWidth = flexible;
            return e;
        }

        static void Setup(HorizontalOrVerticalLayoutGroup group, float spacing, bool expandWidth)
        {
            group.spacing = spacing;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = expandWidth;
            group.childForceExpandHeight = false;
        }

        protected RectTransform Column(Transform parent, float spacing = -1f)
        {
            var go = NewObject("Column", parent);
            Setup(go.AddComponent<VerticalLayoutGroup>(), spacing < 0f ? Kit.spacing : spacing, true);
            return (RectTransform)go.transform;
        }

        protected RectTransform Row(Transform parent, float spacing = -1f)
        {
            var go = NewObject("Row", parent);
            var group = go.AddComponent<HorizontalLayoutGroup>();
            Setup(group, spacing < 0f ? Kit.spacing : spacing, false);
            group.childAlignment = TextAnchor.MiddleLeft;
            return (RectTransform)go.transform;
        }

        /// <summary>Equal cells that share the width.</summary>
        protected RectTransform EqualRow(Transform parent, float spacing = -1f)
        {
            var row = Row(parent, spacing);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            return row;
        }

        protected void Separator(Transform parent)
        {
            var go = NewObject("Separator", parent);
            Image(go, null, Theme.Get(ThemeColor.Divider)).raycastTarget = false;
            Size(go, 2f, Kit.toolHeight * 0.75f);
        }

        protected TMP_Text Label(Transform parent, string text, float size, ThemeColor color, FontStyles style = FontStyles.Normal,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = NewObject("Text", parent).AddComponent<TextMeshProUGUI>();
            if (Theme.font != null) label.font = Theme.font;
            label.text = text;
            label.fontSize = size * UITheme.TextScale;
            label.fontStyle = style;
            label.color = Theme.Get(color);
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            return label;
        }

        protected class AtlasButton
        {
            public Button Button;
            public TMP_Text Label;
            public Image Icon;
            public GameObject Mark;
            public ThemedSelectable Themed;
            public SelectableVariant Idle;
            public GameObject Go => Button.gameObject;
            bool styled;

            public void SetOn(bool on)
            {
                var want = on ? SelectableVariant.Primary : Idle;
                if (Themed.Variant != want || !styled)
                {
                    Themed.Variant = want;
                    var colors = Button.colors; // unavailable controls step back instead of standing out on the dark panel
                    colors.disabledColor = WithAlpha(UITheme.Current.Get(ThemeColor.Primary), Idle == SelectableVariant.Ghost ? 0f : 0.16f);
                    Button.colors = colors;
                    styled = true;
                }
                if (Mark != null && Mark.activeSelf != on) Mark.SetActive(on);
                Tint();
            }

            public void SetEnabled(bool on)
            {
                if (Button.interactable != on) Button.interactable = on;
                Tint();
            }

            void Tint()
            {
                var color = UITheme.Current.Get(ThemeColor.TextPrimary);
                if (!Button.interactable) color.a = 0.32f;
                if (Label != null) Label.color = color;
                if (Icon != null) Icon.color = color;
            }
        }

        /// <summary>A themed button with a label, an icon or both. The label shrinks a little before it wraps.</summary>
        protected AtlasButton Button(Transform parent, string text, Action action, string icon = null, float width = -1f, float height = -1f,
            bool stacked = false, bool ghost = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center, float indent = 0f)
        {
            if (height < 0f) height = Kit.buttonHeight;
            var go = NewObject(string.IsNullOrEmpty(text) ? "Button_" + icon : "Button_" + text, parent);
            var image = Image(go, Theme.controlSprite, Color.white, Kit.controlCorner);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var result = new AtlasButton { Button = button, Idle = ghost ? SelectableVariant.Ghost : SelectableVariant.Secondary };

            float iconSize = Kit.iconSize;
            bool hasText = !string.IsNullOrEmpty(text);
            var sprite = icon != null ? Kit.GetIcon(icon) : null;
            if (sprite != null)
            {
                var iconGo = NewObject("Icon", go.transform);
                result.Icon = Image(iconGo, sprite, Theme.Get(ThemeColor.TextPrimary));
                result.Icon.raycastTarget = false;
                result.Icon.preserveAspect = true;
                var rect = (RectTransform)iconGo.transform;
                rect.sizeDelta = new Vector2(iconSize, iconSize);
                rect.anchorMin = rect.anchorMax = stacked ? new Vector2(0.5f, 1f) : hasText ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = stacked ? new Vector2(0f, -12f - iconSize * 0.5f) : hasText ? new Vector2(14f + iconSize * 0.5f, 0f) : Vector2.zero;
            }
            float left = 12f + indent + (sprite != null && !stacked && hasText ? iconSize + 10f : 0f);
            if (hasText)
            {
                var label = Label(go.transform, text, Kit.buttonSize, ThemeColor.TextPrimary, FontStyles.Normal, alignment);
                Stretch(label.gameObject, stacked ? 6f : left, stacked ? 6f : 12f, stacked && sprite != null ? iconSize + 16f : 4f, 6f);
                label.enableAutoSizing = true;
                label.fontSizeMax = Kit.buttonSize * UITheme.TextScale;
                label.fontSizeMin = label.fontSizeMax * 0.72f;
                label.overflowMode = TextOverflowModes.Truncate;
                result.Label = label;
                if (width < 0f) width = label.GetPreferredValues(text, 2000f, 100f).x * 1.02f + left + 16f;
            }
            else if (width < 0f) width = height;

            result.Mark = NewObject("OnMark", go.transform); // the state is also shown without colour
            Image(result.Mark, Theme.barSprite, Theme.Get(ThemeColor.TextPrimary)).raycastTarget = false;
            var mark = (RectTransform)result.Mark.transform;
            mark.anchorMin = new Vector2(0.25f, 0f);
            mark.anchorMax = new Vector2(0.75f, 0f);
            mark.sizeDelta = new Vector2(0f, 4f);
            mark.anchoredPosition = new Vector2(0f, 7f);
            result.Mark.SetActive(false);

            result.Themed = go.AddComponent<ThemedSelectable>();
            result.Themed.Configure(result.Idle, result.Label);
            go.AddComponent<UISelectableFeedback>();
            Size(go, width, height);
            result.SetOn(false);
            if (action != null) button.onClick.AddListener(() => { action(); UI.MarkChanged(); });
            return result;
        }

        protected AtlasButton Tool(Transform parent, string text, string icon, Action action, Func<bool> enabled = null, Func<bool> on = null)
        {
            var b = Button(parent, text, action, icon, Kit.toolSize, Kit.toolHeight, stacked: true);
            Size(b.Go, Mathf.Clamp(WidestWord(b.Label) + 14f, Kit.toolSize, Kit.toolSize * 1.45f)); // whole words at full size
            Bind(b.Button, () => { b.SetEnabled(enabled == null || enabled()); b.SetOn(on != null && on()); });
            return b;
        }

        static float WidestWord(TMP_Text label)
        {
            float widest = 0f, size = label.fontSize;
            label.enableAutoSizing = false; // measured at full size
            label.fontSize = label.fontSizeMax;
            foreach (var word in label.text.Split(' ')) widest = Mathf.Max(widest, label.GetPreferredValues(word, 2000f, 100f).x);
            label.fontSize = size;
            label.enableAutoSizing = true;
            return widest;
        }

        /// <summary>A list row: left-aligned, transparent until selected.</summary>
        protected AtlasButton ListRow(Transform parent, string text, Action action, int depth = 0, Func<bool> on = null, float height = -1f)
        {
            var b = Button(parent, text, action, height: height < 0f ? Kit.rowHeight : height, ghost: true,
                alignment: TextAlignmentOptions.MidlineLeft, indent: depth * 24f);
            Size(b.Go, flexible: 1f).preferredWidth = 0f;
            b.Go.GetComponent<LayoutElement>().minWidth = 0f;
            if (on != null) Bind(b.Button, () => b.SetOn(on()));
            return b;
        }

        protected Slider Slider(Transform parent, float width, float value, Action<float> changed, Action begin, Action end)
        {
            var go = Object.Instantiate(Kit.sliderPrefab, parent, false);
            foreach (Transform child in go.transform)
                if (child.name != "Slider") child.gameObject.SetActive(false); // the row has its own name and value
            if (go.TryGetComponent<SliderValueLabel>(out var valueLabel)) valueLabel.enabled = false;
            Size(go, width, Kit.rowHeight);
            var slider = go.GetComponentInChildren<Slider>();
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => changed(v));
            slider.gameObject.AddComponent<DragNotifier>().Set(begin, end);
            return slider;
        }

        protected RectTransform Scroll(Transform parent, float height)
        {
            var go = Object.Instantiate(Kit.scrollPrefab, parent, false);
            var e = Size(go, height: height);
            e.flexibleHeight = 0f;
            go.GetComponent<ScrollRect>().verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            var content = go.GetComponent<ScrollRect>().content;
            var bar = go.GetComponent<ScrollRect>().verticalScrollbar;
            ((RectTransform)bar.transform).sizeDelta = new Vector2(Kit.scrollbarWidth, 0f); // wide enough to hit with a ray
            if (bar.TryGetComponent<Image>(out var track)) track.color = WithAlpha(Theme.Get(ThemeColor.Primary), 0.7f);
            var colors = bar.colors;
            colors.normalColor = Theme.Get(ThemeColor.AccentSoft);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = Theme.Get(ThemeColor.Accent);
            bar.colors = colors;
            content.GetComponent<VerticalLayoutGroup>().spacing = 4f;
            return content;
        }

        protected static void Clear(Transform content)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                Object.Destroy(child);
            }
        }

        /// <summary>One undo step per drag, however many values it passes.</summary>
        class DragNotifier : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            Action begin, end;
            bool down;
            public void Set(Action onBegin, Action onEnd) { begin = onBegin; end = onEnd; }
            public void OnPointerDown(PointerEventData _) { down = true; begin?.Invoke(); }
            public void OnPointerUp(PointerEventData _) => Finish();
            void OnDisable() => Finish();
            void Finish() { if (!down) return; down = false; end?.Invoke(); }
        }
    }
}
