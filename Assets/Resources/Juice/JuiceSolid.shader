// Solid-colour sprite shader for feedback effects (hit flashes, pixel shards).
// Keeps the sprite's shape (texture alpha) but paints it one colour, unlit, so a flash reads
// as pure white even in dark, lit scenes. Lives in Resources so Juice can load it in builds.
//   _TintByVertex 0: colour = _Color (hit flash; the renderer's tint only affects alpha)
//   _TintByVertex 1: colour = _Color * vertex colour (particles)
Shader "CODENAME/JuiceSolid"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _TintByVertex ("Tint By Vertex Colour", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _TintByVertex;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed3 rgb = lerp(_Color.rgb, _Color.rgb * i.color.rgb, _TintByVertex);
                return fixed4(rgb, tex.a * i.color.a * _Color.a);
            }
            ENDCG
        }
    }
}
