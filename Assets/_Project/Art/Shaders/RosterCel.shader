// Flat-colored cel shading for the roster models: two soft light steps, a rim light, light paint wear, and a dark
// outline drawn as a slightly larger hull. The outline width comes from RosterVisualConfig.
Shader "MetalShift/Roster Cel"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [HDR] _GlowColor("Glow", Color) = (0, 0, 0, 1)
        _ShadeTint("Shade Tint", Color) = (0.52, 0.56, 0.72, 1)
        _ShadeStep("Shade Step", Range(-1, 1)) = 0.05
        _StepSoftness("Step Softness", Range(0.001, 0.5)) = 0.04
        _Highlight("Highlight", Range(0, 1)) = 0.18
        _Rim("Rim Light", Range(0, 1)) = 0.16
        _Wear("Paint Wear", Range(0, 1)) = 0.25
        _OutlineColor("Outline Color", Color) = (0.03, 0.035, 0.05, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Every pass declares the same block, so the SRP Batcher can batch this shader.
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _GlowColor;
            half4 _ShadeTint;
            half4 _OutlineColor;
            half _ShadeStep;
            half _StepSoftness;
            half _Highlight;
            half _Rim;
            half _Wear;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                output.positionOS = input.positionOS.xyz;
                output.fog = half(ComputeFogFactor(output.positionCS.z));
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float nearSide = lerp(lerp(Hash(cell), Hash(cell + float3(1, 0, 0)), f.x),
                                  lerp(Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)), f.x), f.y);
                float farSide = lerp(lerp(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), f.x),
                                 lerp(Hash(cell + float3(0, 1, 1)), Hash(cell + float3(1, 1, 1)), f.x), f.y);
                return lerp(nearSide, farSide, f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = half3(GetWorldSpaceNormalizeViewDir(input.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                // Short streaks of scuffed paint, in object space so they stay on the part as it moves.
                float streaks = Noise(input.positionOS * float3(7.0, 2.6, 7.0)) * Noise(input.positionOS * 19.0);
                half scuff = half(smoothstep(0.42, 0.52, streaks)) * _Wear;
                half3 paint = lerp(_BaseColor.rgb, _BaseColor.rgb * 0.45 + 0.06, scuff);

                half facing = dot(normal, light.direction);
                half lit = smoothstep(_ShadeStep - _StepSoftness, _ShadeStep + _StepSoftness, facing) * smoothstep(0.35, 0.65, light.shadowAttenuation);
                half3 color = paint * lerp(_ShadeTint.rgb, half3(1, 1, 1), lit) * light.color;
                color += paint * max(half3(0, 0, 0), SampleSH(normal)) * 0.35;

                half3 halfway = normalize(light.direction + view);
                half spark = smoothstep(0.90, 0.93, dot(normal, halfway)) * lit * (1.0 - scuff);
                half rim = smoothstep(0.66, 0.74, 1.0 - saturate(dot(normal, view))) * (0.35 + 0.65 * lit);
                color += light.color * (spark * _Highlight + rim * _Rim) * (0.25 + paint);
                color += _GlowColor.rgb * _BaseColor.rgb;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        // Drawn by URP together with the pass above: a hull pushed out along the smoothed normals, back faces only.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            // Set once per match by RosterVisualConfig. 0 means nothing has set it yet, as in the editor.
            float _RosterOutlineWidth;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                // Smoothed normal, baked by RosterModelImporter. Hard edges would tear the outline without it.
                float3 smoothOS : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 normalOS = dot(input.smoothOS, input.smoothOS) > 0.01 ? input.smoothOS : input.normalOS;
                float width = _RosterOutlineWidth > 0.0 ? _RosterOutlineWidth : 0.025;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + TransformObjectToWorldNormal(normalOS) * width;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.fog = half(ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
