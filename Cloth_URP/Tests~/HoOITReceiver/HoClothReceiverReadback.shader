Shader "Hidden/HoShadows/ClothOITReceiverReadback"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            Texture2D<uint2> _HoClothProbeFirst;
            Texture2D<uint2> _HoClothProbeSecond;
            TEXTURE2D(_HoClothProbeRevealage);
            float4 _HoClothProbe;

            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(id);
            }

            float EyeDepth(uint raw)
            {
                float depth = asfloat(raw);
                return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth, _ZBufferParams);
            }

            float4 Candidate(uint2 packed)
            {
                uint owner = packed.y & 0xffffu;
                return owner >= 256u ? float4(EyeDepth(packed.x), owner, (packed.y >> 16u) / 65535.0, 1) : 0;
            }

            bool Matches(uint2 packed, uint owner, float depth)
            {
                return owner >= 256u && (packed.y & 0xffffu) == owner
                    && abs(EyeDepth(packed.x) - depth) <= max(0.001, abs(depth) * 0.00001);
            }

            float4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                int2 pixel = (int2)position.xy;
                if (_HoClothProbe.x == 2) return float4(LOAD_TEXTURE2D(_HoClothProbeRevealage, pixel).r, 0, 0, 1);
                uint2 front = _HoClothProbeFirst.Load(int3(pixel, 0));
                if (_HoClothProbe.x == 0) return Candidate(front);
                uint2 back = _HoClothProbeSecond.Load(int3(pixel, 0));
                if (_HoClothProbe.x == 1) return Candidate(back);
                uint owner = (uint)_HoClothProbe.y;
                bool frontMatch = Matches(front, owner, _HoClothProbe.z);
                bool backMatch = Matches(back, owner, _HoClothProbe.z);
                if (frontMatch == backMatch) return float4(1, 0, 0, 0);
                return frontMatch ? float4(.25, 1, EyeDepth(front.x), 1) : float4(.75, 2, EyeDepth(back.x), 1);
            }
            ENDHLSL
        }
    }
}
