Shader "Tycho/Lunar" {
 Properties { _MainTex ("Dust", 2D) = "white" {} }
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
  TEXTURE2D(_MainTex);
  SAMPLER(sampler_MainTex);
  half4 frag(Surface IN) : SV_Target {
   half3 c = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,IN.uv).rgb * IN.color.rgb;
   half3 albedo = c * .83h;
   half3 emission = c * .22h;
   half metallic = 0, smoothness = 0;
   half3 normal = normalize(IN.normalWS);
   Light sun = GetMainLight(TransformWorldToShadowCoord(IN.worldPos));
   half3 radiance = sun.color * sun.shadowAttenuation * saturate(dot(normal,sun.direction));
   half3 result = albedo * (SampleSH(normal) + radiance) + emission;
   return half4(result,1);
  }
  ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
