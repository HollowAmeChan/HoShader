Shader "Hidden/HoUrpExtension/World/LightOptics"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off Blend One One ColorMask RGB
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // Slots are submitted in groups of HoLightOpticsPass.BatchSize. _Rects holds
        // either a near-field scissor or the projected pupil and its projected radius.
        float4 _Origins[24],_Axes[24],_Rays[24],_Radiance[24],_Rects[24];
        float4 _Gate,_Response;
        struct Quad
        {
            float4 positionCS : SV_POSITION;
            float2 uv:TEXCOORD0;
            nointerpolation uint index:TEXCOORD1;
            nointerpolation float visibility:TEXCOORD2;
        };
        float2 TexUV(float2 uv)
        {
            uv.y=.5+(uv.y-.5)*_ProjectionParams.x;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y=1-uv.y;
            #endif
            return uv;
        }
        Quad Rect(uint v,uint i,float4 box)
        {
            Quad o;
            float2 p=float2(v==1||v==3||v==4,v==2||v==4||v==5);
            o.uv=lerp(box.xy,box.zw,p);
            o.positionCS=float4(2*o.uv-1,0,1);
            o.positionCS.y*=_ProjectionParams.x;
            o.index=i;
            o.visibility=1;
            return o;
        }
        Quad ShaftVertex(uint v:SV_VertexID,uint i:SV_InstanceID)
        {
            return Rect(v,i,_Rects[i]);
        }
        half4 ShaftPixel(Quad q) : SV_Target
        {
            uint i=q.index;
            float2 uv=TexUV(q.uv);
            float depth=SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
                depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
            #endif
            float3 delta=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP)-_WorldSpaceCameraPos;
            float tEnd=length(delta);
            float3 d=delta/max(tEnd,1e-5);
            float3 o=_WorldSpaceCameraPos-_Origins[i].xyz;
            float3 n=_Axes[i].xyz;
            float lengthZ=_Axes[i].w, r=_Origins[i].w, slope=_Rays[i].x;
            float dz=dot(d,n), oz=dot(o,n);
            float3 u=o-n*oz, v=d-n*dz;
            // Bound the ray segment by the two caps, the enclosing cylinder and camera depth.
            float lo=0, hi=tEnd;
            if(abs(dz)>1e-5)
            {
                float2 cap=(float2(0,lengthZ)-oz)/dz;
                lo=max(lo,min(cap.x,cap.y));
                hi=min(hi,max(cap.x,cap.y));
            }
            else if(oz<0||oz>lengthZ)return 0;
            float maxR=max(r,lengthZ*slope);
            float a=dot(v,v), b=dot(v,u), c=dot(u,u)-maxR*maxR;
            if(a>1e-6)
            {
                float det=b*b-a*c;
                if(det<=0)return 0;
                float j=sqrt(det);
                lo=max(lo,(-b-j)/a);
                hi=min(hi,(-b+j)/a);
            }
            else if(c>0)return 0;
            if(hi<=lo)return 0;
            // Fill only the missing near field. The radius meets the original cone at
            // the far cap; both value and derivative of the added energy fade to zero.
            const int samples=9;
            float dt=(hi-lo)/samples;
            float sum=0;
            [unroll] for(int k=0;k<samples;++k)
            {
                float t=lo+(k+.5)*dt;
                float z=clamp(oz+dz*t,0,lengthZ);
                float progress=z/lengthZ;
                float w=lerp(r,lengthZ*slope,progress);
                float3 lateral=u+t*v;
                float r2=dot(lateral,lateral)/(w*w);
                float edge=1-smoothstep(.34,1,r2);
                float fade=(1-smoothstep(.18,.95,progress))/(1+z*z*.52);
                sum+=edge*fade*r/w;
            }
            float strength=sum*dt*_Rays[i].y;
            return half4(_Radiance[i].rgb*strength,0);
        }

        // Nine points on the actual tilted lens. Evaluate per quad vertex, in camera depth.
        // A small allowance covers the curved glass without admitting a foreground actor.
        float Seen(float3 sampleWS)
        {
            float4 pos=TransformWorldToHClip(sampleWS);
            float2 uv=pos.xy/max(.001,pos.w)*.5+.5;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y=1-uv.y;
            #endif
            if(pos.w<=0||any(uv<0)||any(uv>1))return 0;
            float raw=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r;
            float scene=LinearEyeDepth(raw,_ZBufferParams);
            return smoothstep(-.026,-.003,scene-pos.w);
        }
        float LensVisibility(uint i,float radiusScale)
        {
            float3 p=_Origins[i].xyz,n=_Axes[i].xyz;
            float3 side=normalize(cross(abs(n.y)<.96?float3(0,1,0):float3(1,0,0),n));
            float3 u=side*_Origins[i].w*radiusScale, v=cross(n,u);
            float a=Seen(p)*.24;
            a+=.12*(Seen(p+u)+Seen(p-u)+Seen(p+v)+Seen(p-v));
            a+=.07*(Seen(p+u+v)+Seen(p-u+v)+Seen(p+u-v)+Seen(p-u-v));
            return smoothstep(.03,.97,a);
        }
        float Size(uint i){return clamp(.245*_Rects[i].w,_Gate.y*.055,_Gate.y*.079);}
        Quad PupilVertex(uint v:SV_VertexID,uint i:SV_InstanceID)
        {
            float2 p=_Rects[i].xy;
            float2 extent=3.65*Size(i)*float2(1/_Gate.x,1);
            Quad o=Rect(v,i,_Rays[i].z>.0001?float4(p-extent,p+extent):0);
            o.visibility=LensVisibility(i,.23);
            return o;
        }
        half4 PupilPixel(Quad q):SV_Target
        {
            uint i=q.index;
            float4 p=_Rects[i];
            float2 delta=(q.uv-p.xy)*float2(_Gate.x,1)/Size(i);
            float shape=exp(-.5*dot(delta,delta));
            float3 color=lerp(_Radiance[i].rgb,1,.10);
            return half4(.83*shape*color*(q.visibility*_Rays[i].z*_Rays[i].w*_Response.y),0);
        }

        // A fixture-owned luminous cross. The center is world anchored, but the pupil's
        // long axis follows the sensor even when the camera rolls. No scene-color input.
        float Reach(uint i)
        {
            return _Gate.y*(.72+.25*saturate(_Rays[i].z*.12));
        }
        Quad BladeVertex(uint v:SV_VertexID,uint i:SV_InstanceID)
        {
            float2 p=_Rects[i].xy;
            float2 extent=Reach(i)*float2(1.94/_Gate.x,1.04);
            Quad o=Rect(v,i,_Rays[i].z>.0001?float4(p-extent,p+extent):0);
            o.visibility=LensVisibility(i,.16);
            return o;
        }
        float Blade(float2 x,float span,float width,float px)
        {
            float t=abs(x.x)/span;
            float k=saturate(1-t);
            float w=width*(.23+.77*k*k);
            float aa=sqrt(w*w+.24*px*px);
            float v=abs(x.y)/aa;
            return (exp2(-1.8*v*v)+.24*exp2(-.105*v*v))*(w/aa)*k*k;
        }
        half4 BladePixel(Quad q):SV_Target
        {
            uint i=q.index;
            float scale=Reach(i);
            float2 v=(q.uv-_Rects[i].xy)*float2(_Gate.x,1)/scale;
            float px=max(.0003,fwidth(v.y));
            float2 diagonal=float2(v.x+v.y,v.y-v.x)*.70710678;
            float3 c=lerp(_Radiance[i].rgb,1,.16);
            float center=exp2(-76*dot(v,v));
            float h=Blade(v,lerp(.83,1.91,_Gate.z),.034,px);
            float upright=Blade(v.yx,.82,.026,px);
            float crossLight=Blade(diagonal,.83,.026,px)+Blade(diagonal.yx,.83,.026,px);
            float3 edge=lerp(c,lerp(float3(.53,.77,1),float3(1,.53,.37),smoothstep(.85,1.28,abs(v.x))),
                .34*smoothstep(.45,1.52,abs(v.x)));
            float3 shine=center*c*.31+edge*h*lerp(.39,.60,_Gate.z)+c*(.36*upright+.29*crossLight);
            return half4(shine*(q.visibility*_Rays[i].z*_Response.x),0);
        }
        half4 AddStar(Varyings q):SV_Target
        {
            half3 v=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,q.texcoord,0).rgb;
            return half4(v,0);
        }
        ENDHLSL

        Pass
        {
            Name "Near aperture"
            HLSLPROGRAM
            #pragma vertex ShaftVertex
            #pragma fragment ShaftPixel
            ENDHLSL
        }
        Pass
        {
            Name "Visible pupils"
            HLSLPROGRAM
            #pragma vertex PupilVertex
            #pragma fragment PupilPixel
            ENDHLSL
        }
        Pass
        {
            Name "Add star"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment AddStar
            ENDHLSL
        }
        Pass
        {
            Name "Lamp blades"
            HLSLPROGRAM
            #pragma vertex BladeVertex
            #pragma fragment BladePixel
            ENDHLSL
        }
    }
}
