// Луна в небе (SkyMoon): картинка-диск без освещения, вырезка по альфе.
// Дымка RetroColor целиком закрашивает всё, у чего в текстуре глубины -- небо (на Lvl2 skyFog = 1), а настоящая
// луна на сотнях метров утонула бы в дымке. Поэтому луна пишет в глубину «поддельное» расстояние _HazeDistance:
// дымка ложится на неё как на предмет в _HazeDistance метрах -- слегка. А чтобы дома, деревья и рыбы всё равно
// закрывали луну, она рисуется двумя материалами этого шейдера (очередь задаёт порядок, между вырезкой 2450
// и концом непрозрачных 2500):
//  1) маска (2498): обычная проверка глубины на настоящем месте луны, без цвета и глубины -- отмечает в трафарете
//     бит _StencilBit там, где луну ничто не закрывает;
//  2) цвет (2499): только в отмеченных пикселях -- цвет и поддельная глубина (_FakeDepth = 1), бит стирается.
// Так -- в каждом проходе, что пишет глубину: основной (UniversalForward), и предпроходы DepthOnly / DepthNormals
// (SSAO по нормалям -- текстура глубины для дымки берётся из предпрохода, а не копируется после непрозрачных).
// Состояние (проверка глубины, запись, трафарет) -- из свойств материала, их ставит Level2Tool.MoonMaterial.
Shader "BeerAndDragon/SkyMoon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Moon", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _HazeDistance ("Haze as at (m)", Float) = 30
        [MaterialToggle] _FakeDepth ("Write fake depth", Float) = 1
        [IntRange] _StencilBit ("Stencil bit", Range(0, 255)) = 8
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil comp", Float) = 3
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil pass", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 8
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        _ColorMask ("Color mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest+49" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        ZTest [_ZTest]
        ZWrite [_ZWrite]
        Stencil { Ref [_StencilBit] ReadMask [_StencilBit] WriteMask [_StencilBit] Comp [_StencilComp] Pass [_StencilPass] }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor;
            float _Cutoff, _HazeDistance, _FakeDepth, _StencilBit, _StencilComp, _StencilPass, _ZTest, _ZWrite, _ColorMask;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            return o;
        }

        half4 Moon(Varyings i, out float depth)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
            clip(c.a - _Cutoff);
            float4 p = mul(UNITY_MATRIX_P, float4(0, 0, -_HazeDistance, 1));   // глубина точки в _HazeDistance м
            depth = _FakeDepth > 0.5 ? p.z / p.w : i.positionCS.z;              // маска -- настоящая глубина луны
            return c;
        }
        ENDHLSL

        Pass
        {
            Name "SkyMoon"
            Tags { "LightMode"="UniversalForward" }
            ColorMask [_ColorMask]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i, out float depth : SV_Depth) : SV_Target { return half4(Moon(i, depth).rgb, 1); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i, out float depth : SV_Depth) : SV_Target { Moon(i, depth); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ColorMask [_ColorMask]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i, out float depth : SV_Depth) : SV_Target
            {
                Moon(i, depth);
                return half4(normalize(_WorldSpaceCameraPos - i.positionWS), 0);   // лицом к камере
            }
            ENDHLSL
        }
    }
    Fallback Off
}
