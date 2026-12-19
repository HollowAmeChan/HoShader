Shader "Hidden/HoUrpExtension/ObjectBuffer/Resolve"
{
    // MSAA → 4 层 (ID, 覆盖率) 的唯一归约点。
    // 规则：
    //   * 逐样本 **Load**，绝不做硬件 resolve（resolve 是求平均，身份过不去）；
    //   * 每个样本的一张票投给它的部件 ID，按票数降序取前 4；**平票取更近的样本**；
    //   * 覆盖率 = 票数 / 采样数，**不归一化**，`1 - Σcov` 就是背景占比（ID 0 = 背景，不占层）；
    //   * 因为 K = N = 4，实际配置下**不存在尾部丢失**，所以"层里没有"就等于"没覆盖"。
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "ObjectBuffer Resolve"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _HO_OBJECT_BUFFER_MSAA_2 _HO_OBJECT_BUFFER_MSAA_4

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // 全屏三角形的 Vert / Varyings 由 Blit.hlsl 提供（与 GeometryBuffer 的 resolve 同一做法）。
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Regions/Shaders/HoObjectBufferIdPass.hlsl"

            #if defined(_HO_OBJECT_BUFFER_MSAA_2)
                #define HO_CB_SAMPLES 2
            #else
                #define HO_CB_SAMPLES 4
            #endif

            #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                #define HO_CB_TEXTURE_MS(type, name) Texture2DMSArray<type, HO_CB_SAMPLES> name
                #define HO_CB_LOAD_MS(name, coord, sampleIndex) LOAD_TEXTURE2D_ARRAY_MSAA(name, coord, SLICE_ARRAY_INDEX, sampleIndex)
            #else
                #define HO_CB_TEXTURE_MS(type, name) Texture2DMS<type, HO_CB_SAMPLES> name
                #define HO_CB_LOAD_MS(name, coord, sampleIndex) LOAD_TEXTURE2D_MSAA(name, coord, sampleIndex)
            #endif

                HO_CB_TEXTURE_MS(float, _HoObjectBufferResolveIdTextureMS);
                uint HoObjectBufferLoadSampleId(uint2 coord, int sampleIndex)
                {
                    float encoded = HO_CB_LOAD_MS(_HoObjectBufferResolveIdTextureMS, coord, sampleIndex);
                    return (uint)round(saturate(encoded) * 65535.0);
                }

            HO_CB_TEXTURE_MS(float, _HoObjectBufferResolveDepthTextureMS);

            struct LayerOutput
            {
                float4 id0 : SV_Target0;
                float4 id1 : SV_Target1;
                float4 coverage : SV_Target2;
            };

            // 数票 → 排序（票数降序，平票取更近的样本）。
            void HoObjectBufferResolveLayers(uint2 coord, out uint ids[4], out float coverages[4])
            {
                uint distinct[4] = { 0u, 0u, 0u, 0u };
                float counts[4] = { 0.0, 0.0, 0.0, 0.0 };
                float nearest[4] = { 0.0, 0.0, 0.0, 0.0 };
                int distinctCount = 0;

                [unroll]
                for (int sampleIndex = 0; sampleIndex < HO_CB_SAMPLES; sampleIndex++)
                {
                    uint sampleId = HoObjectBufferLoadSampleId(coord, sampleIndex);
                    if (sampleId == 0u)
                    {
                        continue;   // 背景不占层，只体现在残差里
                    }

                    float sampleRawDepth = HO_CB_LOAD_MS(_HoObjectBufferResolveDepthTextureMS, coord, sampleIndex);
                    // 平票一律在 linear eye depth 上比较，避免 reversed-Z 平台把远处当成近处。
                    float sampleDepth = LinearEyeDepth(sampleRawDepth, _ZBufferParams);

                    int found = -1;
                    [unroll]
                    for (int i = 0; i < 4; i++)
                    {
                        if (i < distinctCount && distinct[i] == sampleId)
                        {
                            found = i;
                            break;
                        }
                    }

                    if (found >= 0)
                    {
                        counts[found] += 1.0;
                        nearest[found] = min(nearest[found], sampleDepth);
                    }
                    else if (distinctCount < 4)
                    {
                        distinct[distinctCount] = sampleId;
                        counts[distinctCount] = 1.0;
                        nearest[distinctCount] = sampleDepth;
                        distinctCount++;
                    }
                }

                // 4 个元素的选择排序：把"票数最多、平票更近"的放到前面。
                [unroll]
                for (int i = 1; i < 4; i++)
                {
                    [unroll]
                    for (int j = i; j > 0; j--)
                    {
                        bool better = counts[j] > counts[j - 1] ||
                            (counts[j] == counts[j - 1] && nearest[j] < nearest[j - 1]);
                        if (!better)
                        {
                            break;
                        }

                        uint swapId = distinct[j];
                        distinct[j] = distinct[j - 1];
                        distinct[j - 1] = swapId;
                        float swapCount = counts[j];
                        counts[j] = counts[j - 1];
                        counts[j - 1] = swapCount;
                        float swapDepth = nearest[j];
                        nearest[j] = nearest[j - 1];
                        nearest[j - 1] = swapDepth;
                    }
                }

                float invSampleCount = rcp((float)HO_CB_SAMPLES);
                [unroll]
                for (int slot = 0; slot < 4; slot++)
                {
                    ids[slot] = slot < distinctCount ? distinct[slot] : 0u;
                    coverages[slot] = slot < distinctCount ? counts[slot] * invSampleCount : 0.0;
                }
            }

            LayerOutput Frag(Varyings input)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                uint2 coord = (uint2)input.positionCS.xy;

                uint ids[4];
                float coverages[4];
                HoObjectBufferResolveLayers(coord, ids, coverages);

                LayerOutput output;
                output.id0 = HoObjectBufferPackIdRow(ids[0], ids[1]);
                output.id1 = HoObjectBufferPackIdRow(ids[2], ids[3]);
                output.coverage = float4(coverages[0], coverages[1], coverages[2], coverages[3]);
                return output;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
