#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Modular;
using PelVR.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Plays the atlas scene with scripted controllers and writes a report and screenshots. Started by AtlasTestRunner
    /// (menu PelVR/Atlas or -executeMethod); editor only. It can't judge comfort, tracking or frame rate on a headset.
    /// </summary>
    public class AtlasSelfTest : MonoBehaviour
    {
        internal class Hand : IAnatomyHand
        {
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool Grip, Trigger, OverUI;
            public bool IsActive { get; set; } = true;
            public Pose Pose => new Pose(Position, Rotation);
            public Ray Aim => new Ray(Position, Rotation * Vector3.forward);
            public bool GripHeld => Grip;
            public bool TriggerPressed => Trigger;
            public bool IsBlockedByUI(float distance) => OverUI;
            public void SendHaptics(float strength, float seconds) { }
            public void PointAt(Vector3 target) => Rotation = Quaternion.LookRotation(target - Position);
        }

        internal class Hands : IAnatomyHandSource
        {
            public readonly Hand Left = new Hand(), Right = new Hand();
            readonly IAnatomyHand[] both;
            public Hands() => both = new IAnatomyHand[] { Left, Right };
            IReadOnlyList<IAnatomyHand> IAnatomyHandSource.Hands => both;
        }

        /// <summary>Stands in for a near-far interactor, to grab parts through the real XR interaction manager.</summary>
        class TestInteractor : XRBaseInteractor { }

        public static string OutputFolder = "";
        /// <summary>Runs the short test for a computer without the education package.</summary>
        public static bool NamesOnly;
        public static Action<int> Finished;

        static readonly Vector3 Eyes = new Vector3(0f, 1.55f, 0.15f);
        readonly StringBuilder log = new StringBuilder();
        readonly Hands hands = new Hands();
        readonly List<string> errors = new List<string>();
        int fails;
        AnatomyAtlasController atlas;
        Camera view;

        IEnumerator Start()
        {
            Application.logMessageReceived += OnLog;
            atlas = FindAnyObjectByType<AnatomyAtlasController>();
            atlas.Source = hands;
            FindAnyObjectByType<AtlasBookPrompt>().Source = hands;
            view = new GameObject("TestCamera").AddComponent<Camera>();
            view.fieldOfView = 68f;
            view.nearClipPlane = 0.05f;
            view.enabled = false;
            yield return Wait(4.5f); // rig, simulator and panels settle
            var run = NamesOnly ? RunNamesOnly() : Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (Exception e) { Check(false, "exception: " + e); break; }
                if (!more) break;
                yield return run.Current;
            }
            Check(errors.Count == 0, $"no errors in the console ({errors.Count}) {string.Join(" | ", errors.Distinct().Take(6))}");
            log.Insert(0, $"PelVR atlas self-test  {DateTime.Now}  {(fails == 0 ? "ALL PASSED" : fails + " FAILED")}\n");
            File.WriteAllText(Path.Combine(OutputFolder, "atlas_selftest.txt"), log.ToString());
            Finished?.Invoke(fails);
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message + " @ " + stack.Split('\n').FirstOrDefault());
        }

        void LateUpdate()
        {
            var main = Camera.main;
            if (main != null) main.transform.SetPositionAndRotation(Eyes, Quaternion.Euler(12f, 0f, 0f));
        }

        void Check(bool ok, string what)
        {
            log.AppendLine((ok ? "OK    " : "FAIL  ") + what);
            if (!ok) fails++;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        IEnumerator Until(Func<bool> done, float limit = 12f)
        {
            for (float t = 0f; t < limit && !done(); t += Time.unscaledDeltaTime) yield return null;
        }

        IEnumerator Shot(string name, Vector3 position, Vector3 target, float fov = 68f)
        {
            yield return null;
            var texture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            view.fieldOfView = fov;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = texture }); // also works in batch mode
            var before = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(OutputFolder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
            texture.Release();
            Destroy(texture);
        }

        struct State
        {
            public string look, pose;
            public bool viewer, zoom, adapter;
        }

        State Capture()
        {
            var sb = new StringBuilder();
            var model = atlas.Model;
            foreach (var b in model.Selection.Bindings)
                sb.Append(b.Renderer.enabled ? 1 : 0).Append(b.Collider.enabled ? 1 : 0).Append(b.Renderer.sharedMaterial.name).Append(b.AlphaOverride).Append(b.HasHiddenAtoms).Append(b.IsHighlighted).Append(';');
            var t = model.transform;
            var pose = $"{t.localPosition.x:R},{t.localPosition.y:R},{t.localPosition.z:R}|{t.localRotation.x:R},{t.localRotation.y:R},{t.localRotation.z:R},{t.localRotation.w:R}|{t.localScale.x:R}";
            return new State
            {
                look = sb.ToString(), pose = pose,
                viewer = model.GetComponentInChildren<AnatomyModelViewer>().enabled, zoom = model.GetComponentInChildren<TwoHandZoom>().enabled,
                adapter = model.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "BoneModelAdapter").enabled,
            };
        }

        void CheckRestored(State before, string when)
        {
            var now = Capture();
            Check(now.look == before.look, when + ": renderers, colliders, materials and highlights are as before");
            Check(now.pose == before.pose, when + ": the model's transform is exactly as before");
            Check(now.viewer && now.zoom && now.adapter && atlas.Model.Owner == AnatomyModelOwner.Classroom, when + ": classroom controls own the model again");
        }

        static int VisibleModels() => FindObjectsByType<AnatomySelectionService>().Count(s => s.isActiveAndEnabled);

        IEnumerator Run()
        {
            var model = atlas.Model;
            var parts = model.Parts;
            var classroom = Capture();
            var controls = FindObjectsByType<UIPanel>().FirstOrDefault(p => p.name == "Lab_Controls");
            var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform;
            var originPose = (origin.position, origin.rotation);
            log.AppendLine($"triangles: {model.Selection.Bindings.Sum(b => b.TriangleCount)}");
            log.AppendLine($"parts {parts.Parts.Count}, model source {model.Selection.transform.root.name}/{model.Selection.name}, reference space {model.ReferenceSpace.name} lossy {model.ReferenceSpace.lossyScale.x:F4}");
            Check(VisibleModels() == 1, "one anatomy model in the room");
            Check(controls != null && controls.IsOpen, "classroom panel open at the start");
            var book = atlas.Book;
            yield return Shot("01_classroom_book_closed", new Vector3(0.05f, 1.62f, 0.02f), new Vector3(0.22f, 1.0f, 1.2f), 74f);

            yield return Classroom(parts, model, book);
            yield return BookLanguages(book);

            // pointing at the book
            hands.Right.Position = new Vector3(0.25f, 1.15f, 0.3f);
            hands.Right.PointAt(book.PointTarget.bounds.center);
            yield return Wait(0.6f);
            Check(book.Highlighted, "ray on the book lights it up");
            var prompt = FindObjectsByType<UIPanel>().FirstOrDefault(p => p.PanelId == "AtlasBookPrompt");
            Check(prompt != null && prompt.IsOpen, "ray on the book shows the open button");
            var pg = prompt.GetComponent<CanvasGroup>();
            log.AppendLine($"prompt at {prompt.transform.position} scale {prompt.transform.lossyScale.x} alpha {pg.alpha} active {prompt.gameObject.activeInHierarchy}, book {book.transform.position}");
            yield return Shot("02_book_hover", new Vector3(0.12f, 1.55f, 0.15f), book.transform.position + Vector3.up * 0.15f, 50f);
            hands.Right.Trigger = true;
            yield return null;
            hands.Right.Trigger = false;
            Check(atlas.State == AtlasState.Opening, "trigger on the book opens it");
            yield return Wait(0.62f);
            yield return Shot("03_book_opening", new Vector3(0.12f, 1.55f, 0.15f), book.transform.position + Vector3.up * 0.1f, 50f);
            yield return Until(() => book.Openness >= 1f);
            yield return Shot("04_book_open", new Vector3(0.12f, 1.55f, 0.15f), book.transform.position + Vector3.up * 0.1f, 50f);
            yield return Until(() => atlas.State == AtlasState.Atlas);
            Check(atlas.State == AtlasState.Atlas, "atlas opened");
            yield return Wait(1f);

            hands.Right.Rotation = Quaternion.Euler(80f, 0f, 0f);
            var explorer = atlas.Session.Controller;
            Check(model.Owner == AnatomyModelOwner.Atlas && !model.GetComponentInChildren<AnatomyModelViewer>().enabled && !model.GetComponentInChildren<TwoHandZoom>().enabled, "atlas owns the model, classroom viewer and zoom rest");
            Check(VisibleModels() == 1, "still one anatomy model");
            Check(!controls.IsOpen, "classroom panel closed");
            Check(book.Openness >= 1f, "book stays open");
            Check((origin.position, origin.rotation) == originPose, "the user was not moved");
            var size = atlas.Presenter.Current;
            Check(Mathf.Abs(size.Size - atlas.Presenter.Settings.inspectionSize) < 0.01f, $"model shown at {size.Size:F2} x life size, middle at {size.Center}");
            var materialsBefore = model.Selection.Bindings.Select(b => b.DefaultMaterial.GetColor("_BaseColor")).ToArray();
            yield return Shot("05_atlas_open", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);

            // explorer functions through the same controller the panels use
            explorer.SelectEntry(explorer.Selection.Catalog.GetWhole("OsCoxa_R"));
            Check(explorer.Multi.Items.Count == 1, "selecting a structure");
            atlas.UI.Section = AtlasSection.Layers;
            explorer.SetLayerOpacity("Ligaments", 0.35f);
            explorer.SetLayerVisible("ConnectiveTissue", true);
            yield return Wait(0.8f);
            yield return Shot("06_atlas_selected", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            explorer.IsolateSelected();
            yield return null;
            Check(model.Selection.Bindings.Count(b => b.Renderer.enabled) == 1, "isolate shows only the selected structure");
            explorer.RestorePreviousVisibility();
            explorer.GhostOthers();
            yield return null;
            Check(model.Selection.Bindings.Any(b => b.AlphaOverride > 0f && b.AlphaOverride < 0.5f), "others transparent");
            explorer.RestorePreviousVisibility();
            explorer.HideSelected();
            yield return null;
            int hidden = explorer.View.Hidden.Count;
            explorer.Undo();
            Check(hidden == 1 && explorer.View.Hidden.Count == 0, "hide and undo");
            explorer.Redo();
            Check(explorer.View.Hidden.Count == 1, "redo");
            explorer.Undo();
            foreach (var preset in explorer.Config.presets) Check(explorer.ApplyPreset(preset.id), "view preset " + preset.id);
            explorer.ExitPelvimetry();
            explorer.ApplyPreset("bones_muscles");
            foreach (var s in new[] { AtlasSection.Views, AtlasSection.Structures, AtlasSection.Assembly })
            {
                atlas.UI.Section = s;
                yield return Wait(0.5f);
                yield return Shot("07_section_" + s, Eyes, Eyes + new Vector3(-0.25f, -0.2f, 1f), 88f);
            }
            foreach (AnatomyLanguage language in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                explorer.SetLanguage(language);
                yield return Wait(0.2f);
                Check(TextsFit(out string bad), $"{language}: panel texts fit {bad}");
            }
            atlas.UI.Section = AtlasSection.None;
            atlas.UI.Tray = AtlasTray.Credits;
            yield return Wait(0.4f);
            Check(ShownTexts().Any(t => t.Contains("CC BY-NC-SA")), "model credits and licences can be opened");
            yield return Shot("07_credits", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            atlas.UI.Tray = AtlasTray.None;
            yield return LearnerTexts(explorer);
            explorer.SetLanguage(AnatomyLanguage.Turkish);
            explorer.SelectConcept(explorer.BuildTree("muscles")[0].Concept.conceptId);
            atlas.UI.Tray = AtlasTray.View;
            yield return Wait(0.5f);
            yield return Shot("08_turkish_view_tray", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            atlas.UI.Tray = AtlasTray.Settings;
            explorer.SetMode(ExplorerMode.Atlas);
            explorer.SetSelectionLevel(SelectionLevel.Region);
            yield return Wait(0.5f);
            yield return Shot("09_atlas_mode_settings", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            explorer.ShowAllLandmarks(true);
            int landmarks = FindObjectsByType<LandmarkMarker>().Count(m => m.IsShown);
            log.AppendLine($"landmarks shown: {landmarks}");
            explorer.ShowAllLandmarks(false);
            atlas.UI.Tray = AtlasTray.None;
            explorer.SetMode(ExplorerMode.Learning);
            explorer.SetSelectionLevel(SelectionLevel.WholeBone);
            explorer.ClearSelection();

            // pointing and selecting
            yield return Wait(0.6f);
            Check(PointAtModel(hands.Right), "a hand can point at the model");
            yield return Wait(0.3f);
            Check(explorer.Selection.Hovered != null, "pointing names a structure: " + explorer.Selection.Hovered?.GetName(AnatomyLanguage.English));
            hands.Right.Trigger = true;
            yield return null;
            hands.Right.Trigger = false;
            yield return null;
            Check(explorer.Multi.Items.Count == 1, "trigger selects it");
            explorer.ClearSelection();
            hands.Right.OverUI = true;
            yield return Wait(0.3f);
            Check(explorer.Selection.Hovered == null, "a panel in front takes the ray");
            hands.Right.OverUI = false;

            yield return RoomForTheModel(explorer, model);
            yield return HiddenPanels(explorer, model);
            explorer.SetLabelMode(LabelMode.Basic);
            atlas.UI.Section = AtlasSection.Layers;
            yield return Wait(1f);
            int basic = FindAnyObjectByType<AtlasLabels>().VisibleCount;
            Check(basic > 2 && LabelsFree(basic, out _), $"basic labels ({basic}) don't cover each other or a panel");
            yield return Steady("in the basic view");
            yield return Shot("24_basic_labels", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            // a slow turn: labels follow without jumping
            var start = atlas.Presenter.Current;
            var labelled = FindAnyObjectByType<AtlasLabels>();
            var last = new Dictionary<RectTransform, Vector3>();
            float jump = 0f;
            for (int i = 0; i < 120; i++)
            {
                atlas.Presenter.Place(new AnatomyModelPresenter.Placement { Center = start.Center, Rotation = Quaternion.Euler(0f, i * 0.25f, 0f) * start.Rotation, Size = start.Size });
                yield return null;
                foreach (var r in labelled.Shown)
                {
                    if (last.TryGetValue(r, out var was)) jump = Mathf.Max(jump, Vector3.Distance(was, r.position) / Mathf.Max(Time.unscaledDeltaTime, 1f / 90f));
                    last[r] = r.position;
                }
                foreach (var old in last.Keys.Where(k => !k.gameObject.activeSelf).ToList()) last.Remove(old);
            }
            log.AppendLine($"fastest label while turning: {jump:F2} m/s");
            atlas.Presenter.Place(start);
            explorer.SetLabelMode(LabelMode.Selected);
            atlas.UI.Section = AtlasSection.None;
            yield return Measurements(explorer, model);
            yield return WholeModel(explorer, model);
            yield return SingleParts(explorer, parts, model);

            var after = model.Selection.Bindings.Select(b => b.DefaultMaterial.GetColor("_BaseColor")).ToArray();
            Check(materialsBefore.SequenceEqual(after), "anatomy materials unchanged");

            // closing, and again several times
            atlas.Close();
            yield return Until(() => atlas.State == AtlasState.Classroom);
            yield return Wait(1.2f);
            CheckRestored(classroom, "after closing");
            Check(controls.IsOpen, "classroom panel open again");
            Check(book.Openness <= 0f, "book closed");
            Check(FindAnyObjectByType<RoomDimmer>().Brightness >= 1f, "room at full brightness");
            yield return Shot("20_classroom_again", new Vector3(0.05f, 1.62f, 0.02f), new Vector3(0.22f, 1.0f, 1.2f), 74f);
            var selection = AnatomySelection.Instance;
            selection.Select("sacrum");
            yield return Wait(0.4f);
            Check(selection.SelectedId == "sacrum" && FindObjectsByType<UIPanel>().Any(p => p.name == "Lab_Info" && p.IsOpen), "classroom selection and info card work");
            selection.ClearSelection();
            yield return Wait(0.4f);
            for (int i = 0; i < 3; i++)
            {
                atlas.Open();
                if (i == 1) { yield return Wait(0.3f); atlas.Close(); } // closed while still opening
                else yield return Until(() => atlas.State == AtlasState.Atlas);
                if (i == 2) { atlas.SetDisassembling(true); parts.SpreadParts(); yield return Wait(0.3f); } // closed with parts out
                atlas.Close();
                yield return Until(() => atlas.State == AtlasState.Classroom, 20f);
                yield return Wait(1f);
                CheckRestored(classroom, $"open/close {i + 1}");
                Check(parts.IsAligned, $"open/close {i + 1}: all parts in place");
            }
            Check(VisibleModels() == 1, "one anatomy model at the end");
        }

        // ------------------------------------------------------------------ without the education package

        IEnumerator RunNamesOnly()
        {
            var classroom = Capture();
            atlas.Session.ForgetDescriptions();
            Check(!atlas.Session.HasDescriptions, "no education catalog");
            atlas.Open();
            yield return Until(() => atlas.State == AtlasState.Atlas);
            Check(atlas.State == AtlasState.Atlas, "the atlas opens without it");
            var explorer = atlas.Session.Controller;
            var whole = atlas.Model.Selection.Bindings.Select(b => explorer.Selection.Catalog.GetWhole(b.StructureId)).Where(e => e != null).ToList();
            log.AppendLine($"{atlas.Model.Selection.Bindings.Count} meshes, {explorer.Education.concepts.Count} structures from the model's own data, model {atlas.Model.Selection.transform.root.name}");
            Check(whole.All(e => explorer.ConceptOf(e) != null && explorer.ConceptOf(e).name.Get(AnatomyLanguage.English).Length > 0), "every mesh has a named structure");
            Check(explorer.Education.concepts.All(c => !c.hasInfoText && !c.hasDefinition && !c.hasLocation && !c.hasFunction), "no description is made up");
            foreach (var category in explorer.Config.sections.Where(s => s != "pelvimetry"))
                log.AppendLine($"list {category}: {explorer.BuildTree(category).Count} entries");
            Check(explorer.BuildTree("bones").Count > 0, "structures are listed");
            explorer.SelectEntry(whole[0]);
            foreach (var section in new[] { AtlasSection.Layers, AtlasSection.Views, AtlasSection.Structures, AtlasSection.Pelvimetry, AtlasSection.Assembly })
            {
                atlas.UI.Section = section;
                explorer.SelectEntry(whole[0]);
                yield return Wait(0.3f);
            }
            foreach (AnatomyLanguage language in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                explorer.SetLanguage(language);
                yield return Wait(0.2f);
                Check(TextsFit(out string bad), $"{language}: panel texts fit {bad}");
            }
            explorer.SetLanguage(AnatomyLanguage.Turkish);
            atlas.UI.Section = AtlasSection.Structures;
            yield return Wait(0.5f);
            yield return Shot("30_names_only", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            explorer.IsolateSelected();
            yield return null;
            Check(atlas.Model.Selection.Bindings.Count(b => b.Renderer.enabled) == 1, "isolate works");
            explorer.ShowAll();
            Check(atlas.SetDisassembling(true), "parts can be taken");
            atlas.Close();
            yield return Until(() => atlas.State == AtlasState.Classroom);
            yield return Wait(1f);
            CheckRestored(classroom, "after closing");
        }

        IEnumerable<string> ShownTexts() => atlas.UI.GetComponentsInChildren<TMPro.TMP_Text>().Select(t => t.text);

        // Working notes of the data: never in the panels, in any language.
        static readonly System.Text.RegularExpressions.Regex Internal = new System.Text.RegularExpressions.Regex(
            @"draft|taslak|rascunho|expert review|uzman onay|revisão especializada|course material pages|ders materyali sayfa|ESEP|\b[IVX]+:\d|Parte I|pending|concept_id|proposed|unverified|registered|TODO|translation",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        IEnumerator LearnerTexts(ExplorerV34Controller explorer)
        {
            var found = new HashSet<string>();
            int cards = 0;
            var ids = explorer.Education.concepts.Where(c => AnatomyEducationCatalog.IsLearningItem(c)).ToList();
            foreach (AnatomyLanguage language in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                explorer.SetLanguage(language);
                foreach (var concept in ids)
                {
                    var entry = explorer.ResolveConcept(concept, null);
                    if (entry != null) explorer.SelectEntry(entry); else atlas.UI.ShowInfo(concept);
                    yield return null;
                    yield return null;
                    cards++;
                    foreach (var text in ShownTexts().Where(t => Internal.IsMatch(t))) found.Add(text);
                }
                atlas.UI.Section = AtlasSection.Pelvimetry;
                foreach (var state in explorer.Pelvimetry.States)
                {
                    explorer.ShowMeasurement(state.Record.id);
                    yield return null;
                    yield return null;
                    foreach (var text in ShownTexts().Where(t => Internal.IsMatch(t))) found.Add(text);
                }
                atlas.UI.Section = AtlasSection.None;
            }
            explorer.SetLanguage(AnatomyLanguage.Turkish);
            explorer.SelectConcept("sacrum");
            yield return Wait(0.4f);
            var clinical = AnatomyDatabase.Current.structures.First(x => x.Id == "sacrum").clinicalRelevance.tr;
            Check(ShownTexts().Contains(clinical), "the classroom's clinical text is reused on the atlas card");
            var contour = FindAnyObjectByType<AtlasSelectionOutline>();
            Check(contour.Count == 1, $"one contour for the selection ({contour.Triangles} triangles)");
            foreach (var id in new[] { "hip_bone", "levator_ani" })
            {
                explorer.SelectConcept(id);
                yield return null;
                log.AppendLine($"contour {id}: {contour.Count} meshes, {contour.Triangles} triangles");
            }
            explorer.SelectConcept("sacrum");
            yield return Wait(0.3f);
            yield return Shot("07_card_sacrum_tr", Eyes, Eyes + new Vector3(0.3f, -0.15f, 1f), 60f);
            explorer.SelectConcept("iliococcygeus", "L");
            explorer.SetLanguage(AnatomyLanguage.Portuguese);
            yield return Wait(0.4f);
            yield return Shot("08_card_muscle_pt", Eyes, Eyes + new Vector3(0.3f, -0.15f, 1f), 60f);
            Check(explorer.SelectConcept("hip_bone", "R"), "one side of a paired bone can be chosen");
            explorer.SetLanguage(AnatomyLanguage.Latin);
            yield return Wait(0.4f);
            var latinPages = FindAnyObjectByType<AtlasBookPages>().Texts.ToList();
            Check(latinPages.Contains("Os coxae") && latinPages.Contains("Ossa") && !latinPages.Any(t => Internal.IsMatch(t)), "book in Latin: names in Latin, the text in English");
            yield return Shot("25_book_pages_LA", atlas.Book.transform.position + new Vector3(-0.12f, 0.55f, -0.25f), atlas.Book.transform.position + Vector3.up * 0.1f, 46f);
            yield return Shot("08_card_hip_la", Eyes, Eyes + new Vector3(0.3f, -0.15f, 1f), 60f);
            explorer.SetLanguage(AnatomyLanguage.Turkish);
            Check(found.Count == 0, $"no review states, course pages or ids in {cards} cards {string.Join(" / ", found.Take(6))}");
            explorer.ClearSelection();
        }

        bool PointAtModel(Hand hand)
        {
            hand.Position = new Vector3(0.25f, 1.2f, 0.4f);
            foreach (var b in atlas.Model.Selection.Bindings)
            {
                if (!b.Renderer.enabled || !b.Collider.enabled) continue;
                hand.PointAt(b.Collider.bounds.center);
                if (Physics.Raycast(hand.Aim, out var hit, 5f) && hit.collider.TryGetComponent<RegionMeshBinding>(out _)) return true;
            }
            return false;
        }

        bool TextsFit(out string bad)
        {
            var list = new List<string>();
            foreach (var text in atlas.UI.GetComponentsInChildren<TMPro.TMP_Text>())
                if (text.isTextTruncated && !string.IsNullOrEmpty(text.text)) list.Add(text.text);
            bad = list.Count > 0 ? "(cut: " + string.Join(" / ", list.Distinct().Take(5)) + ")" : "";
            return list.Count == 0;
        }

        // ------------------------------------------------------------------ panels and a large model

        /// <summary>Panels the model covers: a part is in the same direction and nearer than the panel.</summary>
        List<string> Covered(SharedAnatomyModel model)
        {
            var sight = new AtlasSight(atlas.UI.Eyes, atlas.UI.Facing);
            var found = new List<string>();
            foreach (var panel in atlas.UI.Panels)
            {
                if (!panel.IsShown) continue;
                var area = sight.Area(panel.Root);
                float distance = Vector3.Distance(panel.Root.position, atlas.UI.Eyes);
                foreach (var b in model.Selection.Bindings)
                {
                    if (!b.Renderer.enabled || !sight.Area(b.Renderer.bounds, out float nearest).Overlaps(area) || nearest >= distance - 0.005f) continue;
                    // Boxes are generous: only a real surface in front counts.
                    for (float x = 0.05f; x < 1f; x += 0.1f)
                        for (float y = 0.1f; y < 1f; y += 0.2f)
                        {
                            var ray = new Ray(atlas.UI.Eyes, sight.Direction(new Vector2(Mathf.Lerp(area.xMin, area.xMax, x), Mathf.Lerp(area.yMin, area.yMax, y))));
                            if (b.Collider.Raycast(ray, out var hit, 5f) && hit.distance < distance - 0.01f && !found.Contains(panel.Id)) found.Add(panel.Id);
                        }
                }
            }
            return found;
        }

        // ------------------------------------------------------------------ the room with the book closed

        IEnumerator Classroom(ModularAnatomyController parts, SharedAnatomyModel model, AtlasBook book)
        {
            var home = Capture();
            var buttons = FindAnyObjectByType<ModularControlButtons>();
            Check(buttons != null && buttons.gameObject.activeInHierarchy, "classroom: the panel has the buttons for taking the model apart");
            var toggle = buttons.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == "ModularToggle");
            yield return Shot("26_classroom_panel", new Vector3(0.05f, 1.62f, 0.02f), new Vector3(-0.35f, 1.15f, 1.2f), 60f);
            toggle.onClick.Invoke();
            yield return null;
            var part = parts.GetPart("OsCoxa_R");
            Check(parts.Separated && part.Grab != null && part.Grab.enabled, "classroom: taken apart, parts can be held");
            var hand = new GameObject("TestHand").AddComponent<TestInteractor>();
            yield return null;
            hand.transform.position = part.Binding.Renderer.bounds.center;
            hand.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)part.Grab);
            yield return null;
            hand.transform.position += Vector3.up * 0.3f;
            yield return Wait(0.2f);
            hand.EndManualInteraction();
            yield return Wait(0.2f);
            Check(!part.IsHome && parts.DetachedCount == 1, "classroom: a held part follows the hand and stays out");
            var selection = AnatomySelection.Instance;
            selection.Select("ilium");
            yield return Wait(0.3f);
            Check(selection.SelectedId == "ilium" && FindObjectsByType<UIPanel>().Any(p => p.name == "Lab_Info" && p.IsOpen), "classroom: selecting and info card work with a part out");
            selection.ClearSelection();
            // opening the book with a part still out
            atlas.Open();
            yield return Until(() => atlas.State == AtlasState.Atlas);
            Check(parts.IsAligned && !parts.Separated, "opening the book puts the model together first");
            atlas.Close();
            yield return Until(() => atlas.State == AtlasState.Classroom);
            yield return Wait(1.2f);
            CheckRestored(home, "classroom after a book opened with a part out");
            toggle.onClick.Invoke();
            Check(parts.Separated, "classroom: taking apart works again after the atlas");
            toggle.onClick.Invoke();
            Check(!parts.Separated && parts.IsAligned && model.GetComponentInChildren<TwoHandZoom>().enabled, "classroom: put together, two-hand zoom is back");
            Destroy(hand.gameObject);
        }

        IEnumerator BookLanguages(AtlasBook book)
        {
            var pages = FindAnyObjectByType<AtlasBookPages>();
            var station = book.gameObject;
            var data = atlas.Session.CatalogFor(atlas.Model);
            var usual = PelVREvents.CurrentLang;
            foreach (var lang in new[] { Lang.TR, Lang.PT, Lang.EN })
            {
                PelVREvents.SetLanguage(lang);
                yield return null;
                var language = AtlasExplorerSession.ToExplorer(lang);
                var texts = pages.Texts.ToList();
                Check(texts.Contains(data.Get("hip_bone").name.Get(language)) && texts.Contains(data.Get("hip_bone").definition.Get(language)) && texts.Contains(AtlasStrings.Get("book_subtitle", lang)),
                    $"book in {lang}: cover and pages");
                book.SetOpenness(0f);
                yield return Shot($"25_book_cover_{lang}", book.transform.position + new Vector3(-0.12f, 0.55f, -0.25f), book.transform.position + Vector3.up * 0.1f, 46f);
                book.SetOpenness(1f);
                yield return Shot($"25_book_pages_{lang}", book.transform.position + new Vector3(-0.12f, 0.55f, -0.25f), book.transform.position + Vector3.up * 0.1f, 46f);
                book.SetOpenness(0f);
            }
            log.AppendLine($"book letters {pages.Letters}, mesh vertices {pages.GetComponentsInChildren<TMPro.TextMeshPro>(true).Sum(t => t.mesh != null ? t.mesh.vertexCount : 0)}");
            int drawings = pages.Drawings;
            yield return Wait(0.3f);
            Check(pages.Drawings == drawings && book.gameObject == station, "the pages are drawn once per language, the book stays the same object");
            PelVREvents.SetLanguage(usual);
        }

        bool LabelsFree(int expected, out string clash)
        {
            var sight = new AtlasSight(Camera.main.transform.position, atlas.UI.Facing);
            var labels = FindAnyObjectByType<AtlasLabels>().Shown.Select(r => (name: r.GetComponentInChildren<TMPro.TMP_Text>().text, area: sight.Area(r))).ToList();
            var others = atlas.UI.Panels.Where(p => p.IsShown).Select(p => (name: p.Id, area: sight.Area(p.Root))).ToList();
            var found = new List<string>();
            for (int i = 0; i < labels.Count; i++)
                foreach (var other in labels.Skip(i + 1).Concat(others))
                    if (labels[i].area.Overlaps(other.area)) found.Add(labels[i].name + " / " + other.name);
            clash = $"({labels.Count} labels) {string.Join(", ", found)}";
            return labels.Count == expected && found.Count == 0;
        }

        /// <summary>With nothing moving, no label moves.</summary>
        IEnumerator Steady(string when)
        {
            yield return Wait(0.8f);
            var labels = FindAnyObjectByType<AtlasLabels>();
            var before = labels.Shown.Select(r => r.position).ToArray();
            float most = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                most = Mathf.Max(most, labels.Shown.Select((r, k) => Vector3.Distance(r.position, before[k])).DefaultIfEmpty(0f).Max());
            }
            Check(most < 0.001f, $"labels are steady {when} (moved {most * 1000f:F2} mm)");
        }

        IEnumerator RoomForTheModel(ExplorerV34Controller explorer, SharedAnatomyModel model)
        {
            var place = atlas.Presenter.Current;
            explorer.SelectEntry(explorer.Selection.Catalog.GetWhole("OsCoxa_R"));
            atlas.UI.Section = AtlasSection.Layers;
            yield return Wait(0.6f);
            var bar = atlas.UI.Panel<AtlasTopBar>();
            Vector3 home = bar.Root.position;
            Check(!atlas.UI.Compact && Covered(model).Count == 0, "normal size: large panels, none covered");
            foreach (float size in new[] { 3.4f, 5f })
            {
                atlas.Presenter.Place(new AnatomyModelPresenter.Placement { Center = place.Center + Vector3.up * 0.05f, Rotation = place.Rotation, Size = size });
                yield return Wait(2.2f);
                var covered = Covered(model);
                Check(covered.Count == 0, $"model at {size} x: no panel covered {string.Join(", ", covered)}");
                Check(Mathf.Abs(atlas.Presenter.Current.Size - size) < 0.001f, $"model at {size} x: its size is not limited");
                yield return Shot("21_large_model_" + size.ToString("0", System.Globalization.CultureInfo.InvariantCulture), Eyes, Eyes + new Vector3(0f, -0.15f, 1f), 88f);
            }
            log.AppendLine($"small panels at 5 x: {atlas.UI.Compact}");
            Check(bar.IsShown && ShownTexts().Contains(atlas.UI.Text("close_book")) && atlas.UI.Compact && ShownTexts().Contains(atlas.UI.Text("reset_view")), "reset view and close book stay within reach");
            atlas.UI.ResetView();
            yield return Wait(3f);
            Check(!atlas.UI.Compact && Vector3.Distance(bar.Root.position, home) < 0.01f, "after reset the panels are back in their places");
            atlas.UI.SmallPanels = true;
            yield return Wait(0.5f);
            yield return Shot("22_small_panels", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            atlas.UI.SmallPanels = false;
            atlas.UI.Section = AtlasSection.None;
            explorer.ClearSelection();
        }

        IEnumerator HiddenPanels(ExplorerV34Controller explorer, SharedAnatomyModel model)
        {
            explorer.SelectConcept("sacrum");
            explorer.SetLayerOpacity("Muscles", 0.5f);
            atlas.UI.Section = AtlasSection.Assembly;
            atlas.SetDisassembling(true);
            yield return Wait(0.5f);
            string Now() => $"{atlas.UI.Section} {atlas.UI.Tray} {atlas.UI.CardOpen} {explorer.Multi.Primary?.Key} {explorer.View.GetLayer("Muscles").opacity} {atlas.Disassembling} {atlas.Presenter.Current.Center} {atlas.Presenter.Current.Size} {explorer.Mode} {explorer.Selection.Level}";
            string before = Now();
            var toggle = FindAnyObjectByType<AtlasPanelSwitch>().Action;
            Check(toggle.enabled, "the panel button listens while the atlas is open");
            var shared = UnityEngine.InputSystem.InputSystem.ListEnabledActions().Where(a => a != toggle && a.actionMap?.name != "Player" && a.name != "Haptic Device" // Unity's template map, which nothing reads, and an output
                && a.controls.Any(c => c is UnityEngine.InputSystem.Controls.ButtonControl && toggle.controls.Contains(c))).Select(a => a.actionMap?.name + "/" + a.name).ToList();
            Check(shared.Count == 0, $"no other action uses its buttons ({toggle.controls.Count} found) {string.Join(", ", shared)}");
            if (toggle.controls.Count > 0) yield return Press(toggle.controls[0]);
            else atlas.UI.PanelsHidden = true;
            Check(atlas.UI.PanelsHidden, "one press hides the panels");
            yield return Wait(0.5f);
            Check(atlas.UI.Panels.Where(p => p.IsShown).All(p => p is AtlasHint), "all panels are gone, only the note is there");
            yield return Shot("23_panels_hidden", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            yield return Wait(atlas.UI.Kit.hintSeconds + 0.5f);
            Check(!atlas.UI.Panels.Any(p => p.IsShown), "the note goes away by itself");
            if (toggle.controls.Count > 0) yield return Press(toggle.controls[0]);
            else atlas.UI.PanelsHidden = false;
            yield return Wait(0.5f);
            Check(!atlas.UI.PanelsHidden && Now() == before, "panels, section, selection, layers, grip mode and model are as before");
            atlas.SetDisassembling(false);
            explorer.SetLayerOpacity("Muscles", 1f);
            atlas.UI.Section = AtlasSection.None;
            explorer.ClearSelection();
            yield return Wait(0.3f);
        }

        static IEnumerator Press(UnityEngine.InputSystem.InputControl button)
        {
            foreach (float value in new[] { 1f, 0f })
            {
                using (UnityEngine.InputSystem.LowLevel.StateEvent.From(button.device, out var state))
                {
                    UnityEngine.InputSystem.InputControlExtensions.WriteValueIntoEvent((UnityEngine.InputSystem.InputControl<float>)button, value, state);
                    UnityEngine.InputSystem.InputSystem.QueueEvent(state);
                }
                yield return null;
                yield return null;
            }
        }

        // ------------------------------------------------------------------ measuring does not depend on the presentation

        IEnumerator Measurements(ExplorerV34Controller explorer, SharedAnatomyModel model)
        {
            atlas.UI.Section = AtlasSection.Pelvimetry;
            yield return null;
            var supported = explorer.Pelvimetry.States.Where(s => s.Supported).ToList();
            log.AppendLine($"measurements: {supported.Count} of {explorer.Pelvimetry.States.Count} supported");
            Check(supported.Count > 0, "pelvimetry works on the room's model");
            if (supported.Count == 0) yield break;
            explorer.ShowMeasurement(supported[0].Record.id);
            var values = supported.Select(s => s.Value).ToArray();
            log.AppendLine(string.Join("; ", supported.Select(s => $"{s.Record.id} {s.Value:F2}{(s.Record.isAngle ? "deg" : "mm")}")));
            explorer.ApplyMeasurementView();
            yield return Wait(0.8f);
            yield return Shot("10_pelvimetry", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            var p = atlas.Presenter.Current;
            int computed = explorer.Explorer.Measurements.Recalculations;
            for (int i = 1; i <= 20; i++)
            {
                atlas.Presenter.Place(new AnatomyModelPresenter.Placement { Center = p.Center + Vector3.right * 0.01f * i, Rotation = Quaternion.Euler(0f, 9f * i, 5f * i), Size = p.Size + 0.1f * i });
                yield return null;
            }
            Check(explorer.Explorer.Measurements.Recalculations == computed, $"moving the whole model doesn't measure again ({explorer.Explorer.Measurements.Recalculations - computed} times)");
            float worst = 0f;
            foreach (float size in new[] { 0.7f, 5f })
            {
                atlas.Presenter.Place(new AnatomyModelPresenter.Placement { Center = p.Center + Vector3.one * 0.13f, Rotation = Quaternion.Euler(33f, 71f, 12f), Size = size });
                yield return null;
                yield return null;
                explorer.Explorer.Measurements.Recalculate(); // from scratch, not the carried-along values
                for (int i = 0; i < values.Length; i++) worst = Mathf.Max(worst, Mathf.Abs(values[i] - supported[i].Value));
            }
            Check(worst < 0.02f, $"measurements independent of size, position and rotation (largest change {worst:F4})");
            var line = explorer.Pelvimetry.GetComponentsInChildren<LineRenderer>().First(l => l.enabled);
            Check(Vector3.Distance(line.GetPosition(0), supported[0].World[supported[0].Record.isAngle ? 1 : 0]) < 1e-4f, "the drawn line follows the model");
            atlas.Presenter.Place(p);
            atlas.UI.Section = AtlasSection.None;
            yield return null;
            Check(!explorer.Pelvimetry.Active, "leaving the section ends pelvimetry");
            explorer.ResetCamera();
            yield return Wait(0.7f);
        }

        // ------------------------------------------------------------------ holding the whole model

        IEnumerator WholeModel(ExplorerV34Controller explorer, SharedAnatomyModel model)
        {
            var grabber = atlas.Grabber;
            var start = atlas.Presenter.Current;
            var r = hands.Right;
            var l = hands.Left;
            Check(PointAtModel(r), "aim for the grip");
            yield return null;
            r.Grip = true;
            yield return null;
            Check(grabber.HandCount == 1, "grip along the ray holds the whole model");
            Vector3 center = atlas.Presenter.Current.Center;
            Check(Vector3.Distance(center, start.Center) < 0.002f, "no jump when taking hold");
            r.Position += new Vector3(0.05f, 0.04f, 0.03f);
            r.Rotation = Quaternion.AngleAxis(25f, Vector3.up) * r.Rotation;
            r.Trigger = true;
            yield return Wait(0.5f);
            r.Trigger = false;
            Check(Vector3.Distance(atlas.Presenter.Current.Center, center) > 0.03f && Mathf.Abs(Quaternion.Angle(atlas.Presenter.Current.Rotation, start.Rotation) - 25f) < 1f, "moves and turns with the hand");
            Check(explorer.Multi.Items.Count == 0 && explorer.Selection.Hovered == null, "nothing is selected while holding");

            // second hand joins
            l.Position = r.Position + Vector3.left * 0.4f;
            l.PointAt(atlas.Presenter.Current.Center);
            foreach (var b in model.Selection.Bindings)
            {
                if (!b.Collider.enabled) continue;
                l.PointAt(b.Collider.bounds.center);
                if (Physics.Raycast(l.Aim, out var hit, 5f) && hit.collider.TryGetComponent<RegionMeshBinding>(out _)) break;
            }
            var before = atlas.Presenter.Current;
            l.Grip = true;
            yield return null;
            Check(grabber.HandCount == 2, "both hands hold the model");
            Check(Vector3.Distance(atlas.Presenter.Current.Center, before.Center) < 0.003f && Mathf.Abs(atlas.Presenter.Current.Size - before.Size) < 0.01f, "no jump when the second hand joins");
            Vector3 apart = (l.Position - r.Position).normalized;
            l.Position += apart * 0.2f;
            r.Position -= apart * 0.2f;
            yield return Wait(0.6f);
            Check(Mathf.Abs(atlas.Presenter.Current.Size / before.Size - 2f) < 0.03f, $"hands twice as far apart: twice the size ({before.Size:F2} to {atlas.Presenter.Current.Size:F2})");
            Check(Mathf.Approximately(model.transform.localScale.x, model.transform.localScale.y) && Mathf.Approximately(model.transform.localScale.x, model.transform.localScale.z), "uniform scale");
            yield return Shot("11_two_hand_scale", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            l.Position += apart * 3f;
            yield return Wait(0.6f);
            Check(atlas.Presenter.Current.Size <= atlas.Presenter.Settings.maxSize + 0.001f, "largest size kept");
            l.Position = r.Position + apart * 0.06f;
            yield return Wait(0.8f);
            Check(atlas.Presenter.Current.Size < before.Size && atlas.Presenter.Current.Size >= atlas.Presenter.Settings.minSize - 0.001f, $"hands together: smaller, not below the smallest size ({atlas.Presenter.Current.Size:F2})");
            before = atlas.Presenter.Current;
            l.Grip = false;
            yield return null;
            yield return null;
            Check(grabber.HandCount == 1 && Vector3.Distance(atlas.Presenter.Current.Center, before.Center) < 0.004f, "no jump when one hand lets go");
            r.Grip = false;
            yield return null;
            before = atlas.Presenter.Current;
            yield return Wait(0.5f);
            Check(!grabber.IsHolding && Vector3.Distance(atlas.Presenter.Current.Center, before.Center) < 1e-4f, "stays where it was let go");
            Check(model.Parts.IsAligned, "no part moved against the others");
            r.Position = new Vector3(0.3f, 1f, 0f);
            r.Rotation = l.Rotation = Quaternion.Euler(80f, 0f, 0f);
            r.Grip = true;
            yield return null;
            Check(!grabber.IsHolding, "a grip beside the model holds nothing");
            r.Grip = false;
            explorer.ResetCamera();
            yield return Wait(0.8f);
            Check(Vector3.Distance(atlas.Presenter.Current.Center, start.Center) < 0.002f && Mathf.Abs(atlas.Presenter.Current.Size - start.Size) < 0.01f, "reset view brings the model back");
            foreach (AnatomicalView v in Enum.GetValues(typeof(AnatomicalView)))
            {
                explorer.SetCameraView(v);
                yield return Wait(0.7f);
                var space = model.ReferenceSpace;
                Vector3 side = v == AnatomicalView.Anterior ? -space.forward : v == AnatomicalView.Posterior ? space.forward : v == AnatomicalView.Superior ? space.up
                    : v == AnatomicalView.Inferior ? -space.up : v == AnatomicalView.LeftLateral ? space.right : -space.right;
                Check(Vector3.Angle(side, Vector3.back) < 1f, $"view {v} faces the user");
            }
            explorer.ResetCamera();
            yield return Wait(0.7f);
            explorer.SelectEntry(explorer.Selection.Catalog.GetWhole("Sacrum_Coccyx"));
            explorer.Focus();
            yield return Wait(0.8f);
            yield return Shot("12_focus", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            explorer.BackCamera();
            yield return Wait(0.8f);
            Check(Vector3.Distance(atlas.Presenter.Current.Center, start.Center) < 0.002f, "previous view after focus");
            explorer.ClearSelection();
        }

        // ------------------------------------------------------------------ single parts

        IEnumerator SingleParts(ExplorerV34Controller explorer, ModularAnatomyController parts, SharedAnatomyModel model)
        {
            atlas.UI.Section = AtlasSection.Assembly;
            Check(atlas.SetDisassembling(true) && !atlas.Grabber.enabled, "disassemble: the grip takes parts, not the whole model");
            yield return null;
            var a = parts.GetPart("OsCoxa_R");
            var b = parts.GetPart("Femur_Proximal_L") ?? parts.Parts.First(p => p != a && p.Layer == "Bones");
            var managers = FindAnyObjectByType<XRInteractionManager>();
            TestInteractor NewHand(string name)
            {
                var go = new GameObject(name);
                go.transform.position = Eyes;
                return go.AddComponent<TestInteractor>();
            }
            var right = NewHand("TestRight");
            var left = NewHand("TestLeft");
            yield return null;
            Check(a.Grab != null && a.Grab.enabled, "a part can be taken without spreading the model first");
            right.transform.position = a.Binding.Renderer.bounds.center;
            left.transform.position = b.Binding.Renderer.bounds.center;
            right.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)a.Grab);
            left.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)b.Grab);
            yield return null;
            Check(a.IsHeld && b.IsHeld, "each hand holds its own part");
            Vector3 a0 = a.Binding.Renderer.bounds.center, b0 = b.Binding.Renderer.bounds.center;
            var modelPlacement = atlas.Presenter.Current;
            explorer.SetLanguage(AnatomyLanguage.Turkish);
            right.transform.position += new Vector3(-0.22f, 0.12f, -0.12f);
            right.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            left.transform.position += new Vector3(0.22f, 0.10f, -0.10f);
            yield return Wait(0.3f);
            Check(Vector3.Distance(a.Binding.Renderer.bounds.center, a0) > 0.15f && Vector3.Distance(b.Binding.Renderer.bounds.center, b0) > 0.15f, "both follow their hands");
            Check(Mathf.Abs(atlas.Presenter.Current.Size - modelPlacement.Size) < 1e-4f && parts.DetachedCount == 2, "the rest of the model keeps its size and place");
            yield return Wait(0.6f);
            Check(LabelsFree(2, out string clash), "two held parts: two labels, clear of each other and of the panels " + clash);
            yield return Steady("while the parts are held");
            yield return Shot("13_two_parts_held", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);
            Vector3 stay = b.Binding.Renderer.bounds.center;
            right.EndManualInteraction();
            yield return Wait(0.3f);
            Check(!a.IsHeld && b.IsHeld && Vector3.Distance(b.Binding.Renderer.bounds.center, stay) < 1e-3f, "letting go of one part leaves the other in the hand");
            Check(!a.IsHome, "a part let go far away stays there");
            right.transform.position = b.Binding.Renderer.bounds.center;
            right.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)b.Grab);
            yield return null;
            Check(b.Grab.interactorsSelecting.Count == 1, "one part is never held by both hands at once");
            right.EndManualInteraction(); // the left hand lost the part to the right one
            yield return null;
            Check(parts.LastPart == b, "last part is known");

            // the whole model moves with its loose parts; places are found again afterwards
            atlas.SetDisassembling(false);
            yield return null;
            Check(parts.DetachedCount == 2 && atlas.Grabber.enabled && a.Grab.enabled == false, "back to explore: loose parts stay where they are");
            Vector3 local = model.ReferenceSpace.InverseTransformPoint(a.transform.position);
            atlas.Presenter.Place(new AnatomyModelPresenter.Placement { Center = modelPlacement.Center + Vector3.up * 0.05f, Rotation = Quaternion.Euler(0f, 40f, 10f) * modelPlacement.Rotation, Size = modelPlacement.Size * 1.3f });
            yield return null;
            Check(Vector3.Distance(local, model.ReferenceSpace.InverseTransformPoint(a.transform.position)) < 1e-4f, "loose parts move with the model");
            parts.ResetLastPart();
            yield return Wait(0.6f);
            Check(b.IsHome && !a.IsHome && parts.LastPart == a, "restore last part");
            parts.ResetAll();
            yield return Wait(0.6f);
            Check(parts.IsAligned && parts.DetachedCount == 0, "restore all parts, exactly, after moving, turning and scaling the model");

            // snapping: near its own place only
            atlas.SetDisassembling(true);
            yield return null;
            bool fitted = false;
            void OnFitted(AnatomyPart p) => fitted |= p == a;
            parts.Fitted += OnFitted;
            right.transform.SetPositionAndRotation(a.Binding.Renderer.bounds.center, Quaternion.identity);
            right.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)a.Grab);
            yield return null;
            right.transform.position += Vector3.right * 0.02f;
            right.transform.rotation = Quaternion.Euler(0f, 8f, 0f);
            yield return Wait(0.2f);
            right.EndManualInteraction();
            yield return Wait(0.6f);
            Check(fitted && a.IsHome, "a part let go near its place snaps in");
            right.transform.SetPositionAndRotation(a.Binding.Renderer.bounds.center, Quaternion.identity);
            right.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)a.Grab);
            yield return null;
            right.transform.position = b.Binding.Renderer.bounds.center; // over another part's place
            yield return Wait(0.2f);
            right.EndManualInteraction();
            yield return Wait(0.5f);
            Check(!a.IsHome, "a part does not snap into another part's place");
            parts.Fitted -= OnFitted;
            parts.ResetAll();
            yield return Wait(0.6f);
            explorer.ResetCamera();
            yield return Wait(0.6f);
            parts.SpreadParts();
            yield return Wait(1f);
            log.AppendLine($"spread: {parts.DetachedCount} detached");
            yield return Shot("14_spread", Eyes, Eyes + new Vector3(0f, -0.23f, 1f), 88f);

            // measuring puts the model together first
            atlas.UI.Section = AtlasSection.Pelvimetry;
            yield return null;
            yield return null;
            Check(parts.IsAligned && !atlas.Disassembling, "pelvimetry puts the model together and ends disassembling");
            atlas.UI.Section = AtlasSection.None;
            explorer.ApplyPreset("bones_muscles");
            yield return null;
            Destroy(right.gameObject);
            Destroy(left.gameObject);
        }
    }
}
#endif
