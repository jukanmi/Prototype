// URP 의 Sprite-Lit-Default(17.6.0)에 "캐릭터 주변만 동그랗게 비치는 구멍"을 더한 것.
// 구멍 자리와 세기는 SeeThroughView 가 MaterialPropertyBlock 으로 넣는다. 세기 0 이면 원본과 똑같이 그린다.
Shader "Prototype/SpriteLitSeeThrough"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _HoleCenter("Hole Center (World)", Vector) = (0,0,0,0)
        _HoleRadius("Hole Radius", Float) = 0.78
        _HoleSoftness("Hole Softness", Range(0.01, 1)) = 0.15
        _HoleAlpha("Hole Alpha", Range(0, 1)) = 0.12
        [HideInInspector] _HoleStrength("Hole Strength", Range(0, 1)) = 0
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        // Legacy properties. They're here so that materials using this shader can gracefully fallback to the legacy sprite shader.
        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
                float2 holeOffset  : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _HoleCenter;
                float _HoleRadius;
                float _HoleSoftness;
                float _HoleAlpha;
                float _HoleStrength;
            CBUFFER_END

            // 화면 평면에서 잰다. 기둥과 캐릭터는 깊이가 달라 월드 거리로 재면 원이 어긋난다.
            float2 HoleOffset(float3 positionOS)
            {
                return TransformWorldToView(TransformObjectToWorld(positionOS)).xy
                     - TransformWorldToView(_HoleCenter.xyz).xy;
            }

            half HoleFade(float2 offset)
            {
                float outside = smoothstep(_HoleRadius * (1.0 - _HoleSoftness), _HoleRadius, length(offset));
                return lerp(1.0, lerp(_HoleAlpha, 1.0, outside), _HoleStrength);
            }

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.holeOffset = HoleOffset(input.positionOS);

                return o;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                half4 color = input.color;
                color.a *= HoleFade(input.holeOffset);
                return CommonLitFragment(input, color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
                float4 _HoleCenter;
                float _HoleRadius;
                float _HoleSoftness;
                float _HoleAlpha;
                float _HoleStrength;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;

                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                // Setup instancing for SpriteFlip is used in NormalsRenderingShared
                SetUpSpriteInstanceProperties();

                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float2 holeOffset  : TEXCOORD4;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
          
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            // NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _HoleCenter;
                float _HoleRadius;
                float _HoleSoftness;
                float _HoleAlpha;
                float _HoleStrength;
            CBUFFER_END

            // 화면 평면에서 잰다. 기둥과 캐릭터는 깊이가 달라 월드 거리로 재면 원이 어긋난다.
            float2 HoleOffset(float3 positionOS)
            {
                return TransformWorldToView(TransformObjectToWorld(positionOS)).xy
                     - TransformWorldToView(_HoleCenter.xyz).xy;
            }

            half HoleFade(float2 offset)
            {
                float outside = smoothstep(_HoleRadius * (1.0 - _HoleSoftness), _HoleRadius, length(offset));
                return lerp(1.0, lerp(_HoleAlpha, 1.0, outside), _HoleStrength);
            }

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color *_Color * unity_SpriteColor;
                o.holeOffset = HoleOffset(input.positionOS);
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                half4 color = input.color;
                color.a *= HoleFade(input.holeOffset);
                return CommonUnlitFragment(input, color);
            }
            ENDHLSL
        }
    }
}
