using System;
using UnityEngine;

namespace KoiGame.Subrooms
{
    /// <summary>Room identity and attachment contract; room gameplay belongs to separate content components.</summary>
    [DisallowMultipleComponent]
    public sealed class SubroomPrefabDefinition : MonoBehaviour
    {
        [SerializeField] private SubroomKind kind;
        [SerializeField] private SubroomSide side;
        [SerializeField] private SubroomRoom room;
        [SerializeField] private SubroomTrigger returnDoorway;
        [SerializeField] private Transform alignmentAnchor;
        public SubroomKind Kind => kind;
        public SubroomSide Side => side;
        public SubroomRoom Room => room;
        public SubroomTrigger ReturnDoorway => returnDoorway;
        public Transform AlignmentAnchor => alignmentAnchor;

        private bool Owns(Component value) => value != null && (value.transform == transform || value.transform.IsChildOf(transform));

        private bool LocallyActive(Transform value)
        {
            for (var current = value; current != null; current = current.parent)
            {
                if (!current.gameObject.activeSelf) return false;
                if (current == transform) return true;
            }
            return false;
        }

        public bool Validate(out string error)
        {
            error = null;
            if (!Enum.IsDefined(typeof(SubroomKind), kind) || !Enum.IsDefined(typeof(SubroomSide), side))
                error = "invalid room kind or side";
            else if (!Owns(room)) error = "missing or external room reference";
            else if (!Owns(returnDoorway) || returnDoorway.SourceRoom != room) error = "missing, external, or incorrectly sourced return doorway";
            else if (returnDoorway.IsRandomEntrance) error = "return doorway cannot be a random entrance";
            else if (!room.enabled || !returnDoorway.enabled || !LocallyActive(room.transform) || !LocallyActive(returnDoorway.transform) ||
                     returnDoorway.GetComponent<Collider2D>() == null || !returnDoorway.GetComponent<Collider2D>().enabled)
                error = "room and return doorway/collider must be enabled and locally active";
            else if (!Owns(alignmentAnchor)) error = "missing or external alignment anchor";
            else if (!Owns(room.CameraCenter)) error = "missing or external camera center";
            else if (!Owns(room.ArrivalAnchor)) error = "missing or external arrival anchor";
            else if (room.VisualRoot == null || !room.VisualRoot.transform.IsChildOf(transform)) error = "missing or external content root";
            else if (!Owns(room.PauseGroup)) error = "missing or external pause group";
            else if (room.transform.IsChildOf(room.VisualRoot.transform) || returnDoorway.transform.IsChildOf(room.VisualRoot.transform) ||
                     room.PauseGroup.transform.IsChildOf(room.VisualRoot.transform)) error = "room metadata and doorway must be outside content root";
            if (error == null) return true;
            error = name + ": " + error;
            return false;
        }

        public static bool AnchorInsideDoor(SubroomTrigger door, Transform anchor)
        {
            if (door == null || anchor == null) return false;
            var collider = door.GetComponent<Collider2D>();
            if (collider == null) return false;
            Vector2 point = (Vector2)collider.transform.InverseTransformPoint(anchor.position) - collider.offset;
            if (collider is CircleCollider2D circle) return point.sqrMagnitude <= circle.radius * circle.radius;
            if (collider is BoxCollider2D box)
                return Mathf.Abs(point.x) <= box.size.x * 0.5f && Mathf.Abs(point.y) <= box.size.y * 0.5f;
            return collider.OverlapPoint(anchor.position);
        }
    }
}
