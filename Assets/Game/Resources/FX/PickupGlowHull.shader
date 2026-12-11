// Обводка предмета на земле (PickupGlow): копия меша, раздутая наружу (по нормали и от центра предмета -- без щелей
// на острых углах коробок), рисуется изнанкой и складывается со светом (additive): вокруг силуэта -- светлый ореол.
// Лежит в Resources -- попадает в сборку, грузится Resources.Load<Shader>("FX/PickupGlowHull").
Shader "BeerAndDragon/PickupGlowHull"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.97, 0.88, 0.5)
        _Width ("Width (m)", Float) = 0.03
        _Center ("Center (world)", Vector) = (0, 0, 0, 0)
        _Pulse ("Pulse", Float) = 0.25
        _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        ZTest LEqual
        Cull Front

        Pass
        {
            Name "PickupGlowHull"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Width;
                float4 _Center;
                float _Pulse;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                float3 c = p - _Center.xyz;
                float3 radial = dot(c, c) > 1e-8 ? normalize(c) : n;
                float3 dir = normalize(n + radial);                 // нормаль + «от центра»: углы не расходятся
                p += dir * _Width;
                o.positionWS = p;
                o.normalWS = dir;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                float rim = 1.0 - saturate(abs(dot(normalize(i.normalWS), view)));
                float pulse = 1.0 + _Pulse * sin(_Time.y * 3.0 + _Phase);
                float a = _Color.a * lerp(0.35, 1.0, rim) * pulse;
                return half4(_Color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
