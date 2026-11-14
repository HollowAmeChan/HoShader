using System;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Live GPU display candidate; source animation is evaluated by ordinary Edit/Play mode.</summary>
    public sealed class EndfieldNativeDisplayWindow : EditorWindow
    {
        [SerializeField] EndfieldNativeDisplayProfile profile;
        [SerializeField] Camera source;
        [SerializeField] bool followMainCamera = true, live = true, pixelExact;
        [SerializeField] bool matchSourceAspect = true;
        [SerializeField] int candidate, width = 1280, height = 720, framesPerSecond = 20;
        EndfieldNativeDisplaySession session;
        double nextRender;
        string error;
        bool renderRequested;

        [MenuItem("HoShader/Endfield/Live original304 display candidates")]
        public static void Open()
        {
            var window = GetWindow<EndfieldNativeDisplayWindow>();
            window.titleContent = new GUIContent("Endfield native304");
            window.minSize = new Vector2(560, 420);
            window.Show();
        }

        public static void OpenPrepared()
        {
            EndfieldNativeDisplayImport.Prepare(null);
            Open();
        }

        void OnEnable()
        {
            if (profile == null) profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
            EditorApplication.update += UpdatePreview;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorApplication.quitting += DisposeSession;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeSession;
            renderRequested = true;
        }
        void OnDisable()
        {
            EditorApplication.update -= UpdatePreview;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            EditorApplication.quitting -= DisposeSession;
            AssemblyReloadEvents.beforeAssemblyReload -= DisposeSession;
            DisposeSession();
        }
        void PlayModeChanged(PlayModeStateChange state)
        {
            DisposeSession();
            error = null;
            nextRender = 0;
            renderRequested = true;
            Repaint();
        }
        void DisposeSession() { session?.Dispose(); session = null; }

        void UpdatePreview()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
            if (!renderRequested && (!live || EditorApplication.timeSinceStartup < nextRender)) return;
            if (followMainCamera) source = Camera.main;
            if (source == null || profile == null) { Repaint(); return; }
            renderRequested = false;
            nextRender = EditorApplication.timeSinceStartup + 1.0 / Mathf.Clamp(framesPerSecond, 1, 60);
            try
            {
                session ??= new EndfieldNativeDisplaySession();
                int renderHeight = EffectiveHeight();
                session.Render(source, profile, candidate, width, renderHeight);
                error = null;
            }
            catch (Exception exception)
            {
                error = exception.ToString();
                live = false;
                DisposeSession();
                Debug.LogException(exception);
            }
            Repaint();
            if (live && !EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        }

        int EffectiveHeight()
        {
            if (!matchSourceAspect) return height;
            if (source == null || !float.IsFinite(source.aspect) || !(source.aspect > 0))
                throw new InvalidOperationException("A source camera with a valid aspect is required to match the render size.");
            int result = Mathf.RoundToInt(width / source.aspect);
            if (result < 16 || result > SystemInfo.maxTextureSize)
                throw new InvalidOperationException("Matching the source aspect exceeds the GPU size limit. Reduce GPU width or explicitly select custom dimensions.");
            return result;
        }

        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            profile = (EndfieldNativeDisplayProfile)EditorGUILayout.ObjectField("Original LUT profile", profile, typeof(EndfieldNativeDisplayProfile), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                followMainCamera = EditorGUILayout.ToggleLeft("Follow Camera.main", followMainCamera, GUILayout.Width(155));
                using (new EditorGUI.DisabledScope(followMainCamera))
                    source = (Camera)EditorGUILayout.ObjectField(source, typeof(Camera), true);
            }
            if (profile != null && profile.candidates != null && profile.candidates.Length == 2)
            {
                string[] labels = { profile.candidates[0]?.label ?? "Missing LUT 0", profile.candidates[1]?.label ?? "Missing LUT 1" };
                candidate = EditorGUILayout.Popup("Original source candidate", Mathf.Clamp(candidate, 0, 1), labels);
            }
            else EditorGUILayout.HelpBox("Prepare/select the two original LUT candidates before rendering.", MessageType.Info);
            matchSourceAspect = EditorGUILayout.Toggle("Match source aspect", matchSourceAspect);
            using (new EditorGUILayout.HorizontalScope())
            {
                width = EditorGUILayout.IntField("GPU width", width);
                using (new EditorGUI.DisabledScope(matchSourceAspect))
                {
                    int displayedHeight = height;
                    if (matchSourceAspect && source != null && float.IsFinite(source.aspect) && source.aspect > 0)
                        displayedHeight = Mathf.RoundToInt(width / source.aspect);
                    int editedHeight = EditorGUILayout.IntField("height", displayedHeight);
                    if (!matchSourceAspect) height = editedHeight;
                }
                framesPerSecond = EditorGUILayout.IntField("FPS limit", framesPerSecond);
            }
            width = Mathf.Clamp(width, 16, Mathf.Min(4096, SystemInfo.maxTextureSize));
            height = Mathf.Clamp(height, 16, Mathf.Min(4096, SystemInfo.maxTextureSize));
            framesPerSecond = Mathf.Clamp(framesPerSecond, 1, 60);
            if (EditorGUI.EndChangeCheck()) { error = null; renderRequested = true; }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                live = GUILayout.Toggle(live, "Live GPU", EditorStyles.toolbarButton, GUILayout.Width(75));
                if (GUILayout.Button("Render now", EditorStyles.toolbarButton, GUILayout.Width(85))) renderRequested = true;
                pixelExact = GUILayout.Toggle(pixelExact, "1:1 device pixels", EditorStyles.toolbarButton, GUILayout.Width(125));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(EditorApplication.isPlaying ? "Stop Play" : "Enter Play", EditorStyles.toolbarButton, GUILayout.Width(75)))
                    EditorApplication.isPlaying = !EditorApplication.isPlaying;
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                {
                    if (GUILayout.Button(EditorApplication.isPaused ? "Resume" : "Pause", EditorStyles.toolbarButton, GUILayout.Width(65)))
                        EditorApplication.isPaused = !EditorApplication.isPaused;
                    if (GUILayout.Button("Step", EditorStyles.toolbarButton, GUILayout.Width(45))) EditorApplication.Step();
                }
            }
            EditorGUILayout.HelpBox("Original Uber304 noBloom · controlled exposure 1 · explicit original LUT candidate. Live game Uber352 includes Bloom; this is not final frame parity. Play mode uses the scene's existing animation; this window does not sample or disable Animators.", MessageType.Info);
            if (profile != null && !profile.Validate(out string reason)) EditorGUILayout.HelpBox(reason, MessageType.Error);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            string diagnostic = session?.LastDiagnostic ?? "Awaiting a GPU frame. No cached PNG is used.";
            EditorGUILayout.LabelField(diagnostic, EditorStyles.wordWrappedMiniLabel);
            if (session != null)
                EditorGUILayout.LabelField("Source frame " + session.SourceFrame + " · time " + session.SourceTime.ToString("F3")
                    + " · " + (EditorApplication.isPlaying ? "Play" : "Edit") + " · actual GPU "
                    + (session.EncodedOutput != null ? session.EncodedOutput.width + "×" + session.EncodedOutput.height : "not rendered")
                    + (matchSourceAspect && source != null ? " · source aspect " + source.aspect.ToString("F6") : " · explicit custom size"), EditorStyles.miniLabel);

            Rect available = GUILayoutUtility.GetRect(1, 10000, 80, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(available, new Color(.055f, .055f, .055f, 1));
            if (session?.EncodedOutput != null)
            {
                var image = session.EncodedOutput;
                float scale = pixelExact ? 1f / EditorGUIUtility.pixelsPerPoint : Mathf.Min(available.width / image.width, available.height / image.height);
                Rect destination = new Rect(available.center.x - image.width * scale * .5f, available.center.y - image.height * scale * .5f,
                    image.width * scale, image.height * scale);
                // The group clips a 1:1 image when the window is smaller than its physical pixel size.
                GUI.BeginGroup(available);
                destination.position -= available.position;
                session.DrawEncoded(destination);
                GUI.EndGroup();
            }
            else GUI.Label(available, "Select a source camera and original profile to start the live GPU preview.", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.LabelField(pixelExact ? "1:1 physical pixels; image may be clipped. GUI transport still needs screen calibration."
                : "Fit view resamples original dither; use 1:1 for pixel evidence. GUI transport still needs screen calibration.", EditorStyles.wordWrappedMiniLabel);
        }
    }
}
