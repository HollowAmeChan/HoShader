using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Temporary, current-camera draw-time constants probe. It never
    /// changes rendererData, scene assets, camera matrices or color pixels.</summary>
    public sealed class EndfieldOutlineCameraInputsProbe : ScriptableRendererFeature
    {
        public const int ValuesPerStage = 40;
        public const string ShaderName = "Hidden/HoShader/Endfield/Tests/OutlineCameraInputsProbe";
        static readonly int Tag = Shader.PropertyToID("_EndfieldOutlineProbeTag");
        static readonly int Point = Shader.PropertyToID("_EndfieldOutlineProbeWorldPoint");
        static readonly int Normal = Shader.PropertyToID("_EndfieldOutlineProbeWorldNormal");
        static readonly MethodInfo NoJitter = typeof(UniversalCameraData).GetMethod(
            "GetProjectionMatrixNoJitter", BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(int) }, null);

        Material material;
        GraphicsBuffer buffer;
        BufferHandle importedBuffer;
        RenderGraph recordingGraph;
        ProbePass[] passes;
        int cameraInstanceId, request;
        bool armed;
        readonly CameraStage[] stages = new CameraStage[2];

        [Serializable] public sealed class NamedMatrix
        {
            public string name;
            public float[] rows;
        }
        [Serializable] public sealed class NamedVector
        {
            public string name;
            public float[] value;
        }
        [Serializable] public sealed class CameraStage
        {
            public string name, activeColor, noJitterSource, error;
            public int stage, renderPassEvent, cameraInstanceId, frame, width, height, activeColorWidth, activeColorHeight;
            public bool cameraHasTargetTexture, cameraOrthographic, cameraAllowDynamicResolution, recorded;
            public float[] pixelRect, worldPosition;
            public NamedMatrix[] cpuMatrices, gpuMatrices;
            public NamedVector[] gpuVectors;
            public float rawProjectionVsGpuFalseError, rawProjectionVsGpuTrueError, actualViewVsCameraDataError;
            public float actualVPVsProjectionTimesViewError, actualClipVsSeparatedProjectionError;
            public float screenReciprocalError, optimizedProjectionVsRawError;
            public float historyVsSelectedCurrentNoJitterVPError, historyVsGpuFalseNoJitterVPError, historyVsGpuTrueNoJitterVPError;
            public float sourceZeroOffsetDepthError, signedPyy;
            public float[] noJitterCarrierClip, observedRasterNdcShift, reconstructedRasterJitterUV;
            public string observedGpuProjectionConvention, historyOwnership, outlineAdapterRequirement;
            public bool requiresWholeClipYAdaptation, passed;
        }

        /// <summary>Uses the renderer's current runtime list, without dirtying
        /// its serialized renderer data or triggering renderer recreation.</summary>
        public sealed class Attachment : IDisposable
        {
            List<ScriptableRendererFeature> runtimeFeatures;
            EndfieldOutlineCameraInputsProbe feature;
            readonly int oldCount;
            internal Attachment(List<ScriptableRendererFeature> list, EndfieldOutlineCameraInputsProbe probe)
            { runtimeFeatures = list; feature = probe; oldCount = list.Count - 1; }

            public void Request()
            {
                if (feature == null) throw new ObjectDisposedException(nameof(Attachment));
                if (feature.armed) throw new InvalidOperationException("An Outline camera-input request is already armed.");
                feature.request++;
                feature.importedBuffer = BufferHandle.nullHandle;
                feature.recordingGraph = null;
                for (int i = 0; i < feature.stages.Length; i++) feature.stages[i] = null;
                var empty = new Vector4[2 * ValuesPerStage];
                for (int i = 0; i < empty.Length; i++) empty[i] = new Vector4(float.NaN, float.NaN, float.NaN, float.NaN);
                feature.buffer.SetData(empty);
                feature.armed = true;
            }

            /// <summary>Call after the requested camera has actually rendered.
            /// GetData synchronizes only this imported buffer; no last-global
            /// shader state is read on the CPU.</summary>
            public CameraStage[] Readback()
            {
                if (feature == null) throw new ObjectDisposedException(nameof(Attachment));
                if (feature.armed || feature.stages[0] == null || feature.stages[1] == null)
                    throw new InvalidOperationException("The requested camera did not record both RenderGraph probe stages.");
                var values = new Vector4[2 * ValuesPerStage];
                feature.buffer.GetData(values);
                for (int i = 0; i < 2; i++) Complete(feature.stages[i], values, feature.request);
                return feature.stages;
            }

            public void Dispose()
            {
                if (feature == null) return;
                runtimeFeatures.Remove(feature);
                feature.armed = false;
                feature.Dispose();
                Object.DestroyImmediate(feature);
                feature = null;
                if (runtimeFeatures.Count != oldCount)
                    throw new InvalidOperationException("The runtime renderer feature count changed during the scoped diagnostic.");
                runtimeFeatures = null;
            }
        }

        public static Attachment Attach(Camera camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 || SystemInfo.graphicsShaderLevel < 50)
                throw new InvalidOperationException("The pixel-UAV camera diagnostic requires D3D11 shader model 5.");
            if (camera.stereoEnabled || camera.rect != new Rect(0f, 0f, 1f, 1f))
                throw new InvalidOperationException("This diagnostic requires a non-XR camera with a full target viewport.");
            if (NoJitter == null)
                throw new MissingMethodException("The installed URP no longer exposes the audited cameraData no-jitter matrix source.");
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Import both OutlineCameraInputsProbe test files first.");
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity.ToString() == "Error") throw new InvalidOperationException(message.message);
            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            var field = typeof(ScriptableRenderer).GetField("m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = field?.GetValue(renderer) as List<ScriptableRendererFeature>;
            if (list == null) throw new MissingFieldException("The installed URP runtime renderer-feature list changed.");
            var feature = CreateInstance<EndfieldOutlineCameraInputsProbe>();
            try
            {
                feature.name = "Endfield current-camera constants (temporary diagnostic)";
                feature.hideFlags = HideFlags.HideAndDontSave;
                feature.cameraInstanceId = camera.GetInstanceID();
                feature.Create();
                feature.SetActive(true);
                list.Add(feature);
                return new Attachment(list, feature);
            }
            catch { feature.Dispose(); Object.DestroyImmediate(feature); throw; }
        }

        public override void Create()
        {
            if (material == null)
            {
                Shader shader = Shader.Find(ShaderName);
                if (shader != null) material = CoreUtils.CreateEngineMaterial(shader);
            }
            if (buffer == null) buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, ValuesPerStage * 2, 16);
            passes = new[] {
                new ProbePass(this, 0, (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingOpaques - 1)),
                new ProbePass(this, 1, (RenderPassEvent)((int)RenderPassEvent.AfterRenderingTransparents + 1))
            };
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material); material = null;
            buffer?.Dispose(); buffer = null;
            passes = null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!armed || renderingData.cameraData.camera == null
                || renderingData.cameraData.camera.GetInstanceID() != cameraInstanceId) return;
            if (passes == null || material == null || buffer == null)
                throw new InvalidOperationException("The temporary camera probe was not initialized.");
            renderer.EnqueuePass(passes[0]);
            renderer.EnqueuePass(passes[1]);
        }

        sealed class PassData
        {
            public TextureHandle color;
            public BufferHandle buffer;
            public Material material;
            public MaterialPropertyBlock properties;
        }
        sealed class ProbePass : ScriptableRenderPass
        {
            readonly EndfieldOutlineCameraInputsProbe owner;
            readonly int index;
            public ProbePass(EndfieldOutlineCameraInputsProbe owner, int index, RenderPassEvent stage)
            { this.owner = owner; this.index = index; renderPassEvent = stage; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                if (!owner.armed || cameraData.camera == null
                    || cameraData.camera.GetInstanceID() != owner.cameraInstanceId) return;
                var camera = cameraData.camera;
                var resources = frameData.Get<UniversalResourceData>();
                var descriptor = cameraData.cameraTargetDescriptor;
                if (!resources.activeColorTexture.IsValid() || descriptor.msaaSamples != 1
                    || descriptor.dimension != TextureDimension.Tex2D)
                    throw new InvalidOperationException("The actual camera target must be a valid single-sample Tex2D color attachment.");
                var active = resources.activeColorTexture.GetDescriptor(graph);
                Matrix4x4 projection = cameraData.GetProjectionMatrix();
                var noJitter = (Matrix4x4)NoJitter.Invoke(cameraData, new object[] { 0 });
                Matrix4x4 view = cameraData.GetViewMatrix();
                owner.stages[index] = new CameraStage {
                    name = index == 0 ? "before-opaque" : "after-transparent-before-post",
                    stage = index, renderPassEvent = (int)renderPassEvent, cameraInstanceId = owner.cameraInstanceId,
                    frame = Time.frameCount, width = descriptor.width, height = descriptor.height,
                    activeColor = active.name, activeColorWidth = active.width, activeColorHeight = active.height,
                    cameraHasTargetTexture = camera.targetTexture != null, cameraOrthographic = camera.orthographic,
                    cameraAllowDynamicResolution = camera.allowDynamicResolution,
                    pixelRect = new[] { camera.pixelRect.x, camera.pixelRect.y, camera.pixelRect.width, camera.pixelRect.height },
                    worldPosition = new[] { camera.transform.position.x, camera.transform.position.y, camera.transform.position.z, 1f },
                    noJitterSource = NoJitter.DeclaringType.FullName + "." + NoJitter.Name + "(viewIndex=0) during this camera's RecordRenderGraph",
                    cpuMatrices = new[] {
                        Matrix("cameraData.GetViewMatrix", view), Matrix("cameraData.GetProjectionMatrix", projection),
                        Matrix("cameraData.GetProjectionMatrixNoJitter", noJitter),
                        Matrix("jitteredGLfalse", GL.GetGPUProjectionMatrix(projection, false)),
                        Matrix("jitteredGLtrue", GL.GetGPUProjectionMatrix(projection, true)),
                        Matrix("nonJitteredGLfalse", GL.GetGPUProjectionMatrix(noJitter, false)),
                        Matrix("nonJitteredGLtrue", GL.GetGPUProjectionMatrix(noJitter, true)),
                        Matrix("Camera.projectionMatrix for diagnosis only", camera.projectionMatrix),
                        Matrix("Camera.nonJitteredProjectionMatrix for diagnosis only", camera.nonJitteredProjectionMatrix)
                    }, recorded = true
                };
                Vector3 point = camera.transform.position + camera.transform.forward * 3f
                    + camera.transform.right * .1f + camera.transform.up * .2f;
                Vector3 normal = (camera.transform.right + camera.transform.up * .3f).normalized;
                var properties = new MaterialPropertyBlock();
                properties.SetVector(Tag, new Vector4(index, owner.request, owner.cameraInstanceId, ValuesPerStage));
                properties.SetVector(Point, new Vector4(point.x, point.y, point.z, 1f));
                properties.SetVector(Normal, new Vector4(normal.x, normal.y, normal.z, 0f));
                // Import exactly once. ImportBuffer does not deduplicate a
                // GraphicsBuffer in URP17.3; importing once per stage would
                // conceal their common resource from the dependency tracker.
                if (index == 0)
                {
                    owner.importedBuffer = graph.ImportBuffer(owner.buffer);
                    owner.recordingGraph = graph;
                }
                else if (!ReferenceEquals(owner.recordingGraph, graph) || !owner.importedBuffer.IsValid())
                    throw new InvalidOperationException("Both camera probe stages must belong to the same recorded RenderGraph.");
                using (var builder = graph.AddUnsafePass<PassData>("Endfield actual-camera constants " + index, out var data))
                {
                    data.color = resources.activeColorTexture;
                    data.buffer = owner.importedBuffer;
                    data.material = owner.material;
                    data.properties = properties;
                    // Bind the existing current camera target, retaining its
                    // projection convention. Never switch to a small probe RT.
                    // ReadWrite preserves its prior color and earlier UAV rows.
                    builder.UseTexture(data.color, AccessFlags.ReadWrite);
                    builder.UseBuffer(data.buffer, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (PassData d, UnsafeGraphContext context) => {
                        var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        cmd.SetRenderTarget(d.color);
                        cmd.SetRandomWriteTarget(1, (GraphicsBuffer)d.buffer, false);
                        cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, d.properties);
                        cmd.ClearRandomWriteTargets();
                    });
                }
                if (index == 1) owner.armed = false;
            }
        }

        static void Complete(CameraStage stage, Vector4[] values, int request)
        {
            const float tolerance = 2e-5f;
            int first = stage.stage * ValuesPerStage;
            var expectedTag = new Vector4(stage.stage, request, stage.cameraInstanceId, ValuesPerStage);
            for (int i = 0; i < ValuesPerStage; i++)
                for (int c = 0; c < 4; c++)
                    if (!float.IsFinite(values[first + i][c]))
                        throw new InvalidOperationException(stage.name + " did not write every camera-probe buffer element.");
            if (Error(values[first + 31], expectedTag) != 0f || Error(values[first + 39], expectedTag) != 0f)
                throw new InvalidOperationException(stage.name + " camera-probe stage/request identity is invalid.");
            string[] names = { "UNITY_MATRIX_P", "UNITY_MATRIX_VP", "UNITY_MATRIX_V", "glstate_matrix_projection",
                "unity_CameraProjection", "_NonJitteredViewProjMatrix (ownership unassumed)" };
            stage.gpuMatrices = new NamedMatrix[names.Length];
            for (int i = 0; i < names.Length; i++) stage.gpuMatrices[i] = Matrix(names[i], FromColumns(values, first + i * 4));
            string[] vectors = { "_ProjectionParams", "_ScreenParams", "_ScaledScreenParams", "_ScreenSize", "unity_OrthoParams",
                "_ZBufferParams", "_WorldSpaceCameraPos", "probe identity", "actualVP times point", "P times V times point",
                "projected world normal", "world test point", "world test normal", "_Time",
                "reversedZ / uvStartsAtTop / nearClipValue / tag", "probe identity repeat" };
            stage.gpuVectors = new NamedVector[vectors.Length];
            for (int i = 0; i < vectors.Length; i++) stage.gpuVectors[i] = new NamedVector { name = vectors[i], value = Array(values[first + 24 + i]) };
            Matrix4x4 p = FromRows(stage.gpuMatrices[0].rows), vp = FromRows(stage.gpuMatrices[1].rows);
            Matrix4x4 v = FromRows(stage.gpuMatrices[2].rows), raw = FromRows(stage.gpuMatrices[3].rows);
            stage.rawProjectionVsGpuFalseError = Error(raw, FromRows(stage.cpuMatrices[3].rows));
            stage.rawProjectionVsGpuTrueError = Error(raw, FromRows(stage.cpuMatrices[4].rows));
            bool matchesFalse = stage.rawProjectionVsGpuFalseError <= tolerance;
            bool matchesTrue = stage.rawProjectionVsGpuTrueError <= tolerance;
            stage.observedGpuProjectionConvention = matchesFalse && matchesTrue ? "both candidates match"
                : matchesFalse ? "GL.GetGPUProjectionMatrix(jitteredCPU, false)"
                : matchesTrue ? "GL.GetGPUProjectionMatrix(jitteredCPU, true)" : "neither candidate matches; adapter unproven";
            stage.actualViewVsCameraDataError = Error(v, FromRows(stage.cpuMatrices[0].rows));
            stage.actualVPVsProjectionTimesViewError = Error(vp, p * v);
            stage.actualClipVsSeparatedProjectionError = Error(values[first + 32], values[first + 33]);
            stage.optimizedProjectionVsRawError = Error(p, raw);
            Vector4 screen = values[first + 27];
            stage.screenReciprocalError = Mathf.Max(Mathf.Abs(screen.x * screen.z - 1f), Mathf.Abs(screen.y * screen.w - 1f));
            stage.signedPyy = p.m11;
            stage.requiresWholeClipYAdaptation = p.m11 > 0f;
            stage.outlineAdapterRequirement = p.m11 < 0f
                ? "Observed Pyy matches the source negative-Y convention. Still validate non-jittered carrier, actual jitter and depth before calling the candidate."
                : "Observed Pyy does not match the source negative-Y convention. Validate a whole clip/VP Y-row conversion; abs(Pyy) alone is insufficient.";
            Matrix4x4 history = FromRows(stage.gpuMatrices[5].rows);
            Matrix4x4 noFalse = FromRows(stage.cpuMatrices[5].rows), noTrue = FromRows(stage.cpuMatrices[6].rows);
            stage.historyVsGpuFalseNoJitterVPError = Error(history, noFalse * v);
            stage.historyVsGpuTrueNoJitterVPError = Error(history, noTrue * v);
            // Choose only after observing the GPU projection in this draw.
            Matrix4x4 no = matchesTrue && !matchesFalse ? noTrue : noFalse;
            stage.historyVsSelectedCurrentNoJitterVPError = Error(history, no * v);
            stage.historyOwnership = (matchesFalse || matchesTrue) && stage.historyVsSelectedCurrentNoJitterVPError <= tolerance
                ? "Numerically agrees with this camera's independently reconstructed no-jitter VP in this draw; not assumed across cameras or targets."
                : "Does not establish this camera/target's no-jitter VP. Use the independently identified cameraData producer.";
            Vector4 world = values[first + 35], clip = values[first + 32], carrier = no * v * world;
            stage.noJitterCarrierClip = Array(carrier);
            float dx = clip.x / clip.w - carrier.x / carrier.w;
            float dy = clip.y / clip.w - carrier.y / carrier.w;
            stage.observedRasterNdcShift = new[] { dx, dy };
            stage.reconstructedRasterJitterUV = new[] { -.5f * dx, .5f * dy };
            // Algebraic precondition only: source zero offset uses reversed-Z
            // Pzz/Pzw and w=-viewZ for perspective, carrier.z for orthographic.
            float sourceZeroZ = stage.cameraOrthographic ? carrier.z
                : carrier.w * ((-carrier.w) * no.m22 + no.m23) / carrier.w;
            stage.sourceZeroOffsetDepthError = Mathf.Abs(sourceZeroZ - carrier.z);
            stage.passed = (matchesFalse || matchesTrue) && stage.actualViewVsCameraDataError <= tolerance
                && stage.actualVPVsProjectionTimesViewError <= tolerance && stage.actualClipVsSeparatedProjectionError <= tolerance
                && stage.screenReciprocalError <= tolerance && screen.x > 0f && screen.y > 0f && p.m11 != 0f
                && Error(values[first + 30], Vector(stage.worldPosition)) <= tolerance;
            if (!stage.passed) stage.error = "The draw-time camera input contract failed; inspect individual matrix/screen/camera-position errors.";
        }

        static NamedMatrix Matrix(string name, Matrix4x4 m)
        {
            var rows = new float[16];
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) rows[r * 4 + c] = m[r, c];
            return new NamedMatrix { name = name, rows = rows };
        }
        static Matrix4x4 FromRows(float[] rows)
        {
            var m = new Matrix4x4();
            for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) m[r, c] = rows[r * 4 + c];
            return m;
        }
        static Matrix4x4 FromColumns(Vector4[] values, int first)
        { return new Matrix4x4(values[first], values[first + 1], values[first + 2], values[first + 3]); }
        static float Error(Matrix4x4 a, Matrix4x4 b)
        { float error = 0f; for (int i = 0; i < 16; i++) error = Mathf.Max(error, Mathf.Abs(a[i] - b[i])); return error; }
        static float Error(Vector4 a, Vector4 b)
        { return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z), Mathf.Abs(a.w - b.w)); }
        static float[] Array(Vector4 v) => new[] { v.x, v.y, v.z, v.w };
        static Vector4 Vector(float[] v) => new Vector4(v[0], v[1], v[2], v[3]);
    }

    /// <summary>Run inside the already-loaded canonical Viewer scene. No
    /// OpenScene, asset writes or EditorApplication.Exit. The configured-scene
    /// entry temporarily selects Akekuri and restores public playback/camera
    /// state and exact actor transform poses when it returns.</summary>
    public static class EndfieldOutlineCameraInputsChecks
    {
        [Serializable] sealed class Report
        {
            public string schema = "endfield-outline-current-camera-inputs-v1";
            public string scope = "Two ColorMask0 draws read the actual current-camera shader constants through an imported pixel UAV while retaining the active URP color attachment. CPU candidates are captured from the same UniversalCameraData during RecordRenderGraph. This establishes input transport only: no candidate Outline geometry, real mask sampling, raster/PS, previous motion, original frame or Player-backbuffer parity is asserted.";
            public string invocation = "SingleCameraRequest into a temporary render texture; this target convention must not be assumed for a Player backbuffer.";
            public string device, unityVersion, cameraName, scene, characterId, error;
            public string nextStep = "Use observed signed Pyy and independently reconstructed cameraData no-jitter VP to test whole clip-Y adaptation and single raster-jitter application against the existing 33-fixture candidate. Test a real Player draw separately before generalizing the projection convention.";
            public bool passed, productionOutlineChanged, rendererDataChanged, sceneSaved, candidateGeometryExecuted;
            public int width, height;
            public EndfieldOutlineCameraInputsProbe.CameraStage[] stages;
        }

        public static void RunConfiguredScene(EndfieldViewerController viewer)
        {
            if (viewer?.Character == null || viewer.characters == null
                || viewer.gameObject.scene.path != "Assets/EndfieldPreview/EndministratorPreview.unity")
                throw new InvalidOperationException("The current canonical Viewer camera/scene is required.");
            int target = System.Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == "chr_0019_karin");
            if (target < 0 || !viewer.characters[target].IsAvailable)
                throw new InvalidOperationException("The current Viewer does not contain the existing audited Akekuri entry.");
            int original = viewer.selectedCharacter;
            bool loop = viewer.loop;
            var originalState = new ActorState(viewer.Character, viewer.NormalizedTime);
            var targetState = target == original ? null : new ActorState(viewer.characters[target]);
            var roots = new bool[viewer.characters.Length];
            var controls = new bool[roots.Length];
            var cameras = new bool[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                var actor = viewer.characters[i];
                roots[i] = actor?.root != null && actor.root.activeSelf;
                controls[i] = actor?.controls != null && actor.controls.enabled;
                cameras[i] = actor?.controls?.previewCamera != null && actor.controls.previewCamera.enabled;
            }
            try
            {
                if (target != original && !viewer.SelectCharacter(target))
                    throw new InvalidOperationException("Could not temporarily select the existing Akekuri entry.");
                RunOnCurrentCamera(viewer.Controls.previewCamera, 960, 720, viewer.Character.definition.characterId);
            }
            finally
            {
                try
                {
                    if (viewer.selectedCharacter != original && !viewer.SelectCharacter(original))
                        throw new InvalidOperationException("Could not restore the Viewer's original character selection.");
                }
                finally
                {
                    targetState?.Restore(); originalState.Restore(); viewer.loop = loop;
                    for (int i = 0; i < roots.Length; i++)
                    {
                        var actor = viewer.characters[i];
                        if (actor?.root != null) actor.root.SetActive(roots[i]);
                        if (actor?.controls != null) actor.controls.enabled = controls[i];
                        if (actor?.controls?.previewCamera != null) actor.controls.previewCamera.enabled = cameras[i];
                    }
                }
            }
        }

        sealed class ActorState
        {
            readonly EndfieldViewerCharacter actor;
            readonly int clip;
            readonly float phase, speed, fullHeight, animatorSpeed;
            readonly bool paused, loop, showControls, externalInterface, animatorEnabled, applyRootMotion;
            readonly AnimatorCullingMode cullingMode;
            readonly Transform cameraTarget;
            readonly Animator animator;
            readonly AnimationClip[] clips;
            readonly Transform[] transforms;
            readonly Vector3[] positions, scales;
            readonly Quaternion[] rotations;
            readonly Vector3 cameraPosition;
            readonly Quaternion cameraRotation;
            readonly float fov, aspect, near, far, orthoSize, focalLength;
            readonly bool orthographic, physical;
            readonly Vector2 lensShift, sensorSize;
            readonly Camera.GateFitMode gateFit;
            public ActorState(EndfieldViewerCharacter value, float? currentPhase = null)
            {
                actor = value;
                var c = value.controls;
                clip = c.selectedClip;
                phase = currentPhase ?? (c.UsesDirectTransformPlayback ? c.DirectNormalizedTime
                    : c.animator != null ? Mathf.Repeat(c.animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f);
                speed = c.playbackSpeed; paused = c.paused; loop = c.loop;
                showControls = c.showControls; externalInterface = c.externalInterface;
                cameraTarget = c.cameraTarget; fullHeight = c.fullHeight; animator = c.animator; clips = c.clips;
                animatorEnabled = animator != null && animator.enabled; animatorSpeed = animator != null ? animator.speed : 0f;
                applyRootMotion = animator != null && animator.applyRootMotion;
                cullingMode = animator != null ? animator.cullingMode : AnimatorCullingMode.AlwaysAnimate;
                transforms = value.root.GetComponentsInChildren<Transform>(true);
                positions = new Vector3[transforms.Length]; rotations = new Quaternion[transforms.Length]; scales = new Vector3[transforms.Length];
                for (int i = 0; i < transforms.Length; i++)
                { positions[i] = transforms[i].localPosition; rotations[i] = transforms[i].localRotation; scales[i] = transforms[i].localScale; }
                var camera = c.previewCamera;
                cameraPosition = camera.transform.position; cameraRotation = camera.transform.rotation;
                fov = camera.fieldOfView; aspect = camera.aspect; near = camera.nearClipPlane; far = camera.farClipPlane;
                orthographic = camera.orthographic; orthoSize = camera.orthographicSize;
                physical = camera.usePhysicalProperties; lensShift = camera.lensShift; sensorSize = camera.sensorSize;
                focalLength = camera.focalLength; gateFit = camera.gateFit;
            }
            public void Restore()
            {
                var c = actor.controls;
                c.clips = clips; c.animator = animator; c.selectedClip = clip;
                c.playbackSpeed = speed; c.paused = paused; c.loop = loop;
                c.showControls = showControls; c.externalInterface = externalInterface;
                c.cameraTarget = cameraTarget; c.fullHeight = fullHeight;
                if (clip >= 0 && clips != null && clip < clips.Length) c.Scrub(phase);
                for (int i = 0; i < transforms.Length; i++)
                    if (transforms[i] != null)
                    { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; }
                if (animator != null)
                { animator.speed = animatorSpeed; animator.enabled = animatorEnabled; animator.applyRootMotion = applyRootMotion; animator.cullingMode = cullingMode; }
                var camera = c.previewCamera;
                camera.sensorSize = sensorSize; camera.focalLength = focalLength; camera.gateFit = gateFit;
                camera.usePhysicalProperties = physical; camera.lensShift = lensShift;
                camera.orthographic = orthographic; camera.orthographicSize = orthoSize;
                camera.nearClipPlane = near; camera.farClipPlane = far; camera.fieldOfView = fov; camera.aspect = aspect;
                camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            }
        }

        public static void RunOnCurrentCamera(Camera camera, int width, int height, string characterId = "unasserted")
        {
            if (camera == null || width <= 0 || height <= 0) throw new ArgumentException("A current camera and positive target dimensions are required.");
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) {
                name = "Temporary actual-camera Outline input diagnostic", antiAliasing = 1, hideFlags = HideFlags.HideAndDontSave
            };
            var report = new Report { device = SystemInfo.graphicsDeviceType.ToString(), unityVersion = Application.unityVersion,
                cameraName = camera.name, scene = camera.gameObject.scene.path, characterId = characterId, width = width, height = height };
            string output = Path.Combine(Application.dataPath, "../TestResults/AkekuriFurNative/outline-camera-inputs-gpu.json");
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                if (!target.Create()) throw new InvalidOperationException("Could not create the diagnostic render-request destination.");
                using (var probe = EndfieldOutlineCameraInputsProbe.Attach(camera))
                {
                    probe.Request();
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    report.stages = probe.Readback();
                    report.passed = report.stages.Length == 2 && report.stages[0].passed && report.stages[1].passed;
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                ShaderUtil.allowAsyncCompilation = oldAsync;
                target.Release(); Object.DestroyImmediate(target);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonUtility.ToJson(report, true) + "\n");
            }
            if (!report.passed) throw new InvalidOperationException("Current-camera input diagnostic failed; inspect " + output);
            Debug.Log("ZMD_OUTLINE_CAMERA_INPUTS_PASS " + output);
        }
    }
}
