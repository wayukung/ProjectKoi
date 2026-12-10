using UnityEngine;
using KoiGame.Player;

namespace KoiGame.Subrooms
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class SubroomTrigger : MonoBehaviour
    {
        [SerializeField] private SubroomController controller;
        [Tooltip("Explicit local source room. Leave empty for the main world when using SubroomChunkBinding.")]
        [SerializeField] private SubroomRoom sourceRoom;
        [Tooltip("Explicit local destination room. Leave empty for the main world when using SubroomChunkBinding.")]
        [SerializeField] private SubroomRoom destinationRoom;
        [SerializeField] private SubroomTrigger arrivalTrigger;
        [SerializeField] private Transform arrivalAnchor;
        [Header("Random room generation (chunk entrances only)")]
        [SerializeField] private bool isRandomEntrance;
        [SerializeField] private SubroomSide side;
        [Tooltip("Off-corridor attachment point on this doorway's side of the waterfall.")]
        [SerializeField] private Transform roomSpawnAnchor;
        [Tooltip("Player return position. It may be placed outside this doorway's trigger.")]
        [SerializeField] private Transform mainReturnAnchor;
        private Collider2D triggerCollider;
        private SubroomController boundController;
        private SubroomRoom boundMainRoom;

        public SubroomRoom SourceRoom => sourceRoom != null ? sourceRoom : boundMainRoom;
        public SubroomRoom DestinationRoom => destinationRoom != null ? destinationRoom : boundMainRoom;
        public SubroomTrigger ArrivalTrigger => arrivalTrigger;
        public Transform ArrivalAnchor => arrivalAnchor != null ? arrivalAnchor : DestinationRoom != null ? DestinationRoom.ArrivalAnchor : null;
        public bool IsRandomEntrance => isRandomEntrance;
        public SubroomSide Side => side;
        public Transform RoomSpawnAnchor => roomSpawnAnchor;
        public Transform MainReturnAnchor => mainReturnAnchor;
        public bool HasGeneratedDestination => destinationRoom != null && arrivalTrigger != null;

        public void ConfigurePair(SubroomRoom source, SubroomRoom destination, SubroomTrigger arrival, Transform anchor)
        {
            sourceRoom = source;
            destinationRoom = destination;
            arrivalTrigger = arrival;
            arrivalAnchor = anchor;
        }

        public void Bind(SubroomController sceneController, SubroomRoom mainRoom)
        {
            if (boundController != null) boundController.UnregisterTrigger(this);
            boundController = sceneController;
            boundMainRoom = mainRoom;
            if (boundController != null) boundController.RegisterTrigger(this);
        }

        public void Unbind()
        {
            if (boundController != null) boundController.UnregisterTrigger(this);
            boundController = null;
            boundMainRoom = null;
        }

        private void Awake()
        {
            triggerCollider = GetComponent<Collider2D>();
            triggerCollider.isTrigger = true;
        }

        private void OnEnable()
        {
            var owner = boundController != null ? boundController : controller;
            if (owner != null) owner.RegisterTrigger(this);
        }

        private void OnDisable()
        {
            var owner = boundController != null ? boundController : controller;
            if (owner != null) owner.UnregisterTrigger(this);
        }

        public bool ContainsPlayer(KoiMovement player)
        {
            if (!isActiveAndEnabled || player == null || triggerCollider == null || !triggerCollider.enabled) return false;
            foreach (var collider in player.GetComponentsInChildren<Collider2D>())
            {
                if (collider == null || !collider.enabled) continue;
                if (triggerCollider.Distance(collider).isOverlapped) return true;
            }
            return false;
        }
    }
}
