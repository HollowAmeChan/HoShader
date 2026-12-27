using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    // Numeric defaults for both scripted layers and the inspector. Zero is a valid authored value.
    internal static class HoPostDefaults
    {
        internal static HoPostLayer Create(HoPostEffectInfo info)
        {
            var layer = new HoPostLayer
            {
                effect = info.Effect,
                name = info.Label,
                useMask = info.Effect == HoPostEffect.DropShadow,
                rtStrictExclusion = info.Stage == HoPostStage.BeforeTransparents
            };

            switch (info.Effect)
            {
                case HoPostEffect.AutoWhiteBalance:
                    layer.parameters0 = new Vector4(0, 0, 1, 0);
                    break;
                case HoPostEffect.LogoOverlay:
                    layer.parameters0 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters1 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters2 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters3 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters4 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters5 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters6 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters7 = new Vector4(0.5f, 0.5f, 0.2f, 1);
                    layer.parameters8 = new Vector4(0, 1, 2, 3);
                    layer.parameters9 = new Vector4(4, 5, 6, 7);
                    layer.parameters10 = Vector4.one;
                    layer.parameters11 = Vector4.one;
                    break;
                case HoPostEffect.Fisheye:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(0.2f, 1, 0.1f, 0);
                    layer.parameters1 = new Vector4(1, 0, 0, 0);
                    layer.parameters2 = new Vector4(.5f, .5f, 0, 1);
                    break;
                case HoPostEffect.SoftDiffusion:
                    layer.parameters0 = new Vector4(3, .35f, 2, .5f);
                    layer.parameters1.x = .05f;
                    break;
                case HoPostEffect.IrisBlur:
                    layer.parameters0 = new Vector4(0, 1, 1, 0);
                    layer.parameters1 = new Vector4(1, 2, 3, 0);
                    layer.parameters2 = new Vector4(0.5f, 0.5f, 0.8f, 0.1f);
                    break;
                case HoPostEffect.GateWeave:
                    layer.parameters0 = new Vector4(0.02f, 20, 0.05f, 15);
                    layer.parameters1 = new Vector4(1, 0, 0, 0);
                    break;
                case HoPostEffect.FilmBreathGateWeave:
                    layer.parameters0 = new Vector4(0, 0, 1, 0);
                    layer.parameters1 = new Vector4(0.2f, 1, 1, 0);
                    break;
                case HoPostEffect.GrainCustom:
                    layer.parameters0 = new Vector4(0.5f, 2, 0.9f, 0);
                    break;
                case HoPostEffect.ColorGradingCustom:
                    layer.parameters0 = new Vector4(1, 1, 1, 0);
                    layer.parameters1 = new Vector4(1, 1, 1, 0);
                    layer.parameters2 = new Vector4(1, 1, 1, 0);
                    layer.parameters6 = new Vector4(0.3f, 0.55f, 0, 0);
                    break;
                case HoPostEffect.Pixelize:
                    layer.parameters0 = new Vector4(0, 1920, 1080, 1);
                    layer.parameters1 = new Vector4(0, 1, 0, 0);
                    break;
                case HoPostEffect.ChangeFrameRate:
                    layer.parameters0 = new Vector4(12, 0, 0, 0);
                    break;
                case HoPostEffect.RGBChannelSeparator:
                    layer.parameters1.x = layer.parameters2.y = layer.parameters3.z = 1;
                    break;
                case HoPostEffect.RGBSplit:
                    layer.parameters0 = new Vector4(0, 0.35f, 0, 0);
                    layer.parameters1 = new Vector4(0, 120, 240, 8);
                    layer.parameters2 = new Vector4(0, 1, 0, 12);
                    break;
                case HoPostEffect.DownScaleResolution:
                    layer.parameters0 = new Vector4(0, 0, 0, 1);
                    break;
                case HoPostEffect.Distortion:
                    layer.parameters0 = new Vector4(5, 0.1f, 0.2f, 0.1f);
                    layer.parameters1 = new Vector4(1, 1, 0, -2);
                    break;
                case HoPostEffect.DitheringCustom:
                    layer.parameters0 = new Vector4(0, 1, 0, 1);
                    layer.parameters1 = new Vector4(4, 32, 32, 32);
                    layer.parameters2 = new Vector4(0.5f, 0, 0, 0);
                    layer.parameters3 = new Vector4(0.1254902f, 0.2f, 0.1764706f, 1);
                    layer.parameters4 = new Vector4(0.3372549f, 0.4980392f, 0.3803922f, 1);
                    layer.parameters5 = new Vector4(0.8627451f, 0.8862745f, 0.3882353f, 1);
                    break;
                case HoPostEffect.BlueNoise:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(0, 1, 18, 0.78f);
                    layer.parameters1 = new Vector4(0.35f, 0.75f, 0.18f, 12);
                    break;
                case HoPostEffect.CRTEffects:
                    layer.parameters0 = new Vector4(0, 1, 3, 0);
                    break;
                case HoPostEffect.VignetteCustom:
                    layer.parameters0 = new Vector4(0.5f, 0.5f, 1, 0.5f);
                    layer.parameters1 = new Vector4(0, 0.5f, 0, 1);
                    break;
                case HoPostEffect.Tube:
                    layer.parameters0 = new Vector4(0, 0, 1, 0);
                    break;
                case HoPostEffect.VHS:
                    layer.parameters0 = new Vector4(0, 0, 0, 1);
                    layer.parameters1 = new Vector4(1, 0, 0, 1);
                    layer.parameters2 = new Vector4(6, .25f, 1, .25f);
                    layer.parameters3 = new Vector4(0, 1, 0, 0);
                    break;
                case HoPostEffect.Gradient:
                    layer.blendMode = HoPostBlendMode.SoftLight;
                    layer.parameters0 = new Vector4(1, 1, 5, 1);
                    layer.parameters2 = new Vector4(1, 0.5f, 1, 0);
                    layer.parameters3 = new Vector4(0, 0, 0, 1);
                    layer.parameters4 = new Vector4(0, -0.25f, 1, 0);
                    layer.parameters5 = new Vector4(1, 0, 0, 0);
                    break;
                case HoPostEffect.Glow:
                    layer.parameters0 = new Vector4(1, 0, 2, 0);
                    layer.parameters1 = new Vector4(0.2f, 0, 0, 1);
                    layer.parameters2 = new Vector4(3, 180, 0, 0);
                    layer.parameters3 = new Vector4(0, 48, 3, 0);
                    break;
                case HoPostEffect.ToonMap:
                    layer.parameters0 = new Vector4(2, 0, 0, 0);
                    layer.parameters1 = new Vector4(0, .08f, .65f, 2);
                    layer.parameters2.x = 1;
                    break;
                case HoPostEffect.CenterColorCorrection:
                    layer.parameters0 = new Vector4(0.18f, 0, 0, 0);
                    layer.parameters1 = new Vector4(0.5f, 0.5f, 0, 0);
                    layer.parameters2 = new Vector4(1, 0, 0, 0);
                    break;
                case HoPostEffect.Kuwahara:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(3, 1, 0, 0.1f);
                    layer.parameters1 = new Vector4(0.25f, 0.05f, 0, 0);
                    break;
                case HoPostEffect.LensFlare:
                    layer.color = new Color(1, 0.86f, 0.55f, 1);
                    layer.parameters0 = new Vector4(-0.38f, 0.32f, -18, 1);
                    layer.parameters1 = new Vector4(0.065f, 0.34f, 0.92f, 6);
                    layer.parameters2 = new Vector4(0.78f, 1, 0.55f, 0.55f);
                    layer.parameters3 = new Vector4(0.85f, 2.4f, 0, 0);
                    break;
                case HoPostEffect.Weather:
                    layer.parameters0 = new Vector4(0, 1, 1, 1);
                    layer.parameters1 = new Vector4(1, 0.35f, 1, 1);
                    layer.parameters2 = new Vector4(1, 1, 1, 0.35f);
                    layer.parameters3 = Vector4.one;
                    break;
                case HoPostEffect.Particle:
                    layer.parameters0 = new Vector4(0.85f, 0.85f, 0.85f, 13);
                    layer.parameters1 = new Vector4(0, -90, 0.16f, 0.85f);
                    layer.parameters2 = new Vector4(0.5f, 0.58f, 0, 0);
                    layer.parameters3 = new Vector4(0.62f, 0.85f, 0.35f, 2);
                    layer.parameters4 = new Vector4(0.16f, 0, 0.55f, 0.34f);
                    layer.parameters5 = new Vector4(0, 1, 1, 0.22f);
                    layer.parameters6 = new Vector4(0.13f, 2.4f, 0.65f, 0.58f);
                    layer.parameters7 = new Vector4(1.15f, 1.45f, 0.75f, 1.25f);
                    layer.parameters8 = new Vector4(2, 0, 1, 0);
                    layer.parameters9 = new Vector4(0, -90, 0, 0.75f);
                    break;
                case HoPostEffect.CinematicBars:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(2.39f, 0, 0, 0);
                    break;
                case HoPostEffect.GlitchArt:
                    layer.parameters0 = new Vector4(0.18f, 0.34f, 0.24f, 0.12f);
                    layer.parameters1 = new Vector4(0.42f, 1.10f, 0.04f, 7);
                    layer.parameters2 = new Vector4(0, 8, 1, 0);
                    layer.parameters3 = new Vector4(8, 4, 1, 2);
                    layer.parameters4 = new Vector4(48, 24, 12, 4);
                    layer.parameters5 = new Vector4(1, 1, .5f, 0);
                    break;
                case HoPostEffect.PrismFracture:
                    layer.parameters0 = new Vector4(0.5f, 0.5f, 0.42f, 0.12f);
                    layer.parameters1 = new Vector4(0.58f, 0.74f, 15, 0);
                    layer.parameters2 = new Vector4(0.38f, 1, 0, 0);
                    break;
                case HoPostEffect.Glass:
                    layer.color = new Color(0.82f, 0.92f, 1, 1);
                    layer.parameters0 = new Vector4(0.5f, 0.5f, 0.55f, 0.35f);
                    layer.parameters1 = new Vector4(0, 0, 0.06f, 6);
                    layer.parameters2 = new Vector4(6, 1, 3, 2);
                    layer.parameters3 = new Vector4(0, 2, 0.35f, 1);
                    break;
                case HoPostEffect.GradientMap:
                    layer.parameters0 = new Vector4(0, 0, 1, 0);
                    break;
                case HoPostEffect.Halftone:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(1, 0, 0, 1);
                    layer.parameters1 = new Vector4(6, 45, 1, 0.15f);
                    layer.parameters2 = new Vector4(1, 1, 1, 0);
                    layer.parameters3 = new Vector4(1, 0, 3, 0);
                    layer.parameters4 = new Vector4(1, 0, 0, 0);
                    break;
                case HoPostEffect.SpeedLines:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(0.5f, 0.5f, 0.34f, 0.82f);
                    layer.parameters1 = new Vector4(88, 0.24f, 0.72f, 0.05f);
                    layer.parameters2 = new Vector4(2, 0, 0.16f, 2);
                    layer.parameters3 = new Vector4(0.55f, 0.10f, 10, 0.10f);
                    break;
                case HoPostEffect.SkyGodRays:
                    layer.parameters0 = new Vector4(1.22f, 0.99f, 181, 1.08f);
                    layer.parameters1 = new Vector4(130, 85, 234, -53);
                    layer.parameters2 = new Vector4(1.04f, 146, 3, 3);
                    layer.parameters3 = new Vector4(32, 0.36f, 0, 0.21f);
                    break;
                case HoPostEffect.EdgeLight:
                    layer.color = new Color(1, 0.82f, 0.55f, 1);
                    layer.blendMode = HoPostBlendMode.Add;
                    layer.parameters0 = new Vector4(0.45f, 2, 0.35f, 1);
                    layer.parameters1 = new Vector4(0, 1, 0, 0);
                    layer.parameters2 = new Vector4(1, 0.65f, 0.45f, 1);
                    break;
                case HoPostEffect.RTDI:
                    layer.blendMode = HoPostBlendMode.Add;
                    break;
                case HoPostEffect.RTGI:
                    layer.intensity = 0.25f;
                    layer.blendMode = HoPostBlendMode.Add;
                    break;
                case HoPostEffect.Outline:
                    layer.color = Color.black;
                    layer.parameters0 = new Vector4(0.85f, 0.85f, 0.45f, 0.11f);
                    layer.parameters1 = new Vector4(0.08f, 0.85f, 0.32f, 0.9f);
                    break;
                case HoPostEffect.DropShadow:
                    layer.color = new Color(0, 0, 0, 0.65f);
                    layer.blendMode = HoPostBlendMode.Multiply;
                    layer.parameters0 = new Vector4(0.35f, -45, 0.85f, 6);
                    layer.parameters1 = new Vector4(1, 0, 0, 1);
                    break;
                case HoPostEffect.RegionOutline:
                    layer.useMask = true;
                    layer.parameters0 = new Vector4(2, 1, 1, 2.5f);
                    layer.parameters1 = new Vector4(.1f, .25f, 1, 1);
                    break;
                case HoPostEffect.SphereFog:
                    layer.color = new Color(.6f, .7f, .8f, 1);
                    layer.parameters0 = new Vector4(0, 0, 0, 5);
                    layer.parameters1 = new Vector4(.15f, .6f, .2f, 0);
                    break;
                case HoPostEffect.DepthFog:
                    layer.parameters6.x = 1; // Eye depth, independent of desaturation.
                    layer.color = new Color(0.66f, 0.71f, 0.76f, 1);
                    layer.parameters0 = new Vector4(1, (float)HoPostFogDepthMode.Exponential, 5, 400);
                    layer.parameters1 = new Vector4(0.01f, 0.6f, 1, 0.3f);
                    layer.parameters2 = new Vector4(0.49f, 0.58f, 0.71f, 0);
                    layer.parameters3 = new Vector4((float)HoPostFogHeightMode.WindowBelow, (float)HoPostFogHeightReference.World, 0, 12);
                    layer.parameters4 = new Vector4(1, 0.5f, 0.85f, 0.88f);
                    layer.parameters5 = new Vector4(0.92f, (float)HoPostFogSkyMode.Skip, 0.4f, 0.5f);
                    break;
                case HoPostEffect.BokehZoomBlur:
                    layer.blendMode = HoPostBlendMode.Add;
                    layer.parameters0 = new Vector4(0, 10, 50, 5.6f);
                    layer.parameters1 = new Vector4(0.2f, 1, 0.25f, 1);
                    layer.parameters2 = new Vector4(0, 0, 1, 1);
                    layer.parameters3 = new Vector4(3, 1, 1, 1);
                    layer.parameters4 = new Vector4(6, 1, 0, 0);
                    layer.parameters5 = new Vector4(1, 0, 0.25f, 0);
                    break;
                case HoPostEffect.MotionBlur:
                    layer.parameters0 = new Vector4(40, 8, 32, 0); // exposure degrees, taps, full length in pixels, face protection
                    layer.parameters1 = new Vector4(.5f, .02f, 0, 0); // minimum displacement, relative depth tolerance, output Hz, preview
                    break;
                case HoPostEffect.DepthOfField:
                    layer.parameters0 = new Vector4(1, 10, 50, 5.6f);
                    layer.parameters1 = new Vector4(10, 30, 18, 1);
                    layer.parameters2 = new Vector4(5, 1, 0, 0);
                    layer.parameters3 = new Vector4(3, 1.35f, 1, 1);
                    layer.parameters6 = new Vector4(0, .25f, .5f, 0);
                    layer.parameters7 = new Vector4(1, 4, 1, 1);
                    break;
                case HoPostEffect.PostLighting:
                    layer.color = new Color(1, 0.82f, 0.55f, 1);
                    layer.blendMode = HoPostBlendMode.Screen;
                    layer.parameters0 = new Vector4(0, 0.55f, 0.18f, 0.38f);
                    layer.parameters1 = new Vector4(90, 1.15f, 0.06f, 0.55f);
                    layer.parameters2 = new Vector4(0.5f, 0.58f, 0.62f, 0.28f);
                    layer.parameters3 = new Vector4(1, 0.84f, 0.62f, 1);
                    layer.parameters4 = new Vector4(0, 0, 0, 1);
                    layer.parameters5 = new Vector4(0.35f, 0.28f, 0, 0.45f);
                    break;
                case HoPostEffect.SkyTyndall:
                    layer.color = new Color(1, 0.72f, 0.42f, 1);
                    layer.blendMode = HoPostBlendMode.Screen;
                    layer.parameters0 = new Vector4(1, 8, 1.52f, 1.15f);
                    layer.parameters1 = new Vector4(0.65f, 1, 0.70f, 2);
                    layer.parameters2 = new Vector4(0.72f, 0.45f, 1.15f, 0.75f);
                    layer.parameters3 = new Vector4(0.68f, 0, 1, 1);
                    layer.parameters4 = new Vector4(0, 1, 90, 0);
                    layer.parameters5 = new Vector4(0.06f, 1.2f, 0, 0.99f);
                    break;
                case HoPostEffect.StageGrade:
                    // Linear RGB gains, radii in image heights. New layers are neutral.
                    layer.parameters0 = new Vector4(0, 1, 1, 0);
                    layer.parameters1 = layer.parameters2 = new Vector4(1, 1, 1, 2);
                    layer.parameters3 = layer.parameters12 = new Vector4(1, 1, 1, 0);
                    layer.parameters4 = new Vector4(.25f, .65f, .45f, .6f);
                    layer.parameters5 = new Vector4(.75f, .65f, .45f, .6f);
                    layer.parameters6 = layer.parameters7 = layer.parameters8 = layer.parameters9 = new Vector4(1, 1, 1, 0);
                    layer.parameters10 = new Vector4(0, 0, .5f, 0);
                    layer.parameters11 = new Vector4(.006f, .19f, .2f, .84f);
                    layer.invertMask = true;
                    break;
                case HoPostEffect.LevelAdjustment:
                    layer.parameters0 = new Vector4(0, 1, 1, 0);
                    layer.parameters1 = new Vector4(1, 0, 0, 0);
                    layer.parameters2 = layer.parameters0;
                    layer.parameters3 = layer.parameters1;
                    break;
                case HoPostEffect.SharpenAfter:
                case HoPostEffect.SharpenBefore:
                    layer.parameters0 = new Vector4(0.2f, 0, 0, 0);
                    break;
            }

            return layer;
        }
    }
}
