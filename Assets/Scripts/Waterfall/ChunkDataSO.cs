using UnityEngine;

namespace KoiGame.Waterfall
{
    public enum ChunkType
    {
        Start,      // Slot 0 (player start pool, calm water)
        Standard,   // Slots 1-8 (core platforming & navigation)
        Challenge,  // Slots 4-8 (dense obstacles/predators)
        Rest,       // Slots 3-7 (guaranteed ground/safe pool)
        Summit      // Slot 9 (stage end, clear trigger, tranquil pool)
    }

    [CreateAssetMenu(fileName = "ChunkData_", menuName = "Koi/Waterfall/Chunk Data")]
    public class ChunkDataSO : ScriptableObject
    {
        [Header("Prefab Reference")]
        [Tooltip("The chunk prefab with LevelChunk component, Entry at local (0,0,0), and Exit.")]
        public GameObject prefab;

        [Header("Classification")]
        [Tooltip("Category defining where and how this chunk should spawn in a stage.")]
        public ChunkType chunkType = ChunkType.Standard;

        [Range(1, 5)]
        [Tooltip("Difficulty rating (1 = easiest, 5 = hardest).")]
        public int difficulty = 1;

        [Header("Spawn Rules & Constraints")]
        [Range(1f, 100f)]
        [Tooltip("Relative weight for random selection (higher = more likely).")]
        public float selectionWeight = 10f;

        [Range(0, 9)]
        [Tooltip("Earliest stage slot index (0-9) where this chunk may appear.")]
        public int minStageIndex = 0;

        [Range(0, 9)]
        [Tooltip("Latest stage slot index (0-9) where this chunk may appear.")]
        public int maxStageIndex = 9;

        [Range(1, 5)]
        [Tooltip("Maximum consecutive occurrences of this exact chunk.")]
        public int maxConsecutiveSpawns = 1;

        [TextArea(2, 4)]
        [Tooltip("Designer notes on obstacles, enemy types, or jumps in this chunk.")]
        public string notes;

        /// <summary>
        /// Validates if this chunk can be placed at the given stage slot index.
        /// </summary>
        public bool CanSpawnAtSlot(int slotIndex)
        {
            if (prefab == null) return false;
            return slotIndex >= minStageIndex && slotIndex <= maxStageIndex;
        }

        private void OnValidate()
        {
            if (minStageIndex > maxStageIndex)
            {
                minStageIndex = maxStageIndex;
            }
        }
    }
}
