using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.PostProcessing
{
    internal sealed partial class ColorEffects
    {
        private sealed class PassData
        {
            public TextureHandle source;
            public TextureHandle originalTexture;
            public HoPostLayer layer;
            public Material material;
            public int passIndex;
            public HoPostClock clock;
            /// <summary>Baked GradientMap ramp for this layer (null for other effects).</summary>
            public Texture2D rampTexture;
            public float radius;
            public float screenRatio;
            public TextureHandle blurredTexture;
            public Vector2 center;
            public float centerSize;
            public float smoothness;
            public float distance;
            public float angle;
            public float blurOffsetR;
            public float blurOffsetG;
            public float blurOffsetB;
            public bool enableRgbSplit;
            public TextureHandle frozenFrameTexture;
            public TextureHandle bloomTexture;
        }

        internal sealed class ChangeFrameRateState
        {
            public RTHandle frozenTexture;
            public RenderTextureDescriptor descriptor;
            public bool isValid;
            public int targetFrameRate;
            public double nextUpdateTime;
            public object epoch;
            public double lastSeconds, bucket;
            public uint cutVersion;

            public void Release()
            {
                frozenTexture?.Release();
                frozenTexture = null;
                epoch = null;
                isValid = false;
            }
        }

        private struct IrisBlurParameters
        {
            public int resolutionType;
            public Vector2Int customResolution;
            public float radius;
            public int downScale;
            public int iterations;
            public Vector2 center;
            public float centerSize;
            public float smoothness;
            public bool enableRgbSplit;
            public float blurRadiusR;
            public float blurRadiusG;
            public float blurRadiusB;
            public float distance;
            public float angleRadians;
        }

    }
}
