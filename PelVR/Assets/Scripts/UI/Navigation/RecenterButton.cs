using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Brings every open panel back in front of the user (scene's PanelManager).</summary>
    [RequireComponent(typeof(Button))]
    public class RecenterButton : MonoBehaviour
    {
        void Awake() => GetComponent<Button>().onClick.AddListener(Recenter);

        static void Recenter()
        {
            if (PanelManager.Instance != null) PanelManager.Instance.RecenterOpenPanels();
        }
    }
}
