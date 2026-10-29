using System.Collections.Generic;
using UnityEngine;

namespace KoiGame.Waterfall
{
    [CreateAssetMenu(fileName = "StageConfig_", menuName = "Koi/Waterfall/Stage Config")]
    public class StageConfigSO : ScriptableObject
    {
        [Header("Stage Identity")]
        public string stageName = "Stage 1 - Rapid Ascent";

        [Header("Stage Structure")]
        [Range(1, 50)]
        [Tooltip("Total number of chunks in this stage (the current run format uses 12).")]
        public int totalChunks = 12;

        [Tooltip("Standard chunk height in world units.")]
        public float chunkHeight = 15f;

        [Tooltip("Side-specific room prefabs used by random-room doorways in generated chunks.")]
        public KoiGame.Subrooms.SubroomCatalogSO subroomCatalog;

        [Header("Chunk Pools")]
        [Tooltip("Pool of start chunks for Slot 0 (safe player spawn area).")]
        public List<ChunkDataSO> startChunkPool = new();

        [Tooltip("Pool of middle gameplay chunks for Slots 1 to 10.")]
        public List<ChunkDataSO> middleChunkPool = new();

        [Tooltip("Pool of summit/end chunks for Slot 11 (stage clear, summit goal).")]
        public List<ChunkDataSO> endChunkPool = new();

        [Header("Difficulty Curve")]
        [Tooltip("Target difficulty across slots 1 to 8 (X axis: slot index 1..8, Y axis: target difficulty 1..5).")]
        public AnimationCurve difficultyCurve = AnimationCurve.Linear(1f, 1f, 8f, 4f);

        /// <summary>
        /// Retrieves the appropriate pool for a given chunk slot index (0 to totalChunks - 1).
        /// </summary>
        public List<ChunkDataSO> GetPoolForSlot(int slotIndex)
        {
            if (slotIndex == 0) return startChunkPool;
            if (slotIndex == totalChunks - 1) return endChunkPool;
            return middleChunkPool;
        }
    }
}
