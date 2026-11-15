using System;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local preview controls; each Animator state is named exactly after its supplied clip.</summary>
    public sealed class EndfieldPreviewControls : MonoBehaviour
    {
        public Animator animator;
        public AnimationClip[] clips;
        public Camera previewCamera;
        public EndfieldSourceOverviewCamera sourceOverview;
        public bool useSourceOverview = true;
        [Tooltip("Character root transform. Camera targets are measured upwards from this point.")]
        public Transform cameraTarget;
        public float fullHeight = 1.7f;
        public Light keyLight;
        [Tooltip("Optional visor geometry. Unconnected _MaterialType=5 overlay helpers stay disabled; renderer visibility only, never disables bones.")]
        public Renderer[] optionalVisorRenderers = Array.Empty<Renderer>();
        public bool visorVisible = true;

        [Range(0.1f, 2f)] public float playbackSpeed = 1f;
        public bool showControls = true;
        public bool paused;
        public int selectedClip;
        [Tooltip("The independent viewer owns playback shortcuts and UI; preserve this component as the scene/camera adapter.")]
        public bool externalInterface;
        [NonSerialized] public bool pointerOverExternalUi;

        float yaw;
        float pitch = 5f;
        float distance = 3f;
        float targetHeight = .51f;
        float lightYaw;
        int selectedView;
        bool initialized;
        Rect panel;
        static readonly string[] ViewNames = { "Full body [1]", "Portrait [2]", "Face [3]" };

        sealed class CameraBaseline
        {
            public Camera camera;
            public EndfieldSourceOverviewCamera source;
            public bool overview, capturedPose, orthographic, physical;
            public Vector3 position;
            public Quaternion rotation;
            public Vector2 lensShift, sensorSize;
            public float yaw, pitch, distance, targetHeight, fieldOfView, aspect, nearClip, farClip, orthographicSize, focalLength;
            public int selectedView;
            public Camera.GateFitMode gateFit;
        }

        CameraBaseline initialCamera;

        void Start()
        {
            if (previewCamera == null) previewCamera = Camera.main;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (cameraTarget == null && animator != null) cameraTarget = animator.transform;
            if (keyLight != null) lightYaw = keyLight.transform.eulerAngles.y;
            CaptureInitialCamera();
            SetVisorVisible(visorVisible);
            initialized = true;
            PlayClip(selectedClip);
        }

        void CaptureInitialCamera()
        {
            if (previewCamera == null) previewCamera = Camera.main;
            if (previewCamera == null || (initialCamera != null && initialCamera.camera == previewCamera)) return;
            if (cameraTarget == null && animator != null) cameraTarget = animator.transform;
            Vector3 offset = previewCamera.transform.position - FocusPosition();
            if (offset.sqrMagnitude > .0001f)
            {
                distance = offset.magnitude;
                yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                pitch = Mathf.Asin(Mathf.Clamp(offset.y / distance, -1f, 1f)) * Mathf.Rad2Deg;
            }
            // Cache the effective startup pose, including the same orbit/source update
            // that will run each frame, so restoring it is stable on the next LateUpdate.
            ApplyCameraPose();
            initialCamera = new CameraBaseline
            {
                camera = previewCamera, source = sourceOverview,
                overview = useSourceOverview, capturedPose = sourceOverview != null && sourceOverview.useCapturedPose,
                yaw = yaw, pitch = pitch, distance = distance, targetHeight = targetHeight, selectedView = selectedView,
                position = previewCamera.transform.position, rotation = previewCamera.transform.rotation,
                fieldOfView = previewCamera.fieldOfView, aspect = previewCamera.aspect,
                nearClip = previewCamera.nearClipPlane, farClip = previewCamera.farClipPlane,
                orthographic = previewCamera.orthographic, orthographicSize = previewCamera.orthographicSize,
                physical = previewCamera.usePhysicalProperties, lensShift = previewCamera.lensShift,
                sensorSize = previewCamera.sensorSize, focalLength = previewCamera.focalLength, gateFit = previewCamera.gateFit
            };
        }

        public void RestoreInitialCamera()
        {
            // A reset before Start safely initializes from the available scene camera;
            // a missing camera is a no-op and may be captured when Start later binds it.
            CaptureInitialCamera();
            if (initialCamera == null || previewCamera == null) return;
            var saved = initialCamera;
            yaw = saved.yaw; pitch = saved.pitch; distance = saved.distance;
            targetHeight = saved.targetHeight; selectedView = saved.selectedView;
            useSourceOverview = saved.overview;
            if (saved.source != null) saved.source.useCapturedPose = saved.capturedPose;
            previewCamera.sensorSize = saved.sensorSize;
            previewCamera.focalLength = saved.focalLength;
            previewCamera.gateFit = saved.gateFit;
            previewCamera.usePhysicalProperties = saved.physical;
            previewCamera.lensShift = saved.lensShift;
            previewCamera.orthographic = saved.orthographic;
            previewCamera.orthographicSize = saved.orthographicSize;
            previewCamera.nearClipPlane = saved.nearClip;
            previewCamera.farClipPlane = saved.farClip;
            previewCamera.fieldOfView = saved.fieldOfView;
            if (saved.overview && saved.source != null && saved.source.fixedCapturePreviewAspectOverride > 0f)
                previewCamera.aspect = saved.aspect;
            else
                previewCamera.ResetAspect();
            previewCamera.transform.SetPositionAndRotation(saved.position, saved.rotation);
        }

        void Update()
        {
            if (!initialized) return;
            if (!externalInterface && Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (!externalInterface && Input.GetKeyDown(KeyCode.Tab)) showControls = !showControls;
            if (!externalInterface && Input.GetKeyDown(KeyCode.V)) SetVisorVisible(!visorVisible);
            if (!externalInterface && Input.GetKeyDown(KeyCode.Alpha0) && sourceOverview != null) { sourceOverview.useCapturedPose = false; useSourceOverview = true; }
            if (!externalInterface && Input.GetKeyDown(KeyCode.C) && sourceOverview != null && sourceOverview.capturedPoseAvailable)
            { sourceOverview.useCapturedPose = true; useSourceOverview = true; }
            if (!externalInterface && Input.GetKeyDown(KeyCode.Alpha1)) SetView(0);
            if (!externalInterface && Input.GetKeyDown(KeyCode.Alpha2)) SetView(1);
            if (!externalInterface && Input.GetKeyDown(KeyCode.Alpha3)) SetView(2);
            if (!externalInterface && Input.GetKeyDown(KeyCode.LeftArrow)) PlayClip(selectedClip - 1);
            if (!externalInterface && Input.GetKeyDown(KeyCode.RightArrow)) PlayClip(selectedClip + 1);

            if (animator != null) animator.speed = paused ? 0f : playbackSpeed;
            if (previewCamera == null) return;
            Vector2 mouse = Input.mousePosition;
            bool overPanel = showControls && panel.Contains(new Vector2(mouse.x, Screen.height - mouse.y));
            if (!overPanel && !pointerOverExternalUi)
            {
                if (Input.GetMouseButton(1))
                {
                    if (useSourceOverview) SetView(0);
                    yaw += Input.GetAxisRaw("Mouse X") * 4f;
                    pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 3f, -25f, 75f);
                }
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > .001f)
                {
                    if (useSourceOverview) SetView(0);
                    distance = Mathf.Clamp(distance * Mathf.Exp(-scroll * .12f), .2f, 12f);
                }
            }
        }

        void LateUpdate()
        {
            if (!initialized || previewCamera == null) return;
            ApplyCameraPose();
        }

        void ApplyCameraPose()
        {
            if (useSourceOverview && sourceOverview != null) { sourceOverview.Apply(); return; }
            Vector3 focus = FocusPosition();
            Vector3 direction = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            previewCamera.transform.position = focus + direction * distance;
            previewCamera.transform.LookAt(focus, Vector3.up);
        }

        Vector3 FocusPosition()
        {
            return (cameraTarget != null ? cameraTarget.position : Vector3.zero) +
                   Vector3.up * Mathf.Max(.1f, fullHeight) * targetHeight;
        }

        public void PlayClip(int index)
        {
            if (clips == null || clips.Length == 0 || animator == null) return;
            selectedClip = ((index % clips.Length) + clips.Length) % clips.Length;
            AnimationClip clip = clips[selectedClip];
            if (clip == null) return;
            // Editor still captures temporarily disable the Animator. Always restore the
            // real graph on playback, and keep imported root motion from walking off stage.
            animator.enabled = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.speed = paused ? 0f : playbackSpeed;
            animator.Play(clip.name, 0, 0f);
            animator.Update(0f);
        }

        public void SetVisorVisible(bool visible)
        {
            visorVisible = visible;
            if (optionalVisorRenderers == null) return;
            foreach (Renderer renderer in optionalVisorRenderers)
            {
                if (renderer == null) continue;
                bool unconnectedOverlay = false;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.HasProperty("_MaterialType") && material.GetFloat("_MaterialType") == 5f
                        && !(material.HasProperty("_OverlayNative") && material.GetFloat("_OverlayNative") > .5f))
                    {
                        unconnectedOverlay = true;
                        break;
                    }
                }
                renderer.enabled = visible && !unconnectedOverlay;
            }
        }

        public void SetView(int index)
        {
            CaptureInitialCamera();
            useSourceOverview = false;
            if (previewCamera != null) previewCamera.ResetAspect();
            selectedView = Mathf.Clamp(index, 0, ViewNames.Length - 1);
            float halfAngle = (previewCamera != null ? previewCamera.fieldOfView : 30f) * Mathf.Deg2Rad * .5f;
            float visibleHalfHeight;
            switch (selectedView)
            {
                case 1: targetHeight = .77f; visibleHalfHeight = .27f; break;
                case 2: targetHeight = .90f; visibleHalfHeight = .12f; break;
                default: targetHeight = .51f; visibleHalfHeight = .58f; break;
            }
            distance = Mathf.Clamp(fullHeight * visibleHalfHeight / Mathf.Max(.1f, Mathf.Tan(halfAngle)), .2f, 12f);
            pitch = selectedView == 0 ? 5f : 1.5f;
        }

        public void Scrub(float normalizedTime)
        {
            if (animator == null || clips == null || clips.Length == 0 || clips[selectedClip] == null) return;
            animator.Play(clips[selectedClip].name, 0, Mathf.Clamp(normalizedTime, 0f, .9999f));
            animator.Update(0f);
        }

        void OnGUI()
        {
            if (!showControls || externalInterface) return;
            float scale = Mathf.Clamp(Screen.height / 900f, .8f, 1.4f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float width = 350f;
            bool hasVisor = optionalVisorRenderers != null && optionalVisorRenderers.Length > 0;
            float height = (keyLight != null ? 385f : 340f) + (hasVisor ? 26f : 0f) + (sourceOverview != null ? 28f : 0f)
                + (sourceOverview != null && sourceOverview.capturedPoseAvailable ? 28f : 0f);
            Rect logicalPanel = new Rect(16f, 16f, width, height);
            panel = new Rect(logicalPanel.x * scale, logicalPanel.y * scale, width * scale, height * scale);
            GUI.Box(logicalPanel, GUIContent.none);
            GUILayout.BeginArea(new Rect(logicalPanel.x + 14f, logicalPanel.y + 12f, width - 28f, height - 22f));
            GUILayout.Label("ENDMINF / MATERIAL PREVIEW", GUI.skin.box);
            string name = clips != null && clips.Length > 0 && selectedClip < clips.Length && clips[selectedClip] != null
                ? clips[selectedClip].name.Replace("A_actor_endminf_", "") : "No animation assigned";
            GUILayout.Label(name);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("< Previous")) PlayClip(selectedClip - 1);
            if (GUILayout.Button(paused ? "Play [Space]" : "Pause [Space]")) paused = !paused;
            if (GUILayout.Button("Next >")) PlayClip(selectedClip + 1);
            GUILayout.EndHorizontal();

            float progress = 0f;
            float length = 0f;
            if (animator != null && animator.runtimeAnimatorController != null && clips != null && clips.Length > 0 && clips[selectedClip] != null)
            {
                progress = Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
                length = clips[selectedClip].length;
            }
            GUILayout.Label(string.Format("Time: {0:0.00} / {1:0.00} s", progress * length, length));
            float newProgress = GUILayout.HorizontalSlider(progress, 0f, 1f);
            if (Mathf.Abs(newProgress - progress) > .0001f) Scrub(newProgress);
            GUILayout.Label(string.Format("Playback speed: {0:0.00}x", playbackSpeed));
            playbackSpeed = GUILayout.HorizontalSlider(playbackSpeed, .1f, 2f);

            GUILayout.Space(8f);
            if (sourceOverview != null && GUILayout.Button("Source Overview rest / gyro override 0 [0]"))
            { sourceOverview.useCapturedPose = false; useSourceOverview = true; }
            if (sourceOverview != null && sourceOverview.capturedPoseAvailable && GUILayout.Button("Captured camera pose / no TAA jitter [C]"))
            { sourceOverview.useCapturedPose = true; useSourceOverview = true; }
            GUILayout.BeginHorizontal();
            for (int i = 0; i < ViewNames.Length; ++i)
                if (GUILayout.Button(ViewNames[i])) SetView(i);
            GUILayout.EndHorizontal();
            GUILayout.Label("Orbit: right mouse drag    Zoom: wheel");
            if (hasVisor)
            {
                bool visible = GUILayout.Toggle(visorVisible, "Visor [V] - hide to inspect face / eyes");
                if (visible != visorVisible) SetVisorVisible(visible);
            }
            if (keyLight != null)
            {
                GUILayout.Space(5f);
                GUILayout.Label(string.Format("Key light rotation: {0:0} deg", lightYaw));
                float newYaw = GUILayout.HorizontalSlider(lightYaw, 0f, 360f);
                if (Mathf.Abs(newYaw - lightYaw) > .01f)
                {
                    lightYaw = newYaw;
                    Vector3 angles = keyLight.transform.eulerAngles;
                    keyLight.transform.rotation = Quaternion.Euler(angles.x, lightYaw, angles.z);
                }
            }
            GUILayout.Space(6f);
            GUILayout.Label("Animation: Left / Right    Hide panel: Tab");
            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
