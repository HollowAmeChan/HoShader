using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoUrpExtension.AttributeComposite
{
    /// <summary>Camera-scoped demand collection. Freeze after all consumers have queued their passes.</summary>
    public static class HoAttributeCompositeConsumerRegistry
    {
        private sealed class CameraRequests
        {
            public Camera camera;
            public long sequence;
            public int frame;
            public readonly Dictionary<int, HoAttributeCompositeConsumerDeclaration> consumers = new Dictionary<int, HoAttributeCompositeConsumerDeclaration>();
            public HoAttributeCompositeDemandSnapshot snapshot;
        }
        private static readonly Dictionary<int, CameraRequests> requests = new Dictionary<int, CameraRequests>();
        private static long sequence;
        private static bool registered;
#if UNITY_EDITOR
        public static HoAttributeCompositeDemandSnapshot LastSnapshot { get; private set; }
#endif

        static HoAttributeCompositeConsumerRegistry() { EnsureInitialized(); }
        public static void EnsureInitialized()
        {
            if (registered) return;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
            registered = true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Shutdown(); sequence = 0;
            EnsureInitialized();
        }
        private static void Shutdown()
        {
            // Do not retain camera callbacks while editor/native rendering objects are torn down.
            if (registered)
            {
                RenderPipelineManager.beginCameraRendering -= BeginCamera;
                RenderPipelineManager.endCameraRendering -= EndCamera;
                registered = false;
            }
            requests.Clear();
#if UNITY_EDITOR
            LastSnapshot = null;
#endif
        }
        #if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void InitializeEditor()
        {
            EnsureInitialized();
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            UnityEditor.EditorApplication.quitting -= Shutdown;
            UnityEditor.EditorApplication.quitting += Shutdown;
        }
        #endif
        private static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            // A camera can render twice in one engine frame. Allocate only when someone
            // actually requests inputs or needs to inspect this invocation.
            if (camera != null) requests.Remove(camera.GetInstanceID());
        }
        private static CameraRequests NewRequests(Camera camera) => new CameraRequests
        { camera = camera, sequence = ++sequence, frame = Time.frameCount };
        private static CameraRequests GetRequests(Camera camera)
        {
            EnsureInitialized();
            if (!requests.TryGetValue(camera.GetInstanceID(), out CameraRequests value) ||
                value.camera != camera || value.frame != Time.frameCount)
                requests[camera.GetInstanceID()] = value = NewRequests(camera);
            return value;
        }

        /// <summary>Isolate nested requests even if the pipeline does not emit camera callbacks.</summary>
        public static IDisposable BeginStandaloneCamera(Camera camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            EnsureInitialized();
            return new StandaloneCameraScope(camera);
        }
        private sealed class StandaloneCameraScope : IDisposable
        {
            private readonly int cameraId;
            private readonly CameraRequests previous;
            private bool disposed;
            internal StandaloneCameraScope(Camera camera)
            {
                cameraId = camera.GetInstanceID();
                requests.TryGetValue(cameraId, out previous);
                requests[cameraId] = NewRequests(camera);
                HoAttributeCompositeBindings.ResetGlobalState();
            }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                // SubmitRenderRequest can replace the inner entry at beginCameraRendering and
                // remove it at endCameraRendering. The caller still owns the saved outer state.
                if (previous != null && previous.camera != null && previous.frame == Time.frameCount)
                    requests[cameraId] = previous;
                else
                    requests.Remove(cameraId);
            }
        }
        private static void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null) return;
            int id = camera.GetInstanceID();
#if UNITY_EDITOR
            if (camera.cameraType == CameraType.Game || camera.cameraType == CameraType.SceneView)
                LastSnapshot = requests.ContainsKey(id) ? Freeze(camera) : null;
#endif
            requests.Remove(id);
        }

        public static void DeclareForCamera(Camera camera, UnityEngine.Object owner, string displayName,
            IEnumerable<HoACQueryDescriptor> queries, IEnumerable<string> semanticNames = null,
            HoACDemandResources resources = HoACDemandResources.None, uint attributeMask = 0, uint laneMask = 0)
        {
            if (camera == null || owner == null) return;
            CameraRequests current = GetRequests(camera);
            if (current.snapshot != null) throw new InvalidOperationException("The camera has already resolved its input requirements. Declare region queries during AddRenderPasses.");
            current.consumers[owner.GetInstanceID()] = new HoAttributeCompositeConsumerDeclaration(owner.GetInstanceID(),
                displayName, queries, semanticNames, resources, attributeMask, laneMask);
        }
        public static void DeclareSemantics(Camera camera, UnityEngine.Object owner, string displayName, string[] names,
            HoACDemandResources resources = HoACDemandResources.None)
        {
            DeclareForCamera(camera, owner, displayName, HoAttributeCompositeConsumerDeclaration.ResolveNames(names), names, resources);
        }
        public static HoAttributeCompositeDemandSnapshot Freeze(Camera camera)
        {
            if (camera == null) return null;
            CameraRequests current = GetRequests(camera);
            return current.snapshot ??= new HoAttributeCompositeDemandSnapshot(camera, current.sequence,
                current.frame, current.consumers.Values);
        }

        internal static bool IsCurrent(HoAttributeCompositeDemandSnapshot snapshot) =>
            snapshot != null && snapshot.Frame == Time.frameCount &&
            requests.TryGetValue(snapshot.CameraId, out CameraRequests value) &&
            value.camera != null && ReferenceEquals(value.snapshot, snapshot);

        public static void Remove(UnityEngine.Object owner, Camera camera = null)
        {
            if (owner == null) return;
            int id = owner.GetInstanceID();
            if (camera != null)
            {
                if (requests.TryGetValue(camera.GetInstanceID(), out CameraRequests value) && value.snapshot == null) value.consumers.Remove(id);
            }
            else foreach (CameraRequests value in requests.Values)
                if (value.snapshot == null) value.consumers.Remove(id);
        }
    }
}
