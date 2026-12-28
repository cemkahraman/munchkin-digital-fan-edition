// Purpose: Self-contained vertex-lit URP shader for the isolated 3D escape die tray.
// Target: PC (URP), single pass, zero texture reads, bloom-immune controlled lighting.
Shader "Munchkin/DiceVertexLit"
{
    Properties
    {
        _KeyLightDir ("Key Light Direction", Vector) = (0.48, 0.72, -0.50, 0)
        _KeyLightColor ("Key Light Color", Color) = (0.98, 0.90, 0.74, 1)
        _AmbientColor ("Ambient Color", Color) = (0.28, 0.22, 0.16, 1)
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.24
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100

        Pass
        {
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            half4 _KeyLightDir;
            half4 _KeyLightColor;
            half4 _AmbientColor;
            half _SpecStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 worldNormal : TEXCOORD0;
                half3 viewDir : TEXCOORD1;
                half4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = normalize(UnityObjectToWorldNormal(v.normal));
                o.viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 n = normalize(i.worldNormal);
                half3 l = normalize(_KeyLightDir.xyz);
                half3 v = normalize(i.viewDir);
                half3 h = normalize(l + v);

                half ndl = saturate(dot(n, l));
                half ndh = saturate(dot(n, h));
                half spec = pow(ndh, 24.0h) * _SpecStrength;

                half3 lighting = _AmbientColor.rgb + _KeyLightColor.rgb * ndl;
                half3 color = i.color.rgb * lighting + _KeyLightColor.rgb * spec * i.color.a;
                return half4(saturate(color), 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback "Diffuse"
}
