Shader "Hidden/HoLive/Audience"
{
    Properties
    {
        [HDR] _HoPrimary ("Primary stick", Color) = (.02,.34,1,1)
        [HDR] _HoSecondary ("Second stick", Color) = (.85,.44,.03,1)
        [HDR] _HoBody ("Silhouette", Color) = (.032,.046,.073,1)
        _HoRhythm ("Cycle, radiance, sync, pulse", Vector) = (0,2.4,.76,.35)
        _HoCall ("Move, amount, palette, previous phase", Vector) = (1,.8,.2,0)
        _HoWaves ("Seat and row phase, current / prior", Vector) = (.35,.16,.35,.16)
        [HideInInspector] _HoPreviousPose ("Previous call, amount, sync and cycle", Vector) = (1,.8,.76,0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }
        Cull Back
        ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _HoPrimary, _HoSecondary, _HoBody, _HoRhythm, _HoCall, _HoWaves, _HoPreviousPose;
        CBUFFER_END

        struct Input
        {
            float3 pos : POSITION;
            float3 normal : NORMAL;
            float2 part : TEXCOORD0;
            float4 joint : TEXCOORD1;
            float4 seat : TEXCOORD2;
            float4 seed : COLOR;
            float4 appearance : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output
        {
            float4 pos : SV_POSITION;
            half3 rgb : TEXCOORD0;
            half3 normal : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float3 Bend(float3 q, float2 roll, float2 lift)
        {
            float up = q.y*lift.y - q.z*lift.x;
            return float3(q.x*roll.y + up*roll.x, up*roll.y - q.x*roll.x, q.y*lift.x + q.z*lift.y);
        }

        // Assemble two rigid arm segments around the moving shoulder and elbow.
        // Every pass evaluates the same pose from a supplied time, never _Time.
        void Pose(Input v, float4 pose, float2 waves, out float3 p, out float3 normal, out float brightness)
        {
            float offset = dot(v.seat.zw, waves);
            float randomPhase = (v.seed.x - .5) * (1 - pose.z);
            float angle = (pose.w + randomPhase - offset) * TWO_PI;
            float wave = .5 + .5*cos(angle);
            float strength = pose.x < .5 ? 0 : pose.y;
            float jump = pose.x > 3.5 ? .143 : .026;
            float sway = pose.x < 1.5 ? .73 : .28;
            float drive = (pose.x > 2.5 && pose.x < 3.5) ? wave*wave*wave : wave;
            brightness = lerp(1, .31 + .69*pow(saturate(drive),2), _HoRhythm.w);
            p = v.pos;
            normal = v.normal;
            if (v.part.x < -.5)
            {
                // Optional mesh body, rocking around its own seat pivot in every pass.
                float3 right = float3(v.seat.x,0,v.seat.y);
                float roll = .23 * strength * v.part.y * sin(angle);
                float s, c;
                sincos(roll, s, c);
                float3 q = p - v.joint.xyz;
                float2 a = float2(dot(q,right), q.y);
                float2 b = float2(dot(normal,right), normal.y);
                p += right * ((c-1)*a.x + s*a.y);
                p.y += (c-1)*a.y - s*a.x + strength * v.part.y * .044 * (wave-.5);
                normal += right * ((c-1)*b.x + s*b.y);
                normal.y += (c-1)*b.y - s*b.x;
            }
            else if (v.part.x > .5)
            {
                float3 right = float3(v.seat.x,0,v.seat.y);
                float3 front = float3(-v.seat.y,0,v.seat.x);
                float roll = v.part.y * (.22 + .08*v.seed.z) + strength * sway * sin(angle);
                float pump = (pose.x > 1.5 && pose.x < 3.5) ? 1.06 : .31;
                float upper = clamp(.66 + strength * (pump*(1-drive) - .29),.04,1.96);
                float lower = clamp(.12 + strength * (.4*(1-drive) - .23),-.26,.82);
                float2 r,u,l;
                sincos(roll,r.x,r.y);
                sincos(upper,u.x,u.y);
                sincos(lower,l.x,l.y);
                float3 delta = v.pos - v.joint.xyz;
                float3 q = float3(dot(delta,right),delta.y,dot(delta,front));
                float3 n = float3(dot(normal,right),normal.y,dot(normal,front));
                if (v.part.x > 1.5)
                {
                    float3 elbow = float3(0,v.joint.w,0);
                    q = Bend(elbow,r,u) + Bend(q-elbow,r,l);
                    n = Bend(n,r,l);
                }
                else
                {
                    q = Bend(q,r,u);
                    n = Bend(n,r,u);
                }
                p = v.joint.xyz + right*q.x + float3(0,q.y,0) + front*q.z;
                normal = right*n.x + float3(0,n.y,0) + front*n.z;
            }
            p.y += strength * jump * drive * drive;
        }

        Output Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Output o;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 p,n;float drive;
            Pose(v,float4(_HoCall.xy,_HoRhythm.z,_HoRhythm.x),_HoWaves.xy,p,n,drive);
            float3 world = TransformObjectToWorld(p);
            o.pos = TransformWorldToHClip(world);
            o.normal = TransformObjectToWorldNormal(n);
            float3 tint = lerp(_HoPrimary.rgb, _HoSecondary.rgb, step(v.seed.y + .0001,_HoCall.z));
            if (v.part.x < -.5)
            {
                float3 viewDir = GetWorldSpaceNormalizeViewDir(world);
                float rim = 1 - saturate(dot(o.normal,viewDir));
                float light = saturate(.42 + .52*o.normal.y + .12*o.normal.x);
                o.rgb = v.appearance.rgb * (.28 + .60*light + .12*drive)
                    + tint * (.044 * saturate(_HoRhythm.y) * rim*rim * drive * v.appearance.a);
            }
            else if (v.part.x > 2.5)
                o.rgb = tint * (_HoRhythm.y * lerp(.36,1.17,v.seed.z) * drive);
            else
            {
                float rim = 1 - abs(dot(o.normal, GetWorldSpaceNormalizeViewDir(world)));
                float side = .22 + .2*saturate(o.normal.z+.3*o.normal.x);
                o.rgb = _HoBody.rgb * (side * v.seed.w + rim*rim*.24) +
                    tint * (.008 * saturate(_HoRhythm.y) * rim * rim * drive);
            }
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Audience"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment ColorOut
            #pragma multi_compile_instancing
            half4 ColorOut(Output i) : SV_Target { return half4(i.rgb,1); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half Depth(Output i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            void Normals(Output i, out half4 result : SV_Target0
            #if defined(_WRITE_RENDERING_LAYERS)
                ,out uint layers : SV_Target1
            #endif
            )
            {
                float3 n=SafeNormalize(i.normal);
                #if defined(_GBUFFER_NORMALS_OCT)
                    result=half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    result=half4(n,0);
                #endif
                #if defined(_WRITE_RENDERING_LAYERS)
                    layers=EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma vertex VelocityVertex
            #pragma fragment VelocityOutput
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"
            struct Vel
            {
                float4 pos : SV_POSITION;
                float4 current : TEXCOORD0;
                float4 prior : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Vel VelocityVertex(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Vel o;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p,q,n;float b;
                Pose(v,float4(_HoCall.xy,_HoRhythm.z,_HoRhythm.x),_HoWaves.xy,p,n,b);
                Pose(v,_HoPreviousPose,_HoWaves.zw,q,n,b);
                o.pos=TransformObjectToHClip(p);
                o.current=mul(_NonJitteredViewProjMatrix,mul(UNITY_MATRIX_M,float4(p,1)));
                o.prior=mul(_PrevViewProjMatrix,mul(UNITY_PREV_MATRIX_M,float4(q,1)));
                return o;
            }
            half4 VelocityOutput(Vel i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(CalcNdcMotionVectorFromCsPositions(i.current,i.prior),0,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
