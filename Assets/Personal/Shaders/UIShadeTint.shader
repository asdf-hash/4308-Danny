// UI shader for greyscale gear icons: the Image colour is the clothing colour, the texture only
// supplies shading. Grey is normalised by _Gain (1 / the icon's median grey) so mid-tones show the
// exact colour, darker areas shade it, brighter areas lift it toward white.
Shader "SlopeSmart/UI Shade Tint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Gain ("Shading Gain", Float) = 3
        _Highlight ("Highlight To White", Range(0, 1)) = 0.6
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest (8 = UI overlay, 4 = in the world)", Float) = 8

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [_ZTest]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Gain;
            float _Highlight;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float s = lum * _Gain;
                float3 shaded = s <= 1.0
                    ? i.color.rgb * s
                    : lerp(i.color.rgb, 1.0.xxx, saturate((s - 1.0) * _Highlight));
                return fixed4(shaded, tex.a * i.color.a);
            }
            ENDCG
        }
    }
}
