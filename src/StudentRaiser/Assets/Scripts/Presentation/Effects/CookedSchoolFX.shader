Shader "StudentRaiser/Cooked School FX"
{
    Properties
    {
        _MainTex ("Animation Sheet", 2D) = "white" {}
        _InkColor ("Accent Color", Color) = (1,1,1,1)
        _Recolor ("Recolor Accent", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _InkColor;
            half _Recolor;
            struct appdata { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color; o.uv=v.uv; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                half hi=max(c.r,max(c.g,c.b)), lo=min(c.r,min(c.g,c.b));
                half mask=smoothstep(.12,.35,hi-lo)*smoothstep(.18,.48,hi)*_Recolor;
                c.rgb=lerp(c.rgb,lerp(_InkColor.rgb,fixed3(1,1,1),saturate((hi-.65)*1.5)),mask);
                return c*i.color;
            }
            ENDCG
        }
    }
}
