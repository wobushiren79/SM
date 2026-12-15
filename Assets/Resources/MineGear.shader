Shader "ScreenMiner/MineGear"
{
    Properties
    {
        [Header(Palette)]
        _Metal ("主色（透明通道为光泽）", Color) = (1,1,1,0.08)
        _Leather ("副色（透明通道为光泽）", Color) = (1,1,1,0.01)
        _Trim ("饰件色（透明通道为光泽）", Color) = (1,1,1,0.085)
        [Header(Outline)]
        _InkColor ("描边颜色", Color) = (0.115,0.103,0.125,1)
        _OutlineWidth ("描边宽度", Range(0,0.035)) = 0.013
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "MineGear"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Metal;
                half4 _Leather;
                half4 _Trim;
                half4 _InkColor;
                float _OutlineWidth;
            CBUFFER_END
            #if defined(UNITY_INSTANCING_ENABLED)
                UNITY_INSTANCING_BUFFER_START(Gear)
                    UNITY_DEFINE_INSTANCED_PROP(float, _GearOutlineScale)
                UNITY_INSTANCING_BUFFER_END(Gear)
            #endif

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 mask : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalVS : TEXCOORD0;
                half4 tint : TEXCOORD1;
                half surface : TEXCOORD2;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float width = _OutlineWidth;
                #if defined(UNITY_INSTANCING_ENABLED)
                    width *= max(1.0, UNITY_ACCESS_INSTANCED_PROP(Gear, _GearOutlineScale));
                #endif
                float3 n = normalize(v.normalOS);
                float shell = (1.0 - v.mask.a) * width;
                float3 p = TransformWorldToView(TransformObjectToWorld(v.positionOS - n * shell));
                p.z -= shell * 3.8 * length(GetObjectToWorldMatrix()._m00_m10_m20);
                o.positionCS = mul(UNITY_MATRIX_P, float4(p, 1.0));
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(n));
                o.tint = _Metal * v.mask.r + _Leather * v.mask.g + _Trim * v.mask.b;
                o.surface = v.mask.a;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalVS);
                half key = dot(n, half3(-0.423h, 0.739h, 0.524h));
                half ramp = smoothstep(-0.50h, 0.45h, key);
                half3 light = lerp(half3(0.59h, 0.61h, 0.70h), half3(1, 0.99h, 0.96h), ramp);
                half highlight = saturate(dot(n, half3(-0.32h, 0.63h, 0.707h)));
                half rim = 1.0h - saturate(n.z);
                half shine = i.tint.a * (pow(highlight, 12.0h) + rim * rim * saturate(n.y + 0.2h));
                return half4(lerp(_InkColor.rgb, i.tint.rgb * light + shine, i.surface), 1);
            }
            ENDHLSL
        }
    }
}
