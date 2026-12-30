Shader "Tycho/Fleet" {
 Properties {
  _Badge ("Profile insignia", 2D) = "white" {}
  _Paint ("Paint", Color) = (1,1,1,1)
  _Pattern ("Pattern", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" }
  Pass {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Badge);
   SAMPLER(sampler_Badge);
   CBUFFER_START(UnityPerMaterial)
    float4x4 _StudioVP;
    float4 _Mark;
    float4 _Paint;
    float _Pattern;
   CBUFFER_END
   struct Vertex {
    float3 pos : POSITION;
    float3 normal : NORMAL;
    float4 color : COLOR;
   };
   struct Pixel {
    float4 clipPos : SV_POSITION;
    float3 pos : TEXCOORD0;
    float3 normal : TEXCOORD1;
    float4 color : COLOR;
   };
   Pixel vert(Vertex v) {
    Pixel p;
    p.clipPos = mul(_StudioVP,float4(TransformObjectToWorld(v.pos),1));
    p.pos = v.pos;
    p.normal = TransformObjectToWorldNormal(v.normal);
    p.color = v.color;
    return p;
   }
   half4 frag(Pixel p) : SV_Target {
    int layer = (int)round(p.color.a*255);
    float3 base = p.color.rgb;
    if (layer==2) {
     float2 uv = (p.pos.xz-_Mark.xy)/_Mark.z+.5;
     return half4(SAMPLE_TEXTURE2D(_Badge,sampler_Badge,uv).rgb,1);
    }
    if (layer==3) return half4(saturate(base*1.35+.07),1);
    if (layer==4) {
     float r=length(p.pos.xz);
     float a=atan2(p.pos.z,p.pos.x);
     float marks=step(.944,frac(a*48/6.2831853))*step(2.42,r);
     float rings=1-smoothstep(.005,.019,abs(r-2.37));
     float shadow=smoothstep(.87,2.42,length(p.pos.xz*float2(1.09,.85)));
     return half4(lerp(float3(.024,.039,.065),float3(.19,.27,.34),shadow)
        +float3(.24,.56,.67)*(marks+.6*rings),1);
    }
    if (layer==1) {
     base=_Paint.rgb*_Paint.rgb;
     float2 q=p.pos.xz + p.pos.y*float2(.37,.84);
     float stripes=step(.71,frac(q.x*1.3+q.y*.63));
     float camo=step(.59,frac(sin(dot(floor(q*float2(5,8)),float2(21.3,49.8)))*1937.5));
     base*=1-.62*(_Pattern>1.5 ? camo : _Pattern>.5 ? stripes : 0);
    }
    float3 n=normalize(p.normal);
    float3 view=float3(0,.423,-.906);
    float3 key=normalize(float3(-.6,.88,-.75));
    float3 fill=normalize(float3(.78,.45,-.28));
    float3 rim=normalize(float3(.1,.55,.91));
    float3 light=.16+.1*n.y + .84*saturate(dot(n,key))
        +float3(.29,.37,.53)*saturate(dot(n,fill)) + .32*saturate(dot(n,rim));
    float spec=pow(saturate(dot(n,normalize(key+view))),35)
        +.56*pow(saturate(dot(n,normalize(fill+view))),52);
    float3 result=base*light + (.042+base*.24)*spec
        +float3(.064,.142,.25)*pow(saturate(dot(n,rim)),3);
    result*=lerp(.42,1,smoothstep(0,.62,p.pos.y));
    return half4(sqrt(saturate(result)),1);
   }
   ENDHLSL
  }
 }
}
