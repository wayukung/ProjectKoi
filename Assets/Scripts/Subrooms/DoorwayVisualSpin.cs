using UnityEngine;

namespace KoiGame.Subrooms
{
    public sealed class DoorwayVisualSpin : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 45f;
        private void Update() => transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
    }
}
