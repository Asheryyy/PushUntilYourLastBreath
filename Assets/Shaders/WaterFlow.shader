// River overlay: gentle ripple distortion plus streaks of light flowing down the screen.
Shader "Custom/WaterFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Speed ("Flow Speed", Float) = 1.2
        _Ripple ("Ripple Strength", Float) = 0.0025
        _Shine ("Highlight Strength", Float) = 0.18
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Speed, _Ripple, _Shine;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = i.uv;
                uv.x += sin(uv.y * 90.0 + t * 2.0) * _Ripple;
                uv.y += sin(uv.x * 35.0 + t * 1.3) * _Ripple * 0.5;
                fixed4 c = tex2D(_MainTex, uv) * i.color;

                // two layers of thin highlights drifting downstream (towards lower uv.y)
                float s1 = sin(uv.y * 140.0 + t * 2.0 + sin(uv.x * 17.0 + t * 0.6) * 3.0);
                float s2 = sin(uv.y * 230.0 + t * 3.1 + sin(uv.x * 29.0 - t * 0.5) * 4.0);
                float patch = sin(uv.x * 9.0 + uv.y * 23.0 - t * 0.8) * sin(uv.y * 11.0 + t * 0.4);  // breaks streaks into patches
                float hl = (smoothstep(0.96, 1.0, s1) + 0.5 * smoothstep(0.97, 1.0, s2)) * saturate(patch * 1.5 + 0.3);
                c.rgb += hl * _Shine;

                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
