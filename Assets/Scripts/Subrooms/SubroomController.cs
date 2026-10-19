using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using KoiGame.Camera;
using KoiGame.Player;
using KoiGame.UI;
using KoiGame.Waterfall;

namespace KoiGame.Subrooms
{
    public sealed class SubroomController : MonoBehaviour
    {
        [SerializeField] private KoiMovement player;
        [SerializeField] private KoiHealth health;
        [SerializeField] private KoiComboCounter comboCounter;
        [SerializeField] private KoiCameraController cameraController;
        [SerializeField] private KoiCameraShake cameraShake;
        [SerializeField] private StageTransitionView transitionView;
        [SerializeField] private LevelTransitionController stageController;
        [SerializeField] private SubroomRoom mainRoom;
        [SerializeField] private float fadeDuration = 0.25f;

        private readonly List<SubroomTrigger> triggers = new List<SubroomTrigger>();
        private readonly HashSet<SubroomRoom> rooms = new HashSet<SubroomRoom>();
        private readonly HashSet<SubroomChunkBinding> chunks = new HashSet<SubroomChunkBinding>();
        private bool mainWorldPaused;
        private SubroomRoom activeRoom;
        private SubroomTrigger selectedTrigger;
        private bool decisionActive;
        private bool transitionRunning;
        private bool inputReleaseRequired;
        private bool comboProtected;
        private Coroutine transitionRoutine;
        private SubroomTrigger transferDoor;
        private SubroomTrigger transferArrivalDoor;
        private SubroomRoom transferDestination;
        private Vector3 mainReturnPosition;

        public SubroomRoom ActiveRoom => activeRoom;
        public SubroomTrigger SelectedTrigger => selectedTrigger;
        public bool IsDecisionActive => decisionActive;
        public bool IsTransitionRunning => transitionRunning;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<KoiMovement>();
            if (comboCounter == null && player != null) comboCounter = player.GetComponent<KoiComboCounter>();
            if (health == null && player != null) health = player.GetComponent<KoiHealth>();
            if (cameraController == null) cameraController = FindAnyObjectByType<KoiCameraController>();
            if (cameraShake == null) cameraShake = FindAnyObjectByType<KoiCameraShake>();
            if (transitionView == null) transitionView = FindAnyObjectByType<StageTransitionView>();
            if (stageController == null) stageController = FindAnyObjectByType<LevelTransitionController>();
            activeRoom = mainRoom;
        }

        private void OnEnable()
        {
            foreach (var room in rooms)
                if (room != null) room.BecameUnavailable += OnRoomUnavailable;
        }

        private void Update()
        {
            if (transitionRunning || player == null) return;
            if (inputReleaseRequired && !IsConfirmHeld()) inputReleaseRequired = false;
            SubroomTrigger candidate = null;
            for (int i = 0; i < triggers.Count; i++)
            {
                var trigger = triggers[i];
                if (HasUsableDestination(trigger) && trigger.SourceRoom == activeRoom && trigger.ContainsPlayer(player))
                {
                    candidate = trigger;
                    break;
                }
            }

            if (candidate != null)
            {
                if (selectedTrigger != candidate)
                {
                    selectedTrigger = candidate;
                    EnterDecision();
                }
                if (CanConfirm() && IsConfirmPressed())
                    transitionRoutine = StartCoroutine(Transfer(selectedTrigger));
            }
            else if (decisionActive)
            {
                ExitDecision();
            }
        }

        public void RegisterTrigger(SubroomTrigger trigger)
        {
            if (trigger == null || triggers.Contains(trigger)) return;
            triggers.Add(trigger);
            RegisterRoom(trigger.SourceRoom);
            RegisterRoom(trigger.DestinationRoom);
        }

        private void RegisterRoom(SubroomRoom room)
        {
            if (room == null || room == mainRoom || !rooms.Add(room)) return;
            if (isActiveAndEnabled) room.BecameUnavailable += OnRoomUnavailable;
            room.SetPaused(true);
            room.SetVisuals(false);
        }

        public void RegisterChunk(SubroomChunkBinding chunk)
        {
            if (chunk == null || !chunks.Add(chunk)) return;
            foreach (var room in chunk.EnumerateRooms()) RegisterRoom(room);
            foreach (var door in chunk.EnumerateDoorways())
                if (door != null) door.Bind(this, mainRoom);
            if (chunk.MainWorldPauseGroup != null) chunk.MainWorldPauseGroup.SetPaused(mainWorldPaused);
        }

