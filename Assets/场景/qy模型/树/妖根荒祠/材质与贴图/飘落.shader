Shader "Yaogen/Reference/Drift"
{
    Properties {
        [MainTexture] _BaseMap ("Sprite", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Rate ("Speed", Range(0,2)) = 1
        _Distance ("Fall multiplier", Range(0,2)) = 1
        _Size ("Size", Range(.25,2)) = 1
        _Phase ("Time offset", Float) = 0
        [Toggle] _Leaf ("Needle", Float) = 0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+5" "RenderType"="TransparentCutout" }
        Pass {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
              half4 _BaseColor;
              float _Rate,_Distance,_Size,_Phase,_Leaf;
            CBUFFER_END
            struct V {float3 p:POSITION; float2 uv:TEXCOORD0; float4 seed:TEXCOORD1;};
            struct F {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 anim:TEXCOORD1;};
            F vert(V v) {
                float4 s=v.seed;
                float f=frac((_Time.y*_Rate+_Phase)*s.y/9.+s.x);
                float t=f*9.;
                float angle=t*s.z+s.x*10.;
                float3 drift=float3(.275*t+.3*sin(t*s.z+s.x*6.28),-.42*t*s.y*_Distance,
                                    -.16*t-.30*cos(t*s.z*.8+s.x*3.));
                float3 view=TransformWorldToView(TransformObjectToWorld(v.p+drift));
                float scale=length(TransformObjectToWorldDir(float3(0,1,0),false));
                view.xy+=(v.uv-.5)*s.w*_Size*scale;
                F o;
                o.pos=mul(UNITY_MATRIX_P,float4(view,1));
                o.anim=float4(angle,smoothstep(0.,.06,f)*(1.-smoothstep(.7,1.,f)),ComputeFogFactor(o.pos.z),s.x);
                o.uv=v.uv-.5;
                return o;
            }
            half4 frag(F i):SV_Target {
                float a=i.anim.x;
                float2 uv=mul(float2x2(cos(a),sin(a),-sin(a),cos(a)),i.uv);
                uv.x*=1.+.6*abs(sin(a*.7));
                half4 c=_BaseColor;
                if(_Leaf>.5) {
                    float2 q=uv*float2(4.8,1.);
                    c.a*=1.-smoothstep(.38,.48,length(q));
                    c.rgb*=.72+.36*i.anim.w;
                } else {
                    c*=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv+.5);
                }
                clip(c.a*i.anim.y-.35);
                return half4(MixFog(c.rgb,i.anim.z),1);
            }
            ENDHLSL
        }
    }
}
