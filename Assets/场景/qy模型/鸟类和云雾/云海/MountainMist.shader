Shader "JiangYue/Sanctuary/Cloud Sea"
{
    Properties
    {
        [NoScaleOffset] _Banks ("云形 • 浓度 / 受光 / 扰动", 2D) = "white" {}
        _Light ("云顶", Color) = (0.99,0.978,0.941,1)
        _Shade ("云底", Color) = (0.564,0.635,0.685,1)
        _Haze ("远雾", Color) = (0.915,0.906,0.88,1)
        _Wind ("风向与速度 (横向 / 纵深)", Vector) = (0.58,0.11,0,0)
        _Scale ("云团大小", Range(0.5,2.0)) = 1
        _Veil ("崖边薄雾", Range(0,1.5)) = 1
        _Rim ("山腰浮雾", Range(0,1.5)) = 1
        [HideInInspector] _TimeOffset ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "MorningMist"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Banks);
            SAMPLER(sampler_Banks);
            CBUFFER_START(UnityPerMaterial)
                float4 _Light, _Shade, _Haze, _Wind;
                float _Scale, _Veil, _TimeOffset, _Rim;
            CBUFFER_END
            struct Input {
                float3 pos : POSITION;
                float4 layer : TEXCOORD0; // cloud scale, wind factor, diffuse opacity, lobe opacity
                float2 edge : TEXCOORD1;  // signed distance from courtyard, layer number
            };
            struct Output {
                float4 pos : SV_POSITION;
                float4 coords : TEXCOORD0;
                float4 weight : TEXCOORD1;
                float3 area : TEXCOORD2;
            };
            Output Vert(Input i)
            {
                Output o;
                float t = _Time.y + _TimeOffset;
                float2 p = float2(-i.pos.z,i.pos.x);
                float2 wind = t * _Wind.xy;
                float id = i.edge.y;
                float2 uv = (p - wind * i.layer.y) / (_Scale * float2(1.25,1.69) * i.layer.x) + id * float2(.412,.751);
                float2 curl = (p - wind * (.19 + .095*id)) / float2(63,45) + id*.36;
                // Stacked surfaces rise and dip into the cliff face. Keep the upper
                // layer feathered where the playable floor drops away.
                float wave = SAMPLE_TEXTURE2D_LOD(_Banks,sampler_Banks,uv,1).r;
                i.pos.y += (wave-.45) * (id < 5 ? 1.52 : .64) + .24*sin(dot(p,float2(.21,.18))-wind.x*.6+id);
                o.pos = TransformObjectToHClip(i.pos);
                o.coords = float4(uv,curl);
                o.weight = float4(i.layer.zw,i.edge.x,id);
                o.area = float3(p,-TransformWorldToView(TransformObjectToWorld(i.pos)).z);
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half3 currents = SAMPLE_TEXTURE2D(_Banks,sampler_Banks,i.coords.zw).rgb;
                float2 drift = float2(currents.b-.5,currents.r-.4)*float2(.055,.022);
                half3 shape = SAMPLE_TEXTURE2D(_Banks,sampler_Banks,i.coords.xy+drift).rgb;
                half fog = smoothstep(.12,.86, .45*shape.b + .55*currents.b);
                half farFade = smoothstep(48,89,length(i.area.xy));
                half3 pearl = lerp(_Shade.rgb,_Light.rgb,saturate(shape.g*1.25-.098+fog*.05));
                half3 air = lerp(_Haze.rgb,_Light.rgb,.26*fog);
                air = lerp(air,_Shade.rgb, .25*(1-fog)*(1-currents.r));
                half mist = i.weight.x * (.87 + .5*fog);
                half tuft = i.weight.y * smoothstep(.07,.83,shape.r) * (.79 + .38*fog);
                half alpha = saturate(mist + tuft);
                half3 col = lerp(air,pearl,saturate(tuft/max(.001,alpha)));
                if (i.weight.w < .5) alpha = 1;
                if (i.weight.w > 2.5) {
                    half edge = smoothstep(-3.8,1.4,i.weight.z + (currents.b-.5)*4 + (shape.r-.5)*2);
                    alpha *= lerp(1,edge,smoothstep(2.5,4.9,i.weight.w));
                    if (i.weight.w > 4.5) alpha *= _Veil;
                    // Soft mist curls over the nearer rocks; feather the side away from the peak.
                    if (i.weight.w > 7.5) {
                        half band = 1 - smoothstep(7.5,25.0,i.weight.z);
                        half plume = smoothstep(.16,.81,shape.r*.83 + (currents.b-.4)*.67);
                        alpha = band * edge * _Rim * 1.25 * i.weight.x * (.93 + .94*plume);
                        col = lerp(_Haze.rgb,pearl,.68);
                    } else if (i.weight.w > 6.5) {
                        half bank = smoothstep(.27,.48, shape.r + .36*(currents.b-.5));
                        alpha = edge*_Veil*(.045 + .79*bank);
                        col = lerp(_Haze.rgb,pearl,.65);
                    }
                }
                float depth = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                float z = unity_OrthoParams.w > .5 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth,_ZBufferParams);
                float gap = z-i.area.z;
                // Feather each stratum independently to avoid contour bands on the rocks.
                if (_CameraDepthTexture_TexelSize.z > 4 && gap > -.2)
                    alpha *= smoothstep(0, i.weight.w > 7.5 ? 2.95 : lerp(2.55,1.44,i.weight.w/7), gap);
                float ledge = smoothstep(1,19,i.weight.z+.055*i.area.y+(currents.b-.5)*7);
                col = lerp(col,_Haze.rgb, .017 + ledge*.21 + farFade*.23);
                col = lerp(col,_Haze.rgb, smoothstep(36,54,-i.area.y)*.56);
                return half4(col,saturate(alpha));
            }
            ENDHLSL
        }
    }
}
