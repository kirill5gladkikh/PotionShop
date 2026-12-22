Shader "Potion Shop/Ready Potion Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _SpriteUV ("Sprite UV Bounds", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            CBUFFER_START(UnityPerMaterial)
                float4 _SpriteUV;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half SampleAlpha(float2 uv)
            {
                float2 inside = step(_SpriteUV.xy, uv) * step(uv, _SpriteUV.zw);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a * inside.x * inside.y;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 size = _MainTex_TexelSize.xy * 5.0;
                half original = SampleAlpha(input.uv);
                half edge = max(max(SampleAlpha(input.uv + float2(size.x, 0)), SampleAlpha(input.uv - float2(size.x, 0))),
                    max(SampleAlpha(input.uv + float2(0, size.y)), SampleAlpha(input.uv - float2(0, size.y))));
                edge = max(edge, max(max(SampleAlpha(input.uv + size * 0.707), SampleAlpha(input.uv - size * 0.707)),
                    max(SampleAlpha(input.uv + size * float2(-0.707, 0.707)), SampleAlpha(input.uv + size * float2(0.707, -0.707)))));
                return half4(input.color.rgb, saturate(edge - original) * input.color.a);
            }
            ENDHLSL
        }
    }
}
