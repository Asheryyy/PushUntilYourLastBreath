// Sprite that sways in the wind: top of the sprite moves, the base stays put.
Shader "Custom/SpriteSway"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Amp ("Sway Amplitude (units)", Float) = 0.05
        _Speed ("Sway Speed", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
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
            float _Amp, _Speed;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                float4 w = mul(unity_ObjectToWorld, v.vertex);   // world space also works when sprites are batched
                // Height 0 (base) .. 1 (top). In a sprite atlas uv.y is atlas space, so TreeSwayAtlas writes this
                // sprite's uv range into the vertex colour (r = bottom, g = top); vertex colours survive batching.
                float h = v.color.g > v.color.r ? saturate((v.uv.y - v.color.r) / (v.color.g - v.color.r)) : v.uv.y;
                h *= h;
                float phase = w.x * 0.35 + w.y * 0.6;
                w.x += (sin(_Time.y * _Speed + phase) + 0.4 * sin(_Time.y * _Speed * 2.3 + phase * 1.7)) * _Amp * h;
                o.pos = mul(UNITY_MATRIX_VP, w);
                o.uv = v.uv;
                o.color = (v.color.g > v.color.r ? fixed4(1, 1, 1, v.color.a) : v.color) * _Color;   // colour carried data, not a tint
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