        public void UnregisterChunk(SubroomChunkBinding chunk)
        {
            if (chunk == null || !chunks.Remove(chunk)) return;
            bool removesActiveRoom = false;
            foreach (var room in chunk.EnumerateRooms())
                if (room != null && room == activeRoom) removesActiveRoom = true;
            bool removesSelectedDoor = false;
            foreach (var door in chunk.EnumerateDoorways()) if (door != null && door == selectedTrigger) removesSelectedDoor = true;
            if (removesActiveRoom || removesSelectedDoor)
            {
                CancelTransfer();
                if (removesActiveRoom)
                {
                    foreach (var door in chunk.EnumerateDoorways())
                        if (door != null && door.SourceRoom == mainRoom)
                        {
                            if (player != null) player.Teleport(door.transform.position);
                            break;
                        }
                    activeRoom = mainRoom;
                    mainRoom?.SetVisuals(true);
                    RestoreMainCamera();
                }
                ExitDecision();
            }
            foreach (var door in chunk.EnumerateDoorways())
                if (door != null) door.Unbind();
            foreach (var room in chunk.EnumerateRooms())
                if (room != null) { room.BecameUnavailable -= OnRoomUnavailable; room.SetPaused(false); rooms.Remove(room); }
            if (chunk.MainWorldPauseGroup != null) chunk.MainWorldPauseGroup.SetPaused(false);
        }

        private void SetRoomPaused(SubroomRoom room, bool paused)
        {
            room?.SetPaused(paused);
            if (room != mainRoom) return;
            mainWorldPaused = paused;
            foreach (var chunk in chunks)
                if (chunk != null && chunk.MainWorldPauseGroup != null) chunk.MainWorldPauseGroup.SetPaused(paused);
        }

        public void UnregisterTrigger(SubroomTrigger trigger)
        {
            triggers.Remove(trigger);
            if (selectedTrigger == trigger || transferDoor == trigger || transferArrivalDoor == trigger)
            {
                CancelTransfer();
                selectedTrigger = null;
                if (decisionActive) ExitDecision();
            }
        }

        private static bool HasUsableDestination(SubroomTrigger trigger)
        {
            if (trigger == null || !trigger.isActiveAndEnabled ||
                (trigger.IsRandomEntrance && !trigger.HasGeneratedDestination) ||
                trigger.DestinationRoom == null || !trigger.DestinationRoom.isActiveAndEnabled ||
                trigger.DestinationRoom == trigger.SourceRoom || trigger.ArrivalAnchor == null) return false;
            var arrival = trigger.ArrivalTrigger;
            return arrival == null || (arrival.isActiveAndEnabled && arrival.GetComponent<Collider2D>().enabled);
        }

        private void OnRoomUnavailable(SubroomRoom room)
        {
            // An event publisher can retain an invocation list captured before teardown.
            if (this == null || !isActiveAndEnabled) return;
            bool occupied = activeRoom == room;
            if (!occupied && transferDestination != room &&
                (selectedTrigger == null || selectedTrigger.DestinationRoom != room)) return;
            CancelTransfer();
            room.SetPaused(false);
            room.SetVisuals(false);
            if (occupied)
            {
                activeRoom = mainRoom;
                mainRoom?.SetVisuals(true);
                if (player != null) player.Teleport(mainReturnPosition);
                RestoreMainCamera();
            }
            ExitDecision();
        }

        private void CancelTransfer()
        {
            bool interruptedTransfer = transitionRunning;
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            transitionRunning = false;
            transferDoor = null;
            transferArrivalDoor = null;
            transferDestination = null;
            if (player != null && player.IsTransitionSuspended) player.SetTransitionSuspended(false);
            if (interruptedTransfer && transitionView != null && transitionView.isActiveAndEnabled)
                transitionView.StartCoroutine(transitionView.FadeTo(0f, 0f));
        }

        private void EnterDecision()
        {
            decisionActive = true;
            SetRoomPaused(activeRoom, true);
            SetComboProtection(true);
            // Only suppress the confirmation press when the player entered the
            // doorway while already holding the confirm button. A normal
            // walk-in followed by a fresh E/X press must confirm immediately.
            inputReleaseRequired = IsConfirmHeld();
        }

