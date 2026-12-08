Shader "ProjectD/Dice Range Indicator"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _SpriteUvRect ("Sprite UV Rect", Vector) = (0,0,1,1)
        [HideInInspector] _BorderFraction ("Border Fraction", Float) = 0.1
        _SourceBorderFraction ("Source Border Fraction", Range(0.001, 0.95)) = 0.095
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex RangeVertex
            #pragma fragment RangeFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _SpriteUvRect;
                float _BorderFraction;
                float _SourceBorderFraction;
            CBUFFER_END

            Varyings RangeVertex(Attributes input)
            {
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings output = CommonUnlitVertex(input);
                output.color = input.color * _Color * unity_SpriteColor;
                return output;
            }

            half4 RangeFragment(Varyings input) : SV_Target
            {
                float2 localUv = (input.uv - _SpriteUvRect.xy) / _SpriteUvRect.zw;
                float2 offset = (localUv - 0.5) * 2.0;
                float radius = length(offset);
                if (radius > 1.0)
                    return half4(0, 0, 0, 0);

                // Remap the source's circular rim independently of the scaled interior.
                float border = clamp(_BorderFraction, 0.001, 0.95);
                float sourceBorder = clamp(_SourceBorderFraction, 0.001, 0.95);
                float innerRadius = 1.0 - border;
                float sourceInnerRadius = 1.0 - sourceBorder;
                float sourceRadius = radius < innerRadius
                    ? radius * sourceInnerRadius / innerRadius
                    : sourceInnerRadius + (radius - innerRadius) * sourceBorder / border;
                float2 sourceUv = 0.5 + offset * (sourceRadius / max(radius, 0.00001)) * 0.5;
                sourceUv = _SpriteUvRect.xy + sourceUv * _SpriteUvRect.zw;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sourceUv) * input.color;
            }
            ENDHLSL
        }
    }
}
