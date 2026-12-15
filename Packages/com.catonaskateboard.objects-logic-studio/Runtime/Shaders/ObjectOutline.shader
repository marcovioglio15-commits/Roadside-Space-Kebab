Shader "Objects Logic Studio/Edge Glow"
{
    Properties
    {
        [HideInInspector]
        _ObjectGlowColor ("Outline Colour and Brightness", Color) = (1, 1, 1, 1)
        [HideInInspector]
        _ObjectGlowWidth ("Outline Width Inside the Edge (Pixels)", Range(0, 16)) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Visible Surfaces"
            Cull Off
            ZWrite Off
            ZTest Equal
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ObjectGlowColor;
                float _ObjectGlowWidth;
            CBUFFER_END
            struct SurfaceInput
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct SurfaceVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            struct SurfaceOutput
            {
                half4 colorWidth : SV_Target0;
                float depth : SV_Target1;
            };
            /// <summary>Projects each mesh vertex at its original position for the depth test.</summary>
            /// <param name="input">Vertex data from the renderer, including skinned meshes.</param>
            /// <returns>Clip-space position and stereo state for the mask pass.</returns>
            SurfaceVaryings SurfaceVertex(SurfaceInput input)
            {
                // Use the source transform so the mask lines up with the scene depth.
                SurfaceVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }
            /// <summary>Writes outline data where the source surface matches the camera depth.</summary>
            /// <param name="input">Surface fragment that passed the depth test.</param>
            /// <returns>Glow colour, width and surface depth for the edge pass.</returns>
            SurfaceOutput SurfaceFragment(SurfaceVaryings input)
            {
                SurfaceOutput output;
                output.colorWidth = half4(_ObjectGlowColor.rgb, _ObjectGlowWidth);
                output.depth = input.positionCS.z;
                return output;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Visible Edge Glow"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment GlowFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D_X_FLOAT(_ObjectGlowDepth);
            static const float2 directions[8] =
            {
                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                float2(0.70710678, 0.70710678), float2(-0.70710678, 0.70710678),
                float2(0.70710678, -0.70710678), float2(-0.70710678, -0.70710678)
            };

            /// <summary>Converts the depth buffer value with the camera's projection.</summary>
            /// <param name="depth">Depth from the scene or the outline mask.</param>
            /// <returns>Distance along the camera's view axis.</returns>
            float EyeDepth(float depth)
            {
                return unity_OrthoParams.w > 0 ? LinearDepthToEyeDepth(depth) : LinearEyeDepth(depth, _ZBufferParams);
            }

            /// <summary>Looks for background beside this surface along one screen direction.</summary>
            /// <param name="uv">Screen coordinates of the current pixel.</param>
            /// <param name="direction">Unit direction to sample in pixel space.</param>
            /// <param name="width">Maximum distance to sample in pixels.</param>
            /// <param name="depth">Current pixel depth in view space.</param>
            /// <param name="gradient">Expected depth change along the surface slope.</param>
            /// <returns>Glow strength from 0 to 1 based on distance to the edge.</returns>
            float FindSilhouette(float2 uv, float2 direction, float width, float depth, float2 gradient)
            {
                // Use four samples for a soft falloff inside the edge.
                [unroll]
                for (int index = 1; index <= 4; index++)
                {
                    float2 delta = direction * (width * index * 0.25);
                    float2 sampleUv = uv + delta * _BlitTexture_TexelSize.xy;
                    // Skip samples off the screen so the viewport border does not glow.
                    if (any(sampleUv < 0) || any(sampleUv > _BlitScaleBias.xy))
                        continue;
                    // Keep looking while the neighbouring pixel is still in the outline mask.
                    if (SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, sampleUv, 0).a > 0)
                        continue;
                    // Count gaps only when the neighbour is behind the projected surface.
                    if (EyeDepth(SampleSceneDepth(sampleUv)) > depth + dot(gradient, delta) + max(0.003, depth * 0.003))
                        return exp2(-8.0 * index * index / 16.0);
                }
                return 0;
            }

            /// <summary>Draws a soft glow inside the visible silhouette edge.</summary>
            /// <param name="input">Fullscreen coordinates supplied by URP's blitter.</param>
            /// <returns>Colour to add to the camera image. Alpha stays unchanged.</returns>
            half4 GlowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 center = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0);
                // Read the mask depth because camera depth can have been copied before some cutouts.
                float depth = EyeDepth(SAMPLE_TEXTURE2D_X_LOD(_ObjectGlowDepth, sampler_PointClamp, uv, 0).r);
                float2 gradient = float2(ddx(depth), ddy(depth));
                // Drop slope estimates across the edge of the mask.
                gradient *= float2(ddx(center.a) == 0, ddy(center.a) == 0);
                // Skip neighbour samples outside the outline mask.
                if (center.w <= 0)
                    return 0;
                float glow = 0;
                // Include diagonals to keep the glow smooth around slanted edges.
                [unroll]
                for (int index = 0; index < 8; index++)
                    glow = max(glow, FindSilhouette(uv, directions[index], center.a, depth, gradient));
                return half4(center.rgb * glow, 0);
            }
            ENDHLSL
        }
    }
}
