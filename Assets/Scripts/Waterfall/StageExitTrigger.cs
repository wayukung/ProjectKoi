using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Waterfall
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class StageExitTrigger : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D triggerCollider;
        private LevelTransitionController owner;
        private int generationId = -1;

        public int GenerationId => generationId;
        public bool IsBound => owner != null && generationId >= 0;

        private void Reset()
        {
            triggerCollider = GetComponent<BoxCollider2D>();
            triggerCollider.isTrigger = true;
        }

        private void Awake()
        {
            if (triggerCollider == null) triggerCollider = GetComponent<BoxCollider2D>();
            triggerCollider.isTrigger = true;
        }

        public void Bind(LevelTransitionController transitionOwner, int newGenerationId)
        {
            owner = transitionOwner;
            generationId = newGenerationId;
        }

        public bool ContainsPlayer(KoiMovement player)
        {
            if (!IsBound || player == null || !player.isActiveAndEnabled || triggerCollider == null) return false;
            Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
            Collider2D[] playerColliders = player.GetComponentsInChildren<Collider2D>(false);
            for (int i = 0; i < playerColliders.Length; i++)
            {
                Collider2D collider = playerColliders[i];
                if (collider == null || !collider.enabled || collider.attachedRigidbody != playerBody)
                    continue;
                ColliderDistance2D distance = triggerCollider.Distance(collider);
                if (distance.isOverlapped || distance.distance <= 0f)
                    return true;
            }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (triggerCollider == null) triggerCollider = GetComponent<BoxCollider2D>();
            if (triggerCollider == null) return;
            Gizmos.color = new Color(0.95f, 0.8f, 0.1f, 0.35f);
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(triggerCollider.offset, triggerCollider.size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(triggerCollider.offset, triggerCollider.size);
            Gizmos.matrix = old;
        }
    }
}
