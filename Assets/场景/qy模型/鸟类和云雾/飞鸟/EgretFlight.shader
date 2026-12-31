Shader "JiangYue/Sanctuary/White Birds"
{
    Properties
    {
        _Tint ("羽色", Color) = (1,1,1,1)
        _Size ("鸟的大小", Range(0.45,1.6)) = 1
        _Speed ("飞行速度", Range(0,2)) = 1
        _Beat ("振翅频率", Range(.4,1.6)) = 1
        _Altitude ("高度偏移", Range(-3,8)) = 0
        _Radius ("环飞半径 X / Z", Vector) = (41,41,0,0)
        [HideInInspector] _TimeOffset ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Name "Wings"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Radius;
                float _Size, _Speed, _Beat, _Altitude, _TimeOffset;
            CBUFFER_END
            struct Input {
                float3 pos : POSITION;  // nose towards +Z
                float4 pigment : COLOR;
                float2 joint : TEXCOORD0;
                float4 route : TEXCOORD1; // phase, angular velocity, radial shift, flight height
                float2 bird : TEXCOORD2;  // wingspan scale, individual timing
            };
            struct Output { float4 pos : SV_POSITION; half3 col : COLOR; };
            float3 orbit(float a, float2 radii, float height)
            {
                float r = 2.3*sin(a*3+.4)+1.1*cos(a*5);
                return float3((radii.x+r)*sin(a),height+1.25*sin(a*3-.83), (radii.y+r)*cos(a));
            }
            Output Vert(Input i)
            {
                float time = _Time.y + _TimeOffset;
                float t = time * _Speed;
                float seed = i.bird.y;
                float a = t*i.route.y+i.route.x;
                float2 radii = _Radius.xy + i.route.z + .84*sin(t*.41+seed);
                float3 center = orbit(a,radii,i.route.w+_Altitude);
                float3 fwd = normalize(orbit(a+.008,radii,i.route.w+_Altitude)-center)*sign(i.route.y);
                float3 right = normalize(cross(float3(0,1,0),fwd));
                float3 up = cross(fwd,right);
                float roll = (.15+.11*cos(3*a+.4)+.095*sin(5*a))*sign(i.route.y)+.075*sin(.94*t+seed);
                float3 across = right*cos(roll)-up*sin(roll);
                float3 vertical = up*cos(roll)+right*sin(roll);
                float phase = time*_Beat*(9.55 + .58*sin(seed)) + seed + .35*sin(t*1.7);
                float flap = smoothstep(-.38,.46,sin(time*1.27+seed)+.27*sin(time*.49));
                float lift = .18+.044*sin(t*1.9+seed) + flap*.72*sin(phase);
                // Two hinged spans. Wrists follow shoulders; outer feathers trail the stroke.
                float3 p = i.pos;
                if (i.joint.x > .5) {
                    float span = max(0,abs(p.x)-.105);
                    float inner = min(.79,span);
                    float outer = max(0,span-.79);
                    float bend = lift*.42 - .26 + flap*.66*sin(phase-1.12-outer*.38);
                    p.x = sign(p.x)*(.105+inner*cos(lift)+outer*cos(bend));
                    p.y += inner*sin(lift)+outer*sin(bend);
                    p.z -= outer*(.035+.13*flap*cos(phase-1.23));
                }
                p.y += i.joint.y*(.042*sin(t*2.4+seed)-.041*flap*sin(phase-.62));
                center.y += .44*sin(t*.98+seed)-.085*flap*sin(phase-.8);
                float3 pos = center + (across*p.x+vertical*p.y+fwd*p.z)*_Size*i.bird.x;
                Output o;
                o.pos = TransformObjectToHClip(pos);
                half shade = 1-.066*i.joint.x*abs(sin(lift));
                o.col = i.pigment.rgb * _Tint.rgb * shade;
                return o;
            }
            half4 Frag(Output i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                return half4(i.col,1);
            }
            ENDHLSL
        }
    }
}
