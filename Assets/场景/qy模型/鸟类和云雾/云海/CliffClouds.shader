Shader "JiangYue/Sanctuary/Cliff Clouds"
{
    Properties
    {
        _Crest ("云冠", Color) = (0.968,0.957,0.928,1)
        _Belly ("云腹", Color) = (0.557,0.636,0.701,1)
        _Opacity ("浓度", Range(0,1)) = 0.97
        _Speed ("飘动速度", Range(0,2)) = 1
        _Drift ("横移幅度（米）", Range(0,3)) = 1.65
        _Soft ("轮廓柔度", Range(0.012,0.15)) = 0.053
        [HideInInspector] _TimeOffset ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "RenderType" = "Transparent" "DisableBatching" = "True" }
        Pass
        {
            Name "Cloudlet"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Crest, _Belly;
                float _Opacity, _Speed, _Drift, _Soft, _TimeOffset;
            CBUFFER_END

            struct Attributes { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 cloudUV : TEXCOORD0;
                float4 form : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                float3 center = TransformObjectToWorld(float3(0,0,0));
                float seed = dot(center.xz,float2(.771,1.315));
                float t = (_Time.y + _TimeOffset) * _Speed;
                float beat = t*(.133+.021*sin(seed*.37)) + seed;
                center.z += _Drift * sin(beat);
                center.x += .32 * _Drift * sin(beat*.77 + seed);
                center.y += .23 * sin(beat*1.46 + .4);
                float2 extent = float2(length(TransformObjectToWorldDir(float3(1,0,0),false)),
                                       length(TransformObjectToWorldDir(float3(0,1,0),false)));
                // Keep the silhouette legible as the camera pitches over the rim.
                float3 view = TransformWorldToView(center);
                view.xy += i.position.xy * extent;
                Varyings o;
                o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                o.cloudUV = (i.uv-.5) * float2(2.34,1.18);
                o.cloudUV.x *= sin(seed*1.75) < 0 ? -1.0 : 1.0;
                o.form = float4(sin(seed*2.21),cos(beat*1.33),sin(seed*.54),-view.z);
                return o;
            }

            float oval(float2 p, float2 c, float2 r)
            {
                return (length((p-c)/r)-1.0)*r.y;
            }
            float blendLobes(float a, float b, float k)
            {
                float h = saturate(1-abs(a-b)/k);
                return min(a,b)-h*h*k*.25;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.cloudUV;
                float bias = i.form.x, breath = i.form.y, lean = i.form.z;
                p.y += .019*breath*(p.x*p.x-.3);
                float dome = oval(p, float2(.133+.065*bias,.014), float2(.646+.041*lean,.414+.032*breath));
                float right = oval(p, float2(.54,-.049), float2(.40+.031*bias,.328+.043*lean));
                float shoulder = oval(p, float2(-.35,.004+.044*bias), float2(.381,.311+.047*lean));
                float wisp = oval(p, float2(-.735,-.135+.019*breath), float2(.248+.024*lean,.214+.034*bias));
                float d = blendLobes(blendLobes(dome,right,.122),shoulder,.095);
                d = blendLobes(d,wisp,.056);
                float blur = max(_Soft*.70,.62*fwidth(d));
                float coverage = 1-smoothstep(-blur,blur,d);
                // A broad band of indirect light wraps under the ivory crest.
                float arch = p.y + .345*(p.x-.09)*(p.x-.09) + .028*abs(p.x+.45);
                float sun = smoothstep(-.066,.377,arch+.06*breath);
                float rim = smoothstep(-.236,.006,d) * (.28+.26*smoothstep(-.27,.2,p.y));
                float pearl = saturate(.104+.65*sun+rim*(1.17-.75*sun)+.065*lean);
                pearl += (.84-pearl)*.61*(1-smoothstep(-.82,-.52,p.x));
                half3 col = lerp(_Belly.rgb*float3(1.14,1.024,.945), _Crest.rgb*.954, saturate(pearl));

                float depth = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float sceneZ = unity_OrthoParams.w>.5 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth,_ZBufferParams);
                float gap = sceneZ-i.form.w;
                if (_CameraDepthTexture_TexelSize.z>4 && gap>-.2)
                    coverage *= smoothstep(0,1.04,gap);
                return half4(col,coverage*_Opacity);
            }
            ENDHLSL
        }
    }
}
