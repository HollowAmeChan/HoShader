using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldAkekuriFurChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output = "TestResults/AkekuriFur";
        const string Character = "chr_0019_karin";
        const string FurKeyword = "_CHARACTER_FUR";
        const int Width = 960;
        const int Height = 720;

        public static void CompileSavedForwardBatch()
        {
            int result = 1;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Compile the fur variant on D3D11.");
                var shell = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_fur_01.mat");
                Need(shell != null && shell.IsKeywordEnabled(FurKeyword), "The saved shell variant is missing.");
                int pass = shell.FindPass("ForwardLit");
                Need(pass >= 0, "The fur surface has no ForwardLit pass.");
                ShaderUtil.CompilePass(shell, pass, true);
                var messages = ShaderUtil.GetShaderMessages(shell.shader);
                Need(messages.All(m => m.severity.ToString() != "Error"),
                    string.Join("\n", messages.Select(m => m.message)));
                Debug.Log("ZMD_AKEKURI_FUR_FORWARD_COMPILED");
                result = 0;
            }
            catch (Exception error) { Debug.LogException(error); }
            if (Application.isBatchMode) EditorApplication.Exit(result);
        }

        public static void RunBatch()
        {
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            int result = 1;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run the saved Viewer scene on D3D11.");
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Output);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                if (viewer.document != null) viewer.document.enabled = false;
                int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == Character);
                Need(viewer.SelectCharacter(index), "Akekuri is not available in the saved Viewer.");
                viewer.SetPaused(true);
                viewer.ResetCamera();
                var actor = viewer.Character;
                var renderers = actor.root.GetComponentsInChildren<SkinnedMeshRenderer>();
                var fur = renderers.Single(renderer => renderer.name == "S_actor_karin_fur_01_lod0");
                var hair = renderers.Single(renderer => renderer.name == "S_actor_karin_hair_01_lod0");
                Material[] saved = fur.sharedMaterials;
                CheckAssets(fur, hair, saved);

                var camera = actor.controls.previewCamera;
                Vector3 oldPosition = camera.transform.position;
                Quaternion oldRotation = camera.transform.rotation;
                float oldFov = camera.fieldOfView;
                var withoutFur = new Material(saved[1]) { hideFlags = HideFlags.HideAndDontSave };
                withoutFur.DisableKeyword(FurKeyword);
                withoutFur.SetFloat("_UseCharacterFur", 0f);
                try
                {
                    var (ears, tail) = GetCloseupBounds(fur);
                    Vector3 front = Vector3.ProjectOnPlane(oldPosition - actor.root.transform.position, Vector3.up).normalized;
                    Need(front.sqrMagnitude > .5f, "Preview camera has no horizontal front direction.");
                    Vector3 side = Vector3.Cross(Vector3.up, front);
                    Compare(camera, fur, saved, withoutFur, ears, front + .35f * side + .12f * Vector3.up, "ears");
                    Compare(camera, fur, saved, withoutFur, tail, -front + .7f * side + .2f * Vector3.up, "tail");
                }
                finally
                {
                    camera.fieldOfView = oldFov;
                    camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    fur.sharedMaterials = saved;
                    Object.DestroyImmediate(withoutFur);
                }
                Debug.Log("ZMD_AKEKURI_FUR_PASS");
                result = 0;
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { ShaderUtil.allowAsyncCompilation = oldAsync; }
            if (Application.isBatchMode) EditorApplication.Exit(result);
        }

        static void CheckAssets(SkinnedMeshRenderer fur, SkinnedMeshRenderer hair, Material[] slots)
        {
            Need(fur.enabled && hair.enabled && !fur.forceRenderingOff && !hair.forceRenderingOff, "Fur and hair must render.");
            Need(slots.Select(m => m.name).SequenceEqual(new[] { "M_actor_karin_fur_02", "M_actor_karin_fur_01" }),
                "Fur base and shell slots differ from the source order.");
            Need(!slots[0].IsKeywordEnabled(FurKeyword) && slots[1].IsKeywordEnabled(FurKeyword)
                && slots[1].GetFloat("_UseCharacterFur") > .5f, "Only the shell must use the fur variant.");
            Need(slots[0].renderQueue == 2000 && slots[1].renderQueue == 3015
                && slots[1].GetFloat("_Surface") == 1f && slots[1].GetFloat("_ZWrite") == 1f
                && slots[1].GetFloat("_ZTest") == (float)CompareFunction.LessEqual
                && slots[1].GetFloat("_Cull") == (float)CullMode.Back
                && slots[1].GetFloat("_SrcBlend") == (float)BlendMode.SrcAlpha
                && slots[1].GetFloat("_DstBlend") == (float)BlendMode.OneMinusSrcAlpha, "Fur render state differs from source.");
            CheckTexture(slots[1], "_FurDirMap", "T_actor_karin_hair_01_M", 512, 10);
            var noise = slots[1].GetTexture("_FurMap") as Texture2D;
            Need(noise != null && (noise.width == 128 || noise.width == 32), "Unexpected fur noise mip origin.");
            CheckTexture(slots[1], "_FurMap", "T_actor_karin_fur_01_M", noise.width, noise.width == 128 ? 8 : 6);
            Need(slots[1].GetTextureScale("_FurMap") == new Vector2(100f, 100f), "Fur noise tiling differs from source.");

            var mesh = fur.sharedMesh;
            Need(mesh.vertexCount == 10400 && mesh.subMeshCount == 2 && mesh.GetIndexCount(0) == 2862
                && mesh.GetIndexCount(1) == 54378, "The saved fur mesh lost its authored submeshes.");
            var uv1 = new List<Vector2>();
            mesh.GetUVs(1, uv1);
            Need(uv1.Count == mesh.vertexCount, "The saved fur mesh lost its TEXCOORD1 layer stream.");
            var layers = new int[20];
            foreach (Vector2 uv in uv1)
            {
                int layer = Mathf.RoundToInt(uv.x * 19f);
                Need(layer >= 0 && layer < layers.Length && Mathf.Abs(uv.x - layer / 19f) < 1e-5f
                    && Mathf.Abs(uv.x - uv.y) < 1e-5f, "Invalid fur shell layer.");
                layers[layer]++;
            }
            Need(layers.All(count => count == 520) && mesh.GetIndices(0).All(v => uv1[v].x == 0f)
                && mesh.GetIndices(1).All(v => uv1[v].x > 0f), "Base and 19 fur layers no longer bind to separate submeshes.");

            Material[] head = hair.sharedMaterials;
            Need(head.Select(m => m.name).SequenceEqual(new[] { "M_actor_karin_hair_01", "M_actor_karin_hairt_01" }),
                "Hair/HairT slots differ from the source order.");
            Need(head[0].renderQueue == 2450 && head[1].renderQueue == 2985
                && head[1].GetFloat("_ZTest") == (float)CompareFunction.Less && head[1].GetFloat("_ZWrite") == 1f,
                "Saved Hair/HairT queue or depth state differs from source.");
            Need(head[1].GetShaderPassEnabled("UniversalForwardOnly") && !head[1].GetShaderPassEnabled("ShadowCaster")
                && !head[1].GetShaderPassEnabled("DepthOnly") && !head[1].GetShaderPassEnabled("DepthNormalsOnly"),
                "HairT must keep Forward and exclude the generic depth and shadow routes.");
            Debug.Log($"ZMD_AKEKURI_FUR_ASSETS shells=19 vertices={mesh.vertexCount} dir=512/10 noise={noise.width}/{noise.mipmapCount} hairQueue=2450/2985");
        }

        static void CheckTexture(Material material, string property, string name, int size, int mips)
        {
            var map = material.GetTexture(property) as Texture2D;
            Need(map != null && map.name.StartsWith(name, StringComparison.Ordinal) && map.width == size && map.height == size
                && map.mipmapCount == mips && map.graphicsFormat == GraphicsFormat.RGBA_BC7_UNorm
                && map.wrapModeU == TextureWrapMode.Repeat && map.wrapModeV == TextureWrapMode.Repeat,
                property + " is not the saved linear BC7 fur texture contract.");
        }

        static (Bounds ears, Bounds tail) GetCloseupBounds(SkinnedMeshRenderer renderer)
        {
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                Vector3[] vertices = baked.vertices;
                Vector3[] root = renderer.sharedMesh.GetIndices(0).Distinct()
                    .Select(index => renderer.transform.TransformPoint(vertices[index])).OrderBy(p => p.y).ToArray();
                int split = Enumerable.Range(1, root.Length - 1).OrderByDescending(i => root[i].y - root[i - 1].y).First();
                Need(split > 10 && root.Length - split > 10 && root[split].y - root[split - 1].y > .04f,
                    "Ear and tail carrier geometry do not form distinct height clusters in the preview pose.");
                return (Fit(root.Skip(split)), Fit(root.Take(split)));
            }
            finally { Object.DestroyImmediate(baked); }

            static Bounds Fit(IEnumerable<Vector3> points)
            {
                var bounds = new Bounds(points.First(), Vector3.zero);
                foreach (Vector3 point in points) bounds.Encapsulate(point);
                return bounds;
            }
        }

        static void Compare(Camera camera, SkinnedMeshRenderer renderer, Material[] original, Material control,
            Bounds bounds, Vector3 direction, string view)
        {
            const float fov = 30f;
            camera.fieldOfView = fov;
            float distance = Mathf.Max(.8f, (bounds.extents.magnitude + .05f) / Mathf.Tan(fov * Mathf.Deg2Rad * .5f));
            Vector3 position = bounds.center + direction.normalized * distance;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(bounds.center - position, Vector3.up));
            renderer.sharedMaterials = original;
            Color[] on = Render(camera, view + "-fur-on.png");
            renderer.sharedMaterials = new[] { original[0], control };
            Color[] off = Render(camera, view + "-fur-off.png");
            int changed = 0;
            for (int i = 0; i < on.Length; i++)
            {
                Color delta = on[i] - off[i];
                if (Mathf.Max(Mathf.Abs(delta.r), Mathf.Abs(delta.g), Mathf.Abs(delta.b)) > .003f) changed++;
            }
            Debug.Log($"ZMD_AKEKURI_FUR_VIEW {view} changedPixels={changed}/{on.Length}");
            Need(changed >= 100, "The saved fur branch did not visibly change " + view + ".");
        }

        static Color[] Render(Camera camera, string path)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var image = new Texture2D(Width, Height, TextureFormat.RGBAHalf, false, true);
            var old = RenderTexture.active;
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                Color[] pixels = image.GetPixels();
                foreach (Color pixel in pixels)
                {
                    Need(float.IsFinite(pixel.r) && float.IsFinite(pixel.g) && float.IsFinite(pixel.b), "Non-finite HDR pixel in " + path);
                    Need(!(pixel.r > .9f && pixel.b > .9f && pixel.g < .02f && Mathf.Abs(pixel.r - pixel.b) < .02f),
                        "Possible magenta error shader in " + path);
                }
                var png = new Texture2D(Width, Height, TextureFormat.RGB24, false, true);
                try
                {
                    png.SetPixels(pixels.Select(pixel => (pixel / (1f + Mathf.Max(0f, pixel.maxColorComponent))).gamma).ToArray());
                    png.Apply();
                    File.WriteAllBytes(Path.Combine(Output, path), png.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(png); }
                return pixels;
            }
            finally
            {
                RenderTexture.active = old;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }

        static void Need(bool enabled, string message)
        {
            if (!enabled) throw new InvalidDataException(message);
        }
    }
}
