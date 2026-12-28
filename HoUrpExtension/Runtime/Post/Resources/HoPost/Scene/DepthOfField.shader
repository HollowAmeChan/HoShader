Shader "Hidden/HoUrpExtension/Post/Scene/DepthOfField"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
            #pragma target 4.5
            #pragma multi_compile_local_fragment _ HO_POST_FOCUS_BAND

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/SceneDepthInputs.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/SceneMask.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/ColorBlend.hlsl"

            TEXTURE2D_FLOAT(_HoPostDofRadius);
            float _Intensity;
            float4 _LayerColor;
            float4 _LayerParams0; // x mode 0 Gaussian 1 Bokeh 2 Target Bokeh, y focus distance, z focal length, w aperture
            float4 _LayerParams1; // x gaussian start, y gaussian end, z max radius px, w high quality
            float4 _LayerParams2; // x blade count, y blade curvature, z blade rotation
            float4 _LayerParams3; // x coc gain, y foreground boost, z background boost, w coc curve
            float4 _LayerParams4; // x aperture bokeh enabled, y highlight threshold, z soft knee, w gain
            float4 _LayerParams6; // x artistic focus band, yz sharp distances in meters, w foreground extent in pixels
            float4 _LayerParams7; // xy near and far transition distances, zw near and far radius limits
            float4 _LayerParams8; // x split discs, y lens coefficient, z near magnification, w near retention
            float4 _LayerParams5; // x highlight exposure, y aperture hardness, z chromatic dispersion, w bokeh only
            float _HoSPBlurSampleStride;
            // parameters2.w is the highlight layer blend mode (shared SP/IP numbering).

            // Tap layout: golden-angle spiral, r = sqrt((i + 0.5) / N).
            // sqrt() is what makes the taps uniform per unit AREA instead of per unit radius, so the
            // disk has no inner ring gap and no empty outer ring; a golden-angle sequence keeps them
            // from lining up into spokes.
            static const int SceneLayerDofKernelLqCount = 16;
            static const float2 SceneLayerDofKernelLq[SceneLayerDofKernelLqCount] =
            {
                float2( 0.176777,  0.000000),
                float2(-0.225772,  0.206826),
                float2( 0.034558, -0.393771),
                float2( 0.284571,  0.371173),
                float2(-0.522223, -0.092374),
                float2( 0.494695, -0.314685),
                float2(-0.165466,  0.615525),
                float2(-0.315561, -0.607594),
                float2( 0.684642,  0.250030),
                float2(-0.712256,  0.294009),
                float2( 0.343354, -0.733729),
                float2( 0.253730,  0.808932),
                float2(-0.764746, -0.443186),
                float2( 0.897134, -0.197232),
                float2(-0.547507,  0.778772),
                float2(-0.126487, -0.976090)
            };

            static const int SceneLayerDofKernelHqCount = 48;
            static const float2 SceneLayerDofKernelHq[SceneLayerDofKernelHqCount] =
            {
                float2( 0.102062,  0.000000),
                float2(-0.130350,  0.119411),
                float2( 0.019952, -0.227344),
                float2( 0.164297,  0.214297),
                float2(-0.301506, -0.053332),
                float2( 0.285613, -0.181683),
                float2(-0.095532,  0.355374),
                float2(-0.182189, -0.350795),
                float2( 0.395278,  0.144355),
                float2(-0.411221,  0.169746),
                float2( 0.198236, -0.423618),
                float2( 0.146491,  0.467037),
                float2(-0.441526, -0.255873),
                float2( 0.517961, -0.113872),
                float2(-0.316103,  0.449624),
                float2(-0.073027, -0.563546),
                float2( 0.448315,  0.377841),
                float2(-0.603292,  0.024948),
                float2( 0.440055, -0.437914),
                float2(-0.029441,  0.636697),
                float2(-0.418714, -0.501759),
                float2( 0.663289,  0.089245),
                float2(-0.562003,  0.391027),
                float2( 0.153572, -0.682641),
                float2( 0.355203,  0.619877),
                float2(-0.694388, -0.221529),
                float2( 0.674510, -0.311641),
                float2(-0.292214,  0.698232),
                float2(-0.260795, -0.725077),
                float2( 0.693947,  0.364719),
                float2(-0.770801,  0.203181),
                float2( 0.438129, -0.681391),
                float2( 0.139371,  0.810962),
                float2(-0.660498, -0.511527),
                float2( 0.844897, -0.069998),
                float2(-0.584002,  0.631289),
                float2( 0.004254, -0.872008),
                float2( 0.593868,  0.654653),
                float2(-0.891769, -0.082649),
                float2( 0.722597, -0.548425),
                float2(-0.164407,  0.903726),
                float2(-0.495233, -0.786974),
                float2( 0.907502,  0.248709),
                float2(-0.846956,  0.434644),
                float2( 0.334703, -0.902805),
                float2( 0.367093,  0.901754),
                float2(-0.889424, -0.421515),
                float2( 0.950623, -0.293087)
            };

            // The centre tap is the pixel's own colour. It always participates, both because nothing
            // should be able to erase a pixel's own value and because the reach test below would
            // otherwise reject it whenever the pixel itself is in focus.
            static const float SceneLayerDofCenterWeight = 1.25;
            static const float SceneLayerDofReachMargin = 0.1;
            static const float SceneLayerDofReachMarginMinPx = 1.0;

            float ResolvePositiveDefault(float value, float fallback)
            {
                return value > 0.0001 ? value : fallback;
            }

            float ResolveGaussianCoc(float depth)
            {
                float start = max(_LayerParams1.x, 0.0);
                float end = max(_LayerParams1.y, start + 0.001);
                float gain = ResolvePositiveDefault(_LayerParams3.x, 1.0);
                float curve = max(ResolvePositiveDefault(_LayerParams3.w, 1.0), 0.25);
                float coc = saturate((depth - start) / max(end - start, 0.001) * gain);
                return pow(coc, curve);
            }

            float ResolveBokehCoc(float depth)
            {
                float focusDistance = max(_LayerParams0.y, 0.001);
                float focalLength = max(_LayerParams0.z, 1.0);
                float aperture = max(_LayerParams0.w, 0.05);
                float signedDelta = depth - focusDistance;
                float focusDelta = abs(signedDelta);
                float gain = ResolvePositiveDefault(_LayerParams3.x, 1.0);
                float foregroundBoost = ResolvePositiveDefault(_LayerParams3.y, 1.0);
                float backgroundBoost = ResolvePositiveDefault(_LayerParams3.z, 1.0);
                float sideBoost = signedDelta < 0.0 ? foregroundBoost : backgroundBoost;
                float curve = max(ResolvePositiveDefault(_LayerParams3.w, 1.0), 0.25);
                float lensScale = focalLength / aperture;
                float coc = focusDelta / max(focusDistance, 0.001) * lensScale * 0.014 * gain * sideBoost;
                return pow(saturate(coc), curve);
            }

            // Signed CoC: negative = nearer than the focus plane (foreground), positive = farther
            // (background). Gaussian mode has no focus plane, so it only ever produces a far side.
            float ResolveSignedCoc(float depth)
            {
                int mode = (int)round(_LayerParams0.x);
                if (mode < 1)
                {
                    return ResolveGaussianCoc(depth);
                }

                float signedDelta = depth - max(_LayerParams0.y, 0.001);
                #if defined(HO_POST_FOCUS_BAND)
                    if (_LayerParams8.x > .5 && _LayerParams8.y > 0 && _LayerParams4.x <= .5)
                    {
                        float lens = _LayerParams8.y * signedDelta / max(depth, .00001);
                        return saturate(lens) - saturate(-lens * max(0, _LayerParams8.z));
                    }
                    bool nearSide = signedDelta < 0;
                    float clearDistance = nearSide ? _LayerParams6.y : _LayerParams6.z;
                    float transition = nearSide ? _LayerParams7.x : _LayerParams7.y;
                    float limit = nearSide ? _LayerParams7.z : _LayerParams7.w;
                    float beyond = max(0, abs(signedDelta) - max(clearDistance, 0));
                    float t = saturate(beyond / max(transition, .001));
                    return sign(signedDelta) * saturate(limit) * pow(t, clamp(_LayerParams3.w, .25, 4));
                #else
                    return sign(signedDelta) * ResolveBokehCoc(depth);
                #endif
            }

            float2 ResolveBokehOffset(float2 direction)
            {
                int mode = (int)round(_LayerParams0.x);
                if (mode < 1)
                {
                    return direction;
                }

                float bladeCount = clamp(round(_LayerParams2.x), 3.0, 9.0);
                float curvature = saturate(_LayerParams2.y);
                float rotation = radians(_LayerParams2.z);
                float angle = atan2(direction.y, direction.x) + rotation;
                float sector = 6.2831853 / bladeCount;
                float bladeAngle = abs(frac(angle / sector + 0.5) * 2.0 - 1.0);
                float polygon = lerp(0.72, 1.0, curvature + (1.0 - curvature) * bladeAngle);
                return direction * polygon;
            }

            float RadiusAt(float2 uv, float maxRadiusPx)
            {
                float coc = ResolveSignedCoc(HoPostSceneVisualEyeDepth(uv));
                #if defined(HO_POST_FOCUS_BAND)
                    return coc * maxRadiusPx;
                #else
                    return abs(coc) * maxRadiusPx;
                #endif
            }

            float Radius(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // The disc gather needs signed radii even for physical lenses.
                // The conventional gather recovers its unsigned footprint below.
                if (_LayerParams8.x > .5 && _LayerParams0.x >= .5 && _LayerParams4.x <= .5)
                    return ResolveSignedCoc(HoPostSceneVisualEyeDepth(input.texcoord));
                return RadiusAt(input.texcoord, 1);
            }

            // Match depth/outline coverage to ALL four contributors of the color's bilinear footprint.
            // Testing one point depth and then sampling bilinear color leaks focused outlines into
            // background taps even when every input texture is correct. Keep this contract in the
            // GPU regression tests; a 5% halo threshold previously hid the remaining 2-4% bleed.
            half4 SampleWeightedFootprint(float2 sampleUv, float distancePx, float maxRadiusPx,
                float marginPx, bool precomputed, out float footprintWeight)
            {
                float2 pixel = sampleUv * _BlitTexture_TexelSize.zw - 0.5;
                float2 origin = (floor(pixel) + 0.5) * _BlitTexture_TexelSize.xy;
                float2 blend = frac(pixel);
                float2 uv00 = origin;
                float2 uv10 = origin + float2(_BlitTexture_TexelSize.x, 0);
                float2 uv01 = origin + float2(0, _BlitTexture_TexelSize.y);
                float2 uv11 = origin + _BlitTexture_TexelSize.xy;
                float4 radii;
                // Near an integer pixel boundary tiny UV round-off can change which
                // four texels contribute. Keep the original point-depth evaluation
                // in that interval, accounting for float precision at larger sizes.
                float2 guard = max(0.0002, _BlitTexture_TexelSize.zw * 2.4e-7);
                [branch] if (precomputed && all(abs(blend - 0.5) < 0.5 - guard))
                {
                    // Gather at the middle of the same four texels, even on a border.
                    // A gather at sampleUv can round across the footprint boundary.
                    float2 center = (floor(pixel) + 1.0) * _BlitTexture_TexelSize.xy;
                    radii = _HoPostDofRadius.GatherRed(sampler_PointClamp, center).wzxy * maxRadiusPx;
                    #if !defined(HO_POST_FOCUS_BAND)
                        radii = abs(radii);
                    #endif
                }
                else
                {
                    radii = float4(RadiusAt(uv00, maxRadiusPx), RadiusAt(uv10, maxRadiusPx),
                                   RadiusAt(uv01, maxRadiusPx), RadiusAt(uv11, maxRadiusPx));
                }
                // The soft margin cannot give a focused outline a nonzero blur footprint.
                float4 reach = saturate((radii - distancePx + marginPx) / marginPx);
                reach *= float4(radii > 0.0001);
                float4 area = float4((1-blend.x)*(1-blend.y), blend.x*(1-blend.y),
                    (1-blend.x)*blend.y, blend.x*blend.y);
                float4 weights = area * reach;
                footprintWeight = dot(weights, 1.0);
                if (footprintWeight <= 0.0001)
                {
                    footprintWeight = 0;
                    return 0;
                }

                // Uniform depth regions retain hardware bilinear color filtering (one color fetch).
                if (all(reach == reach.x))
                    return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, sampleUv, 0.0) * reach.x;

                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv00, 0.0) * weights.x
                    + SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv10, 0.0) * weights.y
                    + SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv01, 0.0) * weights.z
                    + SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv11, 0.0) * weights.w;
            }

            // Gather with CoC-consistent weights.
            //
            // A tap may only fill the part of the blur circle its OWN CoC can cover: if the tap is
            // sharper than the distance it sits at, letting it in is what smears an in-focus subject
            // over an out-of-focus background (and vice versa). The margin keeps that cut-off from
            // being a hard edge in the weighting.
            bool HasApertureBokeh()
            {
                return _LayerParams0.x >= 1.0 && _LayerParams4.x > 0.5;
            }

            float3 PrefilterBokeh(float3 weightedColor, float weight)
            {
                if (weight <= 0.0001) return 0.0;
                float3 color = max(weightedColor / weight * max(_LayerParams5.x, 0.0), 0.0);
                float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
                float threshold = max(_LayerParams4.y, 0.0);
                float knee = max(_LayerParams4.z, 0.0);
                float highlight = knee <= 0.0001 ? step(threshold, luma)
                    : smoothstep(max(threshold - knee, 0.0), threshold + knee, luma);
                return color * highlight * weight;
            }

            // Use the SAME reach-tested footprints as the blur. Focused colors must never become
            // a separate full-screen highlight signal that can leak across the depth boundary.
            float3 SampleBokehFootprint(float2 uv, float2 offsetPx, float maxRadiusPx, float marginPx,
                half4 color, float weight, bool precomputed)
            {
                float3 bokeh = PrefilterBokeh(color.rgb, weight);
                float dispersion = saturate(_LayerParams5.z);
                if (dispersion <= 0.0001) return bokeh;
                float2 shiftPx = offsetPx * dispersion * 0.08;
                float redWeight, blueWeight;
                half4 red = SampleWeightedFootprint(uv - shiftPx * _BlitTexture_TexelSize.xy,
                    length(offsetPx - shiftPx), maxRadiusPx, marginPx, precomputed, redWeight);
                half4 blue = SampleWeightedFootprint(uv + shiftPx * _BlitTexture_TexelSize.xy,
                    length(offsetPx + shiftPx), maxRadiusPx, marginPx, precomputed, blueWeight);
                return float3(PrefilterBokeh(red.rgb, redWeight).r, bokeh.g, PrefilterBokeh(blue.rgb, blueWeight).b);
            }

            half4 SampleBlur(float2 uv, float radiusPx, float maxRadiusPx, float marginPx, bool precomputed, out float3 bokeh)
            {
                float2 texel = _BlitTexture_TexelSize.xy;
                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0.0) * SceneLayerDofCenterWeight;
                float weight = SceneLayerDofCenterWeight;
                float highQuality = step(0.5, _LayerParams1.w);
                int sampleStride = clamp((int)round(_HoSPBlurSampleStride), 1, 4);
                bool apertureBokeh = HasApertureBokeh();
                bokeh = apertureBokeh ? PrefilterBokeh(color.rgb, weight) : 0.0;
                float bokehWeight = SceneLayerDofCenterWeight;

                #define ADD_DOF_SAMPLE(dir, scale) \
                    { \
                        float2 offsetPx = ResolveBokehOffset(dir) * radiusPx; \
                        float2 sampleUv = uv + offsetPx * texel; \
                        float distPx = length(offsetPx); \
                        float tapWeight; \
                        half4 tapColor = SampleWeightedFootprint(sampleUv, distPx, maxRadiusPx, marginPx, precomputed, tapWeight); \
                        if (scale != 1.0) { tapColor *= scale; tapWeight *= scale; } \
                        color += tapColor; \
                        weight += tapWeight; \
                        if (apertureBokeh) \
                        { \
                            float apertureWeight = 1.0 - smoothstep(lerp(0.72, 0.98, saturate(_LayerParams5.y)), 1.0, length(dir)); \
                            bokeh += SampleBokehFootprint(sampleUv, offsetPx, maxRadiusPx, marginPx, tapColor, tapWeight, precomputed) * apertureWeight; \
                            bokehWeight += tapWeight * apertureWeight; \
                        } \
                    }

                if (sampleStride == 1)
                {
                    if (highQuality > 0.5)
                    {
                        [loop]
                        for (int i = 0; i < SceneLayerDofKernelHqCount; i++)
                        {
                            ADD_DOF_SAMPLE(SceneLayerDofKernelHq[i], 1.0)
                        }
                    }
                    else
                    {
                        [loop]
                        for (int i = 0; i < SceneLayerDofKernelLqCount; i++)
                        {
                            ADD_DOF_SAMPLE(SceneLayerDofKernelLq[i], 1.0)
                        }
                    }
                }
                else if (highQuality > 0.5)
                {
                    int tapCount = (int)((uint)(SceneLayerDofKernelHqCount + sampleStride - 1) / (uint)sampleStride);
                    float sampleWeightScale = (float)SceneLayerDofKernelHqCount / tapCount;
                    [loop]
                    for (int tap = 0; tap < tapCount; tap++)
                    {
                        int i = tapCount <= 1 ? SceneLayerDofKernelHqCount - 1 :
                            (int)round(tap * (SceneLayerDofKernelHqCount - 1.0) / (tapCount - 1));
                        ADD_DOF_SAMPLE(SceneLayerDofKernelHq[i], sampleWeightScale)
                    }
                }
                else
                {
                    int tapCount = (int)((uint)(SceneLayerDofKernelLqCount + sampleStride - 1) / (uint)sampleStride);
                    float sampleWeightScale = (float)SceneLayerDofKernelLqCount / tapCount;
                    [loop]
                    for (int tap = 0; tap < tapCount; tap++)
                    {
                        int i = tapCount <= 1 ? SceneLayerDofKernelLqCount - 1 :
                            (int)round(tap * (SceneLayerDofKernelLqCount - 1.0) / (tapCount - 1));
                        ADD_DOF_SAMPLE(SceneLayerDofKernelLq[i], sampleWeightScale)
                    }
                }

                #undef ADD_DOF_SAMPLE
                bokeh /= max(bokehWeight, 0.0001);
                return color / max(weight, 0.0001);
            }

            #if defined(HO_POST_FOCUS_BAND)
            // Small, optional occlusion footprint. Only samples in front of the
            // sharp band can cover a more distant pixel. Never extend a far tap
            // over a focused outline. Fetch color only when a near footprint hits.
            float3 ExtendForeground(float3 background, float2 uv, float maxRadius, float amount, bool precomputed)
            {
                float extent = min(clamp(_LayerParams6.w, 0, 4), maxRadius * saturate(_LayerParams7.z));
                if (extent <= 0 || amount <= 0) return background;
                int limit = (int)ceil(extent);
                float3 sum = 0;
                float covered = 0, area = 1;
                [loop] for (int y = -limit; y <= limit; ++y)
                {
                    [loop] for (int x = -limit; x <= limit; ++x)
                    {
                        float2 delta = float2(x, y);
                        float distancePx = length(delta);
                        float weight = saturate(extent + 1 - distancePx);
                        if (weight <= 0 || distancePx < .5) continue;
                        area += weight;
                        float2 tap = uv + delta * _BlitTexture_TexelSize.xy;
                        float coc = precomputed ? SAMPLE_TEXTURE2D_LOD(_HoPostDofRadius, sampler_PointClamp, tap, 0).r
                                                : ResolveSignedCoc(HoPostSceneVisualEyeDepth(tap));
                        float reach = saturate(-coc * maxRadius + 1 - distancePx);
                        [branch] if (reach > 0)
                        {
                            covered += weight * reach;
                            sum += weight * reach * SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, tap, 0).rgb;
                        }
                    }
                }
                return background + (sum - covered * background) * (amount / area);
            }
            #endif

            half4 DepthOfField(Varyings input, bool precomputed)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0.0);
                half4 outputColor = source;
                if (HoPostSceneShouldOutputMaskDebug())
                {
                    outputColor = HoPostSceneMaskDebugColor(uv, false, source.a);
                }
                else if (HoPostSceneHasVisualDepth())
                {
                    float depth = HoPostSceneVisualEyeDepth(uv);
                    float coc = ResolveSignedCoc(depth);
                    float maxRadiusPx = max(_LayerParams1.z, 0.0);
                    float radiusPx = abs(coc) * maxRadiusPx;
                    // The blur strength lives in radiusPx: a pixel with a small CoC gets a small
                    // disk, which is what a lens does. _Intensity only fades the whole layer, so it
                    // must not scale with the CoC as well - doing that kept partially defocused
                    // pixels mostly sharp and turned them into a ghost of the sharp image.
                    float amount = saturate(_Intensity) * HoPostSceneResolveLayerMask(uv);
                    bool bokehOnly = HasApertureBokeh() && _LayerParams5.w > 0.5;
                    if (radiusPx <= 0.0001 || amount <= 0.0001)
                    {
                        if (bokehOnly) outputColor.rgb = 0;
                    }
                    else
                    {
                        float marginPx = max(radiusPx * SceneLayerDofReachMargin, SceneLayerDofReachMarginMinPx);
                        float3 bokeh;
                        // A negative scale selects only near contributors in both the
                        // direct and signed R32 paths, including dispersed highlights.
                        float signedLimit = maxRadiusPx;
                        #if defined(HO_POST_FOCUS_BAND)
                            if (coc < 0) signedLimit = -maxRadiusPx;
                        #endif
                        half4 blurred = SampleBlur(uv, radiusPx, signedLimit, marginPx, precomputed, bokeh);
                        float3 result = lerp(source.rgb, blurred.rgb, amount);
                        if (HasApertureBokeh())
                        {
                            bokeh *= max(_LayerParams4.w, 0.0) * _LayerColor.rgb;
                            result = bokehOnly ? bokeh * amount
                                : lerp(result, ApplyLayerBlendHdr(result, bokeh, _LayerParams2.w), amount);
                        }
                        outputColor.rgb = result;
                    }
                    #if defined(HO_POST_FOCUS_BAND)
                        [branch] if (coc >= 0 && !bokehOnly && _LayerParams6.w > 0)
                            outputColor.rgb = ExtendForeground(outputColor.rgb, uv, maxRadiusPx, amount, precomputed);
                    #endif
                }
                return outputColor;
            }

            half4 Frag(Varyings input) : SV_Target { return DepthOfField(input, false); }
            half4 Filter(Varyings input) : SV_Target { return DepthOfField(input, true); }
            #include "Packages/com.hoshader.urp-extension/Runtime/Post/ShaderLibrary/DiscDepthOfField.hlsl"
        ENDHLSL

        Pass
        {
            Name "SceneLayer Depth Of Field"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Radius"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Radius
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Filter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Filter
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Disc Prefilter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment HoDiscPrepare
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Disc Gather"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment HoDiscGather
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Disc Highlights"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment HoDiscHighlights
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Disc Resolve"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment HoDiscPolish
            ENDHLSL
        }
        Pass
        {
            Name "Ho Post DoF Disc Compose"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment HoDiscComposite
            ENDHLSL
        }
    }
}
