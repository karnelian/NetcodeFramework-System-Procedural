#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using NetcodeFramework.Shared;

namespace GenreFramework.Procedural.Editor
{
    public static class ProceduralMapEditorMenu
    {
        private static ProceduralMapManager FindManager()
        {
            var manager = ProceduralMapManager.HasInstance
                ? ProceduralMapManager.instance
                : Object.FindAnyObjectByType<ProceduralMapManager>();

            if (manager == null)
            {
                Debug.LogWarning("[ProceduralMapEditorMenu] ProceduralMapManager가 씬에 없습니다. 씬에 추가해주세요.");
                return null;
            }

            // Settings 참조가 깨져있으면 자동으로 찾아서 할당
            var so = new SerializedObject(manager);
            var settingsProp = so.FindProperty("_settings");
            if (settingsProp.objectReferenceValue == null)
            {
                var guids = AssetDatabase.FindAssets("t:MapGeneratorSettings");
                if (guids.Length > 0)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    settingsProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<MapGeneratorSettings>(path);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"[ProceduralMapEditorMenu] Settings 자동 할당: {path}");
                }
                else
                {
                    Debug.LogWarning("[ProceduralMapEditorMenu] MapGeneratorSettings SO를 찾을 수 없습니다.");
                    return null;
                }
            }

            if (manager.Generator == null)
                (manager as IManagerInitializable)?.Initialize();

            return manager;
        }

        [MenuItem("NetcodeFramework/Procedural/Generate Map Preview (Random Seed)")]
        public static void GenerateRandomPreview()
        {
            var manager = FindManager();
            if (manager == null) return;

            var seed = UnityEngine.Random.Range(0, int.MaxValue);
            manager.Generate(seed);
            SceneView.RepaintAll();
            Debug.Log($"[ProceduralMapEditorMenu] Map 미리보기 생성 완료 (seed: {seed})");
        }

        [MenuItem("NetcodeFramework/Procedural/Generate Map Preview (Seed: 12345)")]
        public static void GenerateFixedPreview()
        {
            var manager = FindManager();
            if (manager == null) return;

            manager.Generate(12345);
            SceneView.RepaintAll();
            Debug.Log("[ProceduralMapEditorMenu] Map 미리보기 생성 완료 (seed: 12345)");
        }

        [MenuItem("NetcodeFramework/Procedural/Clear Map")]
        public static void ClearArena()
        {
            var manager = FindManager();
            if (manager == null) return;

            manager.Clear();
            SceneView.RepaintAll();
            Debug.Log("[ProceduralMapEditorMenu] Map 초기화 완료");
        }
    }
}
#endif
