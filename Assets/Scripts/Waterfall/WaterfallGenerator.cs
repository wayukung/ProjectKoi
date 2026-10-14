using System.Collections.Generic;
using UnityEngine;

namespace KoiGame.Waterfall
{
    /// <summary>
    /// Procedurally generates a vertical stage by sequentially stacking chunk prefabs bottom-to-up.
    /// Aligns Chunk (N+1)'s Entry (at local 0,0,0) directly to Chunk (N)'s Exit.
    /// </summary>
    public class WaterfallGenerator : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Stage configuration describing chunk pools and stage length.")]
        [SerializeField] private StageConfigSO stageConfig;

        [Tooltip("Anchor position where Chunk 0 begins (Entry of chunk 0 will be placed here).")]
        [SerializeField] private Transform stageOrigin;

        [Tooltip("Transform parent under which spawned chunks are organized in the hierarchy.")]
        [SerializeField] private Transform chunksContainer;

        [Header("Player Integration")]
        [Tooltip("Transform of KoiPlayer to auto-position at Chunk 0 Entry.")]
        [SerializeField] private Transform playerTransform;

        [Tooltip("Automatically move player to Chunk 0 Entry upon generation.")]
        [SerializeField] private bool autoPositionPlayerAtStart = true;

        [Tooltip("Vertical spawn offset above Chunk 0 Entry position.")]
        [SerializeField] private float playerSpawnOffsetY = 0.5f;

        [Header("Continuous Outer Borders")]
        [Tooltip("Transform of left boundary border collider.")]
        [SerializeField] private Transform borderLeft;

        [Tooltip("Transform of right boundary border collider.")]
        [SerializeField] private Transform borderRight;

        [Tooltip("Auto-scale borders to span the entire generated stage height.")]
        [SerializeField] private bool autoScaleBorders = true;

        [Header("Generation Lifecycle")]
        [Tooltip("Generate automatically on Start in play mode.")]
        [SerializeField] private bool generateOnStart = true;

        [Tooltip("Use a random seed each time generation runs.")]
        [SerializeField] private bool useRandomSeed = true;

        [Tooltip("Custom seed for deterministic generation (when useRandomSeed is false).")]
        [SerializeField] private int customSeed = 1337;

        [Header("Runtime State")]
        [SerializeField] private List<LevelChunk> activeChunks = new();

        public IReadOnlyList<LevelChunk> ActiveChunks => activeChunks;
        public StageConfigSO StageConfig => stageConfig;
        public float TotalStageHeight => activeChunks.Count > 0 ? (activeChunks[activeChunks.Count - 1].ExitPosition.y - activeChunks[0].EntryPosition.y) : 0f;

        private void Start()
        {
            if (generateOnStart && stageConfig != null)
            {
                GenerateStage();
            }
        }

        /// <summary>
        /// Clears previous chunks and generates the stage sequentially from bottom to top.
        /// </summary>
        [ContextMenu("Generate Stage")]
        public void GenerateStage()
        {
            if (stageConfig == null)
            {
                Debug.LogError("[WaterfallGenerator] Cannot generate: StageConfigSO is missing!", this);
                return;
            }

            ClearStage();

            int seed = useRandomSeed ? Random.Range(1, 1000000) : customSeed;
            Random.InitState(seed);

            // Container setup
            Transform parentTransform = chunksContainer != null ? chunksContainer : transform;

            Vector3 nextSpawnPosition = stageOrigin != null ? stageOrigin.position : transform.position;

            ChunkDataSO lastSpawnedData = null;
            int consecutiveCount = 0;

            for (int slot = 0; slot < stageConfig.totalChunks; slot++)
            {
                ChunkDataSO selectedData = SelectChunkForSlot(slot, lastSpawnedData, consecutiveCount);
                if (selectedData == null || selectedData.prefab == null)
                {
                    Debug.LogError($"[WaterfallGenerator] Failed to find valid chunk prefab for slot {slot}!", this);
                    break;
                }

                // Instantiate next chunk root directly at nextSpawnPosition
                // Since LevelChunk's Entry is at local (0, 0, 0), this guarantees Entry coincides with nextSpawnPosition!
                GameObject chunkObj = Instantiate(selectedData.prefab, nextSpawnPosition, Quaternion.identity, parentTransform);
                chunkObj.name = $"Chunk_{slot:D2}_{selectedData.prefab.name}";

                LevelChunk chunk = chunkObj.GetComponent<LevelChunk>();
                if (chunk == null)
                {
                    chunk = chunkObj.AddComponent<LevelChunk>();
                }

                chunk.Data = selectedData;
                activeChunks.Add(chunk);

                // Prepare next spawn position for next chunk's Entry
                nextSpawnPosition = chunk.ExitPosition;

                // Track consecutive spawns
                if (selectedData == lastSpawnedData)
                {
                    consecutiveCount++;
                }
                else
                {
                    lastSpawnedData = selectedData;
                    consecutiveCount = 1;
                }
            }

            // Position player at chunk 0 Entry
            if (autoPositionPlayerAtStart && activeChunks.Count > 0)
            {
                PositionPlayerAtStart();
            }

            // Scale borders to cover full stage height
            if (autoScaleBorders && activeChunks.Count > 0)
            {
                AdjustBorders();
            }

            Debug.Log($"[WaterfallGenerator] Successfully generated stage '{stageConfig.stageName}' with {activeChunks.Count} chunks. Total Height: {TotalStageHeight:F1} units (Seed: {seed}).", this);
        }

