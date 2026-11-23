using System;
using System.Linq;
using HoShader.ZMD.Tests;
using HoShader.ZMDURP.Universal;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoShader.ZMD.Viewer
{
    /// <summary>Independent viewer UI. Uses the saved actor/camera/material contracts;
    /// never rebuilds materials, creates substitute lighting, or persists runtime edits.</summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class EndfieldViewerController : MonoBehaviour
    {
        public EndfieldViewerCharacter[] characters = Array.Empty<EndfieldViewerCharacter>();
        public UIDocument document;
        public StyleSheet styleSheet;
        public int selectedCharacter;
        public bool interfaceVisible = true;
        public bool loop = true;
        public bool cameraLocked;
        public bool showDiagnostics;
        public int SelectedMotion => Controls != null ? Controls.selectedClip : -1;
        public EndfieldViewerCharacter Character => characters != null && selectedCharacter >= 0
            && selectedCharacter < characters.Length ? characters[selectedCharacter] : null;
        public EndfieldPreviewControls Controls => Character?.controls;
        public EndfieldMotionEntry Motion => Character?.definition?.motions != null && SelectedMotion >= 0
            && SelectedMotion < Character.definition.motions.Length ? Character.definition.motions[SelectedMotion] : null;
        public float NormalizedTime
        {
            get
            {
                if (Controls == null || Controls.animator == null || Motion?.clip == null) return 0;
                if (Controls.UsesDirectTransformPlayback) return loop ? Mathf.Repeat(Controls.DirectNormalizedTime, 1f) : Mathf.Clamp01(Controls.DirectNormalizedTime);
                float value = Controls.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                return loop ? Mathf.Repeat(value, 1f) : Mathf.Clamp01(value);
            }
        }

        VisualElement root, shell, list, settings;
        Label title, subtitle, currentName, timeLabel, countLabel, diagnostics;
        Button playButton;
        Slider timeline;
        DropdownField category;
        DropdownField fxVariant;
        DropdownField characterPicker;
        DropdownField speed;
        TextField search;
        Toggle loopToggle;
        Toggle lockToggle, visorToggle;
        Toggle fxToggle;
        readonly System.Collections.Generic.Dictionary<string, Toggle> featureToggles = new System.Collections.Generic.Dictionary<string, Toggle>();
        sealed class PlaybackState
        {
            public string motion;
            public float time, speed;
            public bool paused, loop;
        }
        readonly System.Collections.Generic.Dictionary<EndfieldViewerCharacter, PlaybackState> playbackStates =
            new System.Collections.Generic.Dictionary<EndfieldViewerCharacter, PlaybackState>();
        bool updating, draggingTimeline, resumeAfterSeek;
        bool started;
        string filter = "", group = "All";
        float nextRefresh;

        void Start()
        {
            // Existing validation owns the Animator and camera independently.
            if (Environment.GetCommandLineArgs().Contains("--endfield-check"))
            { if (document != null) document.enabled = false; enabled = false; return; }
            BuildInterface();
            started = SelectCharacter(selectedCharacter);
        }

        public bool SelectCharacter(int index)
        {
            if (characters == null || index < 0 || index >= characters.Length || characters[index] == null || !characters[index].IsAvailable) return false;
            var selectedCamera = characters[index].controls.previewCamera;
            if (characters.Where((c, i) => i != index && c?.controls != null).Any(c => c.controls.previewCamera == selectedCamera))
            { Debug.LogWarning("Each registered actor requires its own audited camera/feature contract; a shared character-specific capture camera is not generic."); return false; }
            // A switched actor must provide its own audited render bindings in the scene.
            // The initial profile uses the preserved formal scene; generic auto-conversion is deliberately absent.
            var previous = Character;
            if (started && previous?.controls != null && Motion?.clip != null)
                playbackStates[previous] = new PlaybackState { motion = Motion.id, time = NormalizedTime,
                    speed = previous.controls.playbackSpeed, paused = previous.controls.paused, loop = loop };
            // SelectCharacter is also used by editor checks before Start. Clear
            // the old actor whenever the target differs, regardless of runtime
            // UI initialization state.
            if (previous?.root != null && previous != characters[index])
                previous.root.GetComponent<EndfieldEffectTimeline>()?.ClearForCharacterSwitch();
            selectedCharacter = index;
            var actor = Character;
            if (characterPicker != null && index < characterPicker.choices.Count)
                characterPicker.SetValueWithoutNotify(characterPicker.choices[index]);
            for (int i = 0; i < characters.Length; i++)
            {
                if (characters[i]?.root != null) characters[i].root.SetActive(i == index);
                if (characters[i]?.controls != null)
                {
                    characters[i].controls.enabled = i == index;
                    if (characters[i].controls.previewCamera != null) characters[i].controls.previewCamera.enabled = i == index;
                }
            }
            if (previous?.controls != null && previous.controls != actor.controls) previous.controls.enabled = false;
            var controls = actor.controls;
            controls.enabled = true;
            controls.externalInterface = true;
            controls.showControls = false;
            controls.animator = actor.animator;
            // Formal prefabs preserve the source actor's native rest pose after
            // Avatar assignment. Do not force Rebind here: Unity's Humanoid
            // rebinder canonicalizes this non-standard game skeleton and moves
            // Root/Bip001 away from the authored skinning frame.
            if (controls.animator != null)
                // Generic ZMD clips are sampled directly by the controls. Keep
                // the Animator disabled so a failed/empty state lookup cannot
                // briefly write a competing pose into the skinned hierarchy.
                controls.animator.enabled = !controls.UsesDirectTransformPlayback;
            controls.cameraTarget = actor.root.transform;
            controls.fullHeight = actor.definition.height;
            controls.InitializeViewerCamera(actor.materialPreviewOnly);
            // Keep the definition index stable while tolerating an intentionally
            // unavailable motion entry in an imported character profile.
            controls.clips = actor.definition.motions.Select(m => m != null ? m.clip : null).ToArray();
            if (controls.previewCamera != null) BindSubject(controls.previewCamera, actor.animator.transform);
            filter = ""; group = "All";
            search?.SetValueWithoutNotify("");
            if (category != null)
            {
                category.choices = new[] { "All" }.Concat(actor.definition.motions.Select(m => m.category).Distinct().OrderBy(s => s)).ToList();
                category.SetValueWithoutNotify("All");
            }
            RefreshFxVariant();
            if (title != null) title.text = actor.definition.displayName;
            if (subtitle != null) subtitle.text = actor.definition.characterId + " / ORIGINAL MATERIALS";
            RebuildMotionList();
            int motionIndex = Mathf.Clamp(controls.selectedClip, 0, Mathf.Max(0, controls.clips.Length - 1));
            playbackStates.TryGetValue(actor, out var saved);
            if (saved != null)
            {
                int retained = Array.FindIndex(actor.definition.motions, motion => motion != null && motion.id == saved.motion && motion.IsPlayable);
                if (retained >= 0) motionIndex = retained;
                else saved = null;
            }
            if (PlayMotion(motionIndex) && saved != null)
            {
                SetSpeed(saved.speed);
                loop = saved.loop;
                loopToggle?.SetValueWithoutNotify(loop);
                Seek(saved.time);
                SetPaused(saved.paused);
            }
            RefreshSettings();
            return true;
        }

        static void BindSubject(Camera camera, Transform subject)
        {
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>(); if (ao != null) ao.subject = subject;
            var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>(); if (dof != null) dof.subject = subject;
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>(); if (overlay != null) overlay.subject = subject;
            var shadow = camera.GetComponent<EndfieldCharacterShadow>(); if (shadow != null) shadow.subject = subject;
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>(); if (receiver != null) receiver.subject = subject;
            var floor = camera.GetComponent<EndfieldStageShadow>(); if (floor != null) floor.subject = subject;
        }

        public bool PlayMotion(int index)
        {
            if (Character?.definition?.motions == null || index < 0 || index >= Character.definition.motions.Length) return false;
            var motion = Character.definition.motions[index];
            if (motion == null || !motion.IsPlayable || Controls == null || Controls.animator == null
                || !Controls.animator.HasState(0, Animator.StringToHash("Base Layer." + motion.clip.name))) return false;
            Controls.paused = false;
            loop = motion.loop;
            Controls.loop = loop;
            loopToggle?.SetValueWithoutNotify(loop);
            Controls.PlayClip(index);
            EndfieldViewerClothReset.AfterDiscontinuity(Controls.animator.transform);
            Refresh();
            HighlightSelection();
            return true;
        }

        public void SetPaused(bool paused)
        {
            if (Controls == null) return;
            if (!paused && Controls.paused && !loop && Motion?.clip != null && NormalizedTime >= .9998f)
                Seek(0f);
            Controls.paused = paused;
            if (Controls.animator != null) Controls.animator.speed = paused ? 0 : Controls.playbackSpeed;
            Refresh();
        }

        public void SetSpeed(float speed)
        {
            if (Controls == null) return;
            Controls.playbackSpeed = Mathf.Clamp(speed, .1f, 2f);
            if (Controls.animator != null) Controls.animator.speed = Controls.paused ? 0 : Controls.playbackSpeed;
        }

        public void Seek(float normalizedTime)
        {
            if (Controls == null) return;
            Controls.Scrub(normalizedTime);
            EndfieldViewerClothReset.AfterDiscontinuity(Controls.animator.transform);
            Refresh();
        }

        public void StepFrame(int direction)
        {
            if (Motion?.clip == null) return;
            SetPaused(true);
            float delta = direction / Mathf.Max(1f, Motion.clip.frameRate) / Motion.clip.length;
            float target = NormalizedTime + delta;
            Seek(loop ? Mathf.Repeat(target, 1) : Mathf.Clamp(target, 0, .9999f));
        }

        public void ResetCamera()
        {
            Controls?.RestoreInitialCamera();
        }

        public void SetInterfaceVisible(bool visible)
        {
            interfaceVisible = visible;
            if (shell != null) shell.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible && root?.focusController?.focusedElement is VisualElement focused) focused.Blur();
            if (Controls != null) Controls.pointerOverExternalUi = false;
        }

        public void SetFeature(string name, bool value)
        {
            var camera = Controls?.previewCamera;
            if (camera == null) return;
            switch (name)
            {
                case "AO": var ao = camera.GetComponent<EndfieldGroundContactOcclusion>(); if (ao != null) ao.visualEnabled = value; break;
                case "DoF": var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>(); if (dof != null) dof.visualEnabled = value; break;
                case "Overlay": var overlay = camera.GetComponent<EndfieldCharacterOverlay>(); if (overlay != null) overlay.visualEnabled = value; break;
                case "Role shadow": var shadow = camera.GetComponent<EndfieldCharacterShadow>(); if (shadow != null) shadow.enableRoleShadows = value; break;
                case "Rim shadow": var rim = camera.GetComponent<EndfieldCharacterShadow>(); if (rim != null) rim.enablePunctualShadows = value; break;
            }
        }

        void Update()
        {
            if (Controls == null || !Controls.enabled) return;
            // Keep the viewer-level loop toggle authoritative for Generic clips.
            // Direct transform playback advances from EndfieldPreviewControls,
            // so it must observe the same value before its PlayerLoop update.
            Controls.loop = loop;
            // Playback belongs to the viewer, even while its UI document is disabled.
            if (Motion?.clip != null && !Controls.paused)
            {
                float normalized = Controls.UsesDirectTransformPlayback ? Controls.DirectNormalizedTime
                    : Controls.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                if (!loop && normalized >= .9999f) { Seek(.9999f); SetPaused(true); }
                else if (loop && !Motion.clip.isLooping && normalized >= 1f)
                    Seek(Mathf.Repeat(normalized, 1f));
            }
            if (document == null || !document.isActiveAndEnabled) { Controls.pointerOverExternalUi = false; return; }
            if (started && document.rootVisualElement != root)
            {
                bool wasPaused = Controls.paused, wasLoop = loop;
                float time = NormalizedTime;
                BuildInterface(); SelectCharacter(selectedCharacter); loop = wasLoop; Seek(time); SetPaused(wasPaused);
            }
            var focused = root?.focusController?.focusedElement;
            bool typing = focused is TextField || (focused is VisualElement element && element.GetFirstAncestorOfType<TextField>() != null);
            bool uiNavigation = interfaceVisible && OwnsNavigation(focused);
            if (!typing)
            {
                if (Input.GetKeyDown(KeyCode.H)) SetInterfaceVisible(!interfaceVisible);
                if (!uiNavigation && Input.GetKeyDown(KeyCode.Space)) SetPaused(!Controls.paused);
                if (!uiNavigation && Input.GetKeyDown(KeyCode.LeftArrow)) StepFrame(-1);
                if (!uiNavigation && Input.GetKeyDown(KeyCode.RightArrow)) StepFrame(1);
                if (Input.GetKeyDown(KeyCode.F)) ResetCamera();
                if (Input.GetKeyDown(KeyCode.C)) cameraLocked = !cameraLocked;
                if (Input.GetKeyDown(KeyCode.V)) Controls.SetVisorVisible(!Controls.visorVisible);
                if (Input.GetKeyDown(KeyCode.Alpha0)) ResetCamera();
                if (Input.GetKeyDown(KeyCode.Alpha1)) Controls.SetView(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) Controls.SetView(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) Controls.SetView(2);
            }
            Controls.pointerOverExternalUi = cameraLocked || (interfaceVisible && PointerOverUi());
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + .06f; Refresh(); }
        }

        bool PointerOverUi()
        {
            if (root?.panel == null) return false;
            var pos = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            var picked = root.panel.Pick(pos);
            return picked != null && picked != root && picked != shell;
        }

        static bool OwnsNavigation(Focusable focused)
        {
            // Native fields/buttons already consume Space and navigation arrows.
            // Polling those keys as viewer shortcuts too would apply both actions.
            for (var element = focused as VisualElement; element != null; element = element.parent)
                if (element is Button || element is Toggle || element is Slider || element is DropdownField) return true;
            return false;
        }

        void BuildInterface()
        {
            if (document == null) document = GetComponent<UIDocument>();
            if (document == null) return;
            root = document.rootVisualElement;
            root.Clear();
            featureToggles.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (styleSheet != null) root.styleSheets.Add(styleSheet);
            shell = new VisualElement { name = "viewer-shell", pickingMode = PickingMode.Ignore };
            root.Add(shell);
            var header = new VisualElement { name = "viewer-header" }; shell.Add(header);
            var brand = new VisualElement(); header.Add(brand);
            brand.Add(new Label("H O S H A D E R   /   Z M D   S T U D I O") { name = "brand" });
            title = new Label("CHARACTER VIEWER") { name = "character-name" }; brand.Add(title);
            subtitle = new Label("") { name = "character-id" }; brand.Add(subtitle);
            var actions = Row(header);
            ButtonIn(actions, "Reset camera  F", ResetCamera).name = "camera-reset";
            ButtonIn(actions, "Settings", () => settings.style.display = settings.resolvedStyle.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None);
            ButtonIn(actions, "Hide UI  H", () => SetInterfaceVisible(false));

            var sidebar = new VisualElement { name = "motion-panel" }; shell.Add(sidebar);
            sidebar.Add(new Label("MOTION LIBRARY") { name = "section-heading" });
            characterPicker = null;
            if (characters.Length > 1)
            {
                var choices = characters.Select((c, i) => c?.definition != null ? c.definition.displayName : "Unavailable " + i).ToList();
                characterPicker = new DropdownField("Character", choices, Mathf.Clamp(selectedCharacter, 0, choices.Count - 1)) { name = "character-picker" };
                characterPicker.RegisterValueChangedCallback(e => SelectCharacter(choices.IndexOf(e.newValue))); sidebar.Add(characterPicker);
            }
            search = new TextField("Search") { name = "motion-search", tooltip = "Search display names or original clip names" };
            search.RegisterValueChangedCallback(e => { filter = e.newValue; RebuildMotionList(); }); sidebar.Add(search);
            category = new DropdownField("Category", new System.Collections.Generic.List<string> { "All" }, 0);
            category.RegisterValueChangedCallback(e => { group = e.newValue; RebuildMotionList(); }); sidebar.Add(category);
            fxVariant = new DropdownField("FX Variant", new System.Collections.Generic.List<string> { "Unavailable" }, 0) { name = "fx-variant" };
            fxVariant.RegisterValueChangedCallback(e =>
            {
                var current = Character?.root?.GetComponent<EndfieldEffectTimeline>();
                if (current == null) return;
                int variant = Array.IndexOf(current.VariantIds, e.newValue);
                if (variant >= 0) current.SetVariant(variant);
            });
            sidebar.Add(fxVariant);
            countLabel = new Label("") { name = "motion-count" }; sidebar.Add(countLabel);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "motion-scroll" }; sidebar.Add(scroll); list = scroll.contentContainer;

            settings = new VisualElement { name = "settings-panel" }; shell.Add(settings);
            settings.Add(new Label("VIEW SETTINGS") { name = "settings-heading" });
            var views = Row(settings);
            ButtonIn(views, "Full", () => Controls?.SetView(0)); ButtonIn(views, "Portrait", () => Controls?.SetView(1)); ButtonIn(views, "Face", () => Controls?.SetView(2));
            lockToggle = ToggleIn(settings, "Lock camera  C", false, v => cameraLocked = v);
            visorToggle = ToggleIn(settings, "Visor", true, v => Controls?.SetVisorVisible(v));
            settings.Add(new Label("RENDER COMPARISON") { name = "render-heading" });
            fxToggle = ToggleIn(settings, "Character FX", true, v =>
            {
                var timeline = Character?.root?.GetComponent<EndfieldEffectTimeline>();
                if (timeline != null) timeline.visualEnabled = v;
            });
            foreach (string feature in new[] { "AO", "DoF", "Overlay", "Role shadow", "Rim shadow" })
                featureToggles[feature] = ToggleIn(settings, feature, true, v => SetFeature(feature, v));
            ToggleIn(settings, "Live render diagnostics", false, v => { showDiagnostics = v; if (diagnostics != null) diagnostics.style.display = v ? DisplayStyle.Flex : DisplayStyle.None; });
            settings.Add(new Label("Runtime comparisons only.\nCaptured light projections remain fixed;\nfree cameras are inspection adapters.") { name = "settings-note" });
            settings.style.display = DisplayStyle.None;

            var transport = new VisualElement { name = "transport" }; shell.Add(transport);
            var now = Row(transport); now.name = "now-playing";
            currentName = new Label("No verified motion") { name = "current-motion" }; now.Add(currentName);
            timeLabel = new Label("0:00 / 0:00") { name = "time-label" }; now.Add(timeLabel);
            timeline = new Slider(0f, 1f) { name = "timeline" };
            timeline.RegisterCallback<PointerDownEvent>(e => { draggingTimeline = true; resumeAfterSeek = Controls != null && !Controls.paused; SetPaused(true); }, TrickleDown.TrickleDown);
            timeline.RegisterCallback<PointerCaptureOutEvent>(e => { draggingTimeline = false; if (resumeAfterSeek) SetPaused(false); });
            timeline.RegisterCallback<PointerUpEvent>(e => { draggingTimeline = false; if (resumeAfterSeek) SetPaused(false); });
            timeline.RegisterValueChangedCallback(e => { if (!updating) Seek(e.newValue); }); transport.Add(timeline);
            var controlsRow = Row(transport); controlsRow.name = "playback-controls";
            ButtonIn(controlsRow, "|<", () => { SetPaused(true); Seek(0); });
            ButtonIn(controlsRow, "< Frame", () => StepFrame(-1));
            playButton = ButtonIn(controlsRow, "Pause", () => { if (Controls != null) SetPaused(!Controls.paused); }); playButton.name = "play-toggle";
            ButtonIn(controlsRow, "Frame >", () => StepFrame(1));
            loopToggle = ToggleIn(controlsRow, "Loop", true, v => loop = v);
            speed = new DropdownField(new System.Collections.Generic.List<string> { "0.25x", "0.5x", "0.75x", "1x", "1.25x", "1.5x", "2x" }, 3) { name = "speed" };
            speed.RegisterValueChangedCallback(e => { if (float.TryParse(e.newValue.TrimEnd('x'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value)) SetSpeed(value); }); controlsRow.Add(speed);
            var hint = new Label("RMB orbit   /   Wheel zoom   /   Space play   /   Arrows step   /   F reset   /   H interface") { name = "hint" }; shell.Add(hint);
            diagnostics = new Label("") { name = "diagnostics" }; shell.Add(diagnostics); diagnostics.style.display = DisplayStyle.None;
            SetInterfaceVisible(interfaceVisible);
        }

        void RebuildMotionList()
        {
            if (list == null || Character?.definition == null) return;
            list.Clear(); int total = 0;
            var entries = Character.definition.motions;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry == null || !entry.IsPlayable || (group != "All" && entry.category != group)
                    || (!string.IsNullOrEmpty(filter) && (entry.displayName + " " + entry.id).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                int index = i;
                var button = new Button(() => PlayMotion(index)) { name = "motion-" + i, tooltip = entry.id + "\n" + entry.bindingStatus };
                button.AddToClassList("motion-item");
                button.Add(new Label(entry.displayName) { pickingMode = PickingMode.Ignore });
                var meta = new Label(entry.category.ToUpperInvariant() + "  /  " + entry.clip.length.ToString("0.00") + " s  /  " + (entry.loop ? "LOOP" : "ONCE")) { pickingMode = PickingMode.Ignore };
                meta.AddToClassList("motion-meta"); button.Add(meta); list.Add(button); total++;
            }
            if (countLabel != null) countLabel.text = total + " / " + entries.Count(e => e != null && e.IsPlayable) + " VERIFIED MOTIONS";
            if (total == 0) list.Add(new Label("No matching verified motions."));
            HighlightSelection();
        }

        void HighlightSelection()
        {
            if (list == null) return;
            foreach (var child in list.Children()) child.EnableInClassList("selected", child.name == "motion-" + SelectedMotion);
        }

        void Refresh()
        {
            if (root == null || Controls == null || document == null || !document.isActiveAndEnabled
                || document.rootVisualElement != root) return;
            updating = true;
            if (Motion?.clip != null)
            {
                currentName.text = Motion.displayName;
                timeLabel.text = (NormalizedTime * Motion.clip.length).ToString("0.00") + " / " + Motion.clip.length.ToString("0.00") + " s";
                if (!draggingTimeline) timeline.SetValueWithoutNotify(NormalizedTime);
            }
            playButton.text = Controls.paused ? "Play" : "Pause";
            RefreshSettings();
            if (showDiagnostics && Controls.previewCamera != null)
            {
                var c = Controls.previewCamera;
                var ao = c.GetComponent<EndfieldGroundContactOcclusion>(); var dof = c.GetComponent<EndfieldCameraNativeDepthOfField>();
                var overlay = c.GetComponent<EndfieldCharacterOverlay>(); var shadows = c.GetComponent<EndfieldCharacterShadow>();
                diagnostics.text = SystemInfo.graphicsDeviceType + "  /  " + c.pixelWidth + " x " + c.pixelHeight
                    + "\nAO capsules " + ao?.LastCapsuleCount + "  /  DoF dispatches " + dof?.LastDispatches
                    + "\nOverlay " + overlay?.LastExecutedDrawCount + "  /  Role " + shadows?.LastRoleCasterDrawCount + "  /  Rim " + shadows?.LastPunctualCasterDrawCount;
            }
            updating = false;
        }

        void RefreshSettings()
        {
            lockToggle?.SetValueWithoutNotify(cameraLocked);
            loopToggle?.SetValueWithoutNotify(loop);
            if (Controls == null) return;
            speed?.SetValueWithoutNotify(Controls.playbackSpeed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x");
            visorToggle?.SetValueWithoutNotify(Controls.visorVisible);
            var c = Controls.previewCamera;
            if (c == null) return;
            var timeline = Character?.root?.GetComponent<EndfieldEffectTimeline>();
            fxToggle?.SetEnabled(timeline != null);
            fxToggle?.SetValueWithoutNotify(timeline != null && timeline.visualEnabled);
            foreach (var item in featureToggles)
            {
                bool available = false, value = false;
                switch (item.Key)
                {
                    case "AO": var ao = c.GetComponent<EndfieldGroundContactOcclusion>(); available = ao != null; value = ao != null && ao.visualEnabled; break;
                    case "DoF": var dof = c.GetComponent<EndfieldCameraNativeDepthOfField>(); available = dof != null; value = dof != null && dof.visualEnabled; break;
                    case "Overlay": var overlay = c.GetComponent<EndfieldCharacterOverlay>(); available = overlay != null; value = overlay != null && overlay.visualEnabled; break;
                    case "Role shadow": var shadow = c.GetComponent<EndfieldCharacterShadow>(); available = shadow != null; value = shadow != null && shadow.enableRoleShadows; break;
                    case "Rim shadow": var rim = c.GetComponent<EndfieldCharacterShadow>(); available = rim != null; value = rim != null && rim.enablePunctualShadows; break;
                }
                item.Value.SetEnabled(available); item.Value.SetValueWithoutNotify(value);
            }
        }

        void RefreshFxVariant()
        {
            if (fxVariant == null) return;
            var timeline = Character?.root?.GetComponent<EndfieldEffectTimeline>();
            var ids = timeline?.VariantIds ?? Array.Empty<string>();
            fxVariant.choices = ids.Length > 0 ? ids.ToList() : new System.Collections.Generic.List<string> { "Unavailable" };
            bool available = ids.Length > 1;
            fxVariant.SetEnabled(available);
            fxVariant.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            if (!available) return;
            int selected = 0;
            if (timeline.cues != null)
            {
                int active = Array.FindIndex(timeline.cues, cue => cue != null && cue.previewEnabled);
                if (active >= 0 && active < ids.Length) selected = active;
            }
            fxVariant.SetValueWithoutNotify(ids[selected]);
        }

        static VisualElement Row(VisualElement parent) { var row = new VisualElement(); row.AddToClassList("row"); parent.Add(row); return row; }
        static Button ButtonIn(VisualElement parent, string text, Action action) { var button = new Button(action) { text = text }; parent.Add(button); return button; }
        static Toggle ToggleIn(VisualElement parent, string text, bool value, Action<bool> action)
        {
            var toggle = new Toggle(text) { value = value }; toggle.RegisterValueChangedCallback(e => action(e.newValue)); parent.Add(toggle); return toggle;
        }
        void OnDisable()
        {
            if (Controls != null) Controls.pointerOverExternalUi = false;
            root?.Clear(); root = null;
        }
    }
}
