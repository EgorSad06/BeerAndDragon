// Клубы тумана (FogPatch): каждый клуб -- квадрат, всегда повёрнутый к камере (разворачивается в вершинном шейдере
// из центра клуба), внутри -- мягкое пятно с шумом, медленно плывёт, вращается и «дышит».
//  - низ клуба мягко уходит в пол (сравнение с глубиной сцены), без резких срезов;
//  - вблизи камеры клубы прозрачнеют (камера не упирается в стену тумана);
//  - растворение вокруг игрока: клубы ближе _ClearRadius к _Player (по горизонтали) исчезают, край мягкий (_Soft).
//    Радиус задаёт FogPatch: игрок внутри -- растёт, вышел -- сжимается, туман возвращается.
// Данные клуба в вершинах: uv0 = (угол x, угол y, размер, семя), uv1 = (прозрачность клуба, скорость вращения, 0, 0).
Shader "BeerAndDragon/FogPuff"
{
    Properties
    {
        _ColorLow ("Color (bottom)", Color) = (0.22, 0.2, 0.3, 1)
        _ColorHigh ("Color (top)", Color) = (0.52, 0.5, 0.64, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.6
        _Drift ("Drift (m)", Float) = 0.6
        _SoftDepth ("Soft depth (m)", Float) = 0.8
        _NearFade ("Near camera fade (m)", Vector) = (0.6, 2.4, 0, 0)
        _Player ("Player (world)", Vector) = (0, -1000, 0, 0)
        _ClearRadius ("Clear radius", Float) = 0
        _Soft ("Clear edge", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "FogPuff"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorLow, _ColorHigh, _NearFade, _Player;
                float _Opacity, _Drift, _SoftDepth, _ClearRadius, _Soft;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float4 data : TEXCOORD1;      // семя, прозрачность, угол поворота пятна, 0
                float4 screen : TEXCOORD2;
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += Noise(p) * a; p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float seed = v.uv0.w;
                float t = _Time.y;
                float3 c = TransformObjectToWorld(v.positionOS.xyz);
                c.xz += float2(sin(t * 0.13 + seed * 6.28), cos(t * 0.11 + seed * 4.1)) * _Drift;
                c.y += sin(t * 0.27 + seed * 9.0) * 0.07;
                float size = v.uv0.z * (1.0 + 0.07 * sin(t * 0.37 + seed * 5.0));

                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 world = c + (v.uv0.x * right + v.uv0.y * up) * size;

                float alpha = v.uv1.x;
                float dPlayer = distance(c.xz, _Player.xz);
                alpha *= smoothstep(_ClearRadius, _ClearRadius + _Soft, dPlayer);          // растворение у игрока
                alpha *= smoothstep(_NearFade.x, _NearFade.y, distance(c, _WorldSpaceCameraPos)); // не в лицо камере

                o.positionCS = TransformWorldToHClip(world);
                o.corner = v.uv0.xy;
                o.data = float4(seed, alpha, seed * 6.28 + t * v.uv1.y, 0);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (i.data.y <= 0.001) discard;
                float r = length(i.corner);
                float s, cs;
                sincos(i.data.z, s, cs);
                float2 q = float2(i.corner.x * cs - i.corner.y * s, i.corner.x * s + i.corner.y * cs);
                float n = Fbm(q * 1.7 + i.data.x * 13.0 + _Time.y * 0.04);
                float shape = saturate((1.0 - smoothstep(0.25, 1.0, r)) * (0.45 + n * 1.1) - 0.12);

                // мягко в пол и в стены
                float2 uv = i.screen.xy / i.screen.w;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float self = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                shape *= saturate((scene - self) / max(0.01, _SoftDepth));

                float3 col = lerp(_ColorLow.rgb, _ColorHigh.rgb, saturate(i.corner.y * 0.45 + 0.45 + (n - 0.5) * 0.4));
                return half4(col, shape * _Opacity * i.data.y);
            }
            ENDHLSL
        }
    }
}