        private void ExitDecision()
        {
            decisionActive = false;
            selectedTrigger = null;
            SetRoomPaused(activeRoom, false);
            if (activeRoom == mainRoom) SetComboProtection(false);
        }

        private bool CanConfirm()
        {
            if (player == null || (health != null && !health.IsAlive)) return false;
            if (stageController != null && (stageController.IsTransitioning || stageController.IsCompleted)) return false;
            return HasUsableDestination(selectedTrigger) && !inputReleaseRequired;
        }

        private static bool IsConfirmPressed()
        {
            return (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                   (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
        }

        private static bool IsConfirmHeld()
        {
            return (Keyboard.current != null && Keyboard.current.eKey.isPressed) ||
                   (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
        }

        private void SetComboProtection(bool value)
        {
            comboProtected = value;
            if (comboCounter != null) comboCounter.SetLandingResetSuppressed(value);
        }

        private IEnumerator Transfer(SubroomTrigger trigger)
        {
            transitionRunning = true;
            inputReleaseRequired = true;
            var source = activeRoom;
            var destination = trigger.DestinationRoom;
            var arrival = trigger.ArrivalAnchor;
            if (source == null || destination == null || arrival == null)
            {
                transitionRunning = false;
                yield break;
            }
            transferDoor = trigger;
            transferArrivalDoor = trigger.ArrivalTrigger;
            transferDestination = destination;

            if (transitionView != null) yield return transitionView.FadeTo(1f, fadeDuration);
            if (!HasUsableDestination(trigger))
            {
                CancelTransfer();
                ExitDecision();
                yield break;
            }
            if (source == mainRoom)
                mainReturnPosition = trigger.MainReturnAnchor != null ? trigger.MainReturnAnchor.position :
                    trigger.ArrivalTrigger != null && trigger.ArrivalTrigger.ArrivalAnchor != null ? trigger.ArrivalTrigger.ArrivalAnchor.position : trigger.transform.position;
            player.SetTransitionSuspended(true);
            SetRoomPaused(source, true);
            destination.SetVisuals(true);
            source.SetVisuals(false);
            // Restore Rigidbody2D simulation before teleporting. Teleporting
            // while simulation is disabled lets the body retain its old
            // internal position and snap back when resumed.
            player.SetTransitionSuspended(false);
            player.Teleport(arrival.position);
            activeRoom = destination;
            if (activeRoom != mainRoom && activeRoom.CameraCenter != null)
                player.SetHorizontalBoundsForCameraCenter(activeRoom.CameraCenter.position.x, UnityEngine.Camera.main);
            else
                player.RestoreDefaultHorizontalBounds();
            if (cameraShake != null) cameraShake.ClearShake();
            if (activeRoom != mainRoom && cameraController != null && activeRoom.CameraCenter != null)
                cameraController.LockPositionAt(activeRoom.CameraCenter.position);
            else if (cameraController != null)
            {
                cameraController.UnlockPosition();
                cameraController.SnapToTarget();
            }

            SetRoomPaused(destination, true);
            selectedTrigger = trigger.ArrivalTrigger != null ? trigger.ArrivalTrigger : null;
            decisionActive = selectedTrigger != null;
            SetComboProtection(activeRoom != mainRoom || decisionActive);
            if (decisionActive) inputReleaseRequired = true;
            if (transitionView != null) yield return transitionView.FadeTo(0f, fadeDuration);
            transitionRunning = false;
            transitionRoutine = null;
            transferDoor = null;
            transferArrivalDoor = null;
            transferDestination = null;
        }

        private void OnDisable()
        {
            CancelTransfer();
            SetRoomPaused(mainRoom, false);
            foreach (var room in rooms)
                if (room != null)
                {
                    room.BecameUnavailable -= OnRoomUnavailable;
                    room.SetPaused(false);
                }
            SetComboProtection(false);
            RestoreMainCamera();
        }

        private void RestoreMainCamera()
        {
            if (player != null) player.RestoreDefaultHorizontalBounds();
            if (cameraController != null)
            {
                cameraController.UnlockPosition();
                cameraController.SnapToTarget();
            }
        }
    }
}
