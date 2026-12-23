// HellSchool cartoon shader for the Built-in Render Pipeline:
// two-tone (cel) lighting + inverted-hull outline + received shadows.
Shader "HellSchool/Toon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Tint", Color) = (0.62,0.58,0.72,1)
        _OutlineColor ("Outline Color", Color) = (0.07,0.05,0.09,1)
        _OutlineWidth ("Outline Width (m)", Range(0,0.1)) = 0.025
        _RimStrength ("Rim Strength", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Name "OUTLINE"
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _OutlineWidth;
            fixed4 _OutlineColor;
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata_base v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = UnityObjectToWorldNormal(v.normal);
                wp += wn * _OutlineWidth;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target { return _OutlineColor; }
            ENDCG
        }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            fixed4 _Color;
            fixed4 _ShadowColor;
            float _RimStrength;
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wn : TEXCOORD0;
                float3 wp : TEXCOORD1;
                SHADOW_COORDS(2)
            };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 vdir = normalize(_WorldSpaceCameraPos - i.wp);
                float ndl = saturate(dot(n, l));
                float lit = ndl * SHADOW_ATTENUATION(i);
                float band = smoothstep(0.40, 0.46, lit);
                fixed3 shade = lerp(_ShadowColor.rgb, fixed3(1,1,1), band);
                fixed3 col = _Color.rgb * shade * _LightColor0.rgb;
                col += _Color.rgb * ShadeSH9(float4(n, 1)) * 0.35;
                float rim = smoothstep(0.62, 0.68, 1 - saturate(dot(n, vdir))) * _RimStrength * band;
                col += rim;
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
