// 展厅世界空间文字（TextMesh：铭牌 / 吊牌 / 导览牌）专用着色器。
// 与内置 GUI/Text Shader 等价的透明alpha字形渲染，额外支持 Single Pass Instanced（Multiview）：
// 若继续用默认 GUI/Text Shader，切到 Multiview 后世界文字可能只出现在一只眼睛。
// 深度测试：必须参与场景深度遮挡（ZTest LEqual），否则从建筑外/墙后也能透视看到馆内所有文字；
// 配合 Offset 让贴在铭牌/吊牌底板前的文字与底板不产生深度闪烁，ZWrite Off 保持透明字形正常混合。
Shader "NB9/Text3D"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Text Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }

        Lighting Off
        Cull Off
        ZTest LEqual
        ZWrite Off
        Offset -1, -1
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                fixed4 color    : COLOR;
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
            float4 _MainTex_TexelSize;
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
                // R92 远距可读性：头显里细笔画在远处会被双线性过滤“抹细”消失。
                // 取上下左右 1 texel 的最大 alpha 做极轻的字形加粗（约 0.2~1 px），再做一次对比度收口，
                // 不改变字号、排版与颜色，近看仍保持抗锯齿边缘。
                float2 dx = float2(_MainTex_TexelSize.x, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y);
                fixed a0 = tex2D(_MainTex, i.texcoord).a;
                fixed aL = tex2D(_MainTex, i.texcoord - dx).a;
                fixed aR = tex2D(_MainTex, i.texcoord + dx).a;
                fixed aD = tex2D(_MainTex, i.texcoord - dy).a;
                fixed aU = tex2D(_MainTex, i.texcoord + dy).a;
                fixed a = max(a0, max(max(aL, aR), max(aD, aU)) * 0.92f);
                a = smoothstep(0.06f, 0.82f, a);
                // 顶点色已在 vert 中乘过 _Color，这里只再乘字形贴图的 alpha
                fixed4 col = i.color;
                col.a *= a;
                clip(col.a - 0.001f);
                return col;
            }
            ENDCG
        }
    }
}
