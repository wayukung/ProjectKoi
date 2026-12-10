using System;
using System.Collections.Generic;
using UnityEngine;

namespace KoiGame.Waterfall
{
    [CreateAssetMenu(fileName = "StageConfig_", menuName = "Koi/Waterfall/Stage Config")]
    public class StageConfigSO : ScriptableObject
    {
        [Serializable]
        public class FixedChunk
        {
            [Tooltip("Zero-based chunk index: 0 is the start, and the last index is the summit.")]
            public int chunkIndex = 1;
            [Tooltip("Randomly choose one of these chunk assets for this index. Selection uses each asset's Selection Weight.")]
            public List<ChunkDataSO> chunkPool = new();
        }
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

        [Header("Fixed Middle Chunks")]
        [Tooltip("Optional guaranteed chunks at specific zero-based middle indices. Start and summit remain controlled by their pools.")]
        public List<FixedChunk> fixedChunks = new();

        public bool ValidateFixedChunks(out string error)
        {
            var indices = new HashSet<int>();
            if (fixedChunks != null)
                foreach (var entry in fixedChunks)
                {
                    if (entry == null || entry.chunkPool == null || entry.chunkPool.Count == 0)
                    {
                        error = $"{name}: each fixed chunk index must have at least one pooled chunk.";
                        return false;
                    }
                    if (entry.chunkIndex < 1 || entry.chunkIndex >= totalChunks - 1)
                    {
                        error = $"{name}: fixed chunk index {entry.chunkIndex} must be between 1 and {totalChunks - 2}.";
                        return false;
                    }
                    if (!indices.Add(entry.chunkIndex))
                    {
                        error = $"{name}: fixed chunk index {entry.chunkIndex} is assigned more than once.";
                        return false;
                    }
                    foreach (var chunk in entry.chunkPool)
                        if (chunk == null || chunk.prefab == null)
                        {
                            error = $"{name}: fixed chunk index {entry.chunkIndex} contains a missing chunk asset or prefab.";
                            return false;
                        }
                }
            error = null;
            return true;
        }

        public ChunkDataSO GetFixedChunk(int slotIndex, System.Random random)
        {
            if (fixedChunks != null)
                foreach (var entry in fixedChunks)
                {
                    if (entry == null || entry.chunkIndex != slotIndex || entry.chunkPool == null || entry.chunkPool.Count == 0) continue;
                    float totalWeight = 0f;
                    foreach (var chunk in entry.chunkPool) totalWeight += Mathf.Max(0.1f, chunk.selectionWeight);
                    double roll = random.NextDouble() * totalWeight;
                    float cumulative = 0f;
                    foreach (var chunk in entry.chunkPool)
                    {
                        cumulative += Mathf.Max(0.1f, chunk.selectionWeight);
                        if (roll <= cumulative) return chunk;
                    }
                    return entry.chunkPool[entry.chunkPool.Count - 1];
                }
            return null;
        }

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
