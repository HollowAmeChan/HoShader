using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Manual hash-bound native-wall fixed-camera study. No automatic window or scene opening.</summary>
    public sealed class EndfieldNativeWallBloomDisplayWindow : EditorWindow
    {
        [SerializeField] EndfieldNativeDisplayProfile profile;
        [SerializeField] Camera source;
        [SerializeField] string capturedSpec;
        [SerializeField] string sceneEvidence, integrationEvidence;
        [SerializeField] bool followMainCamera = true, live = true, pixelExact;
        [SerializeField] int candidate, framesPerSecond = 10;
        EndfieldNativeBloomDisplaySession session;
        string sessionSpec, error;
        EndfieldNativeDisplayProfile sessionProfile;
        EndfieldNativeWallBloomDisplayPlayChecks.SourceContract sourceContract;
        string contractSceneEvidence, contractIntegrationEvidence;
        double nextRender;
        bool renderRequested;

        [MenuItem("HoShader/Endfield/Live original wall native352 Bloom candidates")]
        public static void Open()
        {
            var window = GetWindow<EndfieldNativeWallBloomDisplayWindow>();
            window.titleContent = new GUIContent("Endfield wall352");
            window.minSize = new Vector2(620, 480);
            window.Show();
        }


        void OnEnable()
        {
            if (profile == null) profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
            if (string.IsNullOrEmpty(capturedSpec)) capturedSpec = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Research/NativeBloomChain_20261115/captured-2560x1600-spec.json"));
            if (string.IsNullOrEmpty(sceneEvidence)) sceneEvidence = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/NativeWallSceneStudy-20261115-075803-381/native-wall-scene-study.json"));
            if (string.IsNullOrEmpty(integrationEvidence)) integrationEvidence = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/NativeWallBloomStudy-20261115-0811-v2/native-wall-bloom-study.json"));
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
                ResolveSourceContract();
                EndfieldNativeWallBloomDisplayPlayChecks.RequireSceneContract(sourceContract, source, true);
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
            EvidencePicker("Saved WallSceneStudy", ref sceneEvidence, "Successful saved/reloaded native-wall scene study report");
            EvidencePicker("Nonzero-wall v2 evidence", ref integrationEvidence, "Successful reviewed WallBloom v2 integration report");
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
                if (GUILayout.Button(EditorApplication.isPlaying ? "Stop Play" : "Enter Play", EditorStyles.toolbarButton, GUILayout.Width(80))) TogglePlay();
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                    if (GUILayout.Button(EditorApplication.isPaused ? "Resume" : "Pause", EditorStyles.toolbarButton, GUILayout.Width(65))) EditorApplication.isPaused = !EditorApplication.isPaused;
            }
            EditorGUILayout.HelpBox("Original native-wall FIXED-CAMERA study only. Saved scene/hash + v2 nonzero-wall controls + live binder + captured Overview/aspect1.6/FOV are required. Fresh camera FP16 →17 native R11 stages → native352 at fixed2560×1600; ordinary scene Animator/controls own Play. This window does not open a scene, apply a pose, change aspect/override/FOV, disable an Animator or sample a clip. Floor/foot AO/DoF/TAA/history and original game-frame/raster parity remain unaccepted.", MessageType.Info);
            EditorGUILayout.HelpBox("Use a16:10 Game View, or explicitly set Overview.fixedCapturePreviewAspectOverride=1.6 BEFORE entering Play. Default0 keeps ordinary viewport policy. This window never sets it; the actual viewport can still differ from the native target.", MessageType.Info);
            EditorGUILayout.LabelField(sourceContract == null ? "Select both saved source evidence reports to resolve the required scene/hash." : "Required source: " + sourceContract.scene + "\nSHA256 " + sourceContract.sceneSha256
                + "\nPinned static wall contribution " + sourceContract.provenWallPixelsFromEmpty + "; visible background " + sourceContract.provenVisibleWallBackgroundPixels + ". No new per-frame wall-toggle acceptance.", EditorStyles.wordWrappedMiniLabel);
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
            else GUI.Label(available, "Select the bound native-wall scene/camera, both evidence reports, original profile and captured spec.", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.HelpBox("Screen/GUI transport has NOT been calibrated or accepted. Fit view resamples dither;1:1 can clip. Creating/compiling this window is not evidence that it has been opened or displayed correctly.", MessageType.Warning);
        }
        void EvidencePicker(string label, ref string value, string caption)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.TextField(label, value);
                if (GUILayout.Button("Browse", GUILayout.Width(65)))
                {
                    string path = EditorUtility.OpenFilePanel(caption, string.IsNullOrEmpty(value) ? Application.dataPath : Path.GetDirectoryName(value), "json");
                    if (!string.IsNullOrEmpty(path)) { value = path; renderRequested = true; }
                }
            }
        }
        void ResolveSourceContract()
        {
            string scenePath = Path.GetFullPath(sceneEvidence ?? ""), integrationPath = Path.GetFullPath(integrationEvidence ?? "");
            if (sourceContract == null || contractSceneEvidence != scenePath || contractIntegrationEvidence != integrationPath)
            {
                DisposeSession(); sourceContract = null;
                sourceContract = EndfieldNativeWallBloomDisplayPlayChecks.ReadSourceContract(scenePath, integrationPath);
                contractSceneEvidence = scenePath; contractIntegrationEvidence = integrationPath;
            }
        }
        void TogglePlay()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            try
            {
                ResolveSourceContract(); if (followMainCamera) source = Camera.main;
                // The ordinary controls establish projection on Start/LateUpdate; never Apply it here.
                EndfieldNativeWallBloomDisplayPlayChecks.RequireSceneContract(sourceContract, source, false);
                error = null; live = true; renderRequested = true; EditorApplication.isPlaying = true;
            }
            catch (Exception exception) { error = exception.ToString(); live = false; DisposeSession(); Debug.LogException(exception); }
        }
    }
}
