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
        [SerializeField] private SubroomRoom subroom;
        [SerializeField] private float fadeDuration = 0.25f;

        private readonly List<SubroomTrigger> triggers = new List<SubroomTrigger>();
        private SubroomRoom activeRoom;
        private SubroomTrigger selectedTrigger;
        private bool decisionActive;
        private bool transitionRunning;
        private bool inputReleaseRequired;
        private bool comboProtected;
        private Coroutine transitionRoutine;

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
            if (subroom != null) subroom.SetVisuals(false);
        }

        private void Update()
        {
            if (transitionRunning || player == null) return;
            if (inputReleaseRequired && !IsConfirmHeld()) inputReleaseRequired = false;
            SubroomTrigger candidate = null;
            for (int i = 0; i < triggers.Count; i++)
            {
                var trigger = triggers[i];
                if (trigger != null && trigger.SourceRoom == activeRoom && trigger.ContainsPlayer(player))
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
            if (trigger != null && !triggers.Contains(trigger)) triggers.Add(trigger);
        }

        public void UnregisterTrigger(SubroomTrigger trigger)
        {
            triggers.Remove(trigger);
            if (selectedTrigger == trigger)
            {
                selectedTrigger = null;
                if (decisionActive) ExitDecision();
            }
        }

        private void EnterDecision()
        {
            decisionActive = true;
            activeRoom?.SetPaused(true);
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
            activeRoom?.SetPaused(false);
            if (activeRoom == mainRoom) SetComboProtection(false);
        }

        private bool CanConfirm()
        {
            if (player == null || (health != null && !health.IsAlive)) return false;
            if (stageController != null && (stageController.IsTransitioning || stageController.IsCompleted)) return false;
            return selectedTrigger != null && selectedTrigger.DestinationRoom != null && selectedTrigger.ArrivalAnchor != null && !inputReleaseRequired;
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

            if (transitionView != null) yield return transitionView.FadeTo(1f, fadeDuration);
            player.SetTransitionSuspended(true);
            source.SetPaused(true);
            destination.SetVisuals(true);
            source.SetVisuals(false);
            // Restore Rigidbody2D simulation before teleporting. Teleporting
            // while simulation is disabled lets the body retain its old
            // internal position and snap back when resumed.
            player.SetTransitionSuspended(false);
            player.Teleport(arrival.position);
            activeRoom = destination;
            if (activeRoom == subroom && subroom.CameraCenter != null)
                player.SetHorizontalBoundsForCameraCenter(subroom.CameraCenter.position.x, UnityEngine.Camera.main);
            else
                player.RestoreDefaultHorizontalBounds();
            if (cameraShake != null) cameraShake.ClearShake();
            if (activeRoom == subroom && cameraController != null && subroom.CameraCenter != null)
                cameraController.LockPositionAt(subroom.CameraCenter.position);
            else if (cameraController != null)
            {
                cameraController.UnlockPosition();
                cameraController.SnapToTarget();
            }

            destination.SetPaused(true);
            selectedTrigger = trigger.ArrivalTrigger != null ? trigger.ArrivalTrigger : null;
            decisionActive = selectedTrigger != null;
            SetComboProtection(activeRoom != mainRoom || decisionActive);
            if (decisionActive) inputReleaseRequired = true;
            if (transitionView != null) yield return transitionView.FadeTo(0f, fadeDuration);
            transitionRunning = false;
            transitionRoutine = null;
        }

        private void OnDisable()
        {
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            transitionRunning = false;
            if (player != null && player.IsTransitionSuspended) player.SetTransitionSuspended(false);
            activeRoom?.SetPaused(false);
            SetComboProtection(false);
            if (cameraController != null)
            {
                cameraController.UnlockPosition();
                cameraController.SnapToTarget();
            }
        }
    }
}
