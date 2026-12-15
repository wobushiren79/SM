Shader "ScreenMiner/HitSparks"
{
    Properties
    {
        [PerRendererData] _MainTex ("画布纹理", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            StructuredBuffer<float4> _Sparks;
            float2 _CanvasToClip;

            struct Input
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 slot : TEXCOORD0;
            };

            struct Output
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
            };

            Output Vert(Input v)
            {
                // UV 的符号区分四角，横分量的绝对值从 1 开始编号。
                uint index = (uint)abs(v.slot.x) - 1;
                float4 spark = _Sparks[index];
                float2 pixel = spark.xy + sign(v.slot) * spark.z;
                Output o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                // 全屏 Overlay 画布用左下角为原点，保留投影的纵向翻转和深度。
                float2 ndc = pixel * _CanvasToClip - 1.0;
                ndc.y *= sign(UNITY_MATRIX_P._m11);
                o.vertex.xy = ndc * o.vertex.w;
                o.color = v.color;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                return i.color;
            }
            ENDHLSL
        }
    }
}
