using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace HoShader.EffectURP
{
    /// <summary>
    /// One consumer's lease on a camera feed. Dispose releases only this lease.
    /// The provider owns Image and may share it between leases. Count is the current
    /// stream's submitted GPU copy count (zero when there is no image history).
    /// </summary>
    public interface IHoStageProgramFeed : IDisposable
    {
        Camera Source { get; }
        RenderTexture Image { get; }
        ulong Count { get; }
        bool Unavailable { get; }
    }

    /// <summary>
    /// Feeds one Stage Screen material slot. External cameras, players, textures and
    /// shared materials are read-only. Helper cameras, program feeds and clip players exist only in Play.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(32100)]
    [AddComponentMenu("HoShader/Effect URP/Stage Screen")]
    public sealed class HoStageScreen : MonoBehaviour
    {
        public const string ShaderName = "Ho/Effect/URP/Stage Screen";

        /// <summary>
        /// Optional main-thread provider. Return a new lease for each successful call.
        /// A null result means acquisition failed. Only an unregistered provider uses
        /// the built-in CameraCaptureBridge path. Replace outside render callbacks.
        /// </summary>
        public static Func<Camera, int, int, IHoStageProgramFeed> ProgramFeedFactory { get; set; }

        public enum InputMode
        {
            [InspectorName("材质原画面 / Material")] Material,
            [InspectorName("贴图或 RT / Texture")] Texture,
            [InspectorName("读取机位已有 RT / Camera Target")] CameraTarget,
            [InspectorName("独立复制机位 / Camera Copy")] CameraCopy,
            [InspectorName("读取已有播放器 / Video Player")] VideoPlayer,
            [InspectorName("独立播放视频 / Video Clip")] VideoClip,
            [InspectorName("节目回授 / Program Capture")] ProgramCapture
        }

        [Header("显示面 / Screen")]
        [Tooltip("留空使用本物体的 Renderer。仅修改此材质槽的属性块。")]
        public Renderer targetRenderer;
        [Min(0)] public int materialIndex;
        [Tooltip("按本地 XY 平面尺寸估算实体宽高比。曲面、XZ 面、多子网格请关掉并手填材质宽高比。")]
        public bool autoAspect;
        public InputMode input = InputMode.Material;
        public Texture sourceTexture;

        [Header("机位 / Camera")]
        public Camera sourceCamera;
        [Tooltip("复制机位总会额外排除显示面所在 Layer。请把所有屏幕放在独立层。")]
        public LayerMask excludedLayers;
        [Range(16, 8192)] public int width = 1280;
        [Range(16, 8192)] public int height = 720;
        [Tooltip("一般打开。离线采样可关掉，摆好机位后主动调用 RenderCameraNow()。")]
        public bool autoRenderCamera = true;

        [Header("视频 / Video")]
        [Tooltip("借用时只读画面，播放和时间均由原播放器控制。")]
        public VideoPlayer videoPlayer;
        public VideoClip videoClip;
        public bool loopClip = true;

        [Header("手动时钟 / External Clock")]
        [Tooltip("同步材质扫描线和自有 Video Clip。外部机位及借用的 Video Player 仍独立运行。")]
        public bool externalTime;
        public double timeSeconds;

        /// <summary>
        /// Transient per-screen dimmer, multiplied by the material or original property
        /// block brightness. Set before Refresh/SetTime. Unity LDR/HDR feed stays untouched.
        /// Setting 1 restores the original brightness override (or absence of an override).
        /// </summary>
        [field: NonSerialized] public float CueGain { get; set; } = 1f;
        public Texture OutputTexture { get; private set; }
        public Camera CopyCamera => _copy;
        /// <summary>GPU copies submitted by the active stream. Shared streams may already have history.</summary>
        public ulong ProgramCaptureCount => _program?.Count ?? 0;
        public bool ProgramFrameReady => ProgramCaptureCount > 0 && !_program.Unavailable;
        public string Status { get; private set; }
        public bool VideoFrameReady => input == InputMode.VideoClip
            ? _player && _player.isPrepared && _player.texture && _player.frame >= 0 &&
              (!externalTime || (!_seeking && _player.frame == RequestedFrame()))
            : input == InputMode.VideoPlayer && videoPlayer && videoPlayer.isPrepared &&
              videoPlayer.texture && videoPlayer.frame >= 0;

        static readonly int Feed = Shader.PropertyToID("_MainTex");
        static readonly int Brightness = Shader.PropertyToID("_Brightness");
        static readonly int Aspect = Shader.PropertyToID("_ScreenAspect");
        static readonly int UseClock = Shader.PropertyToID("_UseExternalTime");
        static readonly int Seconds = Shader.PropertyToID("_ScreenTime");

        readonly List<Material> _materials = new List<Material>(2);
        MaterialPropertyBlock _saved, _block;
        Renderer _bound;
        Material _boundMaterial;
        int _slot;
        bool _overrideFeed, _overrideClock, _overrideAspect, _overrideGain;
        bool _hasBaseGain;
        float _baseGain;

        IHoStageProgramFeed _program;
        Func<Camera, int, int, IHoStageProgramFeed> _boundFactory;
        Camera _copy;
        RenderTexture _target;
        bool _submitting;
        VideoPlayer _player;
        bool _seeking, _autoplayStarted, _primed;
        long _seekFrame = -1;
        string _videoError;

        void OnEnable() => Refresh();
        void LateUpdate() => Refresh();

        void OnDisable()
        {
            RestoreSlot();
            ReleaseCamera();
            ReleaseProgram();
            ReleasePlayer();
            OutputTexture = null;
            Status = "已关闭";
        }

        /// <summary>Set a non-negative absolute clock. Wait for VideoFrameReady when seeking a clip.</summary>
        public void SetTime(double seconds)
        {
            externalTime = true;
            timeSeconds = Math.Max(0, double.IsFinite(seconds) ? seconds : 0);
            Refresh();
        }

        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            var screen = targetRenderer ? targetRenderer : GetComponent<Renderer>();
            Material mat = null;
            if (screen && screen.gameObject.scene == gameObject.scene)
            {
                screen.GetSharedMaterials(_materials);
                if ((uint)materialIndex < (uint)_materials.Count)
                    mat = _materials[materialIndex];
            }
            if (!mat || !mat.shader || mat.shader.name != ShaderName)
            {
                RestoreSlot();
                ReleaseCamera();
                ReleaseProgram();
                ReleasePlayer();
                OutputTexture = null;
                Status = "请指定同场景的 Stage Screen 材质槽";
                return;
            }

            bool feed = input != InputMode.Material;
            float gain = float.IsFinite(CueGain) ? Mathf.Max(0f, CueGain) : 1f;
            bool dimmed = gain != 1f;
            if (_bound != screen || _slot != materialIndex || _boundMaterial != mat ||
                _overrideFeed != feed || _overrideClock != externalTime || _overrideAspect != autoAspect || _overrideGain != dimmed)
                RestoreSlot();

            bool playing = Application.IsPlaying(gameObject);
            if (!playing || input != InputMode.CameraCopy || !sourceCamera) ReleaseCamera();
            if (_program != null && (!playing || input != InputMode.ProgramCapture ||
                !sourceCamera || !_program.Source || _program.Source != sourceCamera ||
                _boundFactory != ProgramFeedFactory)) ReleaseProgram();
            if (!playing || input != InputMode.VideoClip || !videoClip ||
                (_player && _player.clip != videoClip)) ReleasePlayer();

            Status = "就绪";
            var image = ResolveFeed(screen, mat, playing);
            OutputTexture = image;
            if (!feed && !autoAspect && !externalTime && !dimmed) return;

            if (!_bound)
            {
                _bound = screen;
                _boundMaterial = mat;
                _slot = materialIndex;
                _overrideFeed = feed;
                _overrideClock = externalTime;
                _overrideAspect = autoAspect;
                _saved ??= new MaterialPropertyBlock();
                _block ??= new MaterialPropertyBlock();
                screen.GetPropertyBlock(_saved, _slot);
                // A slot block supersedes the renderer-wide block in Unity.
                if (_saved.isEmpty) screen.GetPropertyBlock(_block);
                else screen.GetPropertyBlock(_block, _slot);
                _overrideGain = dimmed;
                _hasBaseGain = dimmed && _block.HasFloat(Brightness);
                if (_hasBaseGain) _baseGain = _block.GetFloat(Brightness);
            }

            if (dimmed)
                _block.SetFloat(Brightness, (_hasBaseGain ? _baseGain : mat.GetFloat(Brightness)) * gain);
            if (feed) _block.SetTexture(Feed, image ? image : Texture2D.blackTexture);
            if (autoAspect)
            {
                Vector3 size = screen.localBounds.size;
                Vector3 scale = screen.transform.lossyScale;
                float w = Mathf.Abs(size.x * scale.x), h = Mathf.Abs(size.y * scale.y);
                _block.SetFloat(Aspect, w > 1e-5f && h > 1e-5f ? w / h : mat.GetFloat(Aspect));
            }
            if (externalTime)
            {
                _block.SetFloat(UseClock, 1f);
                _block.SetFloat(Seconds, (float)Clock);
            }
            screen.SetPropertyBlock(_block, _slot);
        }

        double Clock => double.IsFinite(timeSeconds) ? Math.Max(0, timeSeconds) : 0;

        void RestoreSlot()
        {
            if (_bound)
            {
                _bound.GetSharedMaterials(_materials);
                if ((uint)_slot < (uint)_materials.Count)
                    _bound.SetPropertyBlock(_saved.isEmpty ? null : _saved, _slot);
            }
            _bound = null;
            _boundMaterial = null;
            _saved?.Clear();
            _block?.Clear();
        }

        Texture Missing(string message)
        {
            Status = message;
            return null;
        }

        Texture ResolveFeed(Renderer screen, Material mat, bool playing)
        {
            int screenLayer = 1 << screen.gameObject.layer;
            switch (input)
            {
                case InputMode.Material:
                    return mat.GetTexture(Feed);
                case InputMode.Texture:
                    return sourceTexture && sourceTexture.dimension == TextureDimension.Tex2D
                        ? sourceTexture : Missing("请选择 2D 贴图或 RenderTexture");
                case InputMode.CameraTarget:
                    if (!sourceCamera || !sourceCamera.targetTexture)
                        return Missing("原机位尚未指定 Target Texture");
                    if (SeesScreen(sourceCamera, screenLayer))
                        return Missing("请从原机位和叠加机位剔除屏幕层，或改用 Camera Copy");
                    return sourceCamera.targetTexture;
                case InputMode.CameraCopy:
                    if (!playing) return Missing("进入 Play 后创建独立机位");
                    if (!sourceCamera) return Missing("请选择源机位");
                    if (sourceCamera == _copy)
                    {
                        _copy.enabled = false;
                        return Missing("源机位不能是大屏自身的复制机位");
                    }
                    return UpdateCamera(screenLayer);
                case InputMode.ProgramCapture:
                    if (!playing) return Missing("进入 Play 后订阅节目机位");
                    if (!sourceCamera) return Missing("请选择节目源机位");
                    return UpdateProgram();
                case InputMode.VideoPlayer:
                    if (!videoPlayer) return Missing("请选择已有 VideoPlayer");
                    if (videoPlayer.renderMode == VideoRenderMode.RenderTexture && videoPlayer.targetTexture)
                        return videoPlayer.targetTexture;
                    return videoPlayer.texture ? videoPlayer.texture : Missing("等待外部播放器画面");
                case InputMode.VideoClip:
                    if (!playing) return Missing("进入 Play 后加载视频");
                    if (!videoClip) return Missing("请选择 VideoClip");
                    return UpdateClip();
                default:
                    return Missing("未知输入");
            }
        }

        static bool SeesScreen(Camera camera, int screenLayer)
        {
            if ((camera.cullingMask & screenLayer) != 0) return true;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                data.renderType != CameraRenderType.Base || data.scriptableRenderer == null ||
                !data.scriptableRenderer.SupportsCameraStackingType(CameraRenderType.Base)) return false;
            var stack = data.cameraStack;
            if (stack != null)
                foreach (var overlay in stack)
                    if (overlay && overlay.isActiveAndEnabled && (overlay.cullingMask & screenLayer) != 0)
                        return true;
            return false;
        }

        GameObject CreateHelper(string label)
        {
            var helper = new GameObject(label) { hideFlags = HideFlags.HideAndDontSave };
            if (helper.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(helper, gameObject.scene);
            return helper;
        }

        Texture UpdateCamera(int screenLayer)
        {
            int mask = sourceCamera.cullingMask & ~(screenLayer | excludedLayers.value);
            if (mask == 0)
            {
                ReleaseCamera();
                return Missing("剔除后没有可见层，请把屏幕移到独立 Layer");
            }

            int maxSize = Mathf.Min(SystemInfo.maxTextureSize, 8192);
            int w = Mathf.Clamp(width, 16, maxSize), h = Mathf.Clamp(height, 16, maxSize);
            if (!_target || _target.width != w || _target.height != h)
            {
                ReleaseCamera();
                var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.Default;
                _target = new RenderTexture(w, h, 24, fmt)
                {
                    name = "Ho Stage Screen RT", hideFlags = HideFlags.HideAndDontSave,
                    useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
            }
            if (!_target.IsCreated() && !_target.Create())
                return Missing("无法创建大屏 RenderTexture");
            if (!_copy)
            {
                var go = CreateHelper("Ho Stage Screen Camera");
                _copy = go.AddComponent<Camera>();
                if (!go.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                    data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderType = CameraRenderType.Base;
                data.renderPostProcessing = false;
                data.allowXRRendering = false;
            }

            _copy.CopyFrom(sourceCamera);
            _copy.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
            // URP uses allowXRRendering above. Setting stereoTargetEye under SRP logs on every refresh.
            if (GraphicsSettings.currentRenderPipeline == null)
                _copy.stereoTargetEye = StereoTargetEyeMask.None;
            _copy.allowDynamicResolution = false;
            _copy.allowMSAA = false;
            _copy.rect = new Rect(0, 0, 1, 1);
            _copy.targetTexture = _target;
            _copy.aspect = (float)w / h;
            _copy.cullingMask = mask;
            _copy.depth = sourceCamera.depth - 1;
            if (_copy.clearFlags == CameraClearFlags.Depth || _copy.clearFlags == CameraClearFlags.Nothing)
            {
                _copy.clearFlags = CameraClearFlags.SolidColor;
                _copy.backgroundColor = Color.black;
            }
            _copy.enabled = autoRenderCamera;
            return _target;
        }

        /// <summary>For offline capture. Call after camera animation, outside render callbacks.</summary>
        public bool RenderCameraNow()
        {
            if (_submitting || input != InputMode.CameraCopy || !isActiveAndEnabled) return false;
            Refresh();
            if (!_copy || !_target || OutputTexture != _target) return false;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = _target };
            if (!RenderPipeline.SupportsRenderRequest(_copy, request)) return false;
            _submitting = true;
            try
            {
                RenderPipeline.SubmitRenderRequest(_copy, request);
                return true;
            }
            finally { _submitting = false; }
        }

        void ReleaseCamera()
        {
            if (_copy)
            {
                _copy.enabled = false;
                _copy.targetTexture = null;
                DisposeOwned(_copy.gameObject);
            }
            if (_target)
            {
                _target.Release();
                DisposeOwned(_target);
            }
            _copy = null;
            _target = null;
        }

        // CapturePass invokes the callback after the opaque screen has been sampled. One
        // persistent target is sufficient: this view reads the previous render, then the
        // bridge writes the new one in GPU order. Never submit a camera from the callback.
        sealed class ProgramFeed : IHoStageProgramFeed
        {
            public Camera Source { get; private set; }
            public RenderTexture Image { get; private set; }
            public ulong Count { get; private set; }
            public bool Unavailable { get; private set; }
            Material _blit;
            int _pass;

            public void Open(Camera camera, int w, int h)
            {
                var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.Default;
                Image = new RenderTexture(w, h, 0, format)
                {
                    name = "Ho Stage Program RT", hideFlags = HideFlags.HideAndDontSave,
                    useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp, useDynamicScale = false
                };
                if (!Image.Create()) return;

                // A new allocation has undefined contents, including on a source switch.
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = Image;
                    GL.Clear(false, true, Color.black);
                }
                finally { RenderTexture.active = previous; }
                Source = camera;
                CameraCaptureBridge.AddCaptureAction(camera, Record);
            }

            void Record(RenderTargetIdentifier color, CommandBuffer cmd)
            {
                if (!Source || !Image || !Image.IsCreated() || Source.targetTexture == Image) return;
                if (!_blit)
                {
                    _blit = Blitter.GetBlitMaterial(TextureDimension.Tex2D);
                    _pass = _blit ? _blit.FindPass("Bilinear") : -1;
                }
                Unavailable = _pass < 0;
                if (Unavailable) return;
                // HoURP's RenderGraph uses an explicit-size intermediate cameraColor with
                // a local viewport, also for sub-rects or renderScale. It is not the screen
                // backbuffer. No extra Y flip or global RTHandles.rtHandleProperties scale.
                // Setting a new render target resets the viewport to its full dimensions.
                Blitter.BlitTexture(cmd, color, Image, RenderBufferLoadAction.DontCare,
                    RenderBufferStoreAction.Store, _blit, _pass);
                Count++;
            }

            public void Dispose()
            {
                // Core 17.3 skips already-destroyed cameras internally. Unsubscribe
                // while the source is alive when using this compatibility path.
                if (!ReferenceEquals(Source, null)) CameraCaptureBridge.RemoveCaptureAction(Source, Record);
                Source = null;
                _blit = null; // Core owns this material.
                if (Image)
                {
                    Image.Release();
                    DisposeOwned(Image);
                }
                Image = null;
            }
        }

        void ReleaseProgram()
        {
            var lease = _program;
            _program = null;
            _boundFactory = null;
            lease?.Dispose();
        }

        bool ValidProgram(int width, int height)
        {
            var image = _program?.Image;
            return image && image.IsCreated() && image.width == width && image.height == height &&
                image.dimension == TextureDimension.Tex2D && image != sourceCamera.targetTexture &&
                _program.Source && _program.Source == sourceCamera;
        }

        Texture UpdateProgram()
        {
            if (sourceCamera.stereoEnabled ||
                (sourceCamera.targetTexture && sourceCamera.targetTexture.dimension != TextureDimension.Tex2D))
            {
                ReleaseProgram();
                return Missing("节目回授仅支持单视图 2D 机位");
            }
            if (sourceCamera.TryGetComponent<UniversalAdditionalCameraData>(out var data) &&
                data.renderType == CameraRenderType.Overlay)
            {
                ReleaseProgram();
                return Missing("节目回授请选择相机栈的 Base 机位");
            }
            int limit = Mathf.Min(SystemInfo.maxTextureSize, 8192);
            int w = Mathf.Clamp(width, 16, limit), h = Mathf.Clamp(height, 16, limit);
            if (_program != null && !ValidProgram(w, h)) ReleaseProgram();
            if (_program == null)
            {
                _boundFactory = ProgramFeedFactory;
                if (_boundFactory != null)
                    _program = _boundFactory(sourceCamera, w, h);
                else
                {
                    var local = new ProgramFeed();
                    _program = local;
                    local.Open(sourceCamera, w, h);
                }
                if (!ValidProgram(w, h))
                {
                    ReleaseProgram();
                    return Missing("无法取得节目回授，检查源机位与输出纹理");
                }
            }
            if (_program.Unavailable) return Missing("节目回授暂不可用，请检查渲染器与输出通道");
            if (_program.Count == 0) Status = "等待源机位首次渲染 · 当前黑场";
            else Status = "节目回授 · 上一次源机位画面";
            return _program.Image;
        }

        Texture UpdateClip()
        {
            if (!_player)
            {
                _player = CreateHelper("Ho Stage Screen Video").AddComponent<VideoPlayer>();
                _player.playOnAwake = false;
                _player.audioOutputMode = VideoAudioOutputMode.None;
                _player.renderMode = VideoRenderMode.APIOnly;
                _player.source = VideoSource.VideoClip;
                _player.clip = videoClip;
                _player.isLooping = loopClip;
                _player.errorReceived += OnVideoError;
                _player.seekCompleted += OnSeekCompleted;
                _player.Prepare();
            }
            if (!string.IsNullOrEmpty(_videoError)) return Missing(_videoError);
            if (!_player.isPrepared) return Missing("等待视频解码");
            _player.isLooping = loopClip;
            if (externalTime)
            {
                // A prepared WMF / APIOnly decoder can acknowledge a seek while frame
                // is still -1. Present its first real frame before making an exact seek.
                if (!_primed)
                {
                    if (_player.frame < 0 || !_player.texture)
                    {
                        if (!_player.isPlaying) _player.Play();
                        return Missing("等待视频首帧");
                    }
                    _primed = true;
                }
                if (_player.isPlaying) _player.Pause();
                _autoplayStarted = false;
                if (!_player.canSetTime) return Missing("此视频不支持定位");
                // Never queue unbounded seeks when scrubbing. Once the current seek
                // completes the next Refresh uses the latest requested time.
                long requested = RequestedFrame();
                if (_seeking && _player.frame == _seekFrame && _player.texture)
                    _seeking = false;
                if (!_seeking && _player.frame != requested && _seekFrame != requested)
                {
                    _seeking = true;
                    _seekFrame = requested;
                    _player.frame = requested;
                }
                if (!VideoFrameReady)
                    Status = _seeking ? "等待目标视频帧" : "解码器尚未返回精确帧，请检查源帧率或编码";
            }
            else if (!_autoplayStarted)
            {
                _autoplayStarted = true;
                _seekFrame = -1;
                _player.Play();
            }
            return _player.texture;
        }

        long RequestedFrame()
        {
            long count = (long)_player.frameCount;
            // Absorb single-precision sampling error from Timeline and Unity clocks.
            double frame = Math.Floor(Clock * _player.frameRate + .0005);
            if (count <= 0) return 0;
            return (long)(loopClip ? frame % count : Math.Min(frame, count - 1));
        }

        void OnSeekCompleted(VideoPlayer sender)
        {
            if (sender == _player) _seeking = false;
        }

        void OnVideoError(VideoPlayer sender, string message)
        {
            if (sender == _player) _videoError = message;
        }

        void ReleasePlayer()
        {
            if (_player)
            {
                _player.seekCompleted -= OnSeekCompleted;
                _player.errorReceived -= OnVideoError;
                _player.Stop();
                DisposeOwned(_player.gameObject);
            }
            _player = null;
            _videoError = null;
            _primed = false;
            _autoplayStarted = false;
            _seeking = false;
            _seekFrame = -1;
        }

        static void DisposeOwned(UnityEngine.Object owned)
        {
            if (Application.isPlaying) Destroy(owned);
            else DestroyImmediate(owned);
        }
    }
}
