Shader "Shader Graphs/InteractiveFoliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _AlphaClipThreshold("Alpha Clip Threshold", Range(0, 1)) = 0.5

        // _FoliageRadius / _FoliageStrength / _FoliagePushDown are GLOBAL uniforms,
        // driven for all foliage by FoliageInteractionSource via Shader.SetGlobalFloat.
        // They are intentionally NOT material properties: keeping them out of the
        // Properties block (and out of UnityPerMaterial) keeps this shader SRP
        // Batcher-compatible. Same pattern as _FoliagePlayerPos.

        // Ветер теперь ГЛОБАЛЬНЫЙ (WindManager): один неоднородный ветер на всю сцену,
        // трава и туман колышутся согласованно. Локальных wind-полей больше нет.

        [Toggle] _UseVertexColorMask("Use Vertex Color Mask", Float) = 0
        _BendMaskPower("Bend Mask Power", Float) = 1
        _ObjectHeight("Object Height For Y Mask", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Cull Off
        ZWrite On
        AlphaToMask On

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _AlphaClipThreshold;
                half _UseVertexColorMask;
                half _BendMaskPower;
                half _ObjectHeight;
            CBUFFER_END

            float4 _FoliagePlayerPos;
            float _FoliageRadius;
            float _FoliageStrength;
            float _FoliagePushDown;

            // Ветер от WindManager (глобалы, вне CBUFFER — как _FoliagePlayerPos):
            float4 _WindDir;      // xy = нормализованное направление
            float4 _WindParams;   // x=сила, y=скорость качания, z=доля порыва (0..1)
            float4 _WindGust;     // x=масштаб порыва(м), yz=прокрутка шума по ветру
            TEXTURE2D(_WindNoise);
            SAMPLER(sampler_WindNoise);

            float SafePositive(float value)
            {
                return max(value, 0.0001);
            }

            float GetHeightMask(float3 positionOS, float4 vertexColor)
            {
                float yMask = saturate(positionOS.y / SafePositive(_ObjectHeight));
                float vcMask = vertexColor.r;
                float mask = lerp(yMask, vcMask, step(0.5, _UseVertexColorMask));
                return pow(saturate(mask), SafePositive(_BendMaskPower));
            }

            float3 GetFoliageOffset(float3 positionOS, float3 positionWS, float4 vertexColor)
            {
                float bendMask = GetHeightMask(positionOS, vertexColor);

                float3 toVertex = positionWS - _FoliagePlayerPos.xyz;
                toVertex.y = 0.0;

                float distanceToPlayer = length(toVertex);
                float3 pushDirection = distanceToPlayer > 0.0001 ? toVertex / distanceToPlayer : float3(0.0, 0.0, 0.0);
                float falloff = smoothstep(_FoliageRadius, 0.0, distanceToPlayer);

                float3 interactionOffset = pushDirection * (_FoliageStrength * falloff);
                interactionOffset.y -= _FoliagePushDown * falloff;

                float2 windDir2 = normalize(_WindDir.xy + float2(0.0001, 0.0));
                float3 windDirV = float3(windDir2.x, 0.0, windDir2.y);
                // Порыв: шум по мировой XZ, прокрученный по ветру → амплитуда «гуляет» по карте.
                float2 gustUV = positionWS.xz / max(_WindGust.x, 0.001) + _WindGust.yz;
                float gust = SAMPLE_TEXTURE2D_LOD(_WindNoise, sampler_WindNoise, gustUV, 0).r;
                float sway = sin(_Time.y * _WindParams.y + positionWS.x * 0.7 + positionWS.z * 0.9);
                float amp = _WindParams.x * lerp(1.0 - _WindParams.z, 1.0 + _WindParams.z, gust);
                float3 windOffset = windDirV * sway * amp;

                return (interactionOffset + windOffset) * bendMask;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 offsetWS = GetFoliageOffset(input.positionOS.xyz, positionWS, input.color);
                positionWS += offsetWS;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogCoord = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(tex.a - _AlphaClipThreshold);

                Light mainLight = GetMainLight();
                half3 normalWS = normalize(input.normalWS);
                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);
                half3 lighting = ambient + mainLight.color * ndotl;
                half3 color = tex.rgb * lighting;
                color = MixFog(color, input.fogCoord);

                return half4(color, tex.a);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP for each shadow-casting light while the ShadowCaster pass runs.
            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _AlphaClipThreshold;
                half _UseVertexColorMask;
                half _BendMaskPower;
                half _ObjectHeight;
            CBUFFER_END

            float4 _FoliagePlayerPos;
            float _FoliageRadius;
            float _FoliageStrength;
            float _FoliagePushDown;

            // Ветер от WindManager (глобалы, вне CBUFFER — как _FoliagePlayerPos):
            float4 _WindDir;      // xy = нормализованное направление
            float4 _WindParams;   // x=сила, y=скорость качания, z=доля порыва (0..1)
            float4 _WindGust;     // x=масштаб порыва(м), yz=прокрутка шума по ветру
            TEXTURE2D(_WindNoise);
            SAMPLER(sampler_WindNoise);

            float SafePositive(float value) { return max(value, 0.0001); }

            float GetHeightMask(float3 positionOS, float4 vertexColor)
            {
                float yMask = saturate(positionOS.y / SafePositive(_ObjectHeight));
                float vcMask = vertexColor.r;
                float mask = lerp(yMask, vcMask, step(0.5, _UseVertexColorMask));
                return pow(saturate(mask), SafePositive(_BendMaskPower));
            }

            float3 GetFoliageOffset(float3 positionOS, float3 positionWS, float4 vertexColor)
            {
                float bendMask = GetHeightMask(positionOS, vertexColor);
                float3 toVertex = positionWS - _FoliagePlayerPos.xyz;
                toVertex.y = 0.0;
                float distanceToPlayer = length(toVertex);
                float3 pushDirection = distanceToPlayer > 0.0001 ? toVertex / distanceToPlayer : float3(0.0, 0.0, 0.0);
                float falloff = smoothstep(_FoliageRadius, 0.0, distanceToPlayer);
                float3 interactionOffset = pushDirection * (_FoliageStrength * falloff);
                interactionOffset.y -= _FoliagePushDown * falloff;
                float2 windDir2 = normalize(_WindDir.xy + float2(0.0001, 0.0));
                float3 windDirV = float3(windDir2.x, 0.0, windDir2.y);
                // Порыв: шум по мировой XZ, прокрученный по ветру → амплитуда «гуляет» по карте.
                float2 gustUV = positionWS.xz / max(_WindGust.x, 0.001) + _WindGust.yz;
                float gust = SAMPLE_TEXTURE2D_LOD(_WindNoise, sampler_WindNoise, gustUV, 0).r;
                float sway = sin(_Time.y * _WindParams.y + positionWS.x * 0.7 + positionWS.z * 0.9);
                float amp = _WindParams.x * lerp(1.0 - _WindParams.z, 1.0 + _WindParams.z, gust);
                float3 windOffset = windDirV * sway * amp;
                return (interactionOffset + windOffset) * bendMask;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += GetFoliageOffset(input.positionOS.xyz, positionWS, input.color);

                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // Apply URP's normal/depth shadow bias, then clamp to the near plane —
                // otherwise the wind/push-bent geometry self-shadows (acne / peter-panning).
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif

                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(tex.a - _AlphaClipThreshold);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
