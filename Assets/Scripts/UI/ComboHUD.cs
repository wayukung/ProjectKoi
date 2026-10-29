using UnityEngine;
using UnityEngine.UI;
using KoiGame.Player;

namespace KoiGame.UI
{
    public sealed class ComboHUD : MonoBehaviour
    {
        [SerializeField] private KoiComboCounter comboCounter;
        [SerializeField] private Text comboText;

        private void OnEnable()
        {
            if (comboCounter == null) comboCounter = FindFirstObjectByType<KoiComboCounter>();
            if (comboCounter != null)
            {
                comboCounter.CountChanged += Refresh;
                Refresh(comboCounter.Count);
            }
            else
            {
                Refresh(0);
            }
        }

        private void OnDisable()
        {
            if (comboCounter != null) comboCounter.CountChanged -= Refresh;
        }

        private void Refresh(int count)
        {
            if (comboText != null) comboText.text = "COMBO " + count;
        }
    }
}
