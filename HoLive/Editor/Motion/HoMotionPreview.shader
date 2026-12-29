Shader "Hidden/HoLive/MotionPreview"
{
    Properties { _MainTex ("Base", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4x4 _HoClip;
            float3 _HoEye;
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = mul(_HoClip, mul(unity_ObjectToWorld, v.vertex));
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = v.texcoord;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - .18);
                float3 n = normalize(i.normal);
                half key = saturate(dot(n, normalize(float3(.4,.8,.25) + _HoEye)));
                half rim = pow(1 - saturate(abs(dot(n, _HoEye))), 3);
                return half4(tex.rgb * (.50 + .58 * key) + rim * half3(.07, .13, .16), 1);
            }
            ENDHLSL
        }
    }
}
