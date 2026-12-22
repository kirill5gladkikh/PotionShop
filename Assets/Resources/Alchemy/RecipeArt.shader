Shader "PotionShop/Recipe Art"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(VertexInput input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 art = tex2D(_MainTex, input.uv);
                // Keep the sprite's shading while replacing its original hue with the potion color.
                half value = max(art.r, max(art.g, art.b));
                half highlight = smoothstep(0.82h, 1.0h, value) * 0.42h;
                half3 tint = lerp(input.color.rgb, half3(1.0h, 1.0h, 1.0h), highlight);
                return fixed4(value * tint, art.a * input.color.a);
            }
            ENDCG
        }
    }
}
