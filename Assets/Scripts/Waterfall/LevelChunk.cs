using UnityEngine;

namespace KoiGame.Waterfall
{
    /// <summary>
    /// Attached to each chunk prefab root.
    /// Defines Entry (strictly at local 0,0,0) and Exit (path exit point, default Y = 15).
    /// </summary>
    [SelectionBase]
    public class LevelChunk : MonoBehaviour
    {
        [Header("Anchor Transforms")]
        [Tooltip("Where the player arrives in the chunk. MUST be at local (0, 0, 0).")]
        [SerializeField] private Transform entryPoint;

        [Tooltip("Where the path leaves the chunk (connects to next chunk's Entry).")]
        [SerializeField] private Transform exitPoint;

        [Header("Chunk Dimensions")]
        [Tooltip("Standard chunk height in world units.")]
        [SerializeField] private float chunkHeight = 15f;
        [Tooltip("Playable width (from -width/2 to +width/2, default 6.0 = [-3.0, +3.0]).")]
        [SerializeField] private float playableWidth = 6f;

        [Header("Metadata Reference (Optional)")]
        [Tooltip("ScriptableObject describing this chunk's metadata.")]
        [SerializeField] private ChunkDataSO chunkData;

        public Transform EntryPoint => entryPoint;
        public Transform ExitPoint => exitPoint;
        public Vector3 EntryPosition => entryPoint != null ? entryPoint.position : transform.position;
        public Vector3 ExitPosition => exitPoint != null ? exitPoint.position : (transform.position + new Vector3(0f, chunkHeight, 0f));
        public float ChunkHeight => chunkHeight;
        public float PlayableWidth => playableWidth;
        public ChunkDataSO Data
        {
            get => chunkData;
            set => chunkData = value;
        }

        private void Reset()
        {
            AutoConfigureAnchors();
        }

        private void OnValidate()
        {
            AutoConfigureAnchors();
        }

        /// <summary>
        /// Finds or creates Entry and Exit transforms and enforces local (0,0,0) on Entry.
        /// </summary>
        public void AutoConfigureAnchors()
        {
            if (playableWidth <= 0f) playableWidth = 6f;
            if (chunkHeight <= 0f) chunkHeight = 15f;

            // Auto-locate Entry
            if (entryPoint == null)
            {
                var found = transform.Find("Entry");
                if (found != null) entryPoint = found;
            }

            // Enforce Entry at local (0, 0, 0)
            if (entryPoint != null)
            {
                if (entryPoint.localPosition != Vector3.zero)
                {
                    Debug.LogWarning($"[LevelChunk] '{name}' Entry must be at local (0, 0, 0). Automatically resetting local position.", this);
                    entryPoint.localPosition = Vector3.zero;
                }
            }

            // Auto-locate Exit
            if (exitPoint == null)
            {
                var found = transform.Find("Exit");
                if (found != null) exitPoint = found;
            }

            // Keep chunkHeight and exitPoint Y in sync
            if (exitPoint != null)
            {
                if (Mathf.Approximately(exitPoint.localPosition.y, 0f))
                {
                    exitPoint.localPosition = new Vector3(0f, chunkHeight, 0f);
                }
                else
                {
                    chunkHeight = exitPoint.localPosition.y;
                }
            }
        }

        private void OnDrawGizmos()
        {
            // 1. Draw Playable Boundary Box (X: -3 to 3, Y: 0 to chunkHeight)
            Vector3 center = transform.position + new Vector3(0f, chunkHeight * 0.5f, 0f);
            Vector3 size = new Vector3(playableWidth, chunkHeight, 0.1f);
            Gizmos.color = new Color(1f, 0.92f, 0.016f, 0.35f);
            Gizmos.DrawWireCube(center, size);

            // 2. Draw Entry Anchor (Green)
            Vector3 entryPos = EntryPosition;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(entryPos, 0.35f);

            // 3. Draw Exit Anchor (Red)
            Vector3 exitPos = ExitPosition;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(exitPos, 0.35f);

            // 4. Draw Path Connection Line (Cyan)
            Gizmos.color = new Color(0f, 0.85f, 1f, 0.7f);
            Gizmos.DrawLine(entryPos, exitPos);
        }

        private void OnDrawGizmosSelected()
        {
            // Highlight active chunk boundary in solid translucent tint
            Vector3 center = transform.position + new Vector3(0f, chunkHeight * 0.5f, 0f);
            Vector3 size = new Vector3(playableWidth, chunkHeight, 0.1f);
            Gizmos.color = new Color(0f, 0.7f, 1f, 0.08f);
            Gizmos.DrawCube(center, size);
        }
    }
}
