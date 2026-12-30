Shader "Tycho/Salvage" {
 Properties {
  _Color("Paint", Color)=(1,1,1,1)
  _Oil("Sludge", Float)=0
  _Camo("Pattern", Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
  Tags { "LightMode"="UniversalForward" }
  HLSLPROGRAM
  #pragma target 3.0
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
  #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  struct Attributes {
   float3 positionOS : POSITION;
   float3 normalOS : NORMAL;
   float2 uv : TEXCOORD0;
   half4 color : COLOR;
  };
  struct Surface {
   float4 positionCS : SV_POSITION;
   float3 worldPos : TEXCOORD0;
   float3 localPos : TEXCOORD1;
   half3 normalWS : TEXCOORD2;
   float2 uv : TEXCOORD3;
   half4 color : COLOR;
  };
  Surface vert(Attributes v) {
   Surface o;
   o.localPos = v.positionOS;
   o.worldPos = TransformObjectToWorld(v.positionOS);
   o.positionCS = TransformWorldToHClip(o.worldPos);
   o.normalWS = TransformObjectToWorldNormal(v.normalOS);
   o.uv = v.uv;
   o.color = v.color;
   return o;
  }
  CBUFFER_START(UnityPerMaterial)
   half4 _Color;
   float _Oil, _Camo;
  CBUFFER_END
  float hash21(float2 p){
   float3 h=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
   h+=dot(h,h.yzx+33.33);
   return frac((h.x+h.y)*h.z);
  }
  float noise2(float2 p){
   float2 i=floor(p),u=frac(p);
   u=u*u*(3-2*u);
   return lerp(lerp(hash21(i),hash21(i+float2(1,0)),u.x),lerp(hash21(i+float2(0,1)),hash21(i+1),u.x),u.y);
  }

  half4 frag(Surface IN) : SV_Target {
   half3 albedo, emission = 0;
   half metallic, smoothness;
   float2 p=IN.worldPos.xz;
   float n=noise2(p*4.5);
   float grain=noise2(p*39);
   float2 q=IN.localPos.xz;
   float wear=.69+.21*n+.16*grain;
   float dust=(1-smoothstep(.03,.37,IN.localPos.y))*.34+.05;
   float3 baseCol=_Color.rgb;
   if(_Camo>.5){
     float pattern=_Camo>1.5?noise2(floor(q*13)*.5):frac((q.x+.5*q.y)*4);
     baseCol*=lerp(.54,1.0,step(.38,pattern));
   }
   albedo=lerp(baseCol*wear,float3(.43,.45,.5),dust);
   metallic=.18;smoothness=.25;
   if(_Oil>.5){
    float f=noise2(p*1.35+noise2(p*2.7)*.4+float2(.05*_Time.y,0));
    float flow=sin(f*33+p.y*14+sin(p.x*3)*3+_Time.y*.29);
    float sheen=smoothstep(.5,1,flow)*smoothstep(.24,.76,f);
    albedo=lerp(float3(.045,.065,.09)+.055*n,lerp(float3(.025,.55,.61),float3(.46,.13,.69),smoothstep(.38,.65,n)),sheen)+grain*.025;
    smoothness=.61;metallic=.29;
   }
   half3 normal = normalize(IN.normalWS);
   Light sun = GetMainLight(TransformWorldToShadowCoord(IN.worldPos));
   half3 radiance = sun.color * sun.shadowAttenuation * saturate(dot(normal,sun.direction));
   half3 result = albedo * (SampleSH(normal) + radiance) + emission;
   half3 h = SafeNormalize(sun.direction + GetWorldSpaceNormalizeViewDir(IN.worldPos));
   result += radiance * lerp(.04h,albedo,metallic) * pow(saturate(dot(normal,h)),exp2(3+smoothness*7));
   return half4(result,1);
  }
  ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
