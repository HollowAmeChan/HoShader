using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using InputMode = HoShader.EffectURP.HoStageScreen.InputMode;

namespace HoShader.EffectURP.Editor
{
    [CustomEditor(typeof(HoStageScreen)), CanEditMultipleObjects]
    public sealed class HoStageScreenEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            PropertyField Field(string name, string label)
            {
                var field = new PropertyField(serializedObject.FindProperty(name), label);
                root.Add(field);
                return field;
            }

            Field(nameof(HoStageScreen.targetRenderer), "屏幕 Renderer");
            Field(nameof(HoStageScreen.materialIndex), "材质槽序号");
            Field(nameof(HoStageScreen.autoAspect), "自动宽高比（XY 平面）");
            Field(nameof(HoStageScreen.input), "画面来源");
            var texture = Field(nameof(HoStageScreen.sourceTexture), "贴图 / RT");
            var camera = Field(nameof(HoStageScreen.sourceCamera), "源机位");
            var excluded = Field(nameof(HoStageScreen.excludedLayers), "额外排除层");
            var width = Field(nameof(HoStageScreen.width), "画面宽度");
            var height = Field(nameof(HoStageScreen.height), "画面高度");
            var automatic = Field(nameof(HoStageScreen.autoRenderCamera), "自动渲染");
            var player = Field(nameof(HoStageScreen.videoPlayer), "已有播放器");
            var clip = Field(nameof(HoStageScreen.videoClip), "视频片段");
            var loop = Field(nameof(HoStageScreen.loopClip), "循环播放");
            Field(nameof(HoStageScreen.externalTime), "使用外部时间");
            var time = Field(nameof(HoStageScreen.timeSeconds), "时间（秒）");

            var mode = serializedObject.FindProperty(nameof(HoStageScreen.input));
            var clock = serializedObject.FindProperty(nameof(HoStageScreen.externalTime));
            var tip = new HelpBox("", HelpBoxMessageType.Info);
            root.Add(tip);
            void UpdateFields(SerializedObject _)
            {
                bool mixed = mode.hasMultipleDifferentValues;
                bool Is(InputMode option) => mixed || mode.intValue == (int)option;
                Show(texture, Is(InputMode.Texture));
                Show(camera, Is(InputMode.CameraCopy) || Is(InputMode.CameraTarget) || Is(InputMode.ProgramCapture));
                Show(excluded, Is(InputMode.CameraCopy));
                Show(width, Is(InputMode.CameraCopy) || Is(InputMode.ProgramCapture));
                Show(height, Is(InputMode.CameraCopy) || Is(InputMode.ProgramCapture));
                Show(automatic, Is(InputMode.CameraCopy));
                Show(player, Is(InputMode.VideoPlayer));
                Show(clip, Is(InputMode.VideoClip));
                Show(loop, Is(InputMode.VideoClip));
                Show(time, clock.hasMultipleDifferentValues || clock.boolValue);

                tip.text = mixed ? "选择了不同的输入方式。" : (InputMode)mode.intValue switch
                {
                    InputMode.Material => "直接在材质上指定画面。曲屏的宽高比请用展开弧长除以高度。",
                    InputMode.Texture => "这里仅覆盖指定材质槽。RT 若由摄像机写入，请从其剔除遮罩中去掉屏幕层。",
                    InputMode.CameraTarget => "仅读取原机位已有的 Target Texture。原机位与叠加机位均需排除屏幕层。",
                    InputMode.CameraCopy => "Play 时自动排除本屏幕所在层。请将所有显示面放在专用层，其他物体留在原层。",
                    InputMode.ProgramCapture => "Play 时读取 Base 机位上一次渲染的画面，首帧黑场。源机位拍到本屏时会出现递归画中画。需要排除屏幕请改用 Camera Copy。",
                    InputMode.VideoPlayer => "只读现有播放器。推荐选择 API Only，由原播放器控制进度与声音。",
                    InputMode.VideoClip => "Play 时独立静音播放。外部时钟定位为异步操作，录制前等待 VideoFrameReady。",
                    _ => ""
                };
            }

            UpdateFields(serializedObject);
            root.TrackSerializedObjectValue(serializedObject, UpdateFields);
            if (serializedObject.isEditingMultipleObjects) return root;

            var screen = (HoStageScreen)target;
            var status = new Label();
            status.style.whiteSpace = WhiteSpace.Normal;
            status.style.marginTop = 4;
            root.Add(status);
            var preview = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            preview.style.height = 132;
            preview.style.backgroundColor = new Color(0.04f, 0.04f, 0.04f);
            root.Add(preview);

            void UpdatePreview()
            {
                if (!screen) return;
                var source = screen.OutputTexture;
                var surface = screen.targetRenderer ? screen.targetRenderer : screen.GetComponent<Renderer>();
                bool program = screen.input == InputMode.ProgramCapture;
                bool usesCamera = screen.input == InputMode.CameraCopy || screen.input == InputMode.CameraTarget || program;
                string layer = usesCamera && surface
                    ? $"  ·  屏幕层 {surface.gameObject.layer} {LayerMask.LayerToName(surface.gameObject.layer)}" : "";
                status.text = (screen.isActiveAndEnabled ? screen.Status : "已关闭") + layer +
                    (program && source ? $"  ·  已采集 {screen.ProgramCaptureCount} 次" : "") +
                    (source ? $"  ·  原始输入 {source.width} × {source.height}" : "");
                Show(preview, source);
                if (preview.image != source) preview.image = source;
                if (source && Application.IsPlaying(screen.gameObject)) preview.MarkDirtyRepaint();
            }

            UpdatePreview();
            root.schedule.Execute(UpdatePreview).Every(200);
            return root;
        }

        static void Show(VisualElement element, bool show)
        {
            element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
