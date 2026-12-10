using UnityEngine;
using UnityEngine.UI;
using KoiGame.Points;

namespace KoiGame.UI
{
    public sealed class PointHUD : MonoBehaviour
    {
        [SerializeField] private PointSystem pointSystem;
        [SerializeField] private Text balanceText;
        [SerializeField] private Image orbIcon;

        private void Awake()
        {
            if (pointSystem == null) pointSystem = FindFirstObjectByType<PointSystem>();
        }

        private void OnEnable()
        {
            if (pointSystem == null) pointSystem = FindFirstObjectByType<PointSystem>();
            if (pointSystem != null)
            {
                pointSystem.Wallet.BalanceChanged += Refresh;
                Refresh(pointSystem.Wallet.Balance);
            }
        }

        private void OnDisable()
        {
            if (pointSystem != null) pointSystem.Wallet.BalanceChanged -= Refresh;
        }

        private void Refresh(int balance)
        {
            if (balanceText != null) balanceText.text = balance.ToString();
        }
    }
}
