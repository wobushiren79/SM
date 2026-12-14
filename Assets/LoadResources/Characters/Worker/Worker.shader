Shader "ScreenMiner/Worker"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BodyWidth ("Body Width", Range(0.80, 1.30)) = 1
        [NoScaleOffset] _ExpressionMap ("Expressions (4 across, R)", 2D) = "black" {}
        [Enum(Neutral,0,Happy,1,Focused,2,Closed,3)] _Expression ("Expression", Float) = 0
        _InkColor ("Face and Outline", Color) = (0.105, 0.091, 0.114, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.035)) = 0.017
        _Sheen ("Sheen", Range(0, 0.1)) = 0.014
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Worker"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ExpressionMap);
            SAMPLER(sampler_ExpressionMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _InkColor;
                float _BodyWidth;
                float _Expression;
                float _OutlineWidth;
                half _Sheen;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 faceUV : TEXCOORD1;
                // R: ambient occlusion, G: width influence, B: face, A: surface (0 on reversed shell)
                half4 shape : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalVS : TEXCOORD0;
                float2 faceUV : TEXCOORD1;
                half3 masks : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                // Bend with the skeleton first. Only the body has nonzero width weights.
                float width = lerp(1.0, clamp(_BodyWidth, 0.8, 1.3), v.shape.g);
                v.positionOS.x *= width;
                v.normalOS.x /= width;
                float3 n = normalize(v.normalOS);
                v.positionOS -= n * ((1.0 - v.shape.a) * _OutlineWidth);
                float3 p = TransformWorldToView(TransformObjectToWorld(v.positionOS));
                // Recess the shell so it only inks silhouettes, including at bent joints.
                p.z -= (1.0 - v.shape.a) * _OutlineWidth * 3.8 * length(GetObjectToWorldMatrix()._m00_m10_m20);
                o.positionCS = mul(UNITY_MATRIX_P, float4(p, 1.0));
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                o.faceUV = float2((v.faceUV.x + clamp(round(_Expression), 0.0, 3.0)) * 0.25, v.faceUV.y);
                o.masks = v.shape.rba;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // View-space studio lighting also works in scenes with only a 2D light.
                half3 n = normalize(i.normalVS);
                half key = dot(n, half3(-0.423h, 0.739h, 0.524h));
                half ramp = smoothstep(-0.50h, 0.45h, key);
                half3 light = lerp(half3(0.59h, 0.61h, 0.70h), half3(1, 0.99h, 0.96h), ramp);
                half highlight = saturate(dot(n, half3(-0.32h, 0.63h, 0.707h)));
                half rim = 1.0h - saturate(n.z);
                half shine = _Sheen * (pow(highlight, 12.0h) + rim * rim * saturate(n.y + 0.2h));
                half3 color = (_BaseColor.rgb * light + shine) * i.masks.x;
                half face = SAMPLE_TEXTURE2D(_ExpressionMap, sampler_ExpressionMap, i.faceUV).r;
                face = smoothstep(0.13h, 0.87h, face) * i.masks.y;
                return half4(lerp(_InkColor.rgb, color, (1.0h - face) * i.masks.z), 1);
            }
            ENDHLSL
        }
    }
}
