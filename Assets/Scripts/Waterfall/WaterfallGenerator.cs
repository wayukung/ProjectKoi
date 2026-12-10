using System.Collections.Generic;
using UnityEngine;
using KoiGame.Subrooms;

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
        [SerializeField] private float playerSpawnOffsetY = 0.8f;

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
        public bool GenerateOnStart { get => generateOnStart; set => generateOnStart = value; }
        public Vector3 PlayerStartPosition => activeChunks.Count > 0
            ? new Vector3(activeChunks[0].EntryPosition.x, activeChunks[0].EntryPosition.y + playerSpawnOffsetY, playerTransform != null ? playerTransform.position.z : 0f)
            : transform.position;
        public float TotalStageHeight => activeChunks.Count > 0 ? (activeChunks[activeChunks.Count - 1].ExitPosition.y - activeChunks[0].EntryPosition.y) : 0f;

        public bool TryGenerateStage(StageConfigSO config, out string error, bool positionPlayer = true)
        {
            if (config == null)
            {
                error = "Stage configuration is missing.";
                return false;
            }

            if (!HasUsablePools(config))
            {
                error = $"{config.name} does not have usable start, middle, and summit chunk pools.";
                return false;
            }

            if (!config.ValidateFixedChunks(out error)) return false;

            Transform parentTransform = chunksContainer != null ? chunksContainer : transform;
            UnityEngine.Random.State randomState = UnityEngine.Random.state;
            var stagingRoot = new GameObject("__StageStaging").transform;
            stagingRoot.SetParent(parentTransform, false);
            stagingRoot.gameObject.SetActive(false);
            var candidates = new List<LevelChunk>();
            Vector3 nextSpawnPosition = stageOrigin != null ? stageOrigin.position : transform.position;
            ChunkDataSO lastSpawnedData = null;
            int consecutiveCount = 0;
            var fixedChunkRandom = new System.Random(SubroomGenerationPass.CreateSeed(randomState));
            try
            {
                for (int slot = 0; slot < config.totalChunks; slot++)
                {
                    ChunkDataSO selectedData = config.GetFixedChunk(slot, fixedChunkRandom) ?? SelectChunkForSlot(config, slot, lastSpawnedData, consecutiveCount);
                    if (selectedData == null || selectedData.prefab == null)
                        throw new System.InvalidOperationException($"No valid chunk prefab for slot {slot}.");
                    GameObject chunkObj = Instantiate(selectedData.prefab, nextSpawnPosition, Quaternion.identity, stagingRoot);
                    chunkObj.name = $"Chunk_{slot:D2}_{selectedData.prefab.name}";
                    LevelChunk chunk = chunkObj.GetComponent<LevelChunk>() ?? chunkObj.AddComponent<LevelChunk>();
                    chunk.Data = selectedData;
                    candidates.Add(chunk);
                    nextSpawnPosition = chunk.ExitPosition;
                    if (selectedData == lastSpawnedData) consecutiveCount++;
                    else { lastSpawnedData = selectedData; consecutiveCount = 1; }
                }
                if (!SubroomGenerationPass.TryPopulate(candidates, config.subroomCatalog, SubroomGenerationPass.CreateSeed(randomState), out error))
                    throw new System.InvalidOperationException(error);
            }
            catch (System.Exception exception)
            {
                UnityEngine.Random.state = randomState;
                DestroyStageObject(stagingRoot.gameObject);
                error = exception.Message;
                return false;
            }

            UnityEngine.Random.state = randomState;

            for (int i = activeChunks.Count - 1; i >= 0; i--)
            {
                if (activeChunks[i] == null) continue;
                DestroyStageObject(activeChunks[i].gameObject);
            }
            activeChunks.Clear();
            stageConfig = config;
            for (int i = 0; i < candidates.Count; i++)
            {
                candidates[i].transform.SetParent(parentTransform, true);
                candidates[i].gameObject.SetActive(true);
                activeChunks.Add(candidates[i]);
            }
            DestroyStageObject(stagingRoot.gameObject);
            if (positionPlayer && autoPositionPlayerAtStart) PositionPlayerAtStart();
            if (autoScaleBorders) AdjustBorders();

            error = null;
            return true;
        }

        private bool HasUsablePools(StageConfigSO config)
        {
            if (config.totalChunks < 2 || config.startChunkPool == null || config.startChunkPool.Count == 0
                || config.endChunkPool == null || config.endChunkPool.Count == 0)
                return false;
            return config.totalChunks == 2
                || (config.middleChunkPool != null && config.middleChunkPool.Count > 0);
        }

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
            int seed = useRandomSeed ? Random.Range(1, 1000000) : customSeed;
            var previousRandom = Random.state;
            try
            {
                Random.InitState(seed);
                if (!TryGenerateStage(stageConfig, out string error))
                {
                    Debug.LogError($"[WaterfallGenerator] Cannot generate: {error}", this);
                    return;
                }
                Debug.Log($"[WaterfallGenerator] Generated '{stageConfig.stageName}' with {activeChunks.Count} chunks (Seed: {seed}).", this);
            }
            finally { Random.state = previousRandom; }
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
                    DestroyStageObject(activeChunks[i].gameObject);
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

        private static void DestroyStageObject(GameObject target)
        {
            if (target == null) return;
            target.SetActive(false);
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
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
            => SelectChunkForSlot(stageConfig, slotIndex, lastData, consecutiveCount);

        private ChunkDataSO SelectChunkForSlot(StageConfigSO config, int slotIndex, ChunkDataSO lastData, int consecutiveCount)
        {
            List<ChunkDataSO> rawPool = config.GetPoolForSlot(slotIndex);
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
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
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
