using UnityEngine;
using System.Collections.Generic;

namespace KoiGame.Subrooms
{
    /// <summary>Prefab-local room links and main-world pause participants for one chunk instance.</summary>
    [DisallowMultipleComponent]
    public sealed class SubroomChunkBinding : MonoBehaviour
    {
        [Tooltip("Subrooms owned by this chunk. Keep their metadata outside their content roots.")]
        [SerializeField] private SubroomRoom[] rooms = new SubroomRoom[0];
        [Tooltip("All entry and return doorways in this chunk. An empty source/destination means the main world.")]
        [SerializeField] private SubroomTrigger[] doorways = new SubroomTrigger[0];
        [Tooltip("Only this chunk's main-world participants. Exclude player, doorways, binding and subroom contents.")]
        [SerializeField] private SubroomWorldPauseGroup mainWorldPauseGroup;
        [SerializeField, HideInInspector] private List<SubroomGeneratedLink> generatedLinks = new List<SubroomGeneratedLink>();

        private SubroomController controller;
        public SubroomRoom[] Rooms => rooms;
        public SubroomTrigger[] Doorways => doorways;
        public SubroomWorldPauseGroup MainWorldPauseGroup => mainWorldPauseGroup;
        public IReadOnlyList<SubroomGeneratedLink> GeneratedLinks => generatedLinks;

        public IEnumerable<SubroomRoom> EnumerateRooms()
        {
            var seen = new HashSet<SubroomRoom>();
            foreach (var room in rooms) if (room != null && seen.Add(room)) yield return room;
            foreach (var link in generatedLinks)
                if (link?.Instance != null && link.Instance.Room != null && seen.Add(link.Instance.Room)) yield return link.Instance.Room;
        }

        public IEnumerable<SubroomTrigger> EnumerateDoorways()
        {
            var seen = new HashSet<SubroomTrigger>();
            foreach (var door in doorways) if (door != null && seen.Add(door)) yield return door;
            foreach (var link in generatedLinks)
                if (link?.Instance != null && link.Instance.ReturnDoorway != null && seen.Add(link.Instance.ReturnDoorway)) yield return link.Instance.ReturnDoorway;
        }

        public bool TryAddGeneratedRoom(SubroomTrigger entrance, SubroomPrefabDefinition instance, out string error)
        {
            error = null;
            if (entrance == null || instance == null || !entrance.IsRandomEntrance ||
                System.Array.IndexOf(doorways, entrance) < 0 || !entrance.transform.IsChildOf(transform) || !instance.transform.IsChildOf(transform))
            { error = name + ": generated room/entrance must belong to this binding"; return false; }
            foreach (var link in generatedLinks)
                if (link != null && link.Entrance == entrance) { error = entrance.name + ": entrance is already populated"; return false; }
            if (!instance.Validate(out error)) return false;
            if (!SubroomPrefabDefinition.AnchorInsideDoor(entrance, entrance.MainReturnAnchor))
            { error = entrance.name + ": main return anchor must be inside its doorway"; return false; }
            if (instance.Side != entrance.Side) { error = entrance.name + ": generated room has the wrong side"; return false; }
            entrance.ConfigurePair(null, instance.Room, instance.ReturnDoorway, instance.Room.ArrivalAnchor);
            instance.ReturnDoorway.ConfigurePair(instance.Room, null, entrance, entrance.MainReturnAnchor);
            generatedLinks.Add(new SubroomGeneratedLink(entrance, instance));
            return true;
        }

        private void OnEnable() => TryRegister();
        private void Start() => TryRegister();

        private void TryRegister()
        {
            // Scene service lookup only; every room, doorway and arrival link
            // remains an explicit reference inside this prefab instance.
            if (controller == null) controller = FindAnyObjectByType<SubroomController>();
            if (controller != null) controller.RegisterChunk(this);
        }

        private void OnDisable()
        {
            if (controller != null) controller.UnregisterChunk(this);
        }
    }
}
