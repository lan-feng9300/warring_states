Shader "FieldTheatre/Focus" {
 Properties { _Center ("Center",Vector)=(.5,.5,0,0) _Strength("Strength",Float)=0 }
 SubShader {Tags {"Queue"="Transparent" "RenderType"="Transparent"} Pass{
 Blend SrcAlpha OneMinusSrcAlpha Cull Off ZWrite Off ZTest Always
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct v2f{float4 pos:SV_POSITION;float4 screen:TEXCOORD0;};
 v2f vert(float4 v:POSITION){v2f o;o.pos=UnityObjectToClipPos(v);o.screen=ComputeScreenPos(o.pos);return o;}
 float4 _Center;float _Strength;
 fixed4 frag(v2f i):SV_Target{float2 d=i.screen.xy/i.screen.w-_Center.xy;d.x*=_ScreenParams.x/_ScreenParams.y;
 float2 other=i.screen.xy/i.screen.w-_Center.zw;other.x*=_ScreenParams.x/_ScreenParams.y;
 return fixed4(.055,.065,.06,smoothstep(.08,.38,min(length(d),length(other)))*_Strength);}
 ENDCG
 }}}
