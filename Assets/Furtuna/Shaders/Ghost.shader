// Fantoma (Mihai, ielele): translucida, cu contur luminos (Fresnel) si dizolvare cu margine stralucitoare.
// _Dissolve: 0 = complet vizibila, 1 = disparuta. Folosit pentru morfisme (apare / dispare in ceata).
Shader "Furtuna/Ghost"
{
    Properties
    {
        _BaseMap ("Textura", 2D) = "white" {}
        _Color ("Culoare", Color) = (0.75, 0.85, 1, 0.35)
        _RimColor ("Contur luminos", Color) = (0.6, 0.8, 1, 1)
        _RimPower ("Ascutime contur", Range(0.5, 8)) = 2.5
        _RimIntensity ("Intensitate contur", Range(0, 8)) = 2.5
        _Dissolve ("Dizolvare", Range(0, 1)) = 0
        _EdgeColor ("Margine dizolvare", Color) = (0.7, 0.9, 1, 1)
        _EdgeWidth ("Latime margine", Range(0, 0.2)) = 0.06
        _NoiseScale ("Scara zgomot", Float) = 18
        _Flicker ("Palpaire", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Ghost"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color, _RimColor, _EdgeColor;
                float _RimPower, _RimIntensity, _Dissolve, _EdgeWidth, _NoiseScale, _Flicker;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; float fog : TEXCOORD3; };

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float n = Noise(i.positionWS * _NoiseScale * 0.1 + _Time.y * 0.3);
                clip(n - _Dissolve * 1.02);
                float edge = 1.0 - saturate((n - _Dissolve) / max(_EdgeWidth, 0.001));

                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1.0 - saturate(dot(normalize(i.normalWS), V)), _RimPower);
                float flicker = 1.0 - _Flicker + _Flicker * Noise(float3(_Time.y * 3.0, 0, 0));

                half3 col = tex * _Color.rgb * 0.6 + _RimColor.rgb * rim * _RimIntensity;
                col += _EdgeColor.rgb * edge * 3.0 * step(0.001, _Dissolve);
                float alpha = saturate(_Color.a + rim * 0.6 + edge) * flicker;
                col = MixFog(col, i.fog);
                return half4(col * flicker, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