        /// <summary>
        /// Clears all active spawned chunks.
        /// </summary>
        [ContextMenu("Clear Stage")]
        public void ClearStage()
        {
            for (int i = activeChunks.Count - 1; i >= 0; i--)
            {
                if (activeChunks[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(activeChunks[i].gameObject);
                    }
                    else
                    {
                        DestroyImmediate(activeChunks[i].gameObject);
                    }
                }
            }
            activeChunks.Clear();

            // Also clean up any loose children in container if in editor
            Transform parentTransform = chunksContainer != null ? chunksContainer : transform;
            if (!Application.isPlaying && parentTransform != null)
            {
                for (int i = parentTransform.childCount - 1; i >= 0; i--)
                {
                    Transform child = parentTransform.GetChild(i);
                    if (child.name.StartsWith("Chunk_"))
                    {
                        DestroyImmediate(child.gameObject);
                    }
                }
            }
        }

        [ContextMenu("Regenerate Stage")]
        public void RegenerateStage()
        {
            GenerateStage();
        }

        /// <summary>
        /// Selects an appropriate ChunkDataSO for a given stage slot index using weighted random selection.
        /// </summary>
        private ChunkDataSO SelectChunkForSlot(int slotIndex, ChunkDataSO lastData, int consecutiveCount)
        {
            List<ChunkDataSO> rawPool = stageConfig.GetPoolForSlot(slotIndex);
            if (rawPool == null || rawPool.Count == 0) return null;

            // Filter valid chunks for this slot
            List<ChunkDataSO> candidates = new();
            foreach (var data in rawPool)
            {
                if (data == null || data.prefab == null) continue;
                if (!data.CanSpawnAtSlot(slotIndex)) continue;

                // Consecutive constraint
                if (data == lastData && consecutiveCount >= data.maxConsecutiveSpawns) continue;

                candidates.Add(data);
            }

            // Fallback to raw pool if filtered is empty
            if (candidates.Count == 0)
            {
                foreach (var data in rawPool)
                {
                    if (data != null && data.prefab != null)
                    {
                        candidates.Add(data);
                    }
                }
            }

            if (candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];

            // Weighted random selection
            float totalWeight = 0f;
            foreach (var candidate in candidates)
            {
                totalWeight += Mathf.Max(0.1f, candidate.selectionWeight);
            }

            float roll = Random.Range(0f, totalWeight);
            float cumulative = 0f;

            foreach (var candidate in candidates)
            {
                cumulative += Mathf.Max(0.1f, candidate.selectionWeight);
                if (roll <= cumulative)
                {
                    return candidate;
                }
            }

            return candidates[candidates.Count - 1];
        }

        /// <summary>
        /// Positions the player at Chunk 0's Entry point.
        /// </summary>
        private void PositionPlayerAtStart()
        {
            if (playerTransform == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null) playerTransform = player.transform;
                else
                {
                    var koi = FindAnyObjectByType<Player.KoiMovement>();
                    if (koi != null) playerTransform = koi.transform;
                }
            }

            if (playerTransform != null && activeChunks.Count > 0)
            {
                Vector3 startPos = activeChunks[0].EntryPosition + new Vector3(0f, playerSpawnOffsetY, 0f);
                // Keep player's original Z depth
                startPos.z = playerTransform.position.z;
                playerTransform.position = startPos;

                if (playerTransform.TryGetComponent<Rigidbody2D>(out var rb))
                {
                    rb.linearVelocity = Vector2.zero;
                }
            }
        }

        /// <summary>
        /// Adjusts continuous outer borders to span the full vertical stage height.
        /// </summary>
        private void AdjustBorders()
        {
            if (activeChunks.Count == 0) return;

            float bottomY = activeChunks[0].EntryPosition.y;
            float topY = activeChunks[activeChunks.Count - 1].ExitPosition.y;
            float totalHeight = topY - bottomY;
            float centerY = (bottomY + topY) * 0.5f;

            if (borderLeft != null)
            {
                borderLeft.position = new Vector3(borderLeft.position.x, centerY, borderLeft.position.z);
                Vector3 scale = borderLeft.localScale;
                scale.y = totalHeight;
                borderLeft.localScale = scale;
            }

            if (borderRight != null)
            {
                borderRight.position = new Vector3(borderRight.position.x, centerY, borderRight.position.z);
                Vector3 scale = borderRight.localScale;
                scale.y = totalHeight;
                borderRight.localScale = scale;
            }
        }
    }
}
