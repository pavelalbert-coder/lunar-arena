Shader "Tycho/Pulse" {
 Properties { _Tint ("Tint", Color)=(1,1,1,1) _Dust("Dust",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Attributes { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; };
 struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
 Output vert(Attributes v){Output o;o.pos=TransformObjectToHClip(v.vertex.xyz);o.uv=v.texcoord.xy*2-1;return o;}
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 float _Dust;
 CBUFFER_END
 half4 frag(Output i):SV_Target {
  float r=length(i.uv);
  float mask=exp(-abs(r-.87)*50)+.3*exp(-abs(r-.82)*13);
  if(_Dust>.5)mask=pow(saturate(1-r*r),2);
  return half4(_Tint.rgb,_Tint.a*saturate(mask));
 }
 ENDHLSL
 }
 }
}
