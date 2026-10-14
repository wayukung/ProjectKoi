using UnityEngine;
using KoiGame.Player;
using KoiGame.Core;

namespace KoiGame.Predators
{
    [RequireComponent(typeof(Collider2D))]
    public class StompReceiver2D : MonoBehaviour
    {
        [Tooltip("Max upward velocity player can have and still trigger a stomp")]
        [SerializeField] private float maxUpwardStompVelocity = 2.5f;

        private IStompable stompableTarget;

        private void Awake()
        {
            stompableTarget = GetComponentInParent<IStompable>();
        }

        private void OnTriggerEnter2D(Collider2D collider)
        {
            HandleStomp(collider.gameObject, collider);
        }

        private void OnTriggerStay2D(Collider2D collider)
        {
            HandleStomp(collider.gameObject, collider);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleStomp(collision.gameObject, collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleStomp(collision.gameObject, collision.collider);
        }

        private void HandleStomp(GameObject targetGo, Collider2D playerCol = null)
        {
            if (stompableTarget == null)
            {
                stompableTarget = GetComponentInParent<IStompable>();
                if (stompableTarget == null) return;
            }

            var player = targetGo.GetComponentInParent<KoiMovement>();
            if (player == null || player.IsHurt) return;
            if (player.Velocity.y > maxUpwardStompVelocity) return;

            if (playerCol == null)
            {
                playerCol = targetGo.GetComponent<Collider2D>() ?? player.GetComponent<Collider2D>();
            }

            var enemyBase = stompableTarget as EnemyBase;
            if (enemyBase != null)
            {
                if (enemyBase.IsValidStomp(player, playerCol))
                {
                    stompableTarget.OnStomped(player);
                }
            }
            else
            {
                float playerBottom = playerCol != null ? playerCol.bounds.min.y : player.transform.position.y;
                if (playerBottom >= transform.position.y - 0.05f)
                {
                    stompableTarget.OnStomped(player);
                }
            }
        }
    }
}
