Shader "Universal Environment/Water URP"
{
    Properties
    {
        [Enum(Ocean,0,Lake,1,River,2,Creek,3)] _WaterType("Water Type", Float) = 0

        [Header(Color)]
        _ShallowColor("Shallow Color", Color) = (0.10, 0.45, 0.50, 1)
        _DeepColor("Deep Color", Color) = (0.01, 0.10, 0.20, 1)
        _Opacity("Opacity", Range(0,1)) = 0.75
        _DepthDistance("Depth Color Distance", Range(0.1,20)) = 4

        [Header(Surface)]
        [Normal] _NormalMap("Normal Map", 2D) = "bump" {}
        _NormalScale("Normal Strength", Range(0,2)) = 0.65
        _NormalTiling("Normal Tiling", Range(0.01,5)) = 0.35
        _Smoothness("Smoothness", Range(0,1)) = 0.88

        [Header(Flow)]
        _FlowDirection("Area Flow Direction XZ", Vector) = (1,0,0,0)
        _FlowSpeed("Flow Speed", Range(0,3)) = 0.2

        [Header(Waves)]
        _WaveHeight("Wave Height", Range(0,1)) = 0.08
        _WaveScale("Wave Scale", Range(0.01,2)) = 0.15
        _WaveSpeed("Wave Speed", Range(0,3)) = 0.5

        [Header(Shore Foam)]
        _FoamColor("Foam Color", Color) = (0.82,0.92,0.90,1)
        _FoamWidth("Foam Width", Range(0.01,3)) = 0.45
        _FoamStrength("Foam Strength", Range(0,2)) = 0.8
        _FoamNoiseScale("Foam Noise Scale", Range(0.1,20)) = 4

        [Header(Refraction)]
        _RefractionStrength("Refraction Strength", Range(0,0.1)) = 0.025

        [Header(Interaction)]
        _InteractionRippleScale("Ripple Scale", Range(1,30)) = 12
        _InteractionRippleSpeed("Ripple Speed", Range(0,20)) = 8
        _InteractionFoam("Interaction Foam", Range(0,2)) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _FlowDirection;

                float _WaterType;
                float _Opacity;
                float _DepthDistance;
                float _NormalScale;
                float _NormalTiling;
                float _Smoothness;
                float _FlowSpeed;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
                float _FoamWidth;
                float _FoamStrength;
                float _FoamNoiseScale;
                float _RefractionStrength;
                float _InteractionRippleScale;
                float _InteractionRippleSpeed;
                float _InteractionFoam;
            CBUFFER_END

            float3 _UES_InteractorPosition;
            float3 _UES_InteractorVelocity;
            float _UES_InteractorRadius;
            float _UES_InteractorStrength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 flow : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float2 flow : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

                float waveA = sin((positionWS.x + positionWS.z) * _WaveScale + _Time.y * _WaveSpeed);
                float waveB = sin((positionWS.x * 0.73 - positionWS.z * 1.21) * (_WaveScale * 1.37) - _Time.y * (_WaveSpeed * 0.81));
                positionWS.y += (waveA + waveB) * 0.5 * _WaveHeight;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.flow = input.flow;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);

                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = -TransformWorldToView(input.positionWS).z;
                float waterDepth = max(0, sceneEyeDepth - waterEyeDepth);

                float2 materialFlow = normalize(_FlowDirection.xz + float2(0.0001, 0.0001));
                float2 ribbonFlow = input.flow;
                float ribbonAmount = saturate(length(ribbonFlow) * 1000);
                float2 flowDirection = normalize(lerp(materialFlow, ribbonFlow, ribbonAmount));

                float2 baseUV = input.positionWS.xz * _NormalTiling;
                float2 uvA = baseUV + flowDirection * (_Time.y * _FlowSpeed);
                float2 uvB = baseUV * 1.37 - flowDirection.yx * (_Time.y * _FlowSpeed * 0.73);

                float3 normalA = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvA),
                    _NormalScale);

                float3 normalB = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvB),
                    _NormalScale * 0.65);

                float3 surfaceNormal = normalize(
                    input.normalWS + float3(normalA.x + normalB.x, 0, normalA.y + normalB.y));

                float2 flowPerpendicular = float2(-flowDirection.y, flowDirection.x);
                float alongFlow = dot(input.positionWS.xz, flowDirection);
                float acrossFlow = dot(input.positionWS.xz, flowPerpendicular);
                float movingPhase = alongFlow * max(0.5, _WaveScale * 18.0)
                                  - _Time.y * max(0.15, _FlowSpeed * 6.0)
                                  + sin(acrossFlow * max(0.4, _WaveScale * 7.0)) * 1.2;
                float movingRipple = sin(movingPhase);
                float crossRipple = sin(acrossFlow * max(0.5, _WaveScale * 11.0) + _Time.y * _WaveSpeed * 1.7);
                float proceduralStrength = saturate(_WaveHeight * 3.0 + 0.035);
                surfaceNormal = normalize(surfaceNormal +
                    float3(flowDirection.x * movingRipple + flowPerpendicular.x * crossRipple, 0,
                           flowDirection.y * movingRipple + flowPerpendicular.y * crossRipple) * proceduralStrength);

                float distanceToInteractor = distance(input.positionWS.xz, _UES_InteractorPosition.xz);
                float interactionMask = saturate(1 - distanceToInteractor / max(_UES_InteractorRadius, 0.001));
                interactionMask *= _UES_InteractorStrength;

                float speedFactor = saturate(length(_UES_InteractorVelocity.xz) * 0.2 + 0.2);
                float ripple = sin(
                    distanceToInteractor * _InteractionRippleScale -
                    _Time.y * _InteractionRippleSpeed);

                ripple *= interactionMask * speedFactor;
                surfaceNormal = normalize(surfaceNormal + float3(ripple * 0.12, 0, ripple * 0.12));

                float depthBlend = saturate(waterDepth / max(_DepthDistance, 0.001));
                float3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthBlend);

                float2 refractedUV = screenUV + surfaceNormal.xz * _RefractionStrength * saturate(waterDepth);
                float3 sceneColor = SampleSceneColor(refractedUV);
                waterColor = lerp(sceneColor, waterColor, saturate(_Opacity + depthBlend * 0.2));

                float3 viewDirection = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                float fresnel = pow(1.0 - saturate(dot(surfaceNormal, viewDirection)), 4.0);
                float movingHighlight = saturate(movingRipple * 0.5 + 0.5) * proceduralStrength;
                waterColor += (_ShallowColor.rgb * 0.22) * (fresnel + movingHighlight * 0.35);

                float foamNoise =
                    sin((input.positionWS.x + input.positionWS.z) * _FoamNoiseScale + _Time.y) * 0.5 + 0.5;

                float shoreFoam = 1 - smoothstep(0, max(_FoamWidth, 0.001), waterDepth);
                shoreFoam *= lerp(0.55, 1.0, foamNoise) * _FoamStrength;

                float interactionFoam =
                    saturate(abs(ripple) * interactionMask * _InteractionFoam);

                float foam = saturate(shoreFoam + interactionFoam);

                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(surfaceNormal, mainLight.direction));
                float3 litColor = waterColor * (0.55 + ndotl * 0.45) * mainLight.color;

                float3 halfVector = SafeNormalize(mainLight.direction + viewDirection);
                float specular = pow(saturate(dot(surfaceNormal, halfVector)), lerp(16, 256, _Smoothness));
                litColor += specular * mainLight.color * _Smoothness;

                litColor = lerp(litColor, _FoamColor.rgb, foam);
                litColor = MixFog(litColor, input.fogFactor);

                float alpha = saturate(_Opacity + fresnel * 0.18 + foam * 0.25);
                return half4(litColor, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
