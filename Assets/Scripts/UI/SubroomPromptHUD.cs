using UnityEngine;
using UnityEngine.UI;
using KoiGame.Subrooms;

namespace KoiGame.UI
{
    public sealed class SubroomPromptHUD : MonoBehaviour
    {
        [SerializeField] private SubroomController controller;
        [SerializeField] private Text promptText;

        private void Awake()
        {
            if (promptText == null) promptText = GetComponentInChildren<Text>();
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            bool visible = controller != null && controller.IsDecisionActive && controller.SelectedTrigger != null;
            if (promptText != null)
            {
                promptText.enabled = visible;
                if (visible) promptText.text = "E / X  ENTER ROOM";
            }
        }

        public void SetController(SubroomController value)
        {
            controller = value;
            Refresh();
        }
    }
}
