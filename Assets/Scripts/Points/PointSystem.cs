using System.Collections.Generic;
using UnityEngine;
using KoiGame.Waterfall;

namespace KoiGame.Points
{
    /// <summary>Scene-level owner for the run wallet and point orb lifecycle.</summary>
    public sealed class PointSystem : MonoBehaviour
    {
        [SerializeField] private PointOrb orbPrefab;
        [SerializeField] private PointCollector collector;
        [SerializeField] private LevelTransitionController transitionController;

        private readonly HashSet<PointOrb> liveOrbs = new HashSet<PointOrb>();
        private PointWallet wallet;

        public PointWallet Wallet => wallet ??= new PointWallet();
        public PointCollector Collector => collector;

        private void Awake()
        {
            wallet = new PointWallet();
            if (collector == null)
            {
                collector = FindFirstObjectByType<PointCollector>();
            }
            if (transitionController == null)
            {
                transitionController = FindFirstObjectByType<LevelTransitionController>();
            }
        }

        private void OnEnable()
        {
            if (transitionController != null)
            {
                transitionController.OnStageStarted += HandleStageStarted;
                transitionController.OnRunCompleted += HandleRunCompleted;
            }
        }

        private void OnDisable()
        {
            if (transitionController != null)
            {
                transitionController.OnStageStarted -= HandleStageStarted;
                transitionController.OnRunCompleted -= HandleRunCompleted;
            }
        }

        private void HandleStageStarted(int level, int stage)
        {
            if (level == 1 && stage == 1)
            {
                BeginNewRun();
            }
            else
            {
                ClearOrbs();
            }
        }

        private void HandleRunCompleted()
        {
            ClearOrbs();
        }

        public PointOrb SpawnPointOrb(Vector2 position, int pointValue)
        {
            if (orbPrefab == null || pointValue <= 0)
            {
                return null;
            }

            PointOrb orb = Instantiate(orbPrefab, position, Quaternion.identity);
            orb.Initialize(this, pointValue);
            RegisterOrb(orb);
            return orb;
        }

        public void BeginNewRun()
        {
            ClearOrbs();
            Wallet.Reset();
        }

        public void ClearOrbs()
        {
            PointOrb[] orbs = new PointOrb[liveOrbs.Count];
            liveOrbs.CopyTo(orbs);
            liveOrbs.Clear();
            foreach (PointOrb orb in orbs)
            {
                if (orb != null)
                {
                    orb.DisableForClear();
                }
            }
        }

        internal void RegisterOrb(PointOrb orb)
        {
            if (orb != null)
            {
                liveOrbs.Add(orb);
            }
        }

        internal void UnregisterOrb(PointOrb orb)
        {
            if (orb != null)
            {
                liveOrbs.Remove(orb);
            }
        }
    }
}
