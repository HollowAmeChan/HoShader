using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Retain old camera states through the last full SRP context, then
    /// release only after a real GPU completion callback. The tiny readback is a
    /// completion marker, never an effect input or a fixed-frame heuristic.</summary>
    public static class EndfieldCameraCapabilityResourceRetirement
    {
        sealed class Entry { public IDisposable state; public Texture marker; public bool inFlight, complete; }
        static readonly List<Entry> waiting = new List<Entry>();
        // A failed completion request is not proof of safe completion. Keep its
        // resources rather than disposing live GPU references after an error.
        static readonly List<Entry> failed = new List<Entry>();
        static bool subscribed, graphContextWithoutBegin, shuttingDown, collectingShutdown;
        static int contextDepth, inFlight;
        public static int WaitingCount => waiting.Count;
        public static int InFlightCount => inFlight;
        public static int FailedCount => failed.Count;
        public static int CompletedCount { get; private set; }
        static bool InsideContext => contextDepth > 0 || graphContextWithoutBegin;
        internal static void Initialize()
        {
            if (subscribed) return;
            RenderPipelineManager.beginContextRendering += BeginContext;
            RenderPipelineManager.endContextRendering += EndContext;
            Application.quitting += CompleteSubmittedForShutdown;
            subscribed = true;
        }
        // Also covers first initialization after the current BeginContext event.
        // A state can only acquire graph references through this call.
        internal static void TrackGraphUse()
        {
            Initialize();
            if (contextDepth == 0) graphContextWithoutBegin = true;
        }
        static void BeginContext(ScriptableRenderContext context, List<Camera> cameras) { contextDepth++; }
        internal static void Retire(IDisposable state, Texture marker, bool hasGraphReferences)
        {
            if (state == null) return;
            if (!hasGraphReferences) { state.Dispose(); return; }
            Initialize();
            var entry = new Entry { state = state, marker = marker };
            if (!SystemInfo.supportsAsyncGPUReadback || marker == null)
            {
                Fail(entry, "No supported GPU completion marker. Resources were not released while possibly in flight.");
                return;
            }
            if (InsideContext) waiting.Add(entry);
            else QueueAfterSubmittedWork(entry);
            if (shuttingDown && !collectingShutdown && !InsideContext) AsyncGPUReadback.WaitAllRequests();
        }
        static void EndContext(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (contextDepth > 0) contextDepth--;
            else graphContextWithoutBegin = false;
            if (InsideContext) return;
            if (waiting.Count == 0) return;
            var batch = waiting.ToArray(); waiting.Clear();
            var commands = CommandBufferPool.Get("Endfield retired camera-state GPU completion");
            try
            {
                foreach (var entry in batch)
                {
                    // Queued after every camera's graph and downstream color
                    // consumer in this SRP context, not just our producer pass.
                    Start(entry);
                    commands.RequestAsyncReadback(entry.marker, 0, 0, 1, 0, 1, 0, 1, request => Finish(entry, request));
                }
                context.ExecuteCommandBuffer(commands);
                context.Submit();
            }
            catch (Exception error)
            {
                foreach (var entry in batch) Fail(entry, "Completion could not be queued; resources retained: " + error.Message);
            }
            finally { CommandBufferPool.Release(commands); }
            if (shuttingDown) AsyncGPUReadback.WaitAllRequests();
        }
        static void QueueAfterSubmittedWork(Entry entry)
        {
            try
            {
                Start(entry);
                // No SRP context is recording. This standalone request is queued
                // after already submitted work, including the last camera's color
                // consumers. It does not require another frame to be rendered.
                AsyncGPUReadback.Request(entry.marker, 0, 0, 1, 0, 1, 0, 1, request => Finish(entry, request));
            }
            catch (Exception error) { Fail(entry, "Submitted-queue completion could not be queued; resources retained: " + error.Message); }
        }
        static void Start(Entry entry) { entry.inFlight = true; inFlight++; }
        static void EndFlight(Entry entry) { if (entry.inFlight) { entry.inFlight = false; inFlight--; } }
        static void Finish(Entry entry, AsyncGPUReadbackRequest request)
        {
            if (entry.complete) return;
            EndFlight(entry);
            if (request.hasError) { Fail(entry, "GPU completion failed; resources retained for safety."); return; }
            entry.complete = true; failed.Remove(entry);
            entry.state.Dispose(); CompletedCount++;
        }
        static void Fail(Entry entry, string reason)
        {
            if (entry.complete) return;
            EndFlight(entry);
            if (!failed.Contains(entry)) failed.Add(entry);
            Debug.LogError("Endfield retired camera-state: " + reason);
        }

        /// <summary>Editor reload/application shutdown only. Retires all loaded
        /// capability states, then waits for the explicitly queued completion
        /// requests. Normal rendering and resizes never perform this CPU wait.</summary>
        public static void CompleteSubmittedForShutdown()
        {
            Initialize(); shuttingDown = true; collectingShutdown = true;
            try
            {
                foreach (var feature in Resources.FindObjectsOfTypeAll<EndfieldCameraNativeDepthOfFieldRendererFeature>())
                    if (feature != null) feature.RetireAllCameraStates();
                foreach (var feature in Resources.FindObjectsOfTypeAll<EndfieldGroundContactOcclusionRendererFeature>())
                    if (feature != null) feature.RetireAllCameraStates();
            }
            finally { collectingShutdown = false; }
            if (InsideContext)
            {
                Debug.LogWarning("Endfield shutdown requested during an unsubmitted SRP context; camera states remain retained until its EndContext completion marker.");
                return;
            }
            // Normally empty: covers a queued retirement whose context ended
            // before this helper was registered, without a fixed-frame guess.
            var batch = waiting.ToArray(); waiting.Clear();
            foreach (var entry in batch) QueueAfterSubmittedWork(entry);
            if (SystemInfo.supportsAsyncGPUReadback) AsyncGPUReadback.WaitAllRequests();
        }
    }
}
