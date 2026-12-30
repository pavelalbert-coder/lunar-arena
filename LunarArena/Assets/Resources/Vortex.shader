Shader "Tycho/Vortex" {
 Properties { _Phase("Phase",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Attributes { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; };
 CBUFFER_START(UnityPerMaterial)
 float _Phase;
 CBUFFER_END
 struct Output { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
 Output vert(Attributes v){Output o;o.pos=TransformObjectToHClip(v.vertex.xyz);o.p=v.vertex.xz;return o;}
 half4 frag(Output i):SV_Target {
  float r=length(i.p);
  float a=atan2(i.p.y,i.p.x+.00001)+r*6-_Phase*2;
  float spiral=.5+.5*cos(a*3+sin(r*25+_Phase)*.29);
  float dust=frac(sin(dot(floor(i.p*43),float2(35.61,81.97)))*2342.113);
  float w=pow(spiral,4)*(.35+abs(sin(a*6+r*7))*.55);
  float core=exp(-r*4.8)*1.5+exp(-abs(r-.91)*75);
  float3 col=float3(.18,.015,.32)+float3(.56,.17,.81)*w+float3(.89,.64,1)*core;
  col+=smoothstep(.974,1,dust)*(.6+.4*sin(_Phase*4+41*r));
  return half4(col,1);
 }
 ENDHLSL
 }
 }
}
