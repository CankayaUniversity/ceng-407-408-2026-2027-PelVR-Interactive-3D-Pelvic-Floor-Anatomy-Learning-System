using System.Collections.Generic;
using PelVR.Anatomy;

namespace PelVR.UI
{
    /// <summary>One answered item of a practice or assessment activity.</summary>
    public struct ActivityItemResult
    {
        public enum Kind { Find, Place }

        public Kind kind;
        public string targetId;
        /// <summary>Find: the structure the student clicked. Place: empty.</summary>
        public string answeredId;
        /// <summary>Place: whether the piece was moved at all.</summary>
        public bool answered;
        public bool correct;
    }

    /// <summary>
    /// Puts the lab into "activity" state and back: info cards hidden, free selection off, all layers shown,
    /// highlights cleared. Name tags can also be hidden when the student has to find structures unaided.
    /// </summary>
    public static class ActivityMode
    {
        public static bool Active { get; private set; }

        public static void Enter(bool hideNames)
        {
            Active = true;
            AnatomyInfoPanel.Suppressed = true;
            StructureNameTag.Suppressed = hideNames;
            AnatomyLayerController.Instance?.ShowAll();
            var selection = AnatomySelection.Instance;
            if (selection != null)
            {
                selection.ResetState();
                selection.SelectionEnabled = false;
            }
        }

        /// <param name="keepInfoSuppressed">True where info cards stay off after the activity (assessment room).</param>
        public static void Exit(bool keepInfoSuppressed = false)
        {
            Active = false;
            AnatomyPlacement.Instance?.End();
            StructureNameTag.Suppressed = false;
            AnatomyInfoPanel.Suppressed = keepInfoSuppressed;
            AnatomySelection.Instance?.ResetState();
        }

        /// <summary>Ids of structures that exist in the scene's model and have content, in database order.</summary>
        public static List<string> AvailableIds(string layer = null)
        {
            var ids = new List<string>();
            var db = AnatomyDatabase.Current;
            if (db == null) return ids;
            foreach (var info in db.structures)
            {
                if (info == null || ids.Contains(info.Id) || !AnatomySelection.Exists(info.Id)) continue;
                if (layer != null && AnatomyDatabase.NormalizeId(info.layer) != layer) continue;
                ids.Add(info.Id);
            }
            return ids;
        }

        public static string Name(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            var db = AnatomyDatabase.Current;
            return db != null && db.TryGet(id, out var info) && info != null
                ? info.Name(PelVREvents.CurrentLang)
                : AnatomyDatabase.PrettifyId(id);
        }

        public static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = false;
    }
}
