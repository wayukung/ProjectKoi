using System;

namespace KoiGame.Points
{
    /// <summary>Run-scoped point balance. Persistence belongs to the owning PointSystem.</summary>
    public sealed class PointWallet
    {
        public event Action<int> BalanceChanged;

        public int Balance { get; private set; }

        public bool AddPoints(int amount)
        {
            if (amount <= 0 || Balance > int.MaxValue - amount)
            {
                return false;
            }

            Balance += amount;
            BalanceChanged?.Invoke(Balance);
            return true;
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0 || amount > Balance)
            {
                return false;
            }

            Balance -= amount;
            BalanceChanged?.Invoke(Balance);
            return true;
        }

        public void Reset()
        {
            if (Balance == 0)
            {
                return;
            }

            Balance = 0;
            BalanceChanged?.Invoke(Balance);
        }
    }
}
