Shader "Hidden/Objects Logic Studio/Sauce Texture Paint"
{
    SubShader
    {
        Pass
        {
            Name "Sauce UV Brush"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BrushVertex
            #pragma fragment BrushFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Mesh-local positions are transformed into the brush's unit projection volume.
            float4x4 _BrushProjection;
            // Receiver-local outward normal and minimum facing cosine.
            float4 _BrushFacing;
            // First and second sauce colours in render space.
            half4 _BrushPrimary;
            half4 _BrushSecondary;
            // Shape index, edge variation, random seed and liquidity.
            float4 _BrushShape;
            // Secondary mix, gloss accent and current opacity.
            half4 _BrushAppearance;

            struct BrushInput
            {
                float3 Position : POSITION;
                float3 Normal : NORMAL;
                float2 UV : TEXCOORD0;
            };

            struct BrushVaryings
            {
                float4 Position : SV_POSITION;
                float3 Brush : TEXCOORD0;
                float3 Normal : TEXCOORD1;
            };

            // Rasterize the existing submesh in texture space without adding scene geometry.
            BrushVaryings BrushVertex(BrushInput input)
            {
                BrushVaryings output;
                float2 clipPosition = input.UV * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                clipPosition.y = -clipPosition.y;
                #endif
                output.Position = float4(clipPosition, 0.0, 1.0);
                output.Brush = mul(_BrushProjection, float4(input.Position, 1.0)).xyz;
                output.Normal = input.Normal;
                return output;
            }

            // Generates deterministic pigment grain for the full lifetime of a brush.
            float Grain(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7)) + _BrushShape.z) * 43758.5453);
            }

            // Blends pigment into the base map while keeping its original alpha and lighting.
            half4 BrushFragment(BrushVaryings input) : SV_Target
            {
                clip(1.0 - abs(input.Brush.z));
                clip(dot(normalize(input.Normal), _BrushFacing.xyz) - _BrushFacing.w);
                float2 uv = input.Brush.xy;
                float grain = Grain(floor(uv * 19.0));
                float angle = atan2(uv.y, uv.x + 0.0001);
                float edge = length(uv);
                if (_BrushShape.x == 1.0)
                    edge += 0.16 * sin(angle * 7.0 + _BrushShape.z);
                else if (_BrushShape.x == 2.0)
                    edge = length(float2(uv.x * 1.35, uv.y));
                else if (_BrushShape.x == 3.0)
                    edge += (grain - 0.25) * 0.44;
                edge += sin(angle * 12.0 + _BrushShape.z) * _BrushShape.y * 0.12;
                float width = max(fwidth(edge), lerp(0.13, 0.07, _BrushShape.w));
                half coverage = 1.0 - smoothstep(1.0 - width, 1.0 + width, edge);
                clip(coverage - 0.001);
                half mix = _BrushAppearance.x + (grain - 0.5) * min(_BrushAppearance.x, 1.0 - _BrushAppearance.x);
                half4 pigment = lerp(_BrushPrimary, _BrushSecondary, mix);
                half rim = smoothstep(0.66, 0.92, edge) * (1.0 - smoothstep(0.92, 1.0, edge));
                pigment.rgb *= lerp(0.76, 1.0, grain * (1.0 - _BrushShape.w) + _BrushShape.w);
                pigment.rgb += pigment.rgb * rim * _BrushAppearance.y * _BrushShape.w * 0.28;
                return half4(pigment.rgb, pigment.a * coverage * _BrushAppearance.z);
            }
            ENDHLSL
        }
    }
}

