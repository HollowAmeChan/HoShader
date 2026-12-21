using System;
using HoUrpExtension.Atmosphere;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HoUrpExtension.Editor.Spatial
{
    // Dependency hashes belong in the editor, never on the per-camera path.
    [InitializeOnLoad]
    internal static class HoVisibilityValidation
    {
        private static bool queued;

        static HoVisibilityValidation()
        {
            EditorApplication.projectChanged += Schedule;
            EditorApplication.hierarchyChanged += Schedule;
            EditorSceneManager.sceneOpened += OnOpened;
            Undo.undoRedoPerformed += Schedule;
            Undo.postprocessModifications += OnModified;
            Schedule();
        }

        private static void OnOpened(Scene scene, OpenSceneMode mode) => Schedule();

        private static UndoPropertyModification[] OnModified(UndoPropertyModification[] changes)
        {
            foreach (var change in changes)
                if (change.currentValue?.target is Material or Mesh or MeshRenderer or MeshFilter or HoAtmosphereRegion)
                {
                    Schedule();
                    break;
                }
            return changes;
        }

        private static void Schedule()
        {
            if (queued || Application.isPlaying || BuildPipeline.isBuildingPlayer) return;
            queued = true;
            EditorApplication.delayCall += Check;
        }

        private static void Check()
        {
            queued = false;
            if (Application.isPlaying || BuildPipeline.isBuildingPlayer) return;
            var region = HoAtmosphereRegionRegistry.Single;
            if (!region || !region.spatial?.asset) return;
            region.spatial.stale = !Current(region);
        }

        internal static bool Current(HoAtmosphereRegion region)
        {
            if (!region) return false;
            var binding = region.spatial;
            if (!binding?.asset || binding.casters == null || binding.casters.Length == 0) return false;
            try
            {
                var casters = new System.Collections.Generic.List<MeshRenderer>(binding.casters.Length);
                if (HoVisibilityPlan.CollectCasters(region, casters) != null || casters.Count != binding.casters.Length)
                    return false;
                for (int i = 0; i < casters.Count; i++)
                    if (casters[i] != binding.casters[i]?.renderer) return false;
                return HoVisibilityPlan.GeometryHash(casters) == binding.asset.geometryHash;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("检查固定布景失败，体积阴影保持实时。" + ex.Message, region);
                return false;
            }
        }
    }

    internal sealed class HoSpatialBuildCheck : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var region in root.GetComponentsInChildren<HoAtmosphereRegion>(true))
            {
                if (!region.spatial?.asset || HoVisibilityValidation.Current(region)) continue;
                Debug.LogWarning(scene.name + " 的固定布景遮挡已过期。本次构建使用实时体积阴影，请在大气区域重新烘焙。", region);
                region.spatial = new HoUrpExtension.Spatial.HoSpatialBinding();
            }
        }
    }
}
