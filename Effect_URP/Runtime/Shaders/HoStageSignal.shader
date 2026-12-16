Shader "Ho/Effect/URP/Stage Signal"
{
    Properties
    {
        [Header(Procedural content for Graphics.Blit)]
        [IntRange] _Pattern ("画面 / Pattern (0..12)", Range(0,12)) = 4
        _Seconds ("时间 / Show time", Float) = 0
        _Aspect ("有效宽高比 / W:H", Float) = 5
        _Gain ("亮度 / Gain", Range(0,4)) = 1
        _Softness ("图形散焦 / Softness",Range(0,0.18)) = .031
        [HDR] _Ink ("底色 / Ink", Color) = (0.015,0.072,0.19,1)
        [HDR] _Blue ("深蓝 / Blue", Color) = (0.025,0.27,0.65,1)
        [HDR] _Cyan ("青色 / Cyan", Color) = (0.025,0.86,1,1)
        [HDR] _Gold ("金色 / Gold", Color) = (1,0.73,0.18,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            Name "StageSignal"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            CBUFFER_START(UnityPerMaterial)
                float4 _Ink, _Blue, _Cyan, _Gold;
                float _Pattern, _Seconds, _Aspect, _Gain, _Softness;
            CBUFFER_END
            float hash21(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031,.103,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x+q.y)*q.z);
            }
            float2 rot(float2 p, float a)
            {
                float s,c; sincos(a,s,c);
                return float2(c*p.x-s*p.y,s*p.x+c*p.y);
            }
            float star(float2 p, float r)
            {
                p=abs(p)/max(.0001,r);
                float d=pow(p.x,.63)+pow(p.y,.63);
                return 1-smoothstep(.88,1.04,d);
            }
            float sdTile(float2 p, float2 r, float c)
            {
                float2 a=abs(p)-r+c;
                return length(max(a,0))+min(max(a.x,a.y),0)-c;
            }
            // Interlocking pieces on a repeating grid, with independent vertical travel.
            float puzzle(float2 p, float t)
            {
                p*=1.20;
                p+=float2(.27*t,.035*sin(t));
                float2 id=floor(p);
                float2 q=frac(p)-.5;
                float a=fmod(abs(id.x+id.y),2.0);
                float hori=length(float2(.5-abs(q.x),q.y));
                float vert=length(float2(.5-abs(q.y),q.x));
                float d=min(vert,hori);
                float toggle=1-smoothstep(.135,.15,d);
                float edge=step(vert,hori);
                float k=lerp(a,edge,toggle);
                return lerp(k,.5,smoothstep(.41,.505,min(abs(q.x),abs(q.y)))*.12);
            }
            float3 fragments(float2 p,float t,bool dark)
            {
                float3 col=dark?_Ink.rgb*.085:lerp(_Blue.rgb*.66,_Cyan.rgb*.63,.5+.5*sin(p.x*2.1+t+sin(p.y*5-t)));
                // Small soft shapes in the distance. Larger, sharply edged paper in front.
                [unroll] for (int i=0;i<6;i++)
                {
                    float fi=(float)i;
                    float s=lerp(2.8,1.10,fi*.2);
                    float2 z=p*s+float2(fi*41.5+.32*sin(t*.83+fi),t*(.27+.049*fi)+fi*7);
                    float2 id=floor(z);
                    float h=hash21(id+fi);
                    float2 q=frac(z)-.5+float2(h-.5,hash21(id+17.4)-.5)*.32;
                    q=rot(q,t*(.5+h)+h*6.283);
                    float rad=lerp(.11,.235,h);
                    q.x+=q.y*(h-.5)*.44;
                    float d=sdTile(q,float2(rad,rad*(.60+.5*hash21(id-1))),.02+.04*h);
                    float softness=(i<3 ? .085 : .008)+_Softness*(1.30-.19*fi);
                    float mask=1-smoothstep(-softness,softness,d);
                    float3 cold=lerp(_Blue.rgb,_Cyan.rgb,h);
                    float3 hot=lerp(_Gold.rgb*float3(1,.64,.63),_Gold.rgb*float3(1.2,1.30,1.5),h);
                    float3 tile=(i>=3 && h>(dark?.58:.56))?hot:cold;
                    float visible=dark?step(.24,h):1;
                    col=lerp(col,tile,mask*visible*(i<3?.56:.98));
                }
                return col;
            }
            float4 frag(v2f_img IN):SV_Target
            {
                float2 p=(IN.uv-.5)*float2(max(.01,_Aspect),1);
                float t=_Seconds;
                float r=length(p);
                float a=atan2(p.y,p.x+.000001);
                int mode=(int)round(_Pattern);
                float3 c=_Ink.rgb*.015;
                if(mode==1)
                {
                    float wave=abs(r-1.34-.47*cos(t*2.8));
                    c=lerp(float3(1.15,1.26,1.41),_Cyan.rgb,1-smoothstep(.036,.072,wave));
                    c=lerp(c,_Gold.rgb*1.52,star(rot(p,.17*t),.26)*smoothstep(-.3,.7,sin(t*4)));
                    c=lerp(c,_Blue.rgb*1.45,star(float2(abs(p.x)-1.93,p.y+.04*sin(t)),.27));
                }
                else if(mode==2)
                {
                    float streak=abs(p.y+.002*cos(4*t+p.x*6));
                    float fill=exp(-abs(p.x)*.85)*exp(-p.y*p.y*2.8);
                    c=float3(.009,.011,.018)+fill*.056+(.35+.58*exp(-abs(p.x)*3))*exp(-streak*115);
                }
                else if(mode==3) c=1.36;
                else if(mode==4)
                {
                    float u=.5+.5*sin(2.42*p.x+t*1.7);
                    c=lerp(_Blue.rgb,_Cyan.rgb,.3+.7*u);
                    float l=sin(76*p.x+sin(p.y*8+t)*.42+2*t);
                    c*=.78+.34*puzzle(p,t)+.10*l;
                    float2 q=p*2.55+float2(.25*t,.33*t);
                    float2 h=floor(q);
                    q=frac(q)-.5;
                    float pin=star(q,.11+.045*sin(t*5+hash21(h)*11));
                    float plus=1-smoothstep(.011,.02,min(abs(q.x),abs(q.y)));
                    plus*=1-smoothstep(.062,.077,max(abs(q.x),abs(q.y)));
                    c=lerp(c,_Gold.rgb*float3(1.6,1.6,2.35),pin*step(.27,hash21(h)));
                    c+=plus*step(.77,hash21(h+3))*float3(.45,.6,.72);
                }
                else if(mode==5)
                {
                    float v=.5+.5*cos(4*a-4.5*r+t*2.38+.7*sin(3.*r+1.5*t));
                    float s=smoothstep(.08,.94,v);
                    c=lerp(_Blue.rgb*.41,_Cyan.rgb,s);
                    c=lerp(_Cyan.rgb,c,smoothstep(.12,.42,r));
                }
                else if(mode==6)
                {
                    float k=smoothstep(.08,.18,abs(sin(13*a+2*t)));
                    c=lerp(float3(.28,.046,.67),_Cyan.rgb,k);
                    c+=exp(-r*8);
                }
                else if(mode==7)c=_Cyan.rgb;
                else if(mode==8 || mode==9)c=fragments(p,t,mode==9);
                else if(mode==10 || mode==11)
                {
                    // Nine columns by two rows. Keep cell boundaries stationary through cuts.
                    float2 q=IN.uv*float2(9,2);
                    float2 g=abs(frac(q)-.5);
                    float edge=smoothstep(.488,.499,max(g.x,g.y));
                    float2 cell=floor(q);
                    float seed=hash21(cell+34);
                    float stepTime=t*4+seed*.42;
                    float2 k=cell+floor(stepTime)*float2(9.46,3.1);
                    float value=hash21(k);
                    float gray=lerp(.023,.20,seed)+.065*value;
                    float pulse=smoothstep(.62,.74,value);
                    float grain=hash21(floor(p*170)+cell)*.017;
                    float3 base=mode==10?float3(.88,.96,1.0)*gray:lerp(_Blue.rgb,_Cyan.rgb,.27+.73*value);
                    c=lerp(base,1.3,pulse)+grain;
                    c=lerp(c,float3(.97,1,1.1),edge*.91);
                }
                else if(mode==12)
                {
                    float2 s=float2(abs(p.x)-1.15,p.y-.28);
                    float spark=star(s,.27)+.35*star(float2(abs(p.x)-2.22,p.y+.35),.103);
                    float pennant=(1-smoothstep(.002,.021,abs(p.x)-.205*max(0,p.y+.13)))*smoothstep(-.148,-.124,p.y);
                    c=_Ink.rgb*.036+spark*float3(1.21,1.45,1.7)+
                      _Gold.rgb*(1.84*pennant+.15*exp(-length(float2(p.x,p.y-.36))*6));
                }
                return float4(max(0,c*_Gain),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
