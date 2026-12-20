using HoShader.EffectURP;
using HoUrpExtension.CameraOutput;
using UnityEngine;

namespace HoLive
{
    /// <summary>Connects Stage Screen to HoUrpExtension without either package depending on HoLive.</summary>
    public sealed class HoLiveProgramFeed : IHoStageProgramFeed
    {
        readonly HoCameraOutput.Lease feed;
        HoLiveProgramFeed(HoCameraOutput.Lease value) => feed = value;
        public Camera Source => feed.Source;
        public RenderTexture Image => feed.Image;
        public ulong Count => feed.Count;
        public bool Unavailable => feed.Unavailable;
        public void Dispose() => feed.Dispose();

        static IHoStageProgramFeed Create(Camera camera, int width, int height)
        {
            var lease = HoCameraOutput.Acquire(camera, width, height);
            return lease != null ? new HoLiveProgramFeed(lease) : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Install()
        {
            HoStageScreen.ProgramFeedFactory ??= Create;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void ReloadInPlayMode()
        {
            if (UnityEditor.EditorApplication.isPlaying) Install();
        }
#endif
    }
}
