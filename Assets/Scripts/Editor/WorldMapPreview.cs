using EpochOfWar.WorldMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Editor
{
    [InitializeOnLoad]
    public static class WorldMapPreview
    {
        const string MenuPath = "Epoch of War/World Map Preview";
        const string MapPath = "Assets/Scenes/WorldMap_Main.unity";
        const string Key = "EpochOfWar.ShowMapPreview";
        static SpriteRenderer preview;
        static double nextCheck;

        static WorldMapPreview()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                if (state == PlayModeStateChange.EnteredEditMode) Refresh();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.quitting += Clear;
            EditorSceneManager.sceneClosing += (scene, _) =>
            {
                if (preview && scene.path == MapPath) Clear();
            };
        }

        [MenuItem(MenuPath)]
        static void Toggle()
        {
            SessionState.SetBool(Key, !SessionState.GetBool(Key, true));
            Refresh();
        }

        [MenuItem(MenuPath, true)]
        static bool Validate()
        {
            Menu.SetChecked(MenuPath, SessionState.GetBool(Key, true));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 0.4;
            Refresh();
        }

        public static void Clear()
        {
            if (preview) Object.DestroyImmediate(preview.gameObject);
            preview = null;
        }

        public static void Refresh()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer ||
                !scene.isLoaded || scene.path != MapPath ||
                !SessionState.GetBool(Key, true) || PrefabStageUtility.GetCurrentPrefabStage() != null)
            {
                Clear();
                return;
            }

            WorldMapController map = null;
            Camera camera = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!map) map = root.GetComponent<WorldMapController>();
                if (!camera && root.CompareTag("MainCamera")) camera = root.GetComponent<Camera>();
            }
            if (!map || !map.enabled || !map.gameObject.activeInHierarchy || !map.PreviewMap ||
                !camera || !camera.isActiveAndEnabled || !camera.orthographic)
            {
                Clear();
                return;
            }

            if (!preview)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags("World Map (Editor Preview)",
                    HideFlags.HideAndDontSave, typeof(SpriteRenderer));
                preview = go.GetComponent<SpriteRenderer>();
                preview.sortingOrder = short.MinValue;
            }

            // Match the runtime CanvasScaler (1920x1080, width/height match = 0.5).
            var sprite = map.PreviewMap;
            float height = 2 * camera.orthographicSize * Mathf.Sqrt(camera.aspect / (16f / 9f))
                           * WorldMapController.PreviewZoom;
            var size = new Vector2(height * 16 / 9, height);
            var bounds = sprite.bounds;
            var scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, 1);
            Vector3 position = camera.transform.position + Vector3.Scale(size, WorldMapController.PreviewOffset)
                               - Vector3.Scale(bounds.center, scale);
            position.z = map.transform.position.z;
            if (preview.sprite == sprite && preview.transform.position == position &&
                preview.transform.localScale == scale) return;
            preview.sprite = sprite;
            preview.transform.position = position;
            preview.transform.localScale = scale;
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
    }
}
