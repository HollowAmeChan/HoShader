using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Manual native352/Bloom view. Creating this type never opens a window automatically.</summary>
    public sealed class EndfieldNativeBloomDisplayWindow : EditorWindow
    {
        public const string ScenePath = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        [SerializeField] EndfieldNativeDisplayProfile profile;
        [SerializeField] Camera source;
        [SerializeField] string capturedSpec;
        [SerializeField] bool followMainCamera = true, live = true, pixelExact;
        [SerializeField] int candidate, framesPerSecond = 10;
        EndfieldNativeBloomDisplaySession session;
        string sessionSpec, error;
        EndfieldNativeDisplayProfile sessionProfile;
        double nextRender;
        bool renderRequested;

        [MenuItem("HoShader/Endfield/Live original352 Bloom display candidates")]
        public static void Open()
        {
            var window = GetWindow<EndfieldNativeBloomDisplayWindow>();
            window.titleContent = new GUIContent("Endfield native352");
            window.minSize = new Vector2(620, 480);
            window.Show();
        }

        public static void OpenPrepared() { EndfieldNativeDisplayImport.Prepare(null); Open(); }

        void OnEnable()
        {
            if (profile == null) profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
            if (string.IsNullOrEmpty(capturedSpec)) capturedSpec = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Research/NativeBloomChain_20261115/captured-2560x1600-spec.json"));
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
        void DisposeSession() { session?.Dispose(); session = null; sessionProfile = null; sessionSpec = null; }
        void PlayModeChanged(PlayModeStateChange state)
        {
            DisposeSession(); error = null; nextRender = 0; renderRequested = true; Repaint();
        }
        void UpdatePreview()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
            if (!renderRequested && (!live || EditorApplication.timeSinceStartup < nextRender)) return;
            if (followMainCamera) source = Camera.main;
            if (source == null || profile == null) { Repaint(); return; }
            renderRequested = false;
            nextRender = EditorApplication.timeSinceStartup + 1.0 / Mathf.Clamp(framesPerSecond, 1, 30);
            try
            {
                if (source.gameObject.scene.path != ScenePath) throw new InvalidOperationException("Open the saved061736 captured-camera preview scene before rendering.");
                var controls = UnityEngine.Object.FindFirstObjectByType<EndfieldPreviewControls>();
                var overview = controls != null ? controls.sourceOverview : null;
                if (controls == null || controls.gameObject.scene != source.gameObject.scene || !controls.enabled || controls.previewCamera != source || !controls.useSourceOverview
                    || overview == null || overview.gameObject.scene != source.gameObject.scene || !overview.isActiveAndEnabled || overview.targetCamera != source || !overview.useCapturedPose || !overview.capturedPoseAvailable || string.IsNullOrEmpty(overview.capturedPoseEvidence))
                    throw new InvalidOperationException("Use the saved scene's enabled captured-pose Overview adapter and its bound preview camera. This window does not replace or apply that adapter.");
                if (!float.IsFinite(source.aspect) || Mathf.Abs(source.aspect - 1.6f) > 1e-5f) throw new InvalidOperationException("The source camera must use aspect1.6 (16:10). Select a16:10 Game View or explicitly configure the source Overview's fixed-capture preview aspect override before Play. This window does not apply a pose or change that override.");
                float expectedFov = overview.EvaluateVerticalFov(1.6f);
                if (!float.IsFinite(source.fieldOfView) || Mathf.Abs(source.fieldOfView - expectedFov) > 1e-5f)
                    throw new InvalidOperationException("The source camera FOV must match the captured Overview's aspect1.6 policy (" + expectedFov.ToString("F6") + " degrees). Reapply the scene's existing camera controls before rendering; this window does not alter the FOV.");
                string path = Path.GetFullPath(capturedSpec ?? "");
                if (!File.Exists(path) || EndfieldNativeDisplayImport.Hash(path) != EndfieldNativeBloomDisplaySession.SpecSha256)
                    throw new InvalidDataException("Select the unchanged fixed2560x1600 captured Bloom specification. SHA256 " + EndfieldNativeBloomDisplaySession.SpecSha256);
                if (session == null || sessionProfile != profile || sessionSpec != path)
                {
                    DisposeSession();
                    session = new EndfieldNativeBloomDisplaySession(profile, path); sessionProfile = profile; sessionSpec = path;
                }
                session.Render(source, Mathf.Clamp(candidate, 0, 1)); error = null;
            }
            catch (Exception exception) { error = exception.ToString(); live = false; DisposeSession(); Debug.LogException(exception); }
            Repaint();
            if (live && !EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        }
        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            profile = (EndfieldNativeDisplayProfile)EditorGUILayout.ObjectField("Original LUT profile", profile, typeof(EndfieldNativeDisplayProfile), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                capturedSpec = EditorGUILayout.TextField("Captured Bloom spec", capturedSpec);
                if (GUILayout.Button("Browse", GUILayout.Width(65)))
                {
                    string path = EditorUtility.OpenFilePanel("Fixed captured Bloom specification", string.IsNullOrEmpty(capturedSpec) ? Application.dataPath : Path.GetDirectoryName(capturedSpec), "json");
                    if (!string.IsNullOrEmpty(path)) { capturedSpec = path; renderRequested = true; }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                followMainCamera = EditorGUILayout.ToggleLeft("Follow Camera.main", followMainCamera, GUILayout.Width(160));
                using (new EditorGUI.DisabledScope(followMainCamera)) source = (Camera)EditorGUILayout.ObjectField(source, typeof(Camera), true);
            }
            string[] labels = { "CharInfo_Env", "Env_Migrated_CharInfo_Volume" };
            if (profile?.candidates?.Length == 2) { labels[0] = profile.candidates[0].label; labels[1] = profile.candidates[1].label; }
            candidate = EditorGUILayout.Popup("Original LUT candidate", Mathf.Clamp(candidate, 0, 1), labels);
            framesPerSecond = Mathf.Clamp(EditorGUILayout.IntField("FPS limit / fixed2560×1600", framesPerSecond), 1, 30);
            if (EditorGUI.EndChangeCheck()) { error = null; renderRequested = true; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                live = GUILayout.Toggle(live, "Live GPU", EditorStyles.toolbarButton, GUILayout.Width(75));
                if (GUILayout.Button("Render now", EditorStyles.toolbarButton, GUILayout.Width(85))) renderRequested = true;
                pixelExact = GUILayout.Toggle(pixelExact, "1:1 device pixels", EditorStyles.toolbarButton, GUILayout.Width(125));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(EditorApplication.isPlaying ? "Stop Play" : "Enter Play", EditorStyles.toolbarButton, GUILayout.Width(80))) EditorApplication.isPlaying = !EditorApplication.isPlaying;
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                    if (GUILayout.Button(EditorApplication.isPaused ? "Resume" : "Pause", EditorStyles.toolbarButton, GUILayout.Width(65))) EditorApplication.isPaused = !EditorApplication.isPaused;
            }
            EditorGUILayout.HelpBox("Fresh camera FP16 →17 native R11 Bloom stages → native352, fixed2560×1600. Play Mode uses the scene's existing Animator. This window never applies a pose, disables an Animator or samples a clip. Controlled sampler; neither LUT is asserted as the original winner. DoF/TAA/history and original game-frame parity remain unaccepted.", MessageType.Info);
            EditorGUILayout.LabelField("Required source: " + ScenePath, EditorStyles.wordWrappedMiniLabel);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.LabelField(session?.LastDiagnostic ?? "Awaiting a fresh GPU frame.", EditorStyles.wordWrappedMiniLabel);
            if (source != null) EditorGUILayout.LabelField("Actual source viewport " + source.pixelWidth + "×" + source.pixelHeight + " · camera aspect " + source.aspect.ToString("F6") + " · native target2560×1600", EditorStyles.wordWrappedMiniLabel);
            Rect available = GUILayoutUtility.GetRect(1, 10000, 80, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(available, new Color(.055f, .055f, .055f, 1));
            if (session?.EncodedOutput != null)
            {
                float scale = pixelExact ? 1f / EditorGUIUtility.pixelsPerPoint : Mathf.Min(available.width / EndfieldNativeBloomDisplaySession.Width, available.height / EndfieldNativeBloomDisplaySession.Height);
                Rect destination = new Rect(available.center.x - EndfieldNativeBloomDisplaySession.Width * scale * .5f, available.center.y - EndfieldNativeBloomDisplaySession.Height * scale * .5f, EndfieldNativeBloomDisplaySession.Width * scale, EndfieldNativeBloomDisplaySession.Height * scale);
                GUI.BeginGroup(available); destination.position -= available.position; session.DrawEncoded(destination); GUI.EndGroup();
            }
            else GUI.Label(available, "Select the saved camera, original LUT profile and hash-bound spec.", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.HelpBox("Screen/GUI transport has NOT been calibrated or accepted. Fit view resamples dither;1:1 can clip. Creating/compiling this window is not evidence that it has been opened or displayed correctly.", MessageType.Warning);
        }
    }
}
