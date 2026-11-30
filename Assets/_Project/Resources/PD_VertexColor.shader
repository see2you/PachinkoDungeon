// 던전 캔버스의 층을 그리는 메시(DungeonMeshLayer): 그림 × 꼭짓점 색. 빛을 받지 않는다 (U4-d2, U4-d3a).
// _DstBlend: 10(OneMinusSrcAlpha)이면 보통 섞기, 1(One)이면 캔버스의 'lighter'(더하기).
// URP(2D Renderer)에서 LightMode가 없는 패스는 SRPDefaultUnlit으로 그린다. Resources에 두어 빌드에 들어간다 (DungeonMeshLayer가 Resources.Load로 부른다).
Shader "PD/VertexColor"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                return tex2D(_MainTex, i.uv) * i.color;
            }
            ENDCG
        }
    }
}
