// 双面 Standard 变体：仅关闭背面剔除，并在背面补一点自发光。
// 用途：3d66 低模是单面片薄壳，从室内看外墙会因剔除而消失。
// 正面渲染与原 Standard 一致，贴图、法线、平滑度全部沿用。
Shader "Nbbwg/DoubleSided"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.2
        _Metallic ("Metallic", Range(0,1)) = 0.0
        _BackSheen ("Back Face Fill", Range(0,1)) = 0.3

        // 兼容 Standard 的隐藏参数：某些脚本/工具会 Material.GetFloat("_Mode")、
        // GetFloat("_SrcBlend") 读取混合模式，缺了就会报
        // "doesn't have a float or range property '_Mode'"。这里只是占位，
        // 本 shader 恒为不透明贴图渲染，不会真的切换混合状态。
        [HideInInspector] _Mode ("Mode", Float) = 0
        [HideInInspector] _SrcBlend ("SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [HideInInspector] _GlossMapScale ("Smoothness Scale", Range(0,1)) = 1.0
        [HideInInspector] _GlossyReflections ("Glossy Reflections", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        // 单通道立体（Multiview）需要 instancing 变体，否则室内外墙在头显里可能错位或单眼缺失
        #pragma multi_compile_instancing

        sampler2D _MainTex;
        sampler2D _BumpMap;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float facing : VFACE;
        };

        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half _BackSheen;

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));

            if (IN.facing < 0)
            {
                // 背面临时按"环境漫射"提亮，避免室内一片死黑
                o.Emission = c.rgb * _BackSheen;
                o.Smoothness = _Glossiness * 0.5;
            }
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Standard"
}
