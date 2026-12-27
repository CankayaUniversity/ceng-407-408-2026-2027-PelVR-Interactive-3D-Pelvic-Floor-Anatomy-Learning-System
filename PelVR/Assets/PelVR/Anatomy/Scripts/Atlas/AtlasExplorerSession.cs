using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Modular;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Connects the V3.4 explorer services to the room's anatomy model. The services are the desktop explorer's own, on an object
    /// that is inactive while the book is closed; no second model, database or selection exists.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasExplorerSession : MonoBehaviour
    {
        [Header("Explorer services (on an object that starts inactive)")]
        [SerializeField] ExplorerV34Controller controller;
        [SerializeField] BoneAnatomyExplorer explorer;
        [SerializeField] AnatomyMeasurementSystem measurements;
        [SerializeField] AnatomyViewStateService viewState;
        [SerializeField] AnatomyMultiSelection multi;
        [SerializeField] AnatomyFocusService focus;
        [SerializeField] AnatomyLabelService labels;
        [SerializeField] PelvimetryTool pelvimetry;
        [SerializeField] PelvimetryAlignmentGuard guard;

        [Header("Data and materials")]
        [Tooltip("Interface texts, layers and view presets. Shared through Git, without any description of a structure.")]
        [SerializeField] AnatomyEducationCatalog core;
        [Tooltip("Education_v1: the descriptions. It comes with the team's explorer package and may be missing; everything else works without it.")]
        [SerializeField] AnatomyEducationCatalog education;
        [SerializeField] Material transparentMaterial;
        [SerializeField] Material overlayMaterial;
        [SerializeField] Material markerMaterial;
        [Tooltip("Offer only the opacity steps meant for Quest instead of a continuous slider.")]
        [SerializeField] bool questOpacitySteps;

        bool bound;

        public ExplorerV34Controller Controller => controller;
        /// <summary>False when the education package is not on this computer: names and tools only.</summary>
        public bool HasDescriptions => education != null;
#if UNITY_EDITOR
        /// <summary>For tests: behaves as on a computer without the education package. Before the first opening only.</summary>
        public void ForgetDescriptions() => education = null;
#endif

        public void Configure(GameObject services, AnatomyEducationCatalog coreCatalog, AnatomyEducationCatalog catalog, Material transparent, Material overlay, Material marker)
        {
            controller = services.GetComponent<ExplorerV34Controller>();
            explorer = services.GetComponent<BoneAnatomyExplorer>();
            measurements = services.GetComponent<AnatomyMeasurementSystem>();
            viewState = services.GetComponent<AnatomyViewStateService>();
            multi = services.GetComponent<AnatomyMultiSelection>();
            focus = services.GetComponent<AnatomyFocusService>();
            labels = services.GetComponent<AnatomyLabelService>();
            pelvimetry = services.GetComponent<PelvimetryTool>();
            guard = services.GetComponent<PelvimetryAlignmentGuard>();
            core = coreCatalog; education = catalog; transparentMaterial = transparent; overlayMaterial = overlay; markerMaterial = marker;
        }

        /// <summary>The education package, or names and layers only where it is missing.</summary>
        public AnatomyEducationCatalog CatalogFor(SharedAnatomyModel model)
        {
            if (education != null) return education;
            if (namesOnly != null) return namesOnly;
            model.Selection.Initialize();
            return namesOnly = AnatomyCatalogFallback.Build(core, model.Selection.Catalog);
        }

        AnatomyEducationCatalog namesOnly;

        void Bind(SharedAnatomyModel model, IAnatomyViewRig rig)
        {
            if (bound) return;
            bound = true;
            var selection = model.Selection;
            var catalog = CatalogFor(model);
            explorer.Configure(selection, null, measurements, null);
            measurements.Configure(selection, model.ReferenceSpace, overlayMaterial);
            viewState.Configure(selection, transparentMaterial);
            multi.Configure(selection);
            focus.Configure(selection, multi, viewState, null, model.ReferenceSpace);
            labels.Configure(selection, multi, catalog);
            pelvimetry.Configure(measurements, overlayMaterial);
            controller.Configure(explorer, catalog, viewState, multi, focus, labels, pelvimetry, markerMaterial);
            guard.Configure(model.Parts, measurements, pelvimetry);
            controller.ViewRig = rig;
            pelvimetry.ScaleWithModel = true;
            viewState.ConstrainedOpacity = questOpacitySteps;
        }

        /// <summary>Starts with the explorer's default view. The model must belong to the atlas already.</summary>
        public void Begin(SharedAnatomyModel model, IAnatomyViewRig rig)
        {
            Bind(model, rig);
            ExplorerLanguage.Current = ToExplorer(PelVREvents.CurrentLang);
            controller.gameObject.SetActive(true);
            controller.ApplyDefaultView();
            controller.LanguageChanged += OnLanguageChanged;
        }

        /// <summary>Clears selection, tools and overlays before the model goes back to the classroom.</summary>
        public void End()
        {
            if (!bound || !controller.gameObject.activeSelf) return;
            controller.LanguageChanged -= OnLanguageChanged;
            controller.ExitPelvimetry();
            controller.ClearSelection();
            controller.SetMultiSelect(false);
            if (controller.AllLandmarksShown) controller.ShowAllLandmarks(false);
            controller.FocusService.ClearHistory();
            controller.gameObject.SetActive(false);
        }

        // Latin exists only in the explorer; the rest of the app keeps its language then.
        static void OnLanguageChanged(AnatomyLanguage language)
        {
            if (language == AnatomyLanguage.Latin) return;
            PelVREvents.SetLanguage(language == AnatomyLanguage.Turkish ? Lang.TR : language == AnatomyLanguage.Portuguese ? Lang.PT : Lang.EN);
        }

        public static AnatomyLanguage ToExplorer(Lang lang) =>
            lang == Lang.TR ? AnatomyLanguage.Turkish : lang == Lang.PT ? AnatomyLanguage.Portuguese : AnatomyLanguage.English;
    }
}
