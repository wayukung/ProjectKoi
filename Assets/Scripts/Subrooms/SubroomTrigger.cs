using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Subrooms
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class SubroomTrigger : MonoBehaviour
    {
        [SerializeField] private SubroomController controller;
        [SerializeField] private SubroomRoom sourceRoom;
        [SerializeField] private SubroomRoom destinationRoom;
        [SerializeField] private SubroomTrigger arrivalTrigger;
        [SerializeField] private Transform arrivalAnchor;
        private Collider2D triggerCollider;

        public SubroomRoom SourceRoom => sourceRoom;
        public SubroomRoom DestinationRoom => destinationRoom;
        public SubroomTrigger ArrivalTrigger => arrivalTrigger;
        public Transform ArrivalAnchor => arrivalAnchor != null ? arrivalAnchor : destinationRoom != null ? destinationRoom.ArrivalAnchor : null;

        private void Awake()
        {
            triggerCollider = GetComponent<Collider2D>();
            triggerCollider.isTrigger = true;
        }

        private void OnEnable()
        {
            if (controller != null) controller.RegisterTrigger(this);
        }

        private void OnDisable()
        {
            if (controller != null) controller.UnregisterTrigger(this);
        }

        public bool ContainsPlayer(KoiMovement player)
        {
            if (player == null || triggerCollider == null) return false;
            foreach (var collider in player.GetComponentsInChildren<Collider2D>())
            {
                if (collider == null || !collider.enabled) continue;
                if (triggerCollider.Distance(collider).isOverlapped) return true;
            }
            return false;
        }
    }
}
