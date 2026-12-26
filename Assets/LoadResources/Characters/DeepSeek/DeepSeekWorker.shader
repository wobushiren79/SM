Shader "ScreenMiner/DeepSeekWorker"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("角色图集", 2D) = "white" {}
        [MainColor] _BaseColor ("肤色乘色", Color) = (1,1,1,1)
        [NoScaleOffset] _ExpressionMap ("鲸鱼娘表情图集", 2D) = "white" {}
        [IntRange] _Expression ("表情帧（-1 为待机原画）", Range(-1,15)) = -1
        _InkColor ("表情线条色", Color) = (0.105,0.091,0.114,1)
        _EdgeShade ("轮廓压暗", Range(0,0.6)) = 0.23
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "DeepSeek"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ExpressionMap);
            SAMPLER(sampler_ExpressionMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _InkColor;
                float _Expression;
                half _EdgeShade;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 shape : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalVS : TEXCOORD2;
                half2 region : TEXCOORD3;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.normalVS = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                o.region = v.shape.gb;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 n = normalize(i.normalVS);
                half light = smoothstep(-0.6h,0.8h,dot(n,half3(-0.42h,0.63h,0.65h)));
                half3 shade = lerp(half3(0.56h,0.60h,0.74h),half3(1.12h,1.10h,1.09h),light);
                half rim = 1.0h-saturate(n.z);
                shade *= 1.0h-_EdgeShade*rim*rim;
                // 待机用原画。其余动作从独立的 4 × 4 彩色表情图中按行取帧。
                if (_Expression >= 0.0)
                {
                    float frame = clamp(round(_Expression),0.0,15.0);
                    float2 cell = float2(fmod(frame,4.0),3.0-floor(frame*0.25));
                    // 颜色图左上 768 × 512 是脸。缩放回每格独立的局部 UV，四周留出过滤余量。
                    float2 faceUV = (i.uv - float2(0,0.5))*float2(4.0/3.0,2.0);
                    float2 tile = (clamp(faceUV,0.045,0.955)+cell)*0.25;
                    half3 face = SAMPLE_TEXTURE2D(_ExpressionMap,sampler_ExpressionMap,tile).rgb;
                    albedo = lerp(albedo,face,i.region.y);
                }
                half skin = i.region.x;
                // 五官维持原色，服饰和头发不参与个人换肤。
                skin *= lerp(1.0h,smoothstep(0.04h,0.45h,albedo.r-albedo.b),i.region.y);
                half3 rgb = albedo*lerp(half3(1,1,1),_BaseColor.rgb,skin)*shade;
                return half4(max(rgb,half3(0.003h,0.003h,0.004h)),1);
            }
            ENDHLSL
        }
    }
}
