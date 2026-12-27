using System.Collections.Generic;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// The classroom's side of the shared model: the room's own pointing, viewer and two-handed zoom work while the classroom
    /// owns the model and rest while another system does. Coming back, the model looks exactly as it was left.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SharedAnatomyModel))]
    [DefaultExecutionOrder(-115)]
    public class ClassroomModelClient : MonoBehaviour, IAnatomyModelClient
    {
        [Tooltip("Scripts on the model that belong to the classroom. The viewer and the two-handed zoom are added by themselves.")]
        [SerializeField] List<Behaviour> classroomBehaviours = new List<Behaviour>();

        readonly List<Behaviour> suspended = new List<Behaviour>();
        readonly AnatomyRenderSnapshot look = new AnatomyRenderSnapshot();
        SharedAnatomyModel model;
        bool cardsSuppressed, namesSuppressed, selectionEnabled;

        public AnatomyModelOwner Role => AnatomyModelOwner.Classroom;

        public void Configure(IEnumerable<Behaviour> behaviours)
        {
            classroomBehaviours.Clear();
            classroomBehaviours.AddRange(behaviours);
        }

        void OnEnable()
        {
            model = GetComponent<SharedAnatomyModel>();
            model.Register(this);
        }

        void OnDisable()
        {
            if (lent) ReleaseSwitches(); // the room is left while someone else has the model: these are shared by all rooms
            model.Unregister(this);
        }

        bool lent;

        void ReleaseSwitches()
        {
            lent = false;
            AnatomyInfoPanel.Suppressed = cardsSuppressed;
            StructureNameTag.Suppressed = namesSuppressed;
        }

        public void OnModelRevoked(SharedAnatomyModel shared)
        {
            var selection = AnatomySelection.Instance;
            if (selection != null)
            {
                selection.ClearSelection();
                selectionEnabled = selection.SelectionEnabled;
                selection.SelectionEnabled = false;
            }
            cardsSuppressed = AnatomyInfoPanel.Suppressed;
            namesSuppressed = StructureNameTag.Suppressed;
            lent = true;
            AnatomyInfoPanel.Suppressed = true;
            StructureNameTag.Suppressed = true;

            // Parts taken out in the classroom go back first: the next owner starts from the whole model.
            if (shared.Parts != null)
            {
                shared.Parts.SetSeparated(false);
                if (!shared.Parts.IsAligned) shared.Parts.PutTogether();
            }
            suspended.Clear();
            Suspend(GetComponentInChildren<TwoHandZoom>()); // before the viewer it belongs to
            Suspend(GetComponentInChildren<AnatomyModelViewer>());
            foreach (var behaviour in classroomBehaviours) Suspend(behaviour);
            look.Capture(shared.Selection.Bindings);
        }

        void Suspend(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            suspended.Add(behaviour);
        }

        public void OnModelGranted(SharedAnatomyModel shared)
        {
            look.Restore();
            foreach (var behaviour in suspended)
                if (behaviour != null) behaviour.enabled = true;
            suspended.Clear();
            ReleaseSwitches();
            if (AnatomySelection.Instance != null) AnatomySelection.Instance.SelectionEnabled = selectionEnabled;
        }
    }
}
