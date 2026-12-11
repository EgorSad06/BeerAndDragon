// "Тошнота" для NauseaFeature (виски, как эффект рыбы-фугу): картинку крутит и тянет.
//  - ось растяжения медленно вращается, растяжение "дышит";
//  - завихрение: середину кадра поворачивает сильнее, чем края;
//  - мелкая волна и лёгкое расхождение цветов;
//  - чуть увеличено, края отражены -- за кадром не видно пустоты.
// Сила -- глобальное _NauseaIntensity (0..1), его ставит PlayerStatusEffects.
Shader "Hidden/BeerAndDragon/Nausea"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off Blend Off
        Pass
        {
            Name "Nausea"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _NauseaIntensity;

            float3 Sample(float2 uv)
            {
                uv = 1.0 - abs(1.0 - abs(uv));   // отражение у краёв
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float k = saturate(_NauseaIntensity);
                float t = _Time.y;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = input.texcoord - 0.5;
                p.x *= aspect;

                // растяжение вдоль медленно вращающейся оси
                float a = t * 0.9;
                float2 d = float2(cos(a), sin(a));
                p += d * dot(p, d) * (0.16 * k * sin(t * 1.7));

                // завихрение: в центре поворот сильнее
                float r = length(p);
                float twist = k * 0.45 * sin(t * 0.8) * (1.0 - smoothstep(0.0, 0.9, r));
                float s = sin(twist), c = cos(twist);
                p = float2(c * p.x - s * p.y, s * p.x + c * p.y);

                // волна
                p += k * 0.012 * float2(sin(p.y * 9.0 + t * 2.3), sin(p.x * 7.0 + t * 1.9));

                p *= 1.0 - 0.07 * k;   // чуть ближе -- края не тянутся
                p.x /= aspect;
                float2 uv = p + 0.5;

                float2 off = (uv - 0.5) * 0.008 * k;
                float3 col;
                col.r = Sample(uv + off).r;
                col.g = Sample(uv).g;
                col.b = Sample(uv - off).b;
                return float4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
