using System;
using System.Collections;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    public enum AtlasState { Classroom, Opening, Atlas, Closing }

    /// <summary>
    /// Runs the change between classroom and atlas: the book opens, the classroom rests, the room gets darker, the one anatomy model
    /// moves in front of the user and the explorer panels appear; closing goes the other way round. The user is never moved.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyAtlasController : MonoBehaviour, IAnatomyModelClient
    {
        [SerializeField] AtlasSettings settings;
        [SerializeField] SharedAnatomyModel model;
        [SerializeField] AnatomyModelPresenter presenter;
        [SerializeField] AnatomyModelGrabber grabber;
        [SerializeField] AnatomyHands hands;
        [SerializeField] AtlasExplorerSession session;
        [SerializeField] AtlasPointer pointer;
        [SerializeField] AtlasLabels labels;
        [SerializeField] AtlasSelectionOutline outline;
        [SerializeField] AtlasUI ui;
        [SerializeField] AtlasBook book;
        [SerializeField] RoomDimmer dimmer;
        [SerializeField] ClassroomPanels classroom;
        [Tooltip("Middle of the table top the model stands on; the atlas is laid out between the user and this point.")]
        [SerializeField] Transform tableTop;

        IAnatomyHandSource source;
        Coroutine transition;
        bool closeRequested;

        public AnatomyModelOwner Role => AnatomyModelOwner.Atlas;
        public AtlasState State { get; private set; } = AtlasState.Classroom;
        public event Action<AtlasState> StateChanged;

        public SharedAnatomyModel Model => model;
        public AnatomyModelPresenter Presenter => presenter;
        public AnatomyModelGrabber Grabber => grabber;
        public AtlasExplorerSession Session => session;
        public AtlasUI UI => ui;
        public AtlasBook Book => book;

        /// <summary>The controllers; replaced by scripted ones in tests.</summary>
        public IAnatomyHandSource Source { get => source ?? hands; set => source = value; }

        /// <summary>True while a hand holds the model or a part, so nothing is selected by accident.</summary>
        public bool IsHolding => grabber.IsHolding || model.Parts.AnyHeld;

        public void Configure(AtlasSettings atlasSettings, SharedAnatomyModel shared, AnatomyHands anatomyHands, AtlasExplorerSession explorerSession,
            AtlasPointer atlasPointer, AtlasLabels atlasLabels, AtlasSelectionOutline selectionOutline, AtlasUI atlasUI, AtlasBook atlasBook, RoomDimmer roomDimmer, ClassroomPanels panels, Transform table)
        {
            settings = atlasSettings; model = shared; hands = anatomyHands; session = explorerSession; pointer = atlasPointer;
            labels = atlasLabels; outline = selectionOutline; ui = atlasUI; book = atlasBook; dimmer = roomDimmer; classroom = panels; tableTop = table;
            presenter = shared.GetComponent<AnatomyModelPresenter>();
            grabber = shared.GetComponent<AnatomyModelGrabber>();
        }

        void OnEnable() => model.Register(this);

        void OnDisable()
        {
            if (transition != null) StopCoroutine(transition);
            transition = null;
            if (model == null) LeaveRoom(); // the room is being unloaded and its model went first
            else
            {
                if (State != AtlasState.Classroom) RestoreNow();
                model.Unregister(this);
            }
        }

        public void Open()
        {
            if (State != AtlasState.Classroom || ActivityMode.Active) return;
            if (!HasModel)
            {
                Debug.LogWarning("PelVR atlas: the bone model is not on this computer. Import the team's package (PelVR > Atlas > 0 - Check Setup).", this);
                UIAudio.Play(UISound.Error);
                return;
            }
            closeRequested = false;
            transition = StartCoroutine(OpenRoutine());
        }

        bool HasModel
        {
            get
            {
                if (model.Selection == null) return false;
                foreach (var b in model.Selection.Bindings) if (b != null && b.LookupMesh != null) return true;
                return false;
            }
        }

        public void Close()
        {
            if (State == AtlasState.Opening) closeRequested = true; // finishes opening first: no half-finished states
            if (State != AtlasState.Atlas) return;
            transition = StartCoroutine(CloseRoutine());
        }

        public void Toggle()
        {
            if (State == AtlasState.Classroom) Open();
            else Close();
        }

        void Enter(AtlasState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        IEnumerator OpenRoutine()
        {
            Enter(AtlasState.Opening);
            UIAudio.Play(UISound.Open);
            yield return book.Play(true);

            classroom.Close();
            if (!model.Request(AnatomyModelOwner.Atlas))
            {
                Debug.LogError($"PelVR atlas: the anatomy model is in use by {model.Owner}.", this);
                RestoreNow();
                yield break;
            }
            StartCoroutine(dimmer.Fade(settings.roomBrightness, settings.dimSeconds));
            while (presenter.IsMoving) yield return null;

            ui.Show(session.Controller, this, eyes, facing, tableTop.position.y);
            Enter(AtlasState.Atlas);
            grabber.Source = Source;
            pointer.Begin(session.Controller, Source, () => IsHolding);
            labels.Begin(session.Controller, model, ui);
            outline.Begin(session.Controller);
            transition = null;
            SetDisassembling(false);
            if (closeRequested) Close();
        }

        IEnumerator CloseRoutine()
        {
            Enter(AtlasState.Closing);
            StopInteraction();
            ui.Hide();
            model.Parts.PutTogether();
            session.End();
            presenter.ReturnHome(settings.modelMoveSeconds);
            while (presenter.IsPresenting) yield return null;
            model.Release(AnatomyModelOwner.Atlas);
            StartCoroutine(dimmer.Fade(1f, settings.dimSeconds));
            UIAudio.Play(UISound.Close);
            yield return book.Play(false);
            classroom.Reopen();
            transition = null;
            Enter(AtlasState.Classroom);
        }

        // Without animation, for a room that is being left or switched off.
        void RestoreNow()
        {
            StopInteraction();
            ui.HideNow();
            if (model.Owner == AnatomyModelOwner.Atlas)
            {
                model.Parts.PutTogether();
                session.End();
                presenter.ReturnHome(0f);
                model.Release(AnatomyModelOwner.Atlas);
            }
            dimmer.ResetNow();
            book.SetOpenness(0f);
            classroom.Reopen();
            transition = null;
            Enter(AtlasState.Classroom);
        }

        void LeaveRoom()
        {
            pointer.enabled = labels.enabled = outline.enabled = false;
            if (ui != null) ui.Hide();
            State = AtlasState.Classroom;
        }

        void StopInteraction()
        {
            grabber.enabled = false;
            pointer.End();
            labels.End();
            outline.End();
            if (model.Parts.Separated) model.Parts.StopGrabbing();
        }

        // ------------------------------------------------------------------ what the grip does

        /// <summary>True: the grip takes single parts. False: it holds the whole model, with any detached parts where they are.</summary>
        public bool Disassembling { get; private set; }
        public event Action InteractionChanged;

        public bool SetDisassembling(bool on)
        {
            if (on && session.Controller.Pelvimetry.Active) session.Controller.ExitPelvimetry(); // measuring needs the assembled model
            if (on && !model.Parts.SetSeparated(true)) return false;
            if (!on) model.Parts.StopGrabbing();
            Disassembling = on;
            grabber.enabled = !on && State == AtlasState.Atlas;
            InteractionChanged?.Invoke();
            return true;
        }

        void Update()
        {
            // A measurement or an activity puts the model together and ends grabbing by itself.
            if (State == AtlasState.Atlas && Disassembling && !model.Parts.Separated) SetDisassembling(false);
        }

        // ------------------------------------------------------------------ the shared model

        Vector3 eyes, facing;

        public void OnModelGranted(SharedAnatomyModel shared)
        {
            FindViewpoint();
            Vector3 center = eyes + facing * settings.inspectionDistance + Vector3.up * settings.inspectionHeight;
            center.y = Mathf.Max(center.y, tableTop.position.y + settings.minHeightAboveTable);
            presenter.Begin(shared, center, eyes);
            session.Begin(shared, presenter);
        }

        public void OnModelRevoked(SharedAnatomyModel shared) { }

        /// <summary>Eye position and direction to the table the atlas is laid out for; read once, so nothing follows the head.</summary>
        void FindViewpoint()
        {
            var cam = Camera.main;
            Vector3 head = cam != null ? cam.transform.position : tableTop.position + Vector3.back + Vector3.up * 0.7f;
            Vector3 away = Vector3.ProjectOnPlane(head - tableTop.position, Vector3.up);
            float distance = Mathf.Clamp(away.magnitude, settings.userDistance.x, settings.userDistance.y);
            away = away.sqrMagnitude < 1e-4f ? Vector3.back : away.normalized;
            facing = -away;
            eyes = tableTop.position + away * distance;
            float floor = transform.position.y;
            eyes.y = floor + Mathf.Clamp(head.y - floor, settings.eyeHeight.x, settings.eyeHeight.y);
        }
    }
}
