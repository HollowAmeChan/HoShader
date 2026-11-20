using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace HoShader.ZZZPreview
{
    [DisallowMultipleComponent]
    public sealed class XiaoZhaoViewerController : MonoBehaviour
    {
        public Animator animator;
        public Camera previewCamera;
        public Transform characterRoot;
        public SkinnedMeshRenderer weaponRenderer;
        public AnimationClip[] motions = Array.Empty<AnimationClip>();
        public UIDocument document;
        public StyleSheet styleSheet;
        public PanelSettings panelSettings;
        public Font interfaceFont;
        public bool loop = true;
        public bool playOnStart = true;
        [Range(.25f, 2f)] public float playbackSpeed = 1f;

        private readonly List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        private AnimatorOverrideController overrideController;
        private AnimationClip sourceMotion;
        private AnimationClip currentMotion;
        private int motionIndex;
        private bool playing;
        private bool changingUi;
        private bool draggingTimeline;
        private bool resumeAfterTimeline;
        private bool orbiting;
        private bool panning;
        private bool interfaceVisible = true;
        private float retainedTime;
        private float yaw;
        private float pitch;
        private float cameraDistance;
        private float subjectHeight = 1f;
        private float nextUiRefresh;
        private Vector3 cameraTarget;
        private Vector3 previousPointer;
        private Rect originalCameraRect;
        private string currentPreset = "closeup";
        private Bounds currentSubjectBounds;
        private VisualElement root;
        private VisualElement shell;
        private VisualElement sidebar;
        private VisualElement viewportLabel;
        private ScrollView motionList;
        private Label currentMotionLabel;
        private Label timeLabel;
        private Label meshInfo;
        private Label diagnostics;
        private Button playButton;
        private Slider timeline;
        private Slider fieldOfView;
        private DropdownField speedPicker;
        private Toggle loopToggle;
        private Toggle weaponToggle;

        private static readonly float[] Speeds = { .25f, .5f, .75f, 1f, 1.25f, 1.5f, 2f };
        private static readonly string[] SpeedNames = { ".25x", ".5x", ".75x", "1x", "1.25x", "1.5x", "2x" };

        private float NormalizedTime
        {
            get
            {
                if (!animator || !playing) return retainedTime;
                float raw = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                return loop ? Mathf.Repeat(raw, 1f) : Mathf.Clamp01(raw);
            }
        }

        private void Start()
        {
            if (!animator) animator = GetComponentInChildren<Animator>(true);
            if (!previewCamera) previewCamera = Camera.main;
            if (!characterRoot) characterRoot = transform;
            if (!document) document = GetComponent<UIDocument>();
            if (!weaponRenderer && characterRoot)
                weaponRenderer = characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .FirstOrDefault(renderer => renderer.sharedMesh && renderer.sharedMesh.name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0);

            if (motions == null || motions.Length == 0)
                motions = animator && animator.runtimeAnimatorController
                    ? animator.runtimeAnimatorController.animationClips.Where(clip => clip).Distinct().OrderBy(clip => clip.name, StringComparer.Ordinal).ToArray()
                    : Array.Empty<AnimationClip>();

            InitializePlayback();
            if (previewCamera) originalCameraRect = previewCamera.rect;
            BuildInterface();
            ResetCamera();
            SetPlaying(playOnStart);
        }

        private void InitializePlayback()
        {
            if (!animator || !animator.runtimeAnimatorController || motions == null || motions.Length == 0) return;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            overrideController.GetOverrides(overrides);
            sourceMotion = overrides.Select(pair => pair.Key).FirstOrDefault(clip => clip && clip.name.StartsWith("Avatar_Female_Size00_XiaoZhao_Ani_UI_MainPage_01", StringComparison.Ordinal))
                ?? overrides.Select(pair => pair.Key).FirstOrDefault(clip => clip);
            if (!sourceMotion) return;

            animator.runtimeAnimatorController = overrideController;
            motionIndex = Mathf.Max(0, Array.FindIndex(motions, clip => clip && clip.name == sourceMotion.name));
            if (motionIndex >= motions.Length) motionIndex = 0;
            SelectMotion(motionIndex, false);
        }

        private void Update()
        {
            if (document && document.rootVisualElement != root) BuildInterface();

            VisualElement focused = root?.focusController?.focusedElement as VisualElement;
            bool textEntry = focused is TextField || (focused != null && focused.GetFirstAncestorOfType<TextField>() != null);
            if (!textEntry)
            {
                if (Input.GetKeyDown(KeyCode.H)) SetInterfaceVisible(!interfaceVisible);
                if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.R)) ResetCamera();
                if (!OwnsNavigation(focused) && Input.GetKeyDown(KeyCode.Space)) SetPlaying(!playing);
                if (!OwnsNavigation(focused) && Input.GetKeyDown(KeyCode.LeftArrow)) StepFrame(-1);
                if (!OwnsNavigation(focused) && Input.GetKeyDown(KeyCode.RightArrow)) StepFrame(1);
            }

            if (animator && playing && !loop && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
            {
                SeekNormalized(1f);
                SetPlaying(false);
            }
            else if (animator && playing && loop && currentMotion && !currentMotion.isLooping
                && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
                SeekNormalized(Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f));
            if (Time.unscaledTime >= nextUiRefresh)
            {
                nextUiRefresh = Time.unscaledTime + .05f;
                RefreshInterface();
            }
        }

        private void LateUpdate()
        {
            if (!previewCamera) return;
            ApplyCameraViewport();
            UpdatePointerCamera();
            ApplyOrbitCamera();
        }

        public void BuildInterface()
        {
            if (!document) return;
            root = document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (styleSheet && !root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            if (interfaceFont) root.style.unityFont = interfaceFont;
            root.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (shell != null) shell.EnableInClassList("compact", evt.newRect.width < 1000f);
                ApplyCameraViewport();
            });

            shell = new VisualElement { name = "zzz-viewer-shell", pickingMode = PickingMode.Ignore };
            root.Add(shell);
            var header = new VisualElement { name = "viewer-header", pickingMode = PickingMode.Ignore };
            var brand = new Label("HOSHADER  /  ZZZ");
            brand.name = "brand";
            var identity = new VisualElement { name = "character-identity", pickingMode = PickingMode.Ignore };
            identity.Add(new Label("照") { name = "character-name" });
            identity.Add(new Label("XIAOZHAO  /  CHARACTER PREVIEW") { name = "character-subtitle" });
            header.Add(brand);
            header.Add(identity);
            header.Add(new Label("URP 17.3  ·  FEATURE-FREE") { name = "header-status" });
            shell.Add(header);

            sidebar = new VisualElement { name = "sidebar" };
            sidebar.Add(Heading("MOTION LIBRARY"));
            motionList = new ScrollView(ScrollViewMode.Vertical) { name = "motion-list" };
            sidebar.Add(motionList);
            sidebar.Add(Heading("CAMERA"));
            var presets = Row("camera-presets");
            presets.Add(PresetButton("特写", "closeup"));
            presets.Add(PresetButton("半身", "half"));
            presets.Add(PresetButton("全身", "full"));
            presets.Add(PresetButton("面部", "face"));
            sidebar.Add(presets);
            fieldOfView = new Slider("FOV", 18f, 55f) { name = "fov" };
            fieldOfView.RegisterValueChangedCallback(evt => { if (!changingUi) SetFieldOfView(evt.newValue); });
            sidebar.Add(fieldOfView);
            sidebar.Add(ActionButton("复位镜头  /  RESET VIEW", ResetCamera, "reset-view"));
            sidebar.Add(Heading("SOURCE MESHES"));
            weaponToggle = new Toggle("显示武器网格") { name = "weapon-toggle", value = weaponRenderer && weaponRenderer.enabled };
            weaponToggle.RegisterValueChangedCallback(evt => SetWeaponVisible(evt.newValue));
            sidebar.Add(weaponToggle);
            sidebar.Add(new Label("初始显隐沿用源 FBX；此处开关只切换武器 Renderer。") { name = "asset-note" });
            meshInfo = new Label { name = "mesh-info" };
            sidebar.Add(meshInfo);
            shell.Add(sidebar);

            var transport = new VisualElement { name = "transport" };
            var nowPlaying = Row("now-playing");
            currentMotionLabel = new Label { name = "current-motion" };
            timeLabel = new Label { name = "time-label" };
            nowPlaying.Add(currentMotionLabel);
            nowPlaying.Add(timeLabel);
            transport.Add(nowPlaying);
            timeline = new Slider(0f, 1f) { name = "timeline" };
            timeline.RegisterValueChangedCallback(evt => { if (!changingUi) SeekNormalized(evt.newValue); });
            timeline.RegisterCallback<PointerDownEvent>(evt =>
            {
                draggingTimeline = true;
                resumeAfterTimeline = playing;
                SetPlaying(false);
            }, TrickleDown.TrickleDown);
            timeline.RegisterCallback<PointerUpEvent>(evt => FinishTimelineDrag());
            timeline.RegisterCallback<PointerCaptureOutEvent>(evt => FinishTimelineDrag());
            transport.Add(timeline);

            var controls = Row("playback-controls");
            controls.Add(ActionButton("|<", () => SeekNormalized(0f), "first-frame"));
            controls.Add(ActionButton("< 1f", () => StepFrame(-1), "prev-frame"));
            playButton = ActionButton("Play", () => SetPlaying(!playing), "play-toggle");
            controls.Add(playButton);
            controls.Add(ActionButton("1f >", () => StepFrame(1), "next-frame"));
            controls.Add(ActionButton(">|", () => { SetPlaying(false); SeekNormalized(1f); }, "last-frame"));
            loopToggle = new Toggle("Loop") { name = "loop", value = loop };
            loopToggle.RegisterValueChangedCallback(evt => SetLoop(evt.newValue));
            controls.Add(loopToggle);
            speedPicker = new DropdownField(new List<string>(SpeedNames), 3) { name = "speed" };
            speedPicker.RegisterValueChangedCallback(evt =>
            {
                if (changingUi || speedPicker.index < 0 || speedPicker.index >= Speeds.Length) return;
                playbackSpeed = Speeds[speedPicker.index];
                if (animator) animator.speed = playing ? playbackSpeed : 0f;
            });
            controls.Add(speedPicker);
            transport.Add(controls);
            shell.Add(transport);

            viewportLabel = new VisualElement { name = "viewport-label", pickingMode = PickingMode.Ignore };
            viewportLabel.Add(new Label("CLOSE-UP  /  FEATURE-FREE PREVIEW"));
            shell.Add(viewportLabel);
            shell.Add(new Label("Drag: orbit  ·  Shift + drag: pan  ·  Wheel: zoom  ·  F: reset  ·  Space: play  ·  H: hide UI")
            { name = "hint", pickingMode = PickingMode.Ignore });
            diagnostics = new Label { name = "diagnostics", pickingMode = PickingMode.Ignore };
            shell.Add(diagnostics);
            PopulateMotionList();
            RefreshInterface();
            ApplyCameraViewport();
        }

        private void PopulateMotionList()
        {
            if (motionList == null) return;
            motionList.Clear();
            if (motions == null || motions.Length == 0)
            {
                motionList.Add(new Label("No imported animation clips") { name = "empty-motion-list" });
                return;
            }
            for (int index = 0; index < motions.Length; index++)
            {
                int selectedIndex = index;
                var clip = motions[index];
                if (!clip) continue;
                var button = new Button(() => SelectMotion(selectedIndex)) { name = "motion-" + selectedIndex, tooltip = clip.name };
                button.AddToClassList("motion-item");
                var title = new Label(MotionName(clip)) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("motion-title");
                button.Add(title);
                var meta = new Label(string.Format("{0:0.00}s  ·  {1:0} fps", clip.length, clip.frameRate));
                meta.AddToClassList("motion-meta");
                button.Add(meta);
                motionList.Add(button);
            }
            UpdateMotionSelection();
        }

        private Button PresetButton(string text, string preset)
        {
            var button = ActionButton(text, () => FramePreset(preset), "camera-" + preset);
            button.AddToClassList("camera-preset");
            return button;
        }

        private void SelectMotion(int index, bool refresh = true)
        {
            if (!animator || overrideController == null || sourceMotion == null || motions == null
                || index < 0 || index >= motions.Length || !motions[index]) return;
            currentMotion = motions[index];
            motionIndex = index;
            for (int item = 0; item < overrides.Count; item++)
                if (overrides[item].Key == sourceMotion)
                    overrides[item] = new KeyValuePair<AnimationClip, AnimationClip>(sourceMotion, currentMotion);
            overrideController.ApplyOverrides(overrides);
            animator.Rebind();
            animator.Play(0, 0, 0f);
            animator.Update(0f);
            retainedTime = 0f;
            animator.speed = playing ? playbackSpeed : 0f;
            if (refresh)
            {
                UpdateMotionSelection();
                RefreshInterface();
            }
        }

        public void FramePreset(string preset)
        {
            if (!previewCamera) return;
            currentPreset = preset;
            currentSubjectBounds = GetSubjectBounds(preset == "face", preset == "half" ? .30f : preset == "closeup" ? .45f : 0f);
            float height = Mathf.Max(currentSubjectBounds.size.y, .0001f);
            float width = Mathf.Max(currentSubjectBounds.size.x, currentSubjectBounds.size.z * .8f, .0001f);
            subjectHeight = height;
            if (preset == "closeup") previewCamera.fieldOfView = 30f;
            else if (preset == "half") previewCamera.fieldOfView = 34f;
            else if (preset == "full") previewCamera.fieldOfView = 36f;
            else if (preset == "face") previewCamera.fieldOfView = 23f;
            float fill = PresetFill(preset);
            cameraTarget = currentSubjectBounds.center;
            yaw = -90f;
            pitch = preset == "face" ? 2f : 0f;
            cameraDistance = DistanceForBounds(currentSubjectBounds, fill, previewCamera.fieldOfView);
            ApplyOrbitCamera();
            UpdatePresetState();
            if (fieldOfView != null) fieldOfView.SetValueWithoutNotify(previewCamera.fieldOfView);
        }

        private void ResetCamera() => FramePreset("closeup");

        private float DistanceForBounds(Bounds bounds, float fill, float fov)
        {
            float verticalTangent = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
            float aspect = Mathf.Max(.1f, previewCamera.aspect);
            float horizontalTangent = verticalTangent * aspect;
            Quaternion inverseRotation = Quaternion.Inverse(Quaternion.Euler(pitch, yaw, 0f));
            float required = .0002f;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 world = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                Vector3 local = inverseRotation * (world - cameraTarget);
                required = Mathf.Max(required, Mathf.Abs(local.x) / (horizontalTangent * fill) - local.z,
                    Mathf.Abs(local.y) / (verticalTangent * fill) - local.z);
            }
            return required + Mathf.Max(.0001f, bounds.size.y * .02f);
        }

        private Bounds GetSubjectBounds(bool faceOnly = false, float lowerFraction = 0f)
        {
            var renderers = characterRoot ? characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Array.Empty<SkinnedMeshRenderer>();
            Bounds bounds = new Bounds(characterRoot ? characterRoot.position : transform.position, Vector3.zero);
            bool hasBounds = false;
            var points = lowerFraction > 0f ? new List<Vector3>() : null;
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy || !renderer.sharedMesh) continue;
                string meshName = renderer.sharedMesh.name;
                if (meshName.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0
                    || meshName.IndexOf("HairShadow", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                bool isFace = meshName.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0;
                if (faceOnly && !isFace) continue;
                var baked = new Mesh { name = "ZZZViewerBounds" };
                renderer.BakeMesh(baked, true);
                var vertices = baked.vertices;
                foreach (var vertex in vertices)
                {
                    Vector3 world = renderer.transform.TransformPoint(vertex);
                    points?.Add(world);
                    if (!hasBounds) { bounds = new Bounds(world, Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(world);
                }
                if (Application.isPlaying) Destroy(baked);
                else DestroyImmediate(baked);
            }
            if (hasBounds)
            {
                if (points != null)
                {
                    float minimumY = bounds.min.y + bounds.size.y * lowerFraction;
                    bool regionFound = false;
                    foreach (var point in points)
                    {
                        if (point.y < minimumY) continue;
                        if (!regionFound) { bounds = new Bounds(point, Vector3.zero); regionFound = true; }
                        else bounds.Encapsulate(point);
                    }
                }
                return bounds;
            }
            return characterRoot ? new Bounds(characterRoot.position + Vector3.up * .01f, Vector3.one * .02f)
                : new Bounds(transform.position + Vector3.up * .01f, Vector3.one * .02f);
        }

        private void SetFieldOfView(float value)
        {
            if (!previewCamera || !Finite(value)) return;
            previewCamera.fieldOfView = Mathf.Clamp(value, 18f, 55f);
            ApplyOrbitCamera();
        }

        private static float PresetFill(string preset)
        {
            if (preset == "half") return .88f;
            if (preset == "full") return .86f;
            if (preset == "face") return .85f;
            return .88f;
        }

        public void SetPlaying(bool value)
        {
            retainedTime = NormalizedTime;
            if (value && !loop && NormalizedTime >= .9999f) SeekNormalized(0f);
            playing = value && animator && currentMotion;
            if (animator) animator.speed = playing ? playbackSpeed : 0f;
            RefreshInterface();
        }

        private void SetLoop(bool value)
        {
            float current = NormalizedTime;
            loop = value;
            SeekNormalized(current);
        }

        public void SeekNormalized(float value)
        {
            if (!animator || !Finite(value) || !currentMotion) return;
            retainedTime = Mathf.Clamp01(value);
            float sample = retainedTime;
            if (retainedTime >= 1f && currentMotion.isLooping) sample = 1f - .000001f;
            animator.Play(0, 0, sample);
            animator.Update(0f);
            animator.speed = playing ? playbackSpeed : 0f;
            RefreshInterface();
        }

        private void StepFrame(int direction)
        {
            if (!currentMotion || currentMotion.length <= 0f) return;
            SetPlaying(false);
            float delta = Math.Sign(direction) / Mathf.Max(1f, currentMotion.frameRate) / currentMotion.length;
            float next = NormalizedTime + delta;
            SeekNormalized(loop && (next < 0f || next > 1f) ? Mathf.Repeat(next, 1f) : Mathf.Clamp01(next));
        }

        private void FinishTimelineDrag()
        {
            if (!draggingTimeline) return;
            draggingTimeline = false;
            if (resumeAfterTimeline) SetPlaying(true);
        }

        private void SetWeaponVisible(bool visible)
        {
            if (weaponRenderer) weaponRenderer.enabled = visible;
            if (diagnostics != null) diagnostics.text = visible
                ? "Weapon renderer enabled; imported hierarchy and pose are unchanged."
                : "Weapon renderer hidden for inspection; imported hierarchy and pose are unchanged.";
        }

        private void RefreshInterface()
        {
            if (root == null || changingUi) return;
            changingUi = true;
            if (currentMotionLabel != null) currentMotionLabel.text = currentMotion ? MotionName(currentMotion) : "No animation clip";
            if (timeLabel != null) timeLabel.text = currentMotion
                ? string.Format("{0:0.00} / {1:0.00}s  ·  {2:0} / {3:0}f", NormalizedTime * currentMotion.length, currentMotion.length,
                    NormalizedTime * currentMotion.length * currentMotion.frameRate, currentMotion.length * currentMotion.frameRate)
                : "0.00 / 0.00s";
            if (playButton != null) playButton.text = playing ? "Pause" : "Play";
            if (timeline != null && !draggingTimeline) timeline.SetValueWithoutNotify(NormalizedTime);
            if (loopToggle != null) loopToggle.SetValueWithoutNotify(loop);
            if (weaponToggle != null) weaponToggle.SetValueWithoutNotify(weaponRenderer && weaponRenderer.enabled);
            if (fieldOfView != null && previewCamera) fieldOfView.SetValueWithoutNotify(previewCamera.fieldOfView);
            if (meshInfo != null)
            {
                var renderers = characterRoot ? characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true) : Array.Empty<SkinnedMeshRenderer>();
                int materials = renderers.Sum(renderer => renderer.sharedMaterials.Length);
                meshInfo.text = string.Format("{0} renderers  ·  {1} material slots\nRenderer Features  ·  {2}", renderers.Length, materials, RendererFeatureCount());
            }
            changingUi = false;
        }

        private void UpdateMotionSelection()
        {
            if (motionList == null) return;
            foreach (var button in motionList.Query<Button>(className: "motion-item").ToList())
                button.EnableInClassList("selected", button.name == "motion-" + motionIndex);
        }

        private void UpdatePresetState()
        {
            if (sidebar != null)
                foreach (var button in sidebar.Query<Button>(className: "camera-preset").ToList())
                    button.EnableInClassList("selected", button.name == "camera-" + currentPreset);
            if (viewportLabel != null && viewportLabel.Q<Label>() is Label label)
                label.text = currentPreset.ToUpperInvariant() + "  /  FEATURE-FREE PREVIEW";
        }

        private void SetInterfaceVisible(bool visible)
        {
            interfaceVisible = visible;
            if (shell != null) shell.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible && root?.focusController?.focusedElement is VisualElement focused) focused.Blur();
            ApplyCameraViewport();
        }

        private void ApplyCameraViewport()
        {
            if (!previewCamera) return;
            if (!interfaceVisible)
            {
                previewCamera.rect = new Rect(0f, 0f, 1f, 1f);
                return;
            }
            float width = root != null && root.resolvedStyle.width > 0f ? root.resolvedStyle.width : 1280f;
            float height = root != null && root.resolvedStyle.height > 0f ? root.resolvedStyle.height : 800f;
            float left = Mathf.Min((width < 1000f ? 286f : 322f) / width, .42f);
            float bottom = Mathf.Min(142f / height, .27f);
            float right = Mathf.Min(16f / width, .05f);
            float top = Mathf.Min(74f / height, .12f);
            previewCamera.rect = new Rect(left, bottom, 1f - left - right, 1f - bottom - top);
        }

        private void UpdatePointerCamera()
        {
            Vector3 pointer = Input.mousePosition;
            bool overUi = PointerOverInterface();
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                previousPointer = pointer;
                if (!overUi && root?.focusController?.focusedElement is VisualElement focused) focused.Blur();
                orbiting = !overUi && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && !shift;
                panning = !overUi && (Input.GetMouseButtonDown(2) || shift && Input.GetMouseButtonDown(0));
            }
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) orbiting = false;
            if (!Input.GetMouseButton(2) && !(shift && Input.GetMouseButton(0))) panning = false;
            Vector3 delta = pointer - previousPointer;
            previousPointer = pointer;
            if (overUi || !previewCamera) return;
            if (orbiting)
            {
                yaw += delta.x * .24f;
                pitch = Mathf.Clamp(pitch - delta.y * .24f, -78f, 78f);
            }
            if (panning)
            {
                float perPixel = 2f * cameraDistance * Mathf.Tan(previewCamera.fieldOfView * .5f * Mathf.Deg2Rad)
                    / Mathf.Max(1f, previewCamera.pixelHeight);
                cameraTarget -= (previewCamera.transform.right * delta.x + previewCamera.transform.up * delta.y) * perPixel;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > .001f)
                cameraDistance = Mathf.Clamp(cameraDistance * Mathf.Exp(-wheel * .14f), subjectHeight * .12f, subjectHeight * 10f);
        }

        private void ApplyOrbitCamera()
        {
            if (!previewCamera) return;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            previewCamera.transform.position = cameraTarget - rotation * Vector3.forward * cameraDistance;
            previewCamera.transform.rotation = rotation;
            previewCamera.nearClipPlane = Mathf.Max(.0001f, cameraDistance * .012f);
            previewCamera.farClipPlane = Mathf.Max(1f, cameraDistance * 100f);
        }

        private bool PointerOverInterface()
        {
            if (!interfaceVisible || root?.panel == null || !document || !document.isActiveAndEnabled) return false;
            Vector2 position = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            VisualElement picked = root.panel.Pick(position);
            return picked != null && picked != root && picked != shell;
        }

        private static bool OwnsNavigation(VisualElement element)
        {
            for (var current = element; current != null; current = current.parent)
                if (current is Button || current is Toggle || current is Slider || current is DropdownField || current is TextField) return true;
            return false;
        }

        private int RendererFeatureCount()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline) return -1;
            int count = 0;
            foreach (var data in pipeline.rendererDataList) if (data) count += data.rendererFeatures.Count;
            return count;
        }

        private static VisualElement Row(string name) => new VisualElement { name = name };
        private static Label Heading(string text) { var label = new Label(text); label.AddToClassList("section-heading"); return label; }
        private static Button ActionButton(string text, Action action, string name = null) => new Button(action) { text = text, name = name ?? string.Empty };
        private static string MotionName(AnimationClip clip) => clip.name.Replace("Avatar_Female_Size00_XiaoZhao_Ani_", "").Replace("|Base", "");
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
