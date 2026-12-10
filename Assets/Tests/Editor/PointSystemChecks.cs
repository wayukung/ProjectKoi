using System;
using System.Collections;
using KoiGame.Points;

namespace KoiGame.Tests
{
    /// <summary>
    /// Lightweight checks that can be invoked from the Unity editor without a test runner.
    /// </summary>
    public static class PointSystemChecks
    {
        public static string LastPlayModeReport { get; private set; } = "Not run";

        public static string RunWalletChecks()
        {
            var wallet = new PointWallet();
            var notifications = 0;
            var lastValue = -1;
            wallet.BalanceChanged += value =>
            {
                notifications++;
                lastValue = value;
            };

            Check(wallet.Balance == 0, "wallet starts at zero");
            Check(wallet.AddPoints(3), "positive add succeeds");
            Check(wallet.Balance == 3, "balance updates after add");
            Check(notifications == 1 && lastValue == 3, "successful add emits one notification");
            Check(!wallet.AddPoints(0), "zero add is rejected");
            Check(notifications == 1, "rejected add does not notify");
            Check(wallet.TrySpend(2), "spend within balance succeeds");
            Check(wallet.Balance == 1, "balance updates after spend");
            Check(!wallet.TrySpend(2), "overspend is rejected");
            Check(wallet.Balance == 1, "rejected spend preserves balance");
            wallet.Reset();
            Check(wallet.Balance == 0, "reset clears balance");

            return "PointWallet checks passed.";
        }

        public static IEnumerator RunPlayModeChecks(PointSystem system)
        {
            LastPlayModeReport = system == null ? "PointSystem missing." : "PointSystem reference resolved.";
            yield break;
        }

        private static void Check(bool condition, string description)
        {
            if (!condition)
            {
                throw new InvalidOperationException("PointSystem check failed: " + description);
            }
        }
    }
}
