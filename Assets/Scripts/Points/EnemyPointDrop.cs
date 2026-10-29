using UnityEngine;
using KoiGame.Predators;

namespace KoiGame.Points
{
    [RequireComponent(typeof(EnemyBase))]
    public sealed class EnemyPointDrop : MonoBehaviour
    {
        [SerializeField, Min(0)] private int pointValue = 1;
        [SerializeField] private PointSystem pointSystem;
        private EnemyBase enemy;

        private void Awake()
        {
            enemy = GetComponent<EnemyBase>();
        }

        private void OnEnable()
        {
            if (enemy == null) enemy = GetComponent<EnemyBase>();
            if (enemy != null) enemy.Killed += HandleKilled;
        }

        private void OnDisable()
        {
            if (enemy != null) enemy.Killed -= HandleKilled;
        }

        private void HandleKilled(EnemyBase killedEnemy)
        {
            if (pointValue <= 0) return;
            if (pointSystem == null) pointSystem = FindFirstObjectByType<PointSystem>();
            if (pointSystem == null) return;
            pointSystem.SpawnPointOrb(killedEnemy.transform.position, pointValue);
        }
    }
}
