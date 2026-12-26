using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI
{
    /// <summary>
    /// TMP_Dropdown that works with XR controller rays. The stock dropdown gives its
    /// pop-up list and click-blocker a plain GraphicRaycaster, which XR rays ignore.
    /// </summary>
    public class XRDropdown : TMP_Dropdown
    {
        protected override GameObject CreateDropdownList(GameObject template)
        {
            var list = base.CreateDropdownList(template);
            EnsureTrackedRaycaster(list);
            return list;
        }

        protected override GameObject CreateBlocker(Canvas rootCanvas)
        {
            var blocker = base.CreateBlocker(rootCanvas);
            EnsureTrackedRaycaster(blocker);
            return blocker;
        }

        static void EnsureTrackedRaycaster(GameObject go)
        {
            if (go != null && go.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                go.AddComponent<TrackedDeviceGraphicRaycaster>();
        }
    }
}
