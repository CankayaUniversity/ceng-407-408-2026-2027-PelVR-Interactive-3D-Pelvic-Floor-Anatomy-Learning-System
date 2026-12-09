using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Switch for showing structure info cards on selection. Disabled while an activity suppresses cards.</summary>
    [RequireComponent(typeof(Toggle))]
    public class InfoCardsToggle : MonoBehaviour
    {
        Toggle toggle;

        void Awake()
        {
            toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(on => AnatomyInfoPanel.CardsEnabled = on);
        }

        void OnEnable()
        {
            AnatomyInfoPanel.CardsEnabledChanged += Refresh;
            Refresh();
        }

        void OnDisable() => AnatomyInfoPanel.CardsEnabledChanged -= Refresh;

        void Refresh()
        {
            toggle.SetIsOnWithoutNotify(AnatomyInfoPanel.CardsEnabled);
            toggle.interactable = !AnatomyInfoPanel.Suppressed;
        }
    }
}
