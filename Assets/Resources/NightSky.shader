Shader "ARVR/Night Sky" {
 Properties { _Night ("Night", Range(0,1)) = 1 }
 SubShader {
 Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
 Cull Off ZWrite Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct Vertex { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
 Vertex vert(appdata_base v) {
     Vertex o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o;
 }
 float _Night;
 float hash3(float3 p) {
     p = frac(p * .1031); p += dot(p,p.yzx+33.33); return frac((p.x+p.y)*p.z);
 }
 half4 frag(Vertex v) : SV_Target {
     float3 d = normalize(v.dir);
     float3 sky = lerp(float3(.055,.08,.16),float3(.006,.012,.045),saturate(d.y));
     sky = lerp(float3(.19,.16,.23),sky,_Night);
     float3 p = d * 145;
     float seed = hash3(floor(p));
     float star = (1-smoothstep(.04,.26,length(frac(p)-.5))) * step(.62,seed);
     float3 moonDir = normalize(float3(.36,.49,.70));
     float radius = length(d-moonDir);
     float disc = 1-smoothstep(.035,.038,radius);
     float shade = .85+.15*sin(d.x*570)*sin(d.y*380);
     sky += _Night * (star*smoothstep(.02,.15,d.y) + float3(.91,.91,.78)*(disc*shade+.1*exp(-radius*22)));
     return half4(sky,1);
 }
 ENDCG
 }
 }
}
