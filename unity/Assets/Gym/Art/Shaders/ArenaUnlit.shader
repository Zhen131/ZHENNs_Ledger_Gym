// 这个文件是新观战舞台用的着色器：只画顶点上的纯色，不受光照，可以半透明。
// 不透明的那份材质写深度（柱子、地面、太阳），半透明的那份不写（道、格子、影线、淡出）。
// 为什么自己写：内置的不受光照着色器不认顶点颜色，或者不写深度。
// （2026-12-03 执行时定，W28 67C 裁决账。）
Shader "Gym/ArenaUnlit"
{
    Properties
    {
        [Enum(Off, 0, On, 1)] _ZWrite ("Write depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            ZWrite [_ZWrite]
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return i.color;
            }
            ENDCG
        }
    }
}
