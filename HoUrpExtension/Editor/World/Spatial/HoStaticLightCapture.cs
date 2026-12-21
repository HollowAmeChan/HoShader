using System;
using System.Collections.Generic;
using HoUrpExtension.Spatial;
using HoUrpExtension.VolumeLight;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoUrpExtension.Editor.Spatial
{
    // Only transform chains, fixed meshes and one light are copied. No scene scripts or live actors.
    internal sealed class HoStaticLightCapture : IDisposable
    {
        private readonly Scene scene;
        private readonly Camera camera;
        private readonly Light lamp;
        private readonly RenderTexture target;
        private readonly BakePass pass;
        private readonly Dictionary<Transform, Transform> transforms = new();

        internal HoStaticLightCapture(IReadOnlyList<MeshRenderer> casters)
        {
            scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var source in casters)
                {
                    GameObject go = CopyTransform(source.transform).gameObject;
                    go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                    var mesh = go.AddComponent<MeshRenderer>();
                    mesh.sharedMaterials = source.sharedMaterials;
                    mesh.renderingLayerMask = source.renderingLayerMask;
                    mesh.shadowCastingMode = source.shadowCastingMode;
                    mesh.additionalVertexStreams = source.additionalVertexStreams;
                }
                lamp = Node("Ho bake light").AddComponent<Light>();
                camera = Node("Ho bake camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.cameraType = CameraType.Preview;
                camera.scene = scene;
                camera.orthographic = true;
                camera.nearClipPlane = .001f;
                camera.useOcclusionCulling = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                var extra = camera.GetUniversalAdditionalCameraData();
                extra.volumeLayerMask = 0;
                extra.renderPostProcessing = false;
                extra.renderShadows = true;
                target = RenderTexture.GetTemporary(64, 64, 24, RenderTextureFormat.ARGB32);
                pass = new BakePass();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private GameObject Node(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        private Transform CopyTransform(Transform source)
        {
            if (transforms.TryGetValue(source, out var existing)) return existing;
            var copy = Node(source.name).transform;
            copy.gameObject.layer = source.gameObject.layer;
            if (source.parent) copy.SetParent(CopyTransform(source.parent), false);
            copy.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
            copy.localScale = source.localScale;
            transforms.Add(source, copy);
            return copy;
        }

        internal byte[] Capture(HoVolumeLightSource source, HoSpatialGrid grid, Matrix4x4 regionToWorld, int startZ = 0, int depth = 0)
        {
            EditorUtility.CopySerialized(source.Source, lamp);
            lamp.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
            lamp.enabled = true;
            lamp.intensity = 1;
            lamp.shadowStrength = 1;
            lamp.cookie = null;
            float range = lamp.range;
            camera.transform.position = lamp.transform.position - Vector3.forward * range;
            camera.orthographicSize = range;
            camera.farClipPlane = range * 2 + .01f;
            if (depth == 0) depth = grid.count.z;
            int count = checked(grid.count.x * grid.count.y * depth);
            using var words = new GraphicsBuffer(GraphicsBuffer.Target.Structured, (count + 3) / 4, 4);
            pass.light = lamp;
            pass.grid = grid;
            pass.startZ = startZ;
            pass.sliceCount = depth;
            pass.gridToWorld = regionToWorld * Matrix4x4.TRS(grid.origin, Quaternion.identity, grid.step);
            pass.resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(source.shadowResolution), 128, 2048);
            pass.output = words;
            pass.completed = false;
            var active = RenderTexture.active;
            RenderPipelineManager.beginCameraRendering += Begin;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.StandardRequest { destination = target });
                if (!pass.completed)
                    throw new InvalidOperationException(source.name + " 未捕获有效阴影，请检查布景投影、灯层和 Render Graph。");
                var raw = new uint[words.count];
                words.GetData(raw);
                var bytes = new byte[count];
                Buffer.BlockCopy(raw, 0, bytes, 0, count);
                return bytes;
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Begin;
                pass.output = null;
                RenderTexture.active = active;
            }
        }

        private void Begin(ScriptableRenderContext context, Camera current)
        {
            if (current == camera)
                current.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        public void Dispose()
        {
            if (target) RenderTexture.ReleaseTemporary(target);
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        private sealed class BakePass : ScriptableRenderPass
        {
            private readonly HoVolumeLightShadowCapture capture = new();
            private readonly ComputeShader shader;
            private readonly int kernel;
            internal Light light;
            internal int resolution, startZ, sliceCount;
            internal HoSpatialGrid grid;
            internal Matrix4x4 gridToWorld;
            internal GraphicsBuffer output;
            internal bool completed;

            internal BakePass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
                shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(
                    "Packages/com.hoshader.urp-extension/Editor/World/Spatial/HoBakeVisibility.compute");
                if (!shader || !shader.HasKernel("Bake")) throw new InvalidOperationException("找不到静态遮挡计算着色器。");
                kernel = shader.FindKernel("Bake");
            }

            private sealed class Data
            {
                public ComputeShader shader;
                public int kernel, groups;
                public TextureHandle atlas;
                public BufferHandle output;
                public Matrix4x4 gridToWorld;
                public Matrix4x4[] matrices;
                public Vector4 position, size, filter;
                public BakePass owner;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                if (!capture.Record(graph, frame, light, resolution, -1, out var depth, isolated: true)) return;
                using var builder = graph.AddComputePass<Data>("Ho bake static visibility", out var data);
                data.owner = this;
                data.shader = shader;
                data.kernel = kernel;
                data.atlas = depth;
                data.output = graph.ImportBuffer(output);
                data.groups = (output.count + 8191) / 8192;
                data.matrices = (Matrix4x4[])capture.Matrices.Clone();
                data.gridToWorld = gridToWorld;
                bool point = light.type == LightType.Point;
                Vector3 p = light.transform.position;
                data.position = new Vector4(p.x, p.y, p.z, point ? 1 : 0);
                data.size = new Vector4(grid.count.x, grid.count.y, sliceCount, startZ);
                data.filter = new Vector4(1f / (resolution * (point ? 3 : 1)), 1f / (resolution * (point ? 2 : 1)),
                    light.shadows == LightShadows.Soft ? 1 : 0, 0);
                builder.UseTexture(data.atlas, AccessFlags.Read);
                builder.UseBuffer(data.output, AccessFlags.WriteAll);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (Data d, ComputeGraphContext ctx) =>
                {
                    ctx.cmd.SetComputeMatrixArrayParam(d.shader, "_ShadowTransform", d.matrices);
                    ctx.cmd.SetComputeMatrixParam(d.shader, "_GridToWorld", d.gridToWorld);
                    ctx.cmd.SetComputeVectorParam(d.shader, "_GridSize", d.size);
                    ctx.cmd.SetComputeVectorParam(d.shader, "_Lamp", d.position);
                    ctx.cmd.SetComputeVectorParam(d.shader, "_Atlas", d.filter);
                    ctx.cmd.SetComputeTextureParam(d.shader, d.kernel, "_DepthAtlas", d.atlas);
                    ctx.cmd.SetComputeBufferParam(d.shader, d.kernel, "_Visibility", d.output);
                    ctx.cmd.DispatchCompute(d.shader, d.kernel, 128, d.groups, 1);
                    d.owner.completed = true;
                });
            }
        }
    }
}
