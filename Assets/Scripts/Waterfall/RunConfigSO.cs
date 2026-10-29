using System;
using UnityEngine;

namespace KoiGame.Waterfall
{
    [CreateAssetMenu(fileName = "RunConfig_", menuName = "Koi/Waterfall/Run Config")]
    public sealed class RunConfigSO : ScriptableObject
    {
        [Serializable]
        public class LevelDefinition
        {
            public string levelName = "Level 1";
            public StageConfigSO[] stages = new StageConfigSO[3];
        }

        [SerializeField] private LevelDefinition[] levels = new LevelDefinition[2]
        {
            new LevelDefinition { levelName = "Level 1", stages = new StageConfigSO[3] },
            new LevelDefinition { levelName = "Level 2", stages = new StageConfigSO[3] }
        };

        public int LevelCount => levels?.Length ?? 0;
        public int StageCount => LevelCount * 3;
        public LevelDefinition[] Levels => levels;

        public StageConfigSO GetStage(int flattenedIndex)
        {
            if (flattenedIndex < 0 || flattenedIndex >= StageCount) return null;
            return levels[flattenedIndex / 3].stages[flattenedIndex % 3];
        }

        public bool Validate(out string error)
        {
            if (levels == null || levels.Length != 2)
            {
                error = "RunConfig must contain exactly two levels.";
                return false;
            }

            for (int level = 0; level < levels.Length; level++)
            {
                if (levels[level] == null || levels[level].stages == null || levels[level].stages.Length != 3)
                {
                    error = $"Level {level + 1} must contain exactly three stage configurations.";
                    return false;
                }

                for (int stage = 0; stage < 3; stage++)
                {
                    StageConfigSO config = levels[level].stages[stage];
                    if (config == null)
                    {
                        error = $"Level {level + 1}, Stage {stage + 1} is missing its configuration.";
                        return false;
                    }
                    if (config.totalChunks < 2)
                    {
                        error = $"{config.name} must contain at least 2 chunks so it has a start and summit chunk.";
                        return false;
                    }
                    if (config.startChunkPool == null || config.startChunkPool.Count == 0 ||
                        config.endChunkPool == null || config.endChunkPool.Count == 0)
                    {
                        error = $"{config.name} must have start and summit chunk pools.";
                        return false;
                    }
                    if (config.totalChunks > 2 && (config.middleChunkPool == null || config.middleChunkPool.Count == 0))
                    {
                        error = $"{config.name} must have a middle chunk pool when it contains more than two chunks.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }
    }
}
