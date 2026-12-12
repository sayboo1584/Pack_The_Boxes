Shader "Hidden/PackTheBoxes/AimOutline"
{
    Properties
    {
        _OutlineColor ("Color", Color) = (1, 0.86, 0.32, 1)
        _OutlineWidth ("Width at 1080p", Range(1, 8)) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _OutlineColor;
        float _OutlineWidth;
        float4 _OutlineViewport;

        float SceneEyeDepth(float2 uv)
        {
            return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
        }
        ENDHLSL

        Pass
        {
            Name "Visible item depth"
            ZWrite Off
            ZTest Always
            Cull Back
            Blend One One
            BlendOp Max
            ColorMask R

            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            struct MaskVaryings
            {
                float4 positionCS : SV_POSITION;
                float eyeDepth : TEXCOORD0;
            };

            MaskVaryings MaskVertex(float3 positionOS : POSITION)
            {
                MaskVaryings output;
                VertexPositionInputs position = GetVertexPositionInputs(positionOS);
                output.positionCS = position.positionCS;
                output.eyeDepth = -position.positionVS.z;
                return output;
            }

            float MaskFragment(MaskVaryings input) : SV_Target
            {
                float sceneDepth = SceneEyeDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                clip(sceneDepth + .015 - input.eyeDepth);
                return rcp(max(input.eyeDepth, .001));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Exterior line"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CompositeFragment
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 CompositeFragment(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 pixel = rcp(_ScaledScreenParams.xy);
                float2 radius = pixel * max(1, _OutlineWidth * _ScaledScreenParams.y / 1080);
                if (any(abs(uv - .5) > _OutlineViewport.xy + radius + pixel))
                    return 0;

                float center = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).r;
                if (center > 0)
                    return 0;
                float depth = SceneEyeDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float nearest = 0;
                const float2 directions[8] = {
                    float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                    float2(.707, .707), float2(-.707, .707), float2(.707, -.707), float2(-.707, -.707)
                };
                [unroll] for (int index = 0; index < 8; index++)
                {
                    float2 offset = directions[index] * radius;
                    nearest = max(nearest, SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv + offset).r);
                    nearest = max(nearest, SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv + offset * .5).r);
                }

                if (nearest <= 0 || depth + .025 < rcp(nearest))
                    return 0;
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
