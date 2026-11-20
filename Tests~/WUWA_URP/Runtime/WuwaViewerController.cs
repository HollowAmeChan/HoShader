using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoShader.WUWA.Viewer
{
    /// <summary>Local diagnostic viewer. Playback always evaluates the saved Animator graph.</summary>
    [DisallowMultipleComponent]
    public sealed class WuwaViewerController : MonoBehaviour
    {
        public GameObject actor;
        public Animator animator;
        public SkinnedMeshRenderer skinnedRenderer;
        public Camera previewCamera;
        public AnimationClip[] motions = Array.Empty<AnimationClip>();
        public Material[] forwardMaterials = Array.Empty<Material>();
        public bool useForwardMaterials = true;
        public UIDocument document;
        public PanelSettings panelSettings;
        public StyleSheet styleSheet;
        public Font interfaceFont;
        public string stateName = "Base Layer.Stand1";
        public int initialMotion = -1;
        public bool playOnStart = true;
        public bool loop = true;
        public bool interfaceVisible = true;
        public bool reserveInterfaceSpace = true;
        [Range(.25f, 2f)] public float playbackSpeed = 1;

        public AnimationClip CurrentMotion => motions != null && motionIndex >= 0 && motionIndex < motions.Length ? motions[motionIndex] : null;
        public int CurrentMotionIndex => motionIndex;
        public bool IsPlaying => isPlaying;
        public bool Loop => loop;
        public float PlaybackSpeed => playbackSpeed;
        public int DebugView => debugView;
        public int MaterialSelection => materialSelection;
        public float Duration => CurrentMotion != null ? CurrentMotion.length : 0;
        public float TimeSeconds => NormalizedTime * Duration;
        public float NormalizedTime
        {
            get
            {
                if (!playbackReady || animator == null || !animator.isActiveAndEnabled) return retainedTime;
                float value = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                return loop ? Mathf.Repeat(value, 1) : Mathf.Clamp01(value);
            }
        }

        static readonly string[] Slots = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
        static readonly string[] ViewNames = {
            "总和还原 / Full recovered",
            "0  底色 / Base color", "1  类型遮罩 / Type mask", "2  打包法线 / Packed normal",
            "3  区域原值 / Region raw", "4  顶点色 / Vertex color", "5  UV0", "6  UV1", "7  UV2", "8  UV3",
            "9  身体切线法线 / Body normal", "10  身体区域 ID / Body region"
        };
        static readonly float[] Speeds = { .25f, .5f, 1, 1.5f, 2 };
        static readonly string[] SpeedNames = { "0.25×", "0.5×", "1×", "1.5×", "2×" };
        static readonly int ViewModeId = Shader.PropertyToID("_ViewMode");

        RuntimeAnimatorController savedController;
        AnimatorOverrideController overrideController;
        AnimationClip originalMotion;
        List<KeyValuePair<AnimationClip, AnimationClip>> overrides;
        Material[] savedMaterials, runtimeMaterials;
        Material[] fallbackForwardMaterials;
        Rect savedCameraRect;
        bool savedCameraRectValid, playbackReady, isPlaying, started, changingUi;
        bool draggingTimeline, resumeAfterTimeline, orbiting, panning;
        int motionIndex = -1, stateHash, debugView, materialSelection = -1;
        float retainedTime, nextUiUpdate;
        Vector3 target, previousPointer;
        float yaw, pitch, distance = 3, subjectHeight = 1.7f;
        Bounds initialBounds;
        VisualElement root, shell, sidebar, transport;
        Label motionLabel, timeLabel, diagnosticsLabel, statusLabel;
        DropdownField motionPicker, speedPicker, viewPicker, materialPicker;
        Slider timeline, fieldOfView;
        Toggle loopToggle;
        Button playButton;

        void Start()
        {
            if (actor == null && animator != null) actor = animator.gameObject;
            if (animator == null && actor != null) animator = actor.GetComponent<Animator>();
            if (skinnedRenderer == null && actor != null) skinnedRenderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            if (previewCamera == null) previewCamera = Camera.main;
            if (previewCamera != null) { savedCameraRect = previewCamera.rect; savedCameraRectValid = true; }
            InitializePlayback();
            InitializeMaterials();
            SetMaterialMode(useForwardMaterials);
            BuildInterface();
            started = true;
            int selected = initialMotion;
            if (selected < 0 && motions != null) selected = Array.FindIndex(motions, clip => clip != null && clip.name == "Stand1");
            if (selected < 0) selected = 0;
            SelectMotion(selected);
            SetPlaying(playOnStart);
            ResetCamera();
            RefreshInterface();
        }

        bool InitializePlayback()
        {
            if (playbackReady) return true;
            if (animator == null && actor != null) animator = actor.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            savedController = animator.runtimeAnimatorController;
            overrideController = new AnimatorOverrideController(savedController) { name = "Suoming Viewer Runtime Overrides" };
            overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrideController.overridesCount);
            overrideController.GetOverrides(overrides);
            originalMotion = overrides.Select(pair => pair.Key).FirstOrDefault(clip => clip != null && clip.name == "Stand1")
                ?? overrides.Select(pair => pair.Key).FirstOrDefault(clip => clip != null);
            if (originalMotion == null) { Destroy(overrideController); overrideController = null; return false; }
            animator.runtimeAnimatorController = overrideController;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            stateHash = Animator.StringToHash(stateName);
            animator.Rebind();
            animator.Update(0);
            playbackReady = animator.HasState(0, stateHash);
            if (!playbackReady) Debug.LogError("WUWA Viewer cannot find its saved Animator state: " + stateName, this);
            return playbackReady;
        }

        void InitializeMaterials()
        {
            if (runtimeMaterials != null || skinnedRenderer == null) return;
            savedMaterials = skinnedRenderer.sharedMaterials;
            runtimeMaterials = savedMaterials.Select(material => material != null
                ? new Material(material) { name = material.name + " (Viewer)" } : null).ToArray();
            skinnedRenderer.sharedMaterials = runtimeMaterials;
            ApplyDiagnosticView();
        }

        public void SetMaterialMode(bool forward)
        {
            if (skinnedRenderer == null || savedMaterials == null) return;
            var source = forward ? GetForwardMaterials() : savedMaterials;
            bool canUseForward = forward && source != null && source.Length == savedMaterials.Length
                && source.All(material => material != null);
            if (!canUseForward) source = savedMaterials;
            if (runtimeMaterials != null)
                foreach (var material in runtimeMaterials) if (material != null) Destroy(material);
            runtimeMaterials = source.Select(material => material != null
                ? new Material(material) { name = material.name + " (Viewer)" } : null).ToArray();
            skinnedRenderer.sharedMaterials = runtimeMaterials;
            useForwardMaterials = canUseForward;
            ApplyDiagnosticView();
            RefreshInterface();
        }

        Material[] GetForwardMaterials()
        {
            if (forwardMaterials != null && forwardMaterials.Length == savedMaterials.Length
                && forwardMaterials.All(material => material != null)) return forwardMaterials;
            if (fallbackForwardMaterials != null) return fallbackForwardMaterials;
            var shader = Shader.Find("HoShader/WutheringWaves/URP/Character/ForwardRecovered");
            if (!shader) return null;
            fallbackForwardMaterials = savedMaterials.Select((source, index) =>
            {
                if (source == null) return null;
                var material = new Material(shader) { name = source.name + " (Forward fallback)" };
                CopyTexture(source, material, "_BaseMap"); CopyTexture(source, material, "_TypeMask");
                CopyTexture(source, material, "_PackedNormal"); CopyTexture(source, material, "_RegionMap");
                material.SetTexture("_RampTex", Resources.Load<Texture2D>("WuwaPreview/T_R2T1SuomingMd10011_Skin"));
                material.SetTexture("_MatCapTex", Resources.Load<Texture2D>("WuwaPreview/T_MC_premake07_D"));
                material.SetFloat("_NormalStrength", 1);
                material.SetFloat("_UseBodyNormal", index >= 3 && index <= 5 ? 1 : 0);
                material.SetFloat("_UseRegionSelection", 1); material.SetFloat("_RegionInfluence", 0);
                material.SetFloat("_LightWrap", .15f); material.SetFloat("_RimStrength", .05f); material.SetFloat("_RimPower", 3);
                material.SetFloat("_ToonShadowThreshold", .5f); material.SetFloat("_SolidShadowStrength", .1f);
                material.SetFloat("_ToonRimWidth", .05f); material.SetFloat("_SpecularThreshold", .9f);
                material.SetFloat("_RampStrength", 0);
                material.SetFloat("_MatCapStrength", 0);
                material.SetFloat("_WuwaEnableShadow", 0); material.SetFloat("_WuwaEnableAO", 0);
                material.SetFloat("_WuwaEnableSSR", 0); material.SetFloat("_WuwaEnableExposure", 0);
                return material;
            }).ToArray();
            return fallbackForwardMaterials;
        }

        static void CopyTexture(Material source, Material destination, string property)
        {
            if (source.HasProperty(property) && destination.HasProperty(property)) destination.SetTexture(property, source.GetTexture(property));
        }

        public bool SelectMotion(int index)
        {
            if (motions == null || index < 0 || index >= motions.Length || motions[index] == null || !InitializePlayback()) return false;
            var clip = motions[index];
            for (int i = 0; i < overrides.Count; i++)
                if (overrides[i].Key == originalMotion) overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(originalMotion, clip);
            overrideController.ApplyOverrides(overrides);
            motionIndex = index;
            // Rebind clears morph values left by a previous clip that has a different curve set.
            animator.Rebind();
            animator.Play(stateHash, 0, 0);
            animator.Update(0);
            retainedTime = 0;
            animator.speed = isPlaying ? playbackSpeed : 0;
            RefreshInterface();
            return true;
        }

        public void SetPlaying(bool value)
        {
            if (value && !loop && NormalizedTime >= .999999f) SeekNormalized(0);
            isPlaying = value && CurrentMotion != null && playbackReady;
            if (animator != null && playbackReady) animator.speed = isPlaying ? playbackSpeed : 0;
            RefreshInterface();
        }

        public void SetLoop(bool value)
        {
            loop = value;
            loopToggle?.SetValueWithoutNotify(value);
        }

        public void SetSpeed(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            playbackSpeed = Mathf.Clamp(value, .25f, 2);
            if (playbackReady && animator != null) animator.speed = isPlaying ? playbackSpeed : 0;
            RefreshInterface();
        }

        public void SeekNormalized(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || CurrentMotion == null || !InitializePlayback()) return;
            retainedTime = Mathf.Clamp01(value);
            // A looping imported clip samples the first frame at exactly 1. Keep its last endpoint visible.
            float sample = retainedTime >= 1 && CurrentMotion.isLooping ? 1 - .000001f : retainedTime;
            animator.Play(stateHash, 0, sample);
            animator.Update(0);
            animator.speed = isPlaying ? playbackSpeed : 0;
            RefreshInterface();
        }

        public void StepFrame(int direction)
        {
            if (CurrentMotion == null || Duration <= 0) return;
            SetPlaying(false);
            float value = NormalizedTime + Math.Sign(direction) / Mathf.Max(1, CurrentMotion.frameRate) / Duration;
            SeekNormalized(loop && (value < 0 || value > 1) ? Mathf.Repeat(value, 1) : Mathf.Clamp01(value));
        }

        public void SetDebugView(int value)
        {
            debugView = Mathf.Clamp(value, 0, ViewNames.Length - 1);
            InitializeMaterials();
            SetMaterialMode(debugView == 0);
            ApplyDiagnosticView();
            RefreshInterface();
        }

        public void SetMaterialSelection(int slot)
        {
            materialSelection = Mathf.Clamp(slot, -1, Slots.Length - 1);
            InitializeMaterials();
            ApplyDiagnosticView();
            RefreshInterface();
        }

        void ApplyDiagnosticView()
        {
            if (runtimeMaterials == null) return;
            if (debugView == 0) return;
            int diagnosticView = debugView - 1;
            for (int i = 0; i < runtimeMaterials.Length; i++)
            {
                var material = runtimeMaterials[i];
                if (material == null || !material.HasProperty(ViewModeId)) continue;
                bool selected = materialSelection < 0 || i == materialSelection;
                bool bodySupported = diagnosticView < 9 || (i >= 3 && i <= 5);
                material.SetFloat(ViewModeId, selected && bodySupported ? diagnosticView : 0);
            }
        }

        Bounds ActorBounds()
        {
            if (skinnedRenderer == null) return new Bounds(actor != null ? actor.transform.position + Vector3.up : Vector3.up, new Vector3(.7f, 1.7f, .6f));
            var baked = new Mesh();
            skinnedRenderer.BakeMesh(baked);
            var local = baked.bounds;
            var result = new Bounds(skinnedRenderer.transform.TransformPoint(local.center), Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        result.Encapsulate(skinnedRenderer.transform.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z))));
            Destroy(baked);
            return result;
        }

        public void ResetCamera()
        {
            FrameFullBody();
        }

        public void FrameFullBody()
        {
            if (previewCamera == null) return;
            ApplyCameraViewport();
            initialBounds = ActorBounds();
            subjectHeight = Mathf.Max(initialBounds.size.y, .1f);
            previewCamera.fieldOfView = 28;
            FrameBounds(initialBounds.center, subjectHeight * 1.15f, Mathf.Max(initialBounds.size.x, initialBounds.size.z) * 1.15f);
        }

        public void FrameHalfBody()
        {
            if (previewCamera == null) return;
            var bounds = ActorBounds();
            subjectHeight = Mathf.Max(bounds.size.y, .1f);
            FrameBounds(bounds.center + Vector3.up * subjectHeight * .24f, subjectHeight * .62f, bounds.size.x * .85f);
        }

        public void FrameFace()
        {
            if (previewCamera == null) return;
            var bounds = ActorBounds();
            subjectHeight = Mathf.Max(bounds.size.y, .1f);
            var head = actor != null ? actor.GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == "Bip001Head") : null;
            var point = head != null ? head.position + Vector3.up * subjectHeight * .035f : bounds.center + Vector3.up * subjectHeight * .36f;
            FrameBounds(point, subjectHeight * .25f, subjectHeight * .22f);
        }

        void FrameBounds(Vector3 point, float height, float width)
        {
            target = point;
            yaw = 0;
            pitch = 0;
            float halfAngle = Mathf.Tan(previewCamera.fieldOfView * .5f * Mathf.Deg2Rad);
            distance = Mathf.Max(height, width / Mathf.Max(previewCamera.aspect, .1f)) * .5f / halfAngle + subjectHeight * .08f;
            ApplyOrbitCamera();
            fieldOfView?.SetValueWithoutNotify(previewCamera.fieldOfView);
        }

        public void SetFieldOfView(float value)
        {
            if (previewCamera == null || float.IsNaN(value) || float.IsInfinity(value)) return;
            previewCamera.fieldOfView = Mathf.Clamp(value, 15, 65);
            fieldOfView?.SetValueWithoutNotify(previewCamera.fieldOfView);
        }

        public void SetInterfaceVisible(bool value)
        {
            interfaceVisible = value;
            if (shell != null) shell.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
            if (!value && root?.focusController?.focusedElement is VisualElement focused) focused.Blur();
            ApplyCameraViewport();
        }

        void Update()
        {
            if (!started) return;
            if (playbackReady && CurrentMotion != null && isPlaying)
            {
                float raw = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                if (raw >= 1)
                {
                    if (!loop) { SeekNormalized(1); SetPlaying(false); }
                    else if (!CurrentMotion.isLooping) SeekNormalized(Mathf.Repeat(raw, 1));
                }
            }
            if (document != null && document.rootVisualElement != root) BuildInterface();
            var focus = root?.focusController?.focusedElement;
            bool ownsKeys = OwnsNavigation(focus);
            bool typing = focus is TextField || (focus is VisualElement focusedElement && focusedElement.GetFirstAncestorOfType<TextField>() != null);
            if (!ownsKeys)
            {
                if (Input.GetKeyDown(KeyCode.Space)) SetPlaying(!isPlaying);
                if (Input.GetKeyDown(KeyCode.LeftArrow)) StepFrame(-1);
                if (Input.GetKeyDown(KeyCode.RightArrow)) StepFrame(1);
            }
            if (!typing)
            {
                if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.R)) ResetCamera();
                if (Input.GetKeyDown(KeyCode.H)) SetInterfaceVisible(!interfaceVisible);
            }
            UpdatePointer();
            if (Time.unscaledTime >= nextUiUpdate) { nextUiUpdate = Time.unscaledTime + .05f; RefreshInterface(); }
        }

        void LateUpdate()
        {
            if (!started) return;
            ApplyCameraViewport();
            ApplyOrbitCamera();
        }

        void UpdatePointer()
        {
            Vector3 pointer = Input.mousePosition;
            bool overUi = PointerOverInterface();
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                previousPointer = pointer;
                if (!overUi && root?.focusController?.focusedElement is VisualElement focused) focused.Blur();
            }
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) orbiting = !overUi;
            if (Input.GetMouseButtonDown(2)) panning = !overUi;
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) orbiting = false;
            if (!Input.GetMouseButton(2)) panning = false;
            Vector3 delta = pointer - previousPointer;
            previousPointer = pointer;
            if (overUi || previewCamera == null) return;
            if (orbiting) { yaw += delta.x * .24f; pitch = Mathf.Clamp(pitch - delta.y * .24f, -80, 80); }
            if (panning)
            {
                float perPixel = 2 * distance * Mathf.Tan(previewCamera.fieldOfView * Mathf.Deg2Rad * .5f) / Mathf.Max(1, previewCamera.pixelHeight);
                target -= (previewCamera.transform.right * delta.x + previewCamera.transform.up * delta.y) * perPixel;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > .001f) distance = Mathf.Clamp(distance * Mathf.Exp(-wheel * .15f), subjectHeight * .09f, subjectHeight * 15);
        }

        void ApplyOrbitCamera()
        {
            if (previewCamera == null) return;
            previewCamera.transform.position = target + Quaternion.Euler(pitch, yaw, 0) * Vector3.forward * distance;
            previewCamera.transform.LookAt(target, Vector3.up);
            previewCamera.nearClipPlane = Mathf.Max(.005f, Mathf.Min(.05f, distance * .02f));
        }

        void ApplyCameraViewport()
        {
            if (previewCamera == null) return;
            if (!reserveInterfaceSpace || !interfaceVisible) { previewCamera.rect = savedCameraRectValid ? savedCameraRect : new Rect(0, 0, 1, 1); return; }
            float width = root != null && root.resolvedStyle.width > 0 ? root.resolvedStyle.width : 1600;
            float height = root != null && root.resolvedStyle.height > 0 ? root.resolvedStyle.height : 900;
            float left = Mathf.Min(342 / width, .43f), bottom = Mathf.Min(151 / height, .3f);
            previewCamera.rect = new Rect(left, bottom, 1 - left - 18 / width, 1 - bottom - 18 / height);
        }

        bool PointerOverInterface()
        {
            if (!interfaceVisible || root?.panel == null || document == null || !document.isActiveAndEnabled) return false;
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root && picked != shell;
        }

        static bool OwnsNavigation(Focusable focus)
        {
            for (var item = focus as VisualElement; item != null; item = item.parent)
                if (item is TextField || item is DropdownField || item is Slider || item is Toggle || item is Button) return true;
            return false;
        }

        void BuildInterface()
        {
            if (document == null) document = GetComponent<UIDocument>();
            if (document == null) document = gameObject.AddComponent<UIDocument>();
            if (panelSettings != null) document.panelSettings = panelSettings;
            if (document.panelSettings == null)
            {
                panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panelSettings.referenceResolution = new Vector2Int(1600, 900);
                panelSettings.match = .5f;
                document.panelSettings = panelSettings;
            }
            root = document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            if (interfaceFont != null) root.style.unityFont = interfaceFont;
            shell = new VisualElement { name = "wuwa-viewer", pickingMode = PickingMode.Ignore };
            root.Add(shell);

            sidebar = new VisualElement { name = "sidebar" };
            shell.Add(sidebar);
            sidebar.Add(new Label("HOSHADER  /  WUTHERING WAVES") { name = "brand" });
            sidebar.Add(new Label("锁暝") { name = "character-name" });
            sidebar.Add(new Label("SUOMING  ·  CHARACTER VIEWER") { name = "character-subtitle" });
            sidebar.Add(new Label("Forward 材质基线 · Shadow/AO/SSR/Exposure 关闭") { name = "research-status" });
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "settings-scroll" };
            sidebar.Add(scroll);
            scroll.Add(Heading("动作 / MOTION"));
            var names = motions != null ? motions.Select((clip, i) => clip != null ? clip.name : "Missing " + i).ToList() : new List<string>();
            if (names.Count == 0) names.Add("无动作 / No motions");
            motionPicker = new DropdownField(names, Mathf.Clamp(motionIndex, 0, names.Count - 1)) { name = "motion-picker" };
            motionPicker.RegisterValueChangedCallback(evt => { if (!changingUi) SelectMotion(motionPicker.index); });
            scroll.Add(motionPicker);
            diagnosticsLabel = new Label { name = "mesh-info" };
            scroll.Add(diagnosticsLabel);

            scroll.Add(Heading("镜头 / CAMERA"));
            var cameras = Row("camera-presets");
            cameras.Add(ActionButton("完整 / Full", FrameFullBody));
            cameras.Add(ActionButton("半身 / Half", FrameHalfBody));
            cameras.Add(ActionButton("脸 / Face", FrameFace));
            scroll.Add(cameras);
            fieldOfView = new Slider("FOV", 15, 65) { name = "field-of-view", showInputField = true };
            fieldOfView.SetValueWithoutNotify(previewCamera != null ? previewCamera.fieldOfView : 28);
            fieldOfView.RegisterValueChangedCallback(evt => SetFieldOfView(evt.newValue));
            scroll.Add(fieldOfView);
            scroll.Add(ActionButton("重置镜头 / Reset camera   F", ResetCamera));

            scroll.Add(Heading("材质输入 / MATERIAL INPUTS"));
            var materialNames = new[] { "全部 / All materials" }.Concat(Slots).ToList();
            materialPicker = new DropdownField("目标 / Target", materialNames, materialSelection + 1) { name = "material-picker" };
            materialPicker.RegisterValueChangedCallback(evt => { if (!changingUi) SetMaterialSelection(materialPicker.index - 1); });
            scroll.Add(materialPicker);
            viewPicker = new DropdownField(ViewNames.ToList(), debugView) { name = "debug-view" };
            viewPicker.RegisterValueChangedCallback(evt => { if (!changingUi) SetDebugView(viewPicker.index); });
            scroll.Add(viewPicker);
            statusLabel = new Label { name = "diagnostic-status" };
            scroll.Add(statusLabel);
            scroll.Add(new Label("七个材质分区保持完整；目标选择仅切换该材质的诊断视图。") { name = "material-note" });
            sidebar.Add(new Label("77,701 VERTICES  /  343 BONES\n161 MORPHS  /  4 UV CHANNELS") { name = "asset-badge" });

            transport = new VisualElement { name = "transport" };
            shell.Add(transport);
            var nowPlaying = Row("now-playing");
            motionLabel = new Label("Stand1") { name = "current-motion" };
            timeLabel = new Label { name = "time-label" };
            nowPlaying.Add(motionLabel); nowPlaying.Add(timeLabel); transport.Add(nowPlaying);
            timeline = new Slider(0, 1) { name = "timeline" };
            timeline.RegisterValueChangedCallback(evt => { if (!changingUi) SeekNormalized(evt.newValue); });
            timeline.RegisterCallback<PointerDownEvent>(evt => { draggingTimeline = true; resumeAfterTimeline = isPlaying; SetPlaying(false); }, TrickleDown.TrickleDown);
            timeline.RegisterCallback<PointerUpEvent>(evt => FinishTimelineDrag());
            timeline.RegisterCallback<PointerCaptureOutEvent>(evt => FinishTimelineDrag());
            transport.Add(timeline);
            var controls = Row("playback-controls");
            controls.Add(ActionButton("|◀ 首帧", () => SeekNormalized(0)));
            controls.Add(ActionButton("−1 帧", () => StepFrame(-1)));
            playButton = ActionButton("暂停 / Pause", () => SetPlaying(!isPlaying)); playButton.name = "play-toggle";
            controls.Add(playButton);
            controls.Add(ActionButton("+1 帧", () => StepFrame(1)));
            loopToggle = new Toggle("循环 / Loop"); loopToggle.RegisterValueChangedCallback(evt => SetLoop(evt.newValue)); controls.Add(loopToggle);
            speedPicker = new DropdownField(SpeedNames.ToList(), 2) { name = "playback-speed" };
            speedPicker.RegisterValueChangedCallback(evt => { if (!changingUi && speedPicker.index >= 0) SetSpeed(Speeds[speedPicker.index]); });
            controls.Add(speedPicker); transport.Add(controls);
            var hints = new Label("右键 / 左键 环绕   ·   中键 平移   ·   滚轮 缩放   ·   F 重置镜头   ·   Space 播放   ·   ← → 逐帧   ·   H 隐藏界面") { name = "camera-hints", pickingMode = PickingMode.Ignore };
            shell.Add(hints);
            SetInterfaceVisible(interfaceVisible);
            RefreshInterface();
        }

        static VisualElement Row(string name)
        {
            var row = new VisualElement { name = name };
            row.AddToClassList("row");
            return row;
        }

        static Label Heading(string text)
        {
            var label = new Label(text); label.AddToClassList("section-heading"); return label;
        }

        static Button ActionButton(string text, Action action) => new Button(action) { text = text };

        void FinishTimelineDrag()
        {
            if (!draggingTimeline) return;
            draggingTimeline = false;
            if (resumeAfterTimeline) SetPlaying(true);
        }

        void RefreshInterface()
        {
            if (root == null || changingUi) return;
            changingUi = true;
            var clip = CurrentMotion;
            motionLabel.text = clip != null ? clip.name : "无动作 / No motion";
            float time = NormalizedTime * Duration;
            int frame = Mathf.RoundToInt(time * (clip != null ? clip.frameRate : 30));
            int total = Mathf.RoundToInt(Duration * (clip != null ? clip.frameRate : 30));
            timeLabel.text = time.ToString("0.00") + " / " + Duration.ToString("0.00") + " s   ·   " + frame + " / " + total + " f";
            playButton.text = isPlaying ? "暂停 / Pause" : "播放 / Play";
            if (!draggingTimeline) timeline.SetValueWithoutNotify(NormalizedTime);
            loopToggle.SetValueWithoutNotify(loop);
            if (motionIndex >= 0 && motionIndex < motionPicker.choices.Count) motionPicker.SetValueWithoutNotify(motionPicker.choices[motionIndex]);
            int speedIndex = Array.FindIndex(Speeds, value => Mathf.Abs(value - playbackSpeed) < .001f);
            speedPicker.SetValueWithoutNotify(speedIndex >= 0 ? SpeedNames[speedIndex] : playbackSpeed.ToString("0.00") + "×");
            viewPicker.SetValueWithoutNotify(ViewNames[debugView]);
            materialPicker.SetValueWithoutNotify(materialPicker.choices[materialSelection + 1]);
            diagnosticsLabel.text = (motions?.Length ?? 0) + " 个动作  ·  " + (clip != null ? clip.frameRate.ToString("0.##") : "30") + " FPS\nAnimator / Generic + morph curves";
            int diagnosticView = debugView - 1;
            bool unsupported = diagnosticView >= 9 && materialSelection >= 0 && (materialSelection < 3 || materialSelection > 5);
            statusLabel.text = debugView == 0 ? "Forward 材质：标准 URP 表面/直射光基线；Shadow、AO、SSR、Exposure 已关闭。"
                : unsupported ? "该模式仅支持 Up / Down / Cloth；当前目标显示底色。"
                : diagnosticView >= 9 ? "Body 模式：仅应用于 Up / Down / Cloth。"
                : "诊断目标：" + (materialSelection < 0 ? "全部七个材质" : Slots[materialSelection]);
            if (!playbackReady) statusLabel.text = "Animator 未就绪；检查场景动作控制器与绑定。";
            changingUi = false;
        }

        void OnDisable()
        {
            if (skinnedRenderer != null && savedMaterials != null) skinnedRenderer.sharedMaterials = savedMaterials;
            if (runtimeMaterials != null) foreach (var material in runtimeMaterials) if (material != null) Destroy(material);
            if (fallbackForwardMaterials != null) foreach (var material in fallbackForwardMaterials) if (material != null) Destroy(material);
            if (animator != null && playbackReady) { retainedTime = NormalizedTime; animator.speed = 0; }
        }

        void OnEnable()
        {
            if (started && animator != null && playbackReady) animator.speed = isPlaying ? playbackSpeed : 0;
        }

        void OnDestroy()
        {
            if (animator != null && overrideController != null && animator.runtimeAnimatorController == overrideController)
                animator.runtimeAnimatorController = savedController;
            if (skinnedRenderer != null && runtimeMaterials != null) skinnedRenderer.sharedMaterials = savedMaterials;
            if (runtimeMaterials != null) foreach (var material in runtimeMaterials) if (material != null) Destroy(material);
            if (overrideController != null) Destroy(overrideController);
            if (previewCamera != null && savedCameraRectValid) previewCamera.rect = savedCameraRect;
        }
    }
}
