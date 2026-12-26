using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Modular
{
    /// <summary>The lab panel's buttons for taking the model apart and putting parts back, in the current language.</summary>
    public class ModularControlButtons : MonoBehaviour
    {
        static readonly LocalizedText TakeApart = new LocalizedText("Parçalara ayır", "Take apart", "Separar peças");
        static readonly LocalizedText PutTogether = new LocalizedText("Modeli birleştir", "Put together", "Juntar modelo");
        static readonly LocalizedText ReturnPart = new LocalizedText("Son parçayı geri koy", "Return last part", "Repor última peça");
        static readonly LocalizedText ReturnAll = new LocalizedText("Tüm parçaları geri koy", "Return all parts", "Repor todas as peças");

        [SerializeField] ModularAnatomyController controller;
        [SerializeField] Button toggleButton, partButton, allButton;
        [SerializeField] TMP_Text toggleLabel, partLabel, allLabel;

        public void Configure(ModularAnatomyController target, Button toggle, Button part, Button all)
        {
            controller = target;
            toggleButton = toggle;
            partButton = part;
            allButton = all;
            toggleLabel = toggle.GetComponentInChildren<TMP_Text>(true);
            partLabel = part.GetComponentInChildren<TMP_Text>(true);
            allLabel = all.GetComponentInChildren<TMP_Text>(true);
        }

        void Awake()
        {
            toggleButton.onClick.AddListener(controller.Toggle);
            partButton.onClick.AddListener(controller.ResetLastPart);
            allButton.onClick.AddListener(controller.ResetAll);
        }

        void OnEnable()
        {
            controller.Changed += Refresh;
            PelVREvents.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        void OnDisable()
        {
            controller.Changed -= Refresh;
            PelVREvents.OnLanguageChanged -= OnLanguageChanged;
        }

        void OnLanguageChanged(Lang _) => Refresh();

        void Refresh()
        {
            var lang = PelVREvents.CurrentLang;
            toggleLabel.text = (controller.Separated ? PutTogether : TakeApart).Get(lang);
            partLabel.text = ReturnPart.Get(lang);
            allLabel.text = ReturnAll.Get(lang);
            partButton.interactable = controller.LastPart != null;
            allButton.interactable = controller.Separated;
        }
    }
}
