Shader "Hidden/HoUrpExtension/Characters/Composite"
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

        Pass
        {
            Name "HoCharacter Composite"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            // 语义只经 AC 查询：这里不再自己声明/解码 OB 的身份池与部件表。
            #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Queries/Shaders/HoACQuery.hlsl"

            float4 _HoCharacterEyeRevealParams; // x strength, y feather px, z dilation px, w depth bias
            float4 _HoCharacterEyeAngleParams; // x strength, y yaw range deg, z pitch range deg, w softness deg
            float4 _HoCharacterHairShadowParams; // x opacity, y distance/height, z angle deg, w softness/height
            float4 _HoCharacterHairShadowParams1; // x spread/height, y blend mode, z use reveal area, w main light influence
            float4 _HoCharacterHairShadowParams2; // xyz legacy strength/depth/min, w reference world height (0 = legacy)
            float4 _HoCharacterHairShadowColor;
            float _HoCharacterActorKeysEnabled;
            float4 _HoCharacterActorKeys[256]; // indexed by AC scope, w valid
            float4 _HoCharacterHairShadowLightDirection; // xyz surface-to-main-light, w valid
            float4 _HoCharacterFaceHairDiffuseParams; // x strength, y radius px, z depth tolerance, w blend mode
            float4 _HoCharacterFaceHairDiffuseLevels; // x black, y white, z inverse range
            float4 _HoCharacterFaceHairDiffuseTintColor;
            float4 _HoCharacterFaceHairDiffuseOptions; // x final enabled, y textures ready, z depth uses color alpha
            float4 _HoCharacterSubjectOutlineParams; // x strength, y radius px, z rotation rad, w flow rad/sec
            float4 _HoCharacterSubjectOutlineLevels; // x black, y white, z inverse range
            float4 _HoCharacterSubjectOutlineColor;
            float4 _HoCharacterSubjectOutlineFogColor;
            float4 _HoCharacterSubjectOutlineFogParams; // x hue shift turns, y saturation, z value, w softness exponent
            float4 _HoCharacterSubjectOutlineHeightFadeParams; // x mode, y ground world y, z fade start distance, w inverse fade distance
            float4 _HoCharacterSubjectOutlineOptions; // x final enabled, y textures ready, z fill mode, w height fade hardness
            float4 _HoCharacterEnhancedOutlineParams; // x strength, y radius px
            float4 _HoCharacterEnhancedOutlineFogColor;
            float4 _HoCharacterEnhancedOutlineFogParams; // x hue shift turns, y saturation, z value, w softness exponent
            float4 _HoCharacterEnhancedOutlineHeightFadeParams; // x mode, y ground world y, z fade start distance, w inverse fade distance
            float4 _HoCharacterEnhancedOutlineOptions; // x final enabled, y textures ready, z source channel, w height fade hardness
            float4 _HoCharacterOutlineHeightPlane0; // xy UV slopes, z world Y at UV origin
            float4 _HoCharacterOutlineHeightPlane1;
            float4 _HoCharacterOptions; // x eye enabled, y shadow enabled, z same character only, w debug mode
            #include "Packages/com.hoshader.urp-extension/Runtime/Characters/Effects/Shaders/HoCharacterComposition.hlsl"

            float4 _HoExtCharacterScreenTexelSize; // xy = 1/宽高（语义平面 / 眼捕获 / 几何都是同一个渲染分辨率）
            TEXTURE2D_X(_HoGeometryBufferNormalDepthTexture);
            // 角色语义位平面（OB 身份池 + 覆盖率打包，见 HoCharacterObjectSemantic.shader）：
            // 一位一个通道，值是**该位在这一点上的覆盖率之和** —— 已经是 MSAA 抗锯齿过的连续场，
            // 原位接收面保持点采样。位移投影只插值已解码的前发覆盖率，不插值身份或语义 ID。
            TEXTURE2D_X(_HoExtCharacterObjectSemantic0_3Texture);
            TEXTURE2D_X(_HoExtCharacterObjectSemantic4_7Texture);
            TEXTURE2D_X(_HoExtCharacterEyeColorTexture);
            TEXTURE2D_X(_HoExtCharacterEyeDataTexture);
            #include "Packages/com.hoshader.urp-extension/Runtime/Characters/Effects/Shaders/HoCharacterReferenceFrame.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Characters/Effects/Shaders/HoCharacterHairShadow.hlsl"
            TEXTURE2D_X(_HoExtCharacterFaceHairDiffuseSourceColorTexture);
            TEXTURE2D_X(_HoExtCharacterFaceHairDiffuseColorTexture);
            TEXTURE2D_X(_HoExtCharacterFaceHairDiffuseDepthTexture);
            TEXTURE2D_X_FLOAT(_HoExtCharacterSubjectOutlineSourceTexture);
            TEXTURE2D_X_FLOAT(_HoExtCharacterSubjectOutlineTexture);
            TEXTURE2D_X_FLOAT(_HoExtCharacterEnhancedOutlineSourceTexture);
            TEXTURE2D_X_FLOAT(_HoExtCharacterEnhancedOutlineTexture);

            float2 ScreenTexelSize()
            {
                return _HoExtCharacterScreenTexelSize.xy;
            }

            /// <summary>两个**字节值**（0..255）是不是同一个角色；容差半个字节。</summary>
            float SameCharacter(float a, float b)
            {
                float same = 1.0 - step(0.5 + 0.00001, abs(a - b));
                return lerp(1.0, same, saturate(_HoCharacterOptions.z));
            }

            // 语义位只有一个来源：OB 身份池打包出来的位平面（通道布局见 HoCharacterObjectSemantic.shader）。
            // channel: 0 = FrontHair（前发）, 1 = Face（脸）, 2 = EyeRevealArea（眼透区）。
            float SampleSemanticBit(float2 uv, int channel)
            {
                if (channel == 2)
                {
                    return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterObjectSemantic4_7Texture, sampler_PointClamp, uv, 0.0).r;
                }

                float4 bits = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterObjectSemantic0_3Texture, sampler_PointClamp, uv, 0.0);
                return channel == 0 ? bits.b : bits.g;
            }

            float SampleFrontHairCoverage(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterObjectSemantic0_3Texture, sampler_LinearClamp, uv, 0).b;
            }

            float SampleHairShadowSpread(float2 uv, float radiusPx)
            {
                float mask = SampleFrontHairCoverage(uv);
                if (radiusPx <= 0.0001) return mask;
                float2 texel = ScreenTexelSize() * radiusPx;
                mask = max(mask, SampleFrontHairCoverage(uv + float2( texel.x, 0.0)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2(-texel.x, 0.0)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2(0.0,  texel.y)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2(0.0, -texel.y)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2( texel.x,  texel.y)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2(-texel.x,  texel.y)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2( texel.x, -texel.y)));
                mask = max(mask, SampleFrontHairCoverage(uv + float2(-texel.x, -texel.y)));
                return mask;
            }

            float SampleHairShadowBlur(float2 uv, float softnessPx, float spreadPx)
            {
                float shadow = 0;
                [branch] if (softnessPx <= 0.0001)
                    shadow = SampleHairShadowSpread(uv, spreadPx);
                else
                {
                    // Keep the center tap. Fractional outer rows/columns enter with
                    // zero weight, so varying the radius never shifts the grid by half a texel.
                    // For larger footprints widen the spacing within the 7x7 budget.
                    float radius = min(softnessPx, 3.0);
                    int extent = (int)ceil(radius);
                    float side = 2.0 * radius + 1.0;
                    float2 tapStep = ScreenTexelSize() * ((2.0 * softnessPx + 1.0) / side);
                    float sum = 0.0;
                    [loop]
                    for (int y = -extent; y <= extent; y++)
                    {
                        float wy = saturate(1.0 + radius - abs((float)y));
                        [loop]
                        for (int x = -extent; x <= extent; x++)
                        {
                            float wx = saturate(1.0 + radius - abs((float)x));
                            sum += wx * wy * SampleHairShadowSpread(uv + tapStep * float2(x, y), spreadPx);
                        }
                    }

                    shadow = saturate(sum / (side * side));
                }
                return shadow;
            }

            float SampleSemanticEdge(float2 uv, int channel)
            {
                return SampleSemanticBit(uv, channel);
            }

            float SampleRevealArea(float2 uv)
            {
                return lerp(1.0, SampleSemanticEdge(uv, 2), saturate(_HoCharacterHairShadowParams1.z));
            }

            float SampleEyeAlphaRaw(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEyeDataTexture, sampler_PointClamp, uv, 0.0).r;
            }

            float SampleDilatedEyeAlpha(float2 uv, float radiusPx)
            {
                float alpha = SampleEyeAlphaRaw(uv);
                if (radiusPx <= 0.0001)
                {
                    return alpha;
                }

                float2 texel = ScreenTexelSize() * radiusPx;
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2( texel.x, 0.0)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2(-texel.x, 0.0)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2(0.0,  texel.y)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2(0.0, -texel.y)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2( texel.x,  texel.y)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2(-texel.x,  texel.y)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2( texel.x, -texel.y)));
                alpha = max(alpha, SampleEyeAlphaRaw(uv + float2(-texel.x, -texel.y)));
                return alpha;
            }

            float SampleEyeAlpha(float2 uv)
            {
                float dilationPx = max(_HoCharacterEyeRevealParams.z, 0.0);
                float featherPx = max(_HoCharacterEyeRevealParams.y, 0.0);
                float alpha = SampleDilatedEyeAlpha(uv, dilationPx);
                if (featherPx <= 0.0001)
                {
                    return alpha;
                }

                float2 texel = ScreenTexelSize() * featherPx;
                float sum = alpha * 0.24;
                sum += SampleDilatedEyeAlpha(uv + float2( texel.x, 0.0), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2(-texel.x, 0.0), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2(0.0,  texel.y), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2(0.0, -texel.y), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2( texel.x,  texel.y), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2(-texel.x,  texel.y), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2( texel.x, -texel.y), dilationPx) * 0.095;
                sum += SampleDilatedEyeAlpha(uv + float2(-texel.x, -texel.y), dilationPx) * 0.095;
                return saturate(sum);
            }

            /// <summary>本像素所属角色的**组字节**（0..255）：AC 查询身份池层 0 的组字节。</summary>
            float ResolveObjectBufferGroupId(float2 uv)
            {
                return HoAC_Layer0Group(uv);
            }

            float ResolveEyeRevealMask(float2 uv)
            {
                if (_HoCharacterOptions.x <= 0.5)
                {
                    return 0.0;
                }

                float4 normalDepth = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferNormalDepthTexture, sampler_PointClamp, uv, 0.0);
                float4 eyeData = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEyeDataTexture, sampler_PointClamp, uv, 0.0);
                float frontHair = SampleSemanticEdge(uv, 0);
                float eyeAlpha = SampleEyeAlpha(uv);
                float revealArea = SampleRevealArea(uv);
                float hairDepth = normalDepth.a;
                float rawEyeAlpha = max(eyeData.r, 0.0001);
                float eyeDepth = eyeData.g / rawEyeAlpha;
                // 眼睛捕获里写的是**同一个 OB 组字节**（CaptureCommon 从 RSUV 解出，存成 x/255），
                // 与 ResolveObjectBufferGroupId 同一套编号，乘回 255 就能直接比。
                float eyeCharacterId = eyeData.b / rawEyeAlpha * 255.0;
                float depthBias = max(_HoCharacterEyeRevealParams.w, 0.0);
                float hairInFront = step(0.0001, eyeDepth) * step(hairDepth, eyeDepth + depthBias);
                float same = SameCharacter(ResolveObjectBufferGroupId(uv), eyeCharacterId);
                return saturate(frontHair * eyeAlpha * revealArea * hairInFront * same * _HoCharacterEyeRevealParams.x);
            }

            float ResolveEyeAngleFactor(float2 uv)
            {
                float strength = saturate(_HoCharacterEyeAngleParams.x);
                if (strength <= 0.0001)
                {
                    return 1.0;
                }

                // 消费者以获胜 Renderer 的完整身份关联 GD；相机仅作为本次消费参数。
                uint identity = HoAC_Layer0Identity(uv);
                float2 yawPitch = HoCharacterObjectViewAngles(identity, _HoCharacterObserverPosition.xyz);
                // 某轴 range 为 0 表示该轴不参与衰减。
                float2 activeAxis = step(0.001, abs(_HoCharacterEyeAngleParams.yz));
                float2 range = max(abs(_HoCharacterEyeAngleParams.yz), 0.0001);
                float2 normalizedAngle = abs(yawPitch) / range;
                float2 softness = max(abs(_HoCharacterEyeAngleParams.w), 0.0001) / range;
                // 超出范围的轴直接衰减到 0（视锥外眼透完全关闭），柔化带位于范围边缘内侧。
                float2 axisFactor = 1.0 - smoothstep(max(float2(0.0, 0.0), float2(1.0, 1.0) - softness), float2(1.0, 1.0), normalizedAngle);
                axisFactor = lerp(float2(1.0, 1.0), axisFactor, activeAxis);
                // 视锥内 = 1（白），视锥外 = 0（黑）；柔化为 0 时是硬边二元。
                return lerp(1.0, axisFactor.x * axisFactor.y, strength);
            }

            float ResolveLegacyHairShadowDistanceScale(float2 uv)
            {
                float strength = saturate(_HoCharacterHairShadowParams2.x);
                float referenceDepth = max(_HoCharacterHairShadowParams2.y, 0.0);
                if (strength <= 0.0001 || referenceDepth <= 0.0001)
                {
                    return 1.0;
                }

                float receiverDepth = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferNormalDepthTexture, sampler_PointClamp, uv, 0.0).a;
                float hasDepth = step(0.0001, receiverDepth);
                float minScale = saturate(_HoCharacterHairShadowParams2.z);
                float perspectiveScale = clamp(referenceDepth / max(receiverDepth, 0.0001), minScale, 1.0);
                float scale = lerp(1.0, perspectiveScale, hasDepth * strength);
                return lerp(scale, 1.0, unity_OrthoParams.w);
            }

            // A camera-facing vertical world unit at the head spans |P11| / (2 * clip.w)
            // of the image. clip.w is eye depth in perspective and 1 in orthographic views.
            float ResolveHairShadowHeadScale(float2 uv, float headClipW)
            {
                float4x4 projection = UNITY_MATRIX_P;
                [branch] if (headClipW <= 0.0001)
                {
                    // Unbound receivers use their own GB depth, never another actor's frame.
                    float depth = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferNormalDepthTexture, sampler_PointClamp, uv, 0.0).a;
                    headClipW = projection._m33 - projection._m32 * depth;
                }
                if (headClipW <= 0.0001) return 1.0;
                float scale = _HoCharacterHairShadowParams2.w * abs(projection._m11) * 0.5 / headClipW;
                return isfinite(scale) && scale > 0.0 ? scale : 1.0;
            }

            float2 ResolveHairShadowDirection(float2 uv, out float appliedInfluence, out float headClipW)
            {
                float angleRadians = radians(_HoCharacterHairShadowParams.z);
                float2 manual = float2(cos(angleRadians), sin(angleRadians));
                appliedInfluence = 0.0;
                headClipW = 0.0;
                if (_HoCharacterOptions.y <= 0.5 && _HoCharacterOptions.w != 22 && _HoCharacterOptions.w != 255)
                    return manual;
                bool followLight = _HoCharacterHairShadowParams1.w > 0.0001 && _HoCharacterHairShadowLightDirection.w > 0.5;
                bool followSize = _HoCharacterHairShadowParams2.w > 0.0 && _HoCharacterOptions.y > 0.5;
                bool actorKeys = _HoCharacterActorKeysEnabled > 0.5;
                [branch] if (!actorKeys && !followLight && !followSize) return manual;

                uint peer;
                uint identity = HoAC_Layer0Identity(uv, peer);
                float4 light = _HoCharacterHairShadowLightDirection;
                float influence = _HoCharacterHairShadowParams1.w;
                bool actorKey = false;
                [branch] if (actorKeys && identity != 0u)
                {
                    float4 key = _HoCharacterActorKeys[HoAC_SurfaceScope(identity)];
                    if (key.w > 0.5)
                    {
                        light = key;
                        influence = 1.0;
                        actorKey = true;
                        followLight = true;
                    }
                }
                bool primaryBound = HoCharacterIdentityFrameValid(identity);
                // Glasses and the face can share an MSAA pixel. A same-actor peer
                // can supply head depth, but must not change the authored light direction.
                if (!primaryBound)
                {
                    if (followSize && HoCharacterIdentityFrameValid(peer))
                    {
                        HoCharacterObjectFrame sizeFrame = _HoCharacterReferenceFrames[_HoCharacterIdentityFrameSlots[peer]];
                        headClipW = mul(UNITY_MATRIX_VP, float4(sizeFrame.originValid.xyz, 1.0)).w;
                    }
                    if (!actorKey) return manual;
                    // No authored head frame. Project the actor key onto the camera plane.
                    float3 viewLight = mul((float3x3)UNITY_MATRIX_V, light.xyz);
                    float2 projected = -viewLight.xy * sign(float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11));
                    #if UNITY_UV_STARTS_AT_TOP
                        projected.y = -projected.y;
                    #endif
                    float len = length(projected);
                    appliedInfluence = smoothstep(0.0, 0.5, viewLight.z) * smoothstep(0.0, 0.35, len);
                    return projected * (appliedInfluence / max(len, 0.0001));
                }
                HoCharacterObjectFrame frame = _HoCharacterReferenceFrames[_HoCharacterIdentityFrameSlots[identity]];
                if (followSize) headClipW = mul(UNITY_MATRIX_VP, float4(frame.originValid.xyz, 1.0)).w;
                if (!followLight) return manual;
                return HoCharacterResolveHairShadowDirection(
                    frame, light, UNITY_MATRIX_VP, _HoExtCharacterScreenTexelSize.zw,
                    angleRadians, influence, appliedInfluence);
            }

            float ResolveHairShadowMask(float2 uv, float revealMask, float2 direction, float headClipW)
            {
                if (_HoCharacterOptions.y <= 0.5)
                {
                    return 0.0;
                }

                float receiver = saturate(SampleSemanticEdge(uv, 1) + revealMask);
                [branch] if (receiver <= 0.0) return 0.0;

                // Correct the entire footprint once. The legacy receiver attenuation
                // and minimum distance are intentionally bypassed for head-relative sizing.
                float kernelScale = 1.0;
                float distanceScale;
                [branch] if (_HoCharacterHairShadowParams2.w > 0.0)
                {
                    kernelScale = ResolveHairShadowHeadScale(uv, headClipW);
                    distanceScale = kernelScale;
                }
                else distanceScale = ResolveLegacyHairShadowDistanceScale(uv);

                // Both axes use the height of this camera's semantic capture. Preserve
                // the direction in square pixels, including portrait and downsampled views.
                float height = _HoExtCharacterScreenTexelSize.w;
                float distanceRatio = max(_HoCharacterHairShadowParams.y, 0.0) * distanceScale;
                float2 offset = direction * distanceRatio * float2(height * ScreenTexelSize().x, 1.0);
                float2 shiftedUv = uv - offset;

                float spreadPx = max(_HoCharacterHairShadowParams1.x, 0.0) * height * kernelScale;
                float softnessPx = max(_HoCharacterHairShadowParams.w, 0.0) * height * kernelScale;
                float shiftedHair = SampleHairShadowBlur(shiftedUv, softnessPx, spreadPx);

                // 同源判定：当前像素与移位像素的**组字节**（OB 身份池层 0）相同才算同一个角色。
                float same = SameCharacter(ResolveObjectBufferGroupId(uv), ResolveObjectBufferGroupId(shiftedUv));
                return saturate(shiftedHair * receiver * same);
            }

            float RemapFaceHairDiffuseMask(float value)
            {
                float blackPoint = saturate(_HoCharacterFaceHairDiffuseLevels.x);
                float invRange = max(_HoCharacterFaceHairDiffuseLevels.z, 0.0001);
                float mask = saturate((value - blackPoint) * invRange);
                return mask * mask * (3.0 - 2.0 * mask);
            }

            float ResolveFaceHairDiffuseMask(float2 uv)
            {
                if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                {
                    return 0.0;
                }

                float frontHair = SampleSemanticEdge(uv, 0);
                float4 blurredColor = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseColorTexture, sampler_LinearClamp, uv, 0.0);
                float blurMask = saturate(blurredColor.a);
                float levelsMask = RemapFaceHairDiffuseMask(blurMask);
                if (levelsMask <= 0.0001)
                {
                    return 0.0;
                }

                float4 normalDepth = SAMPLE_TEXTURE2D_X_LOD(_HoGeometryBufferNormalDepthTexture, sampler_PointClamp, uv, 0.0);
                float4 blurredDepth = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseDepthTexture, sampler_LinearClamp, uv, 0.0);
                float rawDepthMask = max(_HoCharacterFaceHairDiffuseOptions.z > 0.5 ? blurredColor.a : blurredDepth.a, 0.0001);
                float faceDepth = blurredDepth.r / rawDepthMask;
                float hairDepth = normalDepth.a;
                float depthTolerance = max(_HoCharacterFaceHairDiffuseParams.z, 0.0001);
                float depthDelta = hairDepth - faceDepth;
                float depthGate = step(0.0001, hairDepth) * step(0.0001, faceDepth);
                depthGate *= 1.0 - smoothstep(depthTolerance, depthTolerance * 2.0, depthDelta);
                return saturate(frontHair * levelsMask * depthGate);
            }

            half3 ResolveFaceHairDiffuseColor(float2 uv)
            {
                // 模糊后的受光脸颜色（乘颜色乘之前的那一层）：先除掉 alpha 的
                // mask 权重，blurredColor.rgb 里带的就是"受光脸 × mask"的加权和。
                float4 blurredColor = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseColorTexture, sampler_LinearClamp, uv, 0.0);
                float blurMask = max(blurredColor.a, 0.0001);
                return (half3)(blurredColor.rgb / blurMask);
            }

            float RemapSubjectOutlineMask(float value)
            {
                float blackPoint = saturate(_HoCharacterSubjectOutlineLevels.x);
                if (_HoCharacterSubjectOutlineLevels.w > 0.5)
                {
                    return step(blackPoint, value);
                }

                float invRange = max(_HoCharacterSubjectOutlineLevels.z, 0.0001);
                float mask = saturate((value - blackPoint) * invRange);
                return mask * mask * (3.0 - 2.0 * mask);
            }

            float SampleSubjectOutlineSourceMask(float2 uv)
            {
                if (_HoCharacterSubjectOutlineOptions.y <= 0.5)
                {
                    return 0.0;
                }

                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterSubjectOutlineSourceTexture, sampler_PointClamp, uv, 0.0).r;
            }

            float4 SampleSubjectOutlineBlurData(float2 uv)
            {
                if (_HoCharacterSubjectOutlineOptions.y <= 0.5)
                {
                    return float4(0.0, 0.0, 0.0, 0.0);
                }

                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterSubjectOutlineTexture, sampler_LinearClamp, uv, 0.0);
            }

            float SampleEnhancedOutlineSourceMask(float2 uv)
            {
                if (_HoCharacterEnhancedOutlineOptions.y <= 0.5)
                {
                    return 0.0;
                }

                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEnhancedOutlineSourceTexture, sampler_PointClamp, uv, 0.0).r;
            }

            float4 SampleEnhancedOutlineBlurData(float2 uv)
            {
                if (_HoCharacterEnhancedOutlineOptions.y <= 0.5)
                {
                    return float4(0.0, 0.0, 0.0, 0.0);
                }

                return SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEnhancedOutlineTexture, sampler_LinearClamp, uv, 0.0);
            }

            float ResolveSubjectOutlineEdgeSdf(float sourceMask, float blurMask)
            {
                return max(blurMask - sourceMask, 0.0);
            }

            float ResolveSubjectOutlineMask(float edgeSdf)
            {
                return RemapSubjectOutlineMask(edgeSdf);
            }

            float ResolveSubjectOutlineFogMask(float edgeSdf)
            {
                return pow(saturate(edgeSdf), max(_HoCharacterSubjectOutlineFogParams.w, 0.0001));
            }

            float ResolveEnhancedOutlineFogMask(float edgeSdf)
            {
                return pow(saturate(edgeSdf), max(_HoCharacterEnhancedOutlineFogParams.w, 0.0001));
            }

            float ApplySubjectOutlineHeightFadeHardness(float value)
            {
                float hardness = max(_HoCharacterSubjectOutlineOptions.w, 0.0001);
                float a = pow(saturate(value), hardness);
                float b = pow(saturate(1.0 - value), hardness);
                return a / max(a + b, 0.0001);
            }

            float ApplyEnhancedOutlineHeightFadeHardness(float value)
            {
                float hardness = max(_HoCharacterEnhancedOutlineOptions.w, 0.0001);
                float a = pow(saturate(value), hardness);
                float b = pow(saturate(1.0 - value), hardness);
                return a / max(a + b, 0.0001);
            }

            float ResolveOutlineWorldY(float2 uv)
            {
                // A single camera-facing plane: no blurred depth/position or normal field.
                float3 plane = _HoCharacterOutlineHeightPlane0.xyz;
                #if defined(USING_STEREO_MATRICES)
                    if (unity_StereoEyeIndex != 0) plane = _HoCharacterOutlineHeightPlane1.xyz;
                #endif
                return dot(float3(uv, 1.0), plane);
            }

            float ResolveSubjectOutlineHeightFade(float worldY)
            {
                float fadeMode = round(_HoCharacterSubjectOutlineHeightFadeParams.x);
                if (fadeMode < 0.5)
                {
                    return 1.0;
                }

                float groundDistance = abs(worldY - _HoCharacterSubjectOutlineHeightFadeParams.y);
                float fadeT = saturate((groundDistance - _HoCharacterSubjectOutlineHeightFadeParams.z) * _HoCharacterSubjectOutlineHeightFadeParams.w);
                fadeT = fadeT * fadeT * (3.0 - 2.0 * fadeT);
                fadeT = ApplySubjectOutlineHeightFadeHardness(fadeT);
                float fade = fadeMode < 1.5 ? fadeT : 1.0 - fadeT;
                return fade;
            }

            float ResolveEnhancedOutlineHeightFade(float worldY)
            {
                float fadeMode = round(_HoCharacterEnhancedOutlineHeightFadeParams.x);
                if (fadeMode < 0.5)
                {
                    return 1.0;
                }

                float groundDistance = abs(worldY - _HoCharacterEnhancedOutlineHeightFadeParams.y);
                float fadeT = saturate((groundDistance - _HoCharacterEnhancedOutlineHeightFadeParams.z) * _HoCharacterEnhancedOutlineHeightFadeParams.w);
                fadeT = fadeT * fadeT * (3.0 - 2.0 * fadeT);
                fadeT = ApplyEnhancedOutlineHeightFadeHardness(fadeT);
                float fade = fadeMode < 1.5 ? fadeT : 1.0 - fadeT;
                return fade;
            }

            float2 ResolveSubjectOutlineNormal(float2 uv)
            {
                // A symmetric Sobel stencil avoids quad-sized derivative blocks and
                // averages small sampling errors before normalizing the direction.
                float2 texel = ScreenTexelSize() * 2.0;
                float tl = SampleSubjectOutlineBlurData(uv + texel * float2(-1.0, -1.0)).r;
                float t  = SampleSubjectOutlineBlurData(uv + texel * float2( 0.0, -1.0)).r;
                float tr = SampleSubjectOutlineBlurData(uv + texel * float2( 1.0, -1.0)).r;
                float l  = SampleSubjectOutlineBlurData(uv + texel * float2(-1.0,  0.0)).r;
                float r  = SampleSubjectOutlineBlurData(uv + texel * float2( 1.0,  0.0)).r;
                float bl = SampleSubjectOutlineBlurData(uv + texel * float2(-1.0,  1.0)).r;
                float b  = SampleSubjectOutlineBlurData(uv + texel * float2( 0.0,  1.0)).r;
                float br = SampleSubjectOutlineBlurData(uv + texel * float2( 1.0,  1.0)).r;
                // Both axes span the same number of pixels, including non-square targets.
                float2 gradient = float2(tr + 2.0 * r + br - tl - 2.0 * l - bl,
                                         bl + 2.0 * b + br - tl - 2.0 * t - tr);
                #if UNITY_UV_STARTS_AT_TOP
                    gradient.y = -gradient.y;
                #endif
                float gradientLength = length(gradient);
                if (gradientLength <= 1.0e-8)
                {
                    return float2(0.0, 1.0);
                }

                // The blurred subject field falls off outward, so invert the gradient to get the outward direction.
                return -gradient / gradientLength;
            }

            half3 HoCharacterSubjectOutlineHsvToRgb(float3 hsv)
            {
                float3 rgb = saturate(abs(frac(hsv.x + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                rgb = rgb * rgb * (3.0 - 2.0 * rgb);
                return (half3)(hsv.z * lerp(float3(1.0, 1.0, 1.0), rgb, hsv.y));
            }

            float3 HoCharacterSubjectOutlineRgbToHsv(float3 rgb)
            {
                float4 k = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(rgb.bg, k.wz), float4(rgb.gb, k.xy), step(rgb.b, rgb.g));
                float4 q = lerp(float4(p.xyw, rgb.r), float4(rgb.r, p.yzx), step(p.x, rgb.r));
                float d = q.x - min(q.w, q.y);
                float e = 1.0e-10;
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            }

            half3 ResolveSubjectOutlineHueColor(float2 normal)
            {
                float rotation = _HoCharacterSubjectOutlineParams.z + _Time.y * _HoCharacterSubjectOutlineParams.w;
                float s;
                float c;
                sincos(rotation, s, c);
                float2 rotated = float2(
                    normal.x * c - normal.y * s,
                    normal.x * s + normal.y * c);
                float hue = frac(atan2(rotated.y, rotated.x) * 0.159154943 + 0.5);
                return HoCharacterSubjectOutlineHsvToRgb(float3(hue, 1.0, 1.0));
            }

            half3 ResolveSubjectOutlineColor(float2 normal)
            {
                float fillMode = round(_HoCharacterSubjectOutlineOptions.z);
                if (fillMode < 0.5)
                {
                    return (half3)_HoCharacterSubjectOutlineColor.rgb;
                }

                return ResolveSubjectOutlineHueColor(normal);
            }

            half3 ResolveSubjectOutlineFogColor(half3 sourceColor)
            {
                float3 tintedColor = max((float3)sourceColor * _HoCharacterSubjectOutlineFogColor.rgb, 0.0);
                float3 hsv = HoCharacterSubjectOutlineRgbToHsv(tintedColor);
                hsv.x = frac(hsv.x + _HoCharacterSubjectOutlineFogParams.x);
                hsv.y = saturate(hsv.y * max(_HoCharacterSubjectOutlineFogParams.y, 0.0));
                hsv.z = max(hsv.z * max(_HoCharacterSubjectOutlineFogParams.z, 0.0), 0.0);
                return HoCharacterSubjectOutlineHsvToRgb(hsv);
            }

            half3 ResolveEnhancedOutlineFogColor(half3 sourceColor)
            {
                float3 tintedColor = max((float3)sourceColor * _HoCharacterEnhancedOutlineFogColor.rgb, 0.0);
                float3 hsv = HoCharacterSubjectOutlineRgbToHsv(tintedColor);
                hsv.x = frac(hsv.x + _HoCharacterEnhancedOutlineFogParams.x);
                hsv.y = saturate(hsv.y * max(_HoCharacterEnhancedOutlineFogParams.y, 0.0));
                hsv.z = max(hsv.z * max(_HoCharacterEnhancedOutlineFogParams.z, 0.0), 0.0);
                return HoCharacterSubjectOutlineHsvToRgb(hsv);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0.0);
                // 语义全部来自 AC：AC 没产出（feature 不在 renderer 里 / OB 没跑）时整支 no-op，
                // 而不是拿一份来路不明的位掩码去猜。
                if (_HoACActive <= 0.5)
                {
                    return source;
                }

                int debugMode = (int)round(_HoCharacterOptions.w);
                half4 eyeColor = 0;
                float revealMask = 0, shadowMask = 0, faceHairDiffuseMask = 0;
                float eyeAngleFactor = 1.0;
                float hairShadowLightInfluence = 0;
                float2 hairShadowDirection = 0;
                // The eye and color masks both multiply front-hair coverage.
                // Hair shadows receive on face or revealed-eye pixels only.
                // Debug views still need the unmasked capture and reference data.
                float2 faceHair = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterObjectSemantic0_3Texture, sampler_PointClamp, uv, 0.0).gb;
                [branch] if (faceHair.y > 0 || debugMode != 0)
                {
                    revealMask = ResolveEyeRevealMask(uv);
                    if (_HoCharacterOptions.x > 0.5 || debugMode == 1 || debugMode == 255)
                        eyeColor = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEyeColorTexture, sampler_LinearClamp, uv, 0.0);
                    if (_HoCharacterOptions.x > 0.5 || debugMode == 16 || debugMode == 255)
                        eyeAngleFactor = saturate(ResolveEyeAngleFactor(uv));
                    faceHairDiffuseMask = ResolveFaceHairDiffuseMask(uv);
                }
                [branch] if (faceHair.x > 0 || revealMask > 0 || debugMode != 0)
                {
                    float headClipW;
                    hairShadowDirection = ResolveHairShadowDirection(uv, hairShadowLightInfluence, headClipW);
                    shadowMask = ResolveHairShadowMask(uv, revealMask, hairShadowDirection, headClipW);
                }
                float subjectOutlineSourceMask = SampleSubjectOutlineSourceMask(uv);
                float4 subjectOutlineBlurData = SampleSubjectOutlineBlurData(uv);
                float subjectOutlineBlurMask = subjectOutlineBlurData.r;
                float subjectOutlineEdgeSdf = ResolveSubjectOutlineEdgeSdf(subjectOutlineSourceMask, subjectOutlineBlurMask);
                float subjectOutlineMask = ResolveSubjectOutlineMask(subjectOutlineEdgeSdf);
                float2 subjectOutlineNormal = float2(0.0, 1.0);
                [branch] if (debugMode == 12 || (_HoCharacterSubjectOutlineOptions.x > 0.5
                    && round(_HoCharacterSubjectOutlineOptions.z) == 1.0 && subjectOutlineMask > 0))
                    subjectOutlineNormal = ResolveSubjectOutlineNormal(uv);
                float outlineWorldY = ResolveOutlineWorldY(uv);
                float subjectOutlineHeightFade = ResolveSubjectOutlineHeightFade(outlineWorldY);
                float enhancedOutlineSourceMask = SampleEnhancedOutlineSourceMask(uv);
                float4 enhancedOutlineBlurData = SampleEnhancedOutlineBlurData(uv);
                float enhancedOutlineBlurMask = enhancedOutlineBlurData.r;
                float enhancedOutlineEdgeSdf = ResolveSubjectOutlineEdgeSdf(enhancedOutlineSourceMask, enhancedOutlineBlurMask);
                float enhancedOutlineFogMask = ResolveEnhancedOutlineFogMask(enhancedOutlineEdgeSdf);
                float enhancedOutlineHeightFade = ResolveEnhancedOutlineHeightFade(outlineWorldY);
                if (debugMode == 1)
                {
                    return half4(eyeColor.rgb, source.a);
                }

                if (debugMode == 2)
                {
                    half eyeAlpha = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterEyeDataTexture, sampler_PointClamp, uv, 0.0).r;
                    return half4(eyeAlpha, eyeAlpha, eyeAlpha, source.a);
                }

                if (debugMode == 3)
                {
                    return half4(revealMask, revealMask, revealMask, source.a);
                }

                if (debugMode == 16)
                {
                    // 真实因子：正面接近白，绕角色转向侧面时渐暗 → 白=1，灰=0.3x，黑=0。
                    return half4(eyeAngleFactor, eyeAngleFactor, eyeAngleFactor, source.a);
                }

                if (debugMode == 17)
                {
                    // 参考系视角：R = |平转角|/180，G = |俯仰角|/180，B = 修正强度。
                    // 与正式路径一致，未关联 GD 的完整身份不显示参考系信息。
                    uint debugIdentity = HoAC_Layer0Identity(uv);
                    float2 debugYawPitch = HoCharacterObjectViewAngles(debugIdentity, _HoCharacterObserverPosition.xyz);
                    float valid = HoCharacterIdentityFrameValid(debugIdentity) ? 1.0 : 0.0;
                    return half4(abs(debugYawPitch.x) / 180.0, abs(debugYawPitch.y) / 180.0, valid * saturate(_HoCharacterEyeAngleParams.x), source.a);
                }

                if (debugMode == 4)
                {
                    return half4(shadowMask, shadowMask, shadowMask, source.a);
                }

                if (debugMode == 22)
                {
                    float visible = saturate(SampleSemanticEdge(uv, 0) + SampleSemanticEdge(uv, 1));
                    return half4(float3(hairShadowDirection * 0.5 + 0.5, hairShadowLightInfluence) * visible, source.a);
                }

                if (debugMode == 5)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    half sourceMask = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseSourceColorTexture, sampler_PointClamp, uv, 0.0).a;
                    return half4(sourceMask, sourceMask, sourceMask, source.a);
                }

                if (debugMode == 6)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    half blurMask = SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseColorTexture, sampler_LinearClamp, uv, 0.0).a;
                    return half4(blurMask, blurMask, blurMask, source.a);
                }

                if (debugMode == 7)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    return half4(ResolveFaceHairDiffuseColor(uv), source.a);
                }

                if (debugMode == 8)
                {
                    return half4(faceHairDiffuseMask, faceHairDiffuseMask, faceHairDiffuseMask, source.a);
                }

                if (debugMode == 18)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    // ① 捕获到的受光脸（原始采样）：源趟在 debug 18 下把这次采样原样写进源色纹理的 rgb
                    // （HoCharacterFaceHairDiffuse.shader pass 0），这里只是把它显示出来。
                    return half4(SAMPLE_TEXTURE2D_X_LOD(_HoExtCharacterFaceHairDiffuseSourceColorTexture, sampler_PointClamp, uv, 0.0).rgb, source.a);
                }

                if (debugMode == 19)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    // ② 模糊后（乘颜色乘之前）：blurredColor.rgb / blurredColor.a，与 debug 7 同内容，
                    // 这里按"阶段顺序"再给一个入口。
                    return half4(ResolveFaceHairDiffuseColor(uv), source.a);
                }

                if (debugMode == 20)
                {
                    if (_HoCharacterFaceHairDiffuseOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    // ③ 乘颜色乘之后（正式合成用的那层颜色）。
                    return half4(ResolveFaceHairDiffuseColor(uv) * (half3)_HoCharacterFaceHairDiffuseTintColor.rgb, source.a);
                }

                if (debugMode == 21)
                {
                    // ④ 最终合成：本支按正式合成的数学与顺序叠到当前画面上（不叠眼透/前发投影/轮廓，
                    // 也不受它们影响），用来单独判断落色。要看整帧最终画面请用 关闭 +「启用脸色扩散」。
                    half3 faceHairDiffuseOnly = source.rgb;
                    float faceHairDiffuseDebugAmount = faceHairDiffuseMask * saturate(_HoCharacterFaceHairDiffuseParams.x) * saturate(_HoCharacterFaceHairDiffuseTintColor.a) * saturate(_HoCharacterFaceHairDiffuseOptions.x);
                    if (faceHairDiffuseDebugAmount > 0.0001)
                    {
                        half3 faceHairDiffuseDebugColor = ResolveFaceHairDiffuseColor(uv) * (half3)_HoCharacterFaceHairDiffuseTintColor.rgb;
                        faceHairDiffuseOnly = BlendFaceHairDiffuse(faceHairDiffuseOnly, faceHairDiffuseDebugColor, faceHairDiffuseDebugAmount);
                    }

                    return half4(faceHairDiffuseOnly, source.a);
                }

                if (debugMode == 9)
                {
                    if (_HoCharacterSubjectOutlineOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    return half4(subjectOutlineSourceMask, subjectOutlineSourceMask, subjectOutlineSourceMask, source.a);
                }

                if (debugMode == 10)
                {
                    if (_HoCharacterSubjectOutlineOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    return half4(subjectOutlineBlurMask, subjectOutlineBlurMask, subjectOutlineBlurMask, source.a);
                }

                if (debugMode == 11)
                {
                    return half4(subjectOutlineMask, subjectOutlineMask, subjectOutlineMask, source.a);
                }

                if (debugMode == 12)
                {
                    if (_HoCharacterSubjectOutlineOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    float directionVisible = step(1.0e-8, subjectOutlineBlurMask) * (1.0 - subjectOutlineSourceMask);
                    return half4(ResolveSubjectOutlineHueColor(subjectOutlineNormal) * directionVisible, source.a);
                }

                if (debugMode == 13)
                {
                    if (_HoCharacterEnhancedOutlineOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    return half4(enhancedOutlineSourceMask, enhancedOutlineSourceMask, enhancedOutlineSourceMask, source.a);
                }

                if (debugMode == 14)
                {
                    if (_HoCharacterEnhancedOutlineOptions.y <= 0.5)
                    {
                        return half4(0.0, 0.0, 0.0, source.a);
                    }

                    return half4(enhancedOutlineBlurMask, enhancedOutlineBlurMask, enhancedOutlineBlurMask, source.a);
                }

                if (debugMode == 15)
                {
                    return half4(enhancedOutlineFogMask * enhancedOutlineHeightFade, enhancedOutlineFogMask * enhancedOutlineHeightFade, enhancedOutlineFogMask * enhancedOutlineHeightFade, source.a);
                }

                HoCharacterCompositionInputs composition;
                composition.source = source.rgb;
                composition.eyeColor = eyeColor.rgb;
                composition.eyeAmount = revealMask * eyeAngleFactor;
                composition.shadowAmount = shadowMask * saturate(_HoCharacterHairShadowParams.x);
                composition.diffuseAmount = faceHairDiffuseMask * saturate(_HoCharacterFaceHairDiffuseParams.x)
                    * saturate(_HoCharacterFaceHairDiffuseTintColor.a) * saturate(_HoCharacterFaceHairDiffuseOptions.x);
                composition.diffuseColor = 0;
                if (composition.diffuseAmount > 0.0001)
                    composition.diffuseColor = ResolveFaceHairDiffuseColor(uv) * (half3)_HoCharacterFaceHairDiffuseTintColor.rgb;
                composition.enhancedAmount = enhancedOutlineFogMask * enhancedOutlineHeightFade * saturate(_HoCharacterEnhancedOutlineParams.x)
                    * saturate(_HoCharacterEnhancedOutlineFogColor.a) * saturate(_HoCharacterEnhancedOutlineOptions.x);
                composition.enhancedColor = 0;
                if (composition.enhancedAmount > 0.0001)
                    composition.enhancedColor = ResolveEnhancedOutlineFogColor(source.rgb);
                float subjectOutlineStyle = round(_HoCharacterSubjectOutlineOptions.z);
                composition.subjectIsFog = subjectOutlineStyle > 1.5 ? 1 : 0;
                composition.subjectColor = 0;
                if (subjectOutlineStyle > 1.5)
                {
                    composition.subjectAmount = ResolveSubjectOutlineFogMask(subjectOutlineEdgeSdf) * subjectOutlineHeightFade
                        * saturate(_HoCharacterSubjectOutlineParams.x) * saturate(_HoCharacterSubjectOutlineFogColor.a)
                        * saturate(_HoCharacterSubjectOutlineOptions.x);
                    if (composition.subjectAmount > 0.0001) composition.subjectColor = ResolveSubjectOutlineFogColor(source.rgb);
                }
                else
                {
                    float subjectOutlineStyleAlpha = subjectOutlineStyle < 0.5 ? saturate(_HoCharacterSubjectOutlineColor.a) : 1.0;
                    composition.subjectAmount = subjectOutlineMask * subjectOutlineHeightFade * saturate(_HoCharacterSubjectOutlineParams.x)
                        * subjectOutlineStyleAlpha * saturate(_HoCharacterSubjectOutlineOptions.x);
                    if (composition.subjectAmount > 0.0001) composition.subjectColor = ResolveSubjectOutlineColor(subjectOutlineNormal);
                }
                return half4(HoCharacterCompose(composition), source.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
