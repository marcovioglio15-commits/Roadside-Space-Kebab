Shader "Objects Logic Studio/Sauce Stream"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "Sauce Column"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SauceVertex
            #pragma fragment SauceFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SauceGloss.hlsl"

            struct SauceInput
            {
                float4 Position : POSITION;
                float3 Normal : NORMAL;
                half4 Color : COLOR;
                half Gloss : TEXCOORD0;
            };
            struct SauceVaryings
            {
                float4 Position : SV_POSITION;
                float3 World : TEXCOORD0;
                float3 Normal : TEXCOORD1;
                half4 Color : COLOR;
                half Gloss : TEXCOORD2;
            };

            // Pass the drop color and gloss from the shared jet mesh to the fragment.
            SauceVaryings SauceVertex(SauceInput input)
            {
                SauceVaryings output;
                output.World = TransformObjectToWorld(input.Position.xyz);
                output.Position = TransformWorldToHClip(output.World);
                output.Normal = TransformObjectToWorldNormal(input.Normal);
                output.Color = input.Color;
                output.Gloss = input.Gloss;
                return output;
            }

            // Add the wet highlight and keep the opacity set by the drop's lifetime.
            half4 SauceFragment(SauceVaryings input) : SV_Target
            {
                clip(input.Color.a - 0.001);
                return half4(ApplySauceGloss(input.Color.rgb, input.Normal, input.World, input.Gloss), input.Color.a);
            }
            ENDHLSL
        }
    }
}
