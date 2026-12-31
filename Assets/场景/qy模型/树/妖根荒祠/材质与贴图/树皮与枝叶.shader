Shader "Yaogen/Reference/Tree"
{
    Properties {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _Kind ("Surface", Float) = 0
        _Cutoff ("Cutout", Range(0,1)) = 0
        _Wind ("Wind", Range(0,2)) = 0
        _MossA ("Moss shadow", Color) = (.04,.06,.02,1)
        _MossB ("Moss light", Color) = (.15,.2,.06,1)
        _Moss ("Moss", Range(0,1)) = 0.95
        _Bias ("Coverage bias", Range(-1,1)) = -0.3
        _Bump ("Relief", Range(0,1)) = 0.55
        _Streak ("Streaks", Range(0,1)) = 0.38
        _Detail ("Detail", Range(0,1)) = 0.6
        _Glow ("Blossom glow", Color) = (0,0,0,1)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        ZWrite On
        HLSLINCLUDE
        #define BOTANIC 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_TexelSize, _BaseColor, _MossA, _MossB, _Glow;
        float _Kind, _Cutoff, _Wind, _Moss, _Bias, _Bump, _Streak, _Detail, _Cull;
        CBUFFER_END
        float3 _LightDirection, _LightPosition;
        struct InData {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
            float3 source : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Vary {
            float4 p : SV_POSITION;
            float3 ws : TEXCOORD0;
            float3 n : TEXCOORD1;
            float3 refpos : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half3 c : TEXCOORD4;
            float fog : TEXCOORD5;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Vary vert(InData v) {
            Vary o=(Vary)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 p=v.vertex.xyz;
            #ifdef BOTANIC
            float w=0.6*sin(1.25*_Time.y+dot(v.source.xz,float2(0.45,0.30)))+
                    0.3*sin(2.6*_Time.y+dot(v.source.xy,float2(0.8,1.1)));
            p+=_Wind*w*float3(.03,.008,-.022);
            #endif
            o.ws=TransformObjectToWorld(p);
            o.p=TransformWorldToHClip(o.ws);
            o.n=TransformObjectToWorldNormal(v.normal);
            o.uv=v.uv;
            o.c=v.color.rgb;
            o.refpos=v.source;
            o.fog=ComputeFogFactor(o.p.z);
            return o;
        }
        Vary shadowVert(InData v){
            Vary o=vert(v);
            #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 l=normalize(_LightPosition-o.ws);
            #else
            float3 l=_LightDirection;
            #endif
            o.p=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws,o.n,l)));
            return o;
        }
        half3 sampleAlbedo(Vary i){
            half3 color = i.c*_BaseColor.rgb;
            #ifdef BOTANIC
            if (_Cutoff>0) {
                half4 tap=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                float2 xy=i.uv*_BaseMap_TexelSize.zw;
                float2 a=ddx(xy),b=ddy(xy);
                float lod=0.5*log2(max(1.,max(dot(a,a),dot(b,b))));
                clip(tap.a*(1.0+lod*.30)-_Cutoff);
                color*=tap.rgb;
            }
            #endif
            return color;
        }
        half4 depth(Vary i) : SV_Target { return half4(sampleAlbedo(i),1); }

        // 3D simplex field sampled in the reference object's original coordinate space.
        float4 hashCorners(float4 a){
            float4 q=a*(34*a+10);
            return q-floor(q/289.)*289.;
        }
        float field(float3 v) {
            float3 cell=floor(v+dot(v,float3(1,1,1))/3.);
            float3 p=v-cell+dot(cell,float3(1,1,1))/6.;
            float3 up=step(p.yzx,p);
            float3 u=min(up,1.-up.zxy),w=max(up,1.-up.zxy);
            float3 q=p-u+1./6.,r=p-w+1./3.,s=p-0.5;
            cell-=289.*floor(cell/289.);
            float4 a=hashCorners(cell.z+float4(0,u.z,w.z,1));
            a=hashCorners(a+cell.y+float4(0,u.y,w.y,1));
            a=hashCorners(a+cell.x+float4(0,u.x,w.x,1));
            a-=49.*floor(a/49.);
            float4 gx=floor(a/7.), gy=a-7.*gx;
            gx=(gx*2.-6.5)/7.; gy=(gy*2.-6.5)/7.;
            float4 gz=1.-abs(gx)-abs(gy);
            float4 flip=step(gz,0.);
            gx-=flip*(floor(gx)*2.+1.);
            gy-=flip*(floor(gy)*2.+1.);
            float4 invmag=1.792842914-.85373472*(gx*gx+gy*gy+gz*gz);
            float4 weights=max(0.,.6-float4(dot(p,p),dot(q,q),dot(r,r),dot(s,s)));
            weights*=weights;
            float4 dots=gx*float4(p.x,q.x,r.x,s.x)+gy*float4(p.y,q.y,r.y,s.y)+gz*float4(p.z,q.z,r.z,s.z);
            return 42.*dot(weights*weights,dots*invmag);
        }
        float layers(float3 p){
            float value=0.,amp=.5;
            [unroll] for(int z=0;z<4;z++){value+=amp*field(p); p=2.02*p+float3(1.7,9.2,4.1); amp*=.5;}
            return value;
        }
        float3 relief(float3 p,float3 n,float h) {
            float3 a=ddx(p), b=ddy(p);
            float3 tx=cross(b,n), ty=cross(n,a);
            float det=dot(a,tx);
            float3 g=tx*ddx(h)+ty*ddy(h);
            return normalize(n-sign(det)*g/max(1e-8,abs(det)));
        }
        half4 forwardPass(Vary i) : SV_Target {
            float3 n=normalize(i.n);
            float3 p=i.refpos;
            float3 albedo=sampleAlbedo(i);
            #ifdef BOTANIC
            if(_Kind<.5) {
                float a=i.uv.y*6.2831853;
                float3 q=float3(cos(a)*.85,sin(a)*.85,i.uv.x*.95);
                float bark=field(q*float3(2.4,2.4,2.7)+7.);
                float grain=lerp(field(q),bark,.38);
                float l=layers(p*.45), d=field(p*1.7);
                albedo*=.8+.34*smoothstep(-.55,.65,grain)+.14*l;
                albedo*=.5+.5*smoothstep(-.6,-.12,grain);
                float moss=_Moss*smoothstep(.5,.88,n.y*.8+.55*l+.25*d+_Bias);
                albedo=lerp(albedo,lerp(_MossA.rgb,_MossB.rgb,smoothstep(-.6,.7,d+.3*bark)),moss);
                n=relief(i.ws,n,(.06*grain+.03*moss)*_Bump*(.35+.65*_Detail));
            }
            #else
            float l=layers(.32*p),d=field(p*1.45),fleck=field(4.3*p+3.);
            float streak=field(p*float3(2.4,.28,2.4));
            float wall=1.-abs(n.y);
            albedo*=.9+.16*l+_Detail*(.06*d+.05*fleck);
            albedo*=1.-_Streak*wall*smoothstep(-.15,.85,streak)*(.5+.5*_Detail);
            albedo+=(albedo*float3(.1,.09,0)+.03)*.5*_Detail*smoothstep(.48,.8,field(2.6*p+13.));
            float moss=smoothstep(.32,.72,.85*n.y+.60*l+.28*d+_Bias);
            moss=max(moss,.55*wall*smoothstep(.7,.95,.75*l+.45*d+.15*fleck+.5*_Bias))*_Moss;
            albedo=lerp(albedo,lerp(_MossA.rgb,_MossB.rgb,smoothstep(-.7,.8,d+.5*fleck)),moss);
            float height=.22*d+.07*fleck+.10*moss+.012*field(9.*p)+.05*wall*streak;
            n=relief(i.ws,n,height*_Bump*_Detail);
            #endif
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
            float4 sc=ComputeScreenPos(TransformWorldToHClip(i.ws));
            #else
            float4 sc=TransformWorldToShadowCoord(i.ws);
            #endif
            Light sun=GetMainLight(sc);
            half3 sky=lerp(half3(.065,.059,.047),half3(.238,.269,.298),saturate(n.y*.5+.5));
            half3 bounce=half3(.13,.15,.18)*saturate(dot(n,normalize(float3(30,14,12))));
            half3 direct=sun.color*sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(n,sun.direction));
            half3 rgb=albedo*(sky+bounce+direct)+_Glow.rgb;
            return half4(MixFog(rgb,i.fog),1);
        }
        ENDHLSL
        Pass {
            Name "ForwardLit" Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment forwardPass
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex shadowVert
            #pragma fragment depth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment depth
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
