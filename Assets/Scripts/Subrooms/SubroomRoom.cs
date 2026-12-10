using UnityEngine;

namespace KoiGame.Subrooms
{
    public sealed class SubroomRoom : MonoBehaviour
    {
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private SubroomWorldPauseGroup pauseGroup;
        [SerializeField] private Transform cameraCenter;
        [SerializeField] private Transform arrivalAnchor;

        public GameObject VisualRoot => visualRoot;
        public SubroomWorldPauseGroup PauseGroup => pauseGroup;
        public Transform CameraCenter => cameraCenter;
        public Transform ArrivalAnchor => arrivalAnchor;
        public event System.Action<SubroomRoom> BecameUnavailable;

        private void OnDisable() => BecameUnavailable?.Invoke(this);

        public void SetVisuals(bool visible)
        {
            if (visualRoot != null) visualRoot.SetActive(visible);
        }

        public void SetPaused(bool paused)
        {
            if (pauseGroup != null) pauseGroup.SetPaused(paused);
        }
    }
}
