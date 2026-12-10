using UnityEditor;
using UnityEngine;

namespace KoiGame.Waterfall.Editor
{
    [CustomEditor(typeof(WaterfallGenerator))]
    public class WaterfallGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var generator = (WaterfallGenerator)target;

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("Procedural Generation Controls", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.3f, 0.85f, 0.4f);
            if (GUILayout.Button("Generate Stage", GUILayout.Height(32)))
            {
                Undo.RegisterFullObjectHierarchyUndo(generator.gameObject, "Generate Stage");
                generator.GenerateStage();
                EditorUtility.SetDirty(generator);
            }

            GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
            if (GUILayout.Button("Clear Stage", GUILayout.Height(32)))
            {
                Undo.RegisterFullObjectHierarchyUndo(generator.gameObject, "Clear Stage");
                generator.ClearStage();
                EditorUtility.SetDirty(generator);
            }
            EditorGUILayout.EndHorizontal();

            GUI.backgroundColor = Color.white;

            // Info box
            if (generator.ActiveChunks != null && generator.ActiveChunks.Count > 0)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.HelpBox($"Active Chunks: {generator.ActiveChunks.Count}\nTotal Stage Height: {generator.TotalStageHeight:F1} units", MessageType.Info);
            }
        }
    }
}
