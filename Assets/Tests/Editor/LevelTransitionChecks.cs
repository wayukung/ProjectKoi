using UnityEngine;
using KoiGame.Waterfall;

namespace KoiGame.Tests
{
    /// <summary>Focused checks for the stage transition contracts.</summary>
    public static class LevelTransitionChecks
    {
        public static string Run()
        {
            int passed = 0;
            int failed = 0;
            void Check(string name, bool condition)
            {
                if (condition) passed++;
                else { failed++; Debug.LogError("[LevelTransitionChecks] FAIL " + name); }
            }

            var config = ScriptableObject.CreateInstance<RunConfigSO>();
            try
            {
                Check("run config exposes three stage slots", config.StageCount == 3);
                Check("invalid empty config is rejected", !config.Validate(out _));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }

            return $"LevelTransitionChecks: {passed} passed, {failed} failed";
        }
    }
}
