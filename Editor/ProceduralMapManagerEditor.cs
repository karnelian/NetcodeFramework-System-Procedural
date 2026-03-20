#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using NetcodeFramework.Shared;

namespace GenreFramework.Procedural.Editor
{
    /// <summary>
    /// ProceduralMapManager의 CustomEditor.
    /// Inspector에서 바로 Generate/Clear + 시드 입력 가능.
    /// </summary>
    [CustomEditor(typeof(ProceduralMapManager))]
    public class ProceduralMapManagerEditor : UnityEditor.Editor
    {
        private int _previewSeed = 12345;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var manager = (ProceduralMapManager)target;

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("=== Map Preview ===", EditorStyles.boldLabel);

            _previewSeed = EditorGUILayout.IntField("Preview Seed", _previewSeed);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Generate", GUILayout.Height(30)))
            {
                if (manager.Generator == null)
                    (manager as IManagerInitializable)?.Initialize();

                if (manager.Generator != null)
                {
                    manager.Generate(_previewSeed);
                    SceneView.RepaintAll();
                }
                else
                {
                    Debug.LogWarning("[MapManagerEditor] Settings를 할당해주세요");
                }
            }

            if (GUILayout.Button("Random", GUILayout.Height(30)))
            {
                if (manager.Generator == null)
                    (manager as IManagerInitializable)?.Initialize();

                if (manager.Generator != null)
                {
                    _previewSeed = UnityEngine.Random.Range(0, int.MaxValue);
                    manager.Generate(_previewSeed);
                    SceneView.RepaintAll();
                }
            }

            if (GUILayout.Button("Clear", GUILayout.Height(30)))
            {
                manager.Clear();
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndHorizontal();

            // 현재 상태 표시
            if (manager.IsMapGenerated)
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.HelpBox(
                    $"Seed: {manager.CurrentSeed}\n" +
                    $"Children: {manager.transform.childCount}",
                    MessageType.Info);
            }
        }
    }
}
#endif
