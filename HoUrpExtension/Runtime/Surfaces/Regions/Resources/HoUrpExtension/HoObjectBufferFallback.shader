Shader "Hidden/HoUrpExtension/ObjectBuffer/Fallback"
{
    // 非 Ho 材质（以及临时验证）用的 ID pass：身份只从 RSUV 来。
    // 注意：拿不到 RSUV 的 renderer 类型会写成 0（= 背景），组件会在编辑器里就此告警。
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        ZWrite On
        ZTest Less
        Cull Off

        // Pass 0：非 MSAA（N = 1）。直接写 4 层结果——一层一票，覆盖率是 1 或 0。
        Pass
        {
            Name "ObjectBuffer IdLayers"
            Tags { "LightMode" = "HoObjectBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.hoshader.urp-extension/Runtime/Surfaces/Regions/Shaders/HoObjectBufferIdPass.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            struct LayerOutput
            {
                float4 id0 : SV_Target0;
                float4 id1 : SV_Target1;
                float4 coverage : SV_Target2;
            };

            uint HoObjectBufferPartIdFromRsuv()
            {
                // RSUV 只当索引用：低 16 bit = 角色 8 + 槽位 8。
                // 前置条件（少一个读到的就恒为 0，症状是"物体被 clip 干净、屏幕只剩背景"）：
                //   #pragma multi_compile_instancing          —— 生成 instanced 变体
                //   #pragma instancing_options renderinglayer —— 才会声明 unity_RendererUserValue
                // 这个函数本来就是 uint（UnityInstancing.hlsl 里是 asuint(...)）。
                return unity_RendererUserValue & 0xFFFFu;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            LayerOutput Frag(Varyings input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                uint partId = HoObjectBufferPartIdFromRsuv();
                float coverage = partId != 0u ? 1.0 : 0.0;

                LayerOutput output;
                output.id0 = HoObjectBufferPackIdRow(partId, 0u);
                output.id1 = float4(0.0, 0.0, 0.0, 0.0);
                output.coverage = float4(coverage, 0.0, 0.0, 0.0);
                return output;
            }
            ENDHLSL
        }

        // Pass 1 stores the per-sample ID as R16_UNorm.
        Pass
        {
            Name "ObjectBuffer IdMsaaUnorm"
            Tags { "LightMode" = "HoObjectBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            struct MsaaOutput
            {
                float sampleId : SV_Target0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            MsaaOutput Frag(Varyings input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                MsaaOutput output;
                output.sampleId = (float)(unity_RendererUserValue & 0xFFFFu) / 65535.0;
                return output;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
