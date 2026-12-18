// 头显端世界空间 UI 专用：始终绘制在最前（ZTest Always），不做深度测试，
// 这样放大观察时展品贴到眼前 0.3 m 也不会把 1.1 m 处的标题/操作提示条挡住。
// 仅用于 ExhibitWorldUI 的 Canvas 图形（Image / Legacy Text），带透明混合，无光照。
Shader "NB9/OverlayUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            // 立体渲染（Multiview / Single Pass Instanced）需要每顶点输出眼索引与立体实例 ID，
            // 否则世界空间 UI 只会画在单眼；加 instancing 变体以兼容单通道立体。
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.texcoord = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Image 用纯色（白色贴图），Legacy Text 的字体图集是 Alpha 贴图：
                // 颜色取顶点色，透明度取贴图 alpha，白字/彩色字都能正确显示。
                // 顶点色里已经乘过 _Color，这里不要再乘第二次（旧写法在 _Color 非白时会叠加两次）。
                fixed4 tex = tex2D(_MainTex, i.texcoord);
                fixed4 col = i.color;
                col.a *= tex.a;
                return col;
            }
            ENDCG
        }
    }
}
