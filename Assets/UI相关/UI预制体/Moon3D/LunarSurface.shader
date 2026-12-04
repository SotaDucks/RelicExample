Shader "Kaoru/HUD Lunar Surface"
{
    Properties
    {
        [NoScaleOffset] _LunarSurface("Lunar color and relief", 2D) = "gray" {}
        _DayTint("Sunlight tint", Color) = (1, 0.95, 0.88, 1)
        _NightTint("Earthshine tint", Color) = (0.56, 0.68, 0.88, 1)
        _BloodTint("Blood moon tint", Color) = (1, 0.48, 0.26, 1)
        _Exposure("Exposure", Range(0, 3)) = 1.35
        _Earthshine("Earthshine", Range(0, 0.3)) = 0.11
        _Relief("Crater relief", Range(0, 4)) = 1.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            Texture2D _LunarSurface;
            SamplerState sampler_LunarSurface;
            float4 _LunarSurface_TexelSize;
            float4 _DayTint, _NightTint, _BloodTint;
            float _Exposure, _Earthshine, _Relief;

            float4x4 _MoonProjection;
            float3 _SunDirection;
            float _BloodMoon;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalOS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = mul(_MoonProjection, float4(input.positionOS, 1));
                output.normalOS = input.normalOS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalOS);
                const float3 north = float3(-0.174, 0.985, 0);
                const float3 east = float3(0.985, 0.174, 0);
                float latitude = asin(clamp(dot(normal, north), -1, 1));
                float longitude = atan2(dot(normal, east), normal.z);
                float2 uv = float2(longitude * 0.159155, latitude * 0.318310) + 0.5;
                float4 surface = _LunarSurface.Sample(sampler_LunarSurface, uv);

                // The alpha channel holds the signed local relief, centered on 0.5.
                float2 du = float2(_LunarSurface_TexelSize.x * 2, 0);
                float2 dv = float2(0, _LunarSurface_TexelSize.y * 2);
                float slopeU = _LunarSurface.Sample(sampler_LunarSurface, uv + du).a -
                    _LunarSurface.Sample(sampler_LunarSurface, uv - du).a;
                float slopeV = _LunarSurface.Sample(sampler_LunarSurface, uv + dv).a -
                    _LunarSurface.Sample(sampler_LunarSurface, uv - dv).a;
                float3 tangent = cross(north, normal);
                tangent *= rsqrt(max(dot(tangent, tangent), 0.06));
                float3 bitangent = cross(normal, tangent);
                float3 reliefNormal = normalize(normal - _Relief * (slopeU * tangent + slopeV * bitangent));

                float light = saturate(dot(reliefNormal, _SunDirection));
                float view = saturate(normal.z);
                float horizon = smoothstep(-0.07, 0.04, dot(normal, _SunDirection));
                // Lommel-Seeliger scattering keeps lunar highlands visible near the limb.
                float diffuse = light / max(view + light, 0.08);
                float daylight = (1.6 * diffuse + 0.2 * light) * horizon;

                float3 dayTint = lerp(_DayTint.rgb, _BloodTint.rgb, _BloodMoon);
                float3 nightTint = lerp(_NightTint.rgb, _BloodTint.rgb * 0.72, _BloodMoon);
                float3 fill = nightTint * (_Earthshine * (0.5 + 0.5 * view));
                return float4(surface.rgb * (daylight * dayTint + fill) * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
