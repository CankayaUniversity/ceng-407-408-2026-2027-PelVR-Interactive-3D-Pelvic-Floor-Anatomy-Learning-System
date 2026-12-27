using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PelVR.Anatomy.Explorer;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Writes the book's texts in the current language. The lettering is drawn once into a copy of each page's picture, so the pages keep
    /// their shape, curve and animation and cost nothing extra per frame. Neither the book nor the atlas is rebuilt.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasBookPages : MonoBehaviour
    {
        class Page
        {
            public Renderer Renderer;
            public int Slot;
            public Material Original, Shown;
            public RenderTexture Picture;
        }

        // Places on a page of 1200 x 1600, as the pictures were laid out.
        static readonly Vector2 Paper = new Vector2(1200f, 1600f);
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), ScreenParams = Shader.PropertyToID("_ScreenParams");

        [SerializeField] AnatomyAtlasController atlas;
        [SerializeField] AtlasBookContent content;
        [SerializeField] Renderer cover, left, right;

        readonly List<TextMeshPro> texts = new List<TextMeshPro>();
        Page coverPage, leftPage, rightPage;
        AnatomyLanguage? drawn;
        int used;
        bool ready;

        /// <summary>The texts on the pages now, for tests.</summary>
        public IEnumerable<string> Texts => texts.Take(used).Select(t => t.text);
        public int Drawings { get; private set; }
        public int Letters => texts.Take(used).Sum(t => t.textInfo.characterCount);

        public void Configure(AnatomyAtlasController controller, AtlasBookContent bookContent, Renderer coverRenderer, Renderer leftPages, Renderer rightPages)
        {
            atlas = controller; content = bookContent; cover = coverRenderer; left = leftPages; right = rightPages;
        }

        void OnEnable()
        {
            ExplorerLanguage.Changed += OnExplorerLanguage;
            PelVREvents.OnLanguageChanged += OnAppLanguage;
            atlas.StateChanged += OnState;
            if (ready) Refresh();
        }

        void OnDisable()
        {
            ExplorerLanguage.Changed -= OnExplorerLanguage;
            PelVREvents.OnLanguageChanged -= OnAppLanguage;
            atlas.StateChanged -= OnState;
        }

        IEnumerator Start()
        {
            while (atlas.Model.Selection == null) yield return null;
            yield return null; // the room swaps its model while it loads
            coverPage = Open(cover);
            leftPage = Open(left);
            rightPage = Open(right);
            ready = true;
            Refresh();
        }

        void OnDestroy()
        {
            foreach (var page in new[] { coverPage, leftPage, rightPage })
            {
                if (page == null) continue;
                Destroy(page.Shown);
                page.Picture.Release();
                Destroy(page.Picture);
            }
        }

        // A headset may drop pictures drawn at run time while it sleeps.
        void OnApplicationPause(bool paused)
        {
            if (paused || !ready) return;
            drawn = null;
            Refresh();
        }

        void OnExplorerLanguage(AnatomyLanguage _) => Refresh();
        void OnAppLanguage(Lang _) => Refresh();
        void OnState(AtlasState _) => Refresh();

        // Latin can only be chosen inside the atlas; the closed book speaks the app's language.
        AnatomyLanguage Language => atlas.State == AtlasState.Atlas ? ExplorerLanguage.Current : AtlasExplorerSession.ToExplorer(PelVREvents.CurrentLang);

        void Refresh()
        {
            var language = Language;
            if (!ready || drawn == language) return;
            drawn = language;
            Drawings++;
            used = 0;
            var data = atlas.Session.CatalogFor(atlas.Model);

            Begin(coverPage);
            string subtitle = AtlasStrings.Get(content.subtitleKey, language);
            Write(subtitle, content.regular, 66f, content.coverText, new Rect(158f, 318f, 900f, 240f), true);
            Finish(coverPage);

            Begin(leftPage);
            var category = data.GetCategory(content.category);
            if (category != null) Title(category.name, language);
            Write(atlas.Model.Selection.Database.Ui(content.viewKey, language), content.regular, 42f, content.body, new Rect(112f, 1326f, 960f, 60f));
            Finish(leftPage);

            Begin(rightPage);
            var concept = data.Get(content.concept);
            if (concept != null)
            {
                Title(concept.name, language);
                var fields = StructureCard.Fields(concept, null, atlas.Model.Selection.Database, key => null, language);
                if (fields.Count > 0) Write(fields[0].Text, content.regular, 50f, content.body, new Rect(112f, 376f, 960f, 560f), true).lineSpacing = 12f;
                float y = 960f;
                foreach (var id in content.parts)
                {
                    var part = data.Get(id);
                    if (part == null) continue;
                    Write(part.name.Get(language), content.regular, 46f, content.body, new Rect(112f, y + 12f, 960f, 62f));
                    y += 85f;
                }
            }
            Finish(rightPage);
        }

        void Title(LocalizedName name, AnatomyLanguage language)
        {
            Write(name.Get(language), content.semiBold, 84f, content.heading, new Rect(110f, 116f, 980f, 110f));
            if (language != AnatomyLanguage.Latin && !string.IsNullOrEmpty(name.la)) Write(name.la, content.italic, 46f, content.latin, new Rect(112f, 228f, 960f, 66f));
        }

        // ------------------------------------------------------------------ drawing

        Page Open(Renderer renderer)
        {
            var materials = renderer.sharedMaterials;
            var page = new Page { Renderer = renderer, Slot = materials.Length - 1 }; // the picture is the last material of each mesh
            page.Original = materials[page.Slot];
            page.Shown = new Material(page.Original) { name = page.Original.name + " (written)", hideFlags = HideFlags.DontSave };
            page.Picture = new RenderTexture(content.resolution.x, content.resolution.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = page.Shown.name, useMipMap = true, autoGenerateMips = false, anisoLevel = 6, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            };
            page.Shown.SetTexture(BaseMap, page.Picture);
            materials[page.Slot] = page.Shown;
            renderer.sharedMaterials = materials;
            return page;
        }

        int first;

        void Begin(Page page)
        {
            Graphics.Blit(page.Original.GetTexture(BaseMap), page.Picture);
            first = used;
        }

        TextMeshPro Write(string text, TMP_FontAsset font, float size, Color color, Rect place, bool wraps = false)
        {
            if (used == texts.Count)
            {
                var go = new GameObject("BookText");
                go.transform.SetParent(transform, false);
                var made = go.AddComponent<TextMeshPro>();
                made.renderer.enabled = false; // only its mesh is used
                texts.Add(made);
            }
            var t = texts[used++];
            t.isOrthographic = true;
            t.font = font;
            t.color = color;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = wraps ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; // long names and texts get a little smaller instead of running off the page
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.55f;
            t.lineSpacing = 0f;
            t.rectTransform.pivot = new Vector2(0f, 1f);
            t.rectTransform.sizeDelta = place.size;
            t.rectTransform.localPosition = new Vector3(place.x, -place.y, 0f);
            t.text = text ?? string.Empty;
            return t;
        }

        void Finish(Page page)
        {
            var commands = new CommandBuffer { name = "Atlas book page" };
            commands.SetRenderTarget(page.Picture);
            commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, Paper.x, -Paper.y, 0f, -10f, 10f));
            commands.SetGlobalVector(ScreenParams, new Vector4(page.Picture.width, page.Picture.height, 1f + 1f / page.Picture.width, 1f + 1f / page.Picture.height));
            for (int i = first; i < used; i++)
            {
                texts[i].ForceMeshUpdate(true, true);
                commands.DrawMesh(texts[i].mesh, Matrix4x4.Translate(texts[i].rectTransform.localPosition), texts[i].fontSharedMaterial, 0, 0);
            }
            commands.GenerateMips(page.Picture);
            Graphics.ExecuteCommandBuffer(commands);
            commands.Release();
        }
    }
}
