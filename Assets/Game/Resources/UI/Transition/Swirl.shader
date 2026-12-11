// Переход между сценами (SceneTransition): картинка закручивается спиралью к центру и размывается по кругу.
// _Amount 0..1: 0 -- картинка как есть, 1 -- закручена в размытую воронку. Центр крутится сильнее краёв.
// _Aspect -- ширина/высота картинки (чтобы спираль была круглой), _Twist -- поворот в центре при 1 (радианы),
// _Blur -- размытие по кругу при 1 (радианы), _Zoom -- насколько картинку «затягивает» к центру, _Darken -- темнеет.
Shader "BeerAndDragon/UI/Swirl"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        _Amount ("Amount", Range(0, 1)) = 0
        _Aspect ("Aspect", Float) = 1.7778
        _Twist ("Twist", Float) = 10
        _Blur ("Blur", Float) = 0.9
        _Zoom ("Zoom", Range(0, 0.9)) = 0.45
        _Darken ("Darken", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define TAPS 14

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float _Amount, _Aspect, _Twist, _Blur, _Zoom, _Darken;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float2 Rotate(float2 p, float a)
            {
                float s, c;
                sincos(a, s, c);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float a = _Amount;
                float2 p = i.uv - 0.5;
                p.x *= _Aspect;
                float maxR = length(float2(0.5 * _Aspect, 0.5));
                float f = saturate(1.0 - length(p) / maxR);
                f *= f;                                             // к центру крутит сильнее
                p *= 1.0 - _Zoom * a;                               // затягивает к центру
                float twist = _Twist * a * f;
                float spread = _Blur * a * (0.25 + f);

                fixed3 sum = 0;
                [unroll] for (int k = 0; k < TAPS; k++)
                {
                    float2 q = Rotate(p, twist + (k / (TAPS - 1.0) - 0.5) * spread);
                    q.x /= _Aspect;
                    sum += tex2D(_MainTex, saturate(q + 0.5)).rgb;
                }
                fixed3 c = sum / TAPS;
                c *= 1.0 - _Darken * a * (1.0 - f * 0.6);           // края темнеют сильнее центра
                return fixed4(c, i.color.a);
            }
            ENDCG
        }
    }
}
