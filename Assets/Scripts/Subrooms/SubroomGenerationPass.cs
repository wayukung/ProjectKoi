using System;
using System.Collections.Generic;
using UnityEngine;
using KoiGame.Waterfall;

namespace KoiGame.Subrooms
{
    /// <summary>Populates prepared inactive chunks. The stage transaction owns rollback/destruction on failure.</summary>
    public static class SubroomGenerationPass
    {
        private struct Request { public SubroomChunkBinding Binding; public SubroomTrigger Entrance; }

        public static int CreateSeed(UnityEngine.Random.State state)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in JsonUtility.ToJson(state)) hash = (hash ^ c) * 16777619;
                return (int)hash;
            }
        }

        private static void Collect(Transform root, List<Request> requests, HashSet<SubroomTrigger> seen)
        {
            var binding = root.GetComponent<SubroomChunkBinding>();
            if (binding != null)
                foreach (var door in binding.Doorways)
                    if (door != null && door.IsRandomEntrance)
                    {
                        if (!door.transform.IsChildOf(binding.transform) || !seen.Add(door))
                            throw new InvalidOperationException(door.name + ": entrance has invalid or duplicate chunk ownership");
                        requests.Add(new Request { Binding = binding, Entrance = door });
                    }
            for (int i = 0; i < root.childCount; i++) Collect(root.GetChild(i), requests, seen);
        }

        public static bool TryPopulate(IReadOnlyList<LevelChunk> chunks, SubroomCatalogSO catalog, int roomSeed, out string error)
        {
            error = null;
            try
            {
                var requests = new List<Request>();
                var seen = new HashSet<SubroomTrigger>();
                foreach (var chunk in chunks)
                {
                    Collect(chunk.transform, requests, seen);
                    foreach (var door in chunk.GetComponentsInChildren<SubroomTrigger>(true))
                        if (door.IsRandomEntrance && !seen.Contains(door))
                            throw new InvalidOperationException(door.name + ": random entrance is missing from a chunk binding");
                }
                if (requests.Count == 0) return true;
                if (catalog == null) throw new InvalidOperationException("Random-room entrances require a subroom catalog on the stage config.");
                if (!catalog.Validate(out error)) return false;
                foreach (var request in requests)
                {
                    var door = request.Entrance;
                    if (!Enum.IsDefined(typeof(SubroomSide), door.Side) || door.RoomSpawnAnchor == null || !door.RoomSpawnAnchor.IsChildOf(request.Binding.transform))
                        throw new InvalidOperationException(door.name + ": invalid side or missing/external room spawn anchor");
                    if (door.MainReturnAnchor == null || !door.MainReturnAnchor.IsChildOf(request.Binding.transform))
                        throw new InvalidOperationException(door.name + ": main return anchor is missing or external to its chunk");
                }
                var random = new System.Random(roomSeed);
                SubroomKind? previousKind = null;
                foreach (var request in requests)
                {
                    bool populated = false;
                    foreach (var link in request.Binding.GeneratedLinks)
                        if (link != null && link.Entrance == request.Entrance)
                        {
                            if (link.Instance == null || link.Instance.Side != request.Entrance.Side || !link.Instance.Validate(out error))
                                throw new InvalidOperationException(request.Entrance.name + ": invalid existing generated-room record: " + error);
                            previousKind = link.Instance.Kind;
                            populated = true;
                            break;
                        }
                    if (populated) continue;
                    if (request.Binding.gameObject.activeInHierarchy)
                        throw new InvalidOperationException(request.Entrance.name + ": prepare chunks inactive before populating rooms");
                    if (!catalog.TrySelect(request.Entrance.Side, random, previousKind, out var prefab, out error)) return false;
                    var instance = UnityEngine.Object.Instantiate(prefab, request.Binding.transform);
                    instance.name = prefab.name;
                    instance.transform.position += request.Entrance.RoomSpawnAnchor.position - instance.AlignmentAnchor.position;
                    if (!request.Binding.TryAddGeneratedRoom(request.Entrance, instance, out error)) return false;
                    previousKind = instance.Kind;
                    // Editor previews serialize scene objects, but pause-group
                    // snapshots are runtime-only. Preserve authored enabled/body
                    // states on disk; registration captures them when Play starts.
                    if (Application.isPlaying) instance.Room.SetPaused(true);
                    instance.Room.SetVisuals(false);
                }
                return true;
            }
            catch (Exception exception) { error = exception.Message; return false; }
        }
    }
}
