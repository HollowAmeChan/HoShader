using System;
using System.IO;
using System.Linq;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Geometry-only check: distinguish vertex basis errors from the inherited FBX rig basis.
public static class WuwaPoseBasisCheck
{
    public static void Run()
    {
        const string reports = "D:/WUWA_unpack/work/viewer-validation";
        try
        {
            EditorSceneManager.OpenScene(WuwaViewerSetup.ViewerScene);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            var smr = viewer.skinnedRenderer;
            var binding = smr.GetComponent<WuwaCapturedPoseBinding>();
            if (binding && binding.IsCaptured && !binding.Restore())
                throw new InvalidOperationException("Saved captured fixture cannot restore its animated binding.");
            viewer.enabled = false;
            viewer.animator.enabled = false;
            var mesh = WuwaCapturedPoseImport.Import(false);
            var originalMesh = smr.sharedMesh;
            var originalBones = smr.bones;
            var originalRoot = smr.rootBone;
            var originalRotation = smr.transform.localRotation;
            if (!binding) binding = smr.gameObject.AddComponent<WuwaCapturedPoseBinding>();
            binding.Apply(mesh);
            if (smr.rootBone || smr.bones.Length != 0)
                throw new InvalidOperationException("Captured binding retained a skin transform.");
            if (!binding.Restore() || smr.sharedMesh != originalMesh || smr.rootBone != originalRoot
                || !smr.bones.SequenceEqual(originalBones) || smr.transform.localRotation != originalRotation)
                throw new InvalidOperationException("Animated binding did not survive captured-pose round trip.");
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new InvalidOperationException("URP unlit shader is missing.");
            var white = new Material(shader);
            white.SetColor("_BaseColor", Color.white);
            white.SetFloat("_Cull", 0);
            smr.sharedMesh = mesh;
            smr.sharedMaterials = Enumerable.Repeat(white, 7).ToArray();
            smr.transform.localPosition = Vector3.zero;
            smr.transform.localRotation = Quaternion.identity;
            WuwaCapturedPoseImport.ApplyCamera(viewer.previewCamera, false);
            viewer.previewCamera.rect = new Rect(0, 0, 1, 1);
            var log = "mesh=" + mesh.bounds + "\nsmrTransform=" + smr.transform.localToWorldMatrix + "\nrootBone=" + smr.rootBone.localToWorldMatrix;
            log += "\nsmrBoundsBefore=" + smr.bounds;
            WuwaNativeRenderCheck.Render(viewer.previewCamera, "pose-basis-smr-inherited");
            // Apply through the binding so the serialized captured-state flag
            // and the rigid transform contract are tested together.
            binding.Apply(mesh);
            log += "\nsmrBoundsCleared=" + smr.bounds;
            var staticBinding = smr.GetComponent<WuwaCapturedPoseBinding>();
            if (!staticBinding || smr.rootBone != null || smr.bones.Length != 0
                || smr.transform.localRotation != Quaternion.identity
                || smr.transform.localPosition != Vector3.zero || smr.transform.localScale != Vector3.one)
                throw new InvalidOperationException("Captured pose static state was not locked to identity transform.");
            log += "\ncapturedStaticBindingComponent=true\nstaticRootBoneNull=true\nstaticTransformIdentity=true\n";
            WuwaNativeRenderCheck.Render(viewer.previewCamera, "pose-basis-smr-cleared");
            smr.enabled = false;
            var obj = new GameObject("CapturedPoseGeometryDiagnostic");
            obj.transform.SetParent(viewer.actor.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rigid = obj.AddComponent<MeshRenderer>();
            rigid.sharedMaterials = Enumerable.Repeat(white, 7).ToArray();
            log += "\nrigidBounds=" + rigid.bounds;
            WuwaNativeRenderCheck.Render(viewer.previewCamera, "pose-basis-rigid");
            var inherited = File.ReadAllBytes(reports + "/pose-basis-smr-inherited.png");
            var cleared = File.ReadAllBytes(reports + "/pose-basis-smr-cleared.png");
            var rigidImage = File.ReadAllBytes(reports + "/pose-basis-rigid.png");
            if (!cleared.SequenceEqual(rigidImage)) throw new InvalidOperationException("Cleared static SMR differs from identity MeshRenderer reference.");
            if (inherited.SequenceEqual(rigidImage)) throw new InvalidOperationException("Regression fixture did not exercise the inherited root-bone basis.");
            log += "\npassed=true\nstaticSmrMatchesRigid=true\ninheritedRootDiffers=true\n";
            File.WriteAllText(reports + "/pose-basis-check.txt", log);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText(reports + "/pose-basis-check-failure.txt", error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
