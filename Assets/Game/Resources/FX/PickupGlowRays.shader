// Лучи света от предмета на земле (PickupGlow): квадрат всегда лицом к камере (поворот -- в вершинном шейдере,
// для любой камеры), отодвинут за предмет (_Push), лучи медленно крутятся и «дышат»; складывается со светом.
Shader "BeerAndDragon/PickupGlowRays"
{
    Properties
    {
        _MainTex ("Rays", 2D) = "white" {}
        _Color ("Color", Color) = (1, 0.97, 0.88, 0.8)
        _Size ("Size (m)", Float) = 1
        _Push ("Push back (m)", Float) = 0.2
        _Spin ("Spin (rad/s)", Float) = 0.25
        _Pulse ("Pulse", Float) = 0.3
        _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "PickupGlowRays"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Size;
                float _Push;
                float _Spin;
                float _Pulse;
                float _Phase;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 vs = TransformWorldToView(centerWS);
                float ang = _Time.y * _Spin + _Phase;
                float s = sin(ang), c = cos(ang);
                float2 q = v.positionOS.xy * _Size;
                vs.xy += float2(q.x * c - q.y * s, q.x * s + q.y * c);
                vs.z -= _Push;                                      // в пространстве вида камера смотрит в -Z
                o.positionCS = TransformWViewToHClip(vs);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                float pulse = 1.0 + _Pulse * sin(_Time.y * 2.1 + _Phase * 1.7);
                return half4(_Color.rgb, saturate(a * _Color.a * pulse));
            }
            ENDHLSL
        }
    }
}
