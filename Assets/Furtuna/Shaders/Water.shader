// Apa pentru Lacul Negru si parau (URP).
// Culoare dupa adancime, refractie, reflexia cerului (Fresnel), stralucirea soarelui,
// valuri procedurale si spuma la mal. Proprietatile _RainIntensity si _WaveStrength
// vor fi controlate din script cand vine furtuna.
Shader "Furtuna/Water"
{
    Properties
    {
        _ShallowColor ("Culoare mica adancime", Color) = (0.20, 0.32, 0.28, 1)
        _DeepColor ("Culoare adancime", Color) = (0.02, 0.06, 0.07, 1)
        _DepthDistance ("Adancime pana la culoarea inchisa (m)", Float) = 3.5
        _Clarity ("Transparenta (m)", Float) = 1.6
        _WaveScale ("Marime valuri", Float) = 0.35
        _WaveSpeed ("Viteza valuri", Float) = 0.6
        _WaveStrength ("Putere valuri", Range(0, 2)) = 0.6
        _FlowDirection ("Directia curgerii (XZ)", Vector) = (1, 0.3, 0, 0)
        _Refraction ("Refractie", Range(0, 0.1)) = 0.03
        _Smoothness ("Luciu", Range(0, 1)) = 0.93
        _ReflectionStrength ("Putere reflexie", Range(0, 1)) = 0.85
        _FoamColor ("Culoare spuma", Color) = (0.85, 0.85, 0.8, 1)
        _FoamDistance ("Latime spuma la mal (m)", Float) = 0.35
        _RainIntensity ("Ploaie", Range(0, 1)) = 0
        _EdgeFade ("Topire margine (m)", Float) = 0.1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DepthDistance;
                float _Clarity;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;
                float4 _FlowDirection;
                float _Refraction;
                half _Smoothness;
                half _ReflectionStrength;
                half4 _FoamColor;
                float _FoamDistance;
                float _RainIntensity;
                float _EdgeFade;
            CBUFFER_END

            // Cerul curent, trimis de componenta SkyReflection
            TEXTURECUBE(_FurtunaSkyCube);
            SAMPLER(sampler_FurtunaSkyCube);
            float _FurtunaSkyIntensity;
            float _FurtunaSkyRotation;

            half3 SampleSky(float3 dir, half roughness)
            {
                float s = sin(_FurtunaSkyRotation), c = cos(_FurtunaSkyRotation);
                dir = float3(c * dir.x + s * dir.z, dir.y, -s * dir.x + c * dir.z);
                return SAMPLE_TEXTURECUBE_LOD(_FurtunaSkyCube, sampler_FurtunaSkyCube, dir, roughness * 6.0).rgb * _FurtunaSkyIntensity;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Inaltimea valurilor: doua straturi care se misca in directii diferite
            float WaveHeight(float2 xz, float t)
            {
                float2 flow = normalize(_FlowDirection.xy + 1e-4);
                float2 p1 = xz * _WaveScale + flow * t * _WaveSpeed;
                float2 p2 = xz * _WaveScale * 2.3 - flow.yx * t * _WaveSpeed * 1.3;
                float h = ValueNoise(p1) * 0.6 + ValueNoise(p2) * 0.4;
                h += ValueNoise(xz * _WaveScale * 6.0 + t * _WaveSpeed * 2.0) * 0.15;
                return h;
            }

            // Picaturile de ploaie: cercuri care apar si se sting
            float RainRipples(float2 xz, float t)
            {
                float2 cell = floor(xz * 1.5);
                float2 local = frac(xz * 1.5) - 0.5;
                float rnd = Hash(cell);
                float phase = frac(t * 1.2 + rnd);
                float2 offset = (float2(Hash(cell + 7.1), Hash(cell + 3.7)) - 0.5) * 0.5;
                float d = length(local - offset);
                float ring = sin((d - phase * 0.5) * 60.0) * saturate(1.0 - phase) * saturate(1.0 - d * 3.0);
                return ring;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws.y += (WaveHeight(ws.xz, _Time.y) - 0.5) * 0.06 * _WaveStrength;
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 xz = i.positionWS.xz;

                // Normala din valuri (diferente finite)
                float e = 0.08;
                float h0 = WaveHeight(xz, t);
                float hx = WaveHeight(xz + float2(e, 0), t);
                float hz = WaveHeight(xz + float2(0, e), t);
                float2 grad = float2(hx - h0, hz - h0) / e * 0.35 * _WaveStrength;
                if (_RainIntensity > 0.001)
                {
                    float r0 = RainRipples(xz, t);
                    float rx = RainRipples(xz + float2(0.02, 0), t);
                    float rz = RainRipples(xz + float2(0, 0.02), t);
                    grad += float2(rx - r0, rz - r0) / 0.02 * 0.004 * _RainIntensity;
                }
                float3 N = normalize(float3(-grad.x, 1.0, -grad.y));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Adancimea apei in acest pixel
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float surfaceDepth = i.screenPos.w;
                float waterDepth = max(0.0, sceneDepth - surfaceDepth);

                // Refractie: ce e sub apa, usor deformat de valuri
                float2 refrUV = screenUV + N.xz * _Refraction * saturate(waterDepth);
                float refrDepth = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams);
                if (refrDepth < surfaceDepth) refrUV = screenUV; // nu lua obiecte din fata apei
                half3 under = SampleSceneColor(refrUV);

                float depth01 = saturate(waterDepth / _DepthDistance);
                float visibility = exp(-waterDepth / max(_Clarity, 0.01));
                half3 waterCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, depth01);
                half3 body = lerp(waterCol, under * _ShallowColor.rgb * 2.2, visibility);

                // Lumina soarelui si umbrele
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = mainLight.shadowAttenuation;
                body *= lerp(0.55, 1.0, shadow) * (0.35 + 0.65 * saturate(mainLight.color.r + mainLight.color.g));

                // Reflexia cerului (Fresnel)
                float3 R = reflect(-V, N);
                half perceptualRoughness = 1.0 - _Smoothness;
                R.y = abs(R.y); // reflexiile de sub orizont iau tot cerul
                half3 reflection = SampleSky(R, perceptualRoughness);
                float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half3 col = lerp(body, reflection, saturate(fresnel * _ReflectionStrength * 1.4));

                // Stralucirea soarelui pe apa
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 600.0 * _Smoothness + 20.0) * 6.0;
                col += mainLight.color * spec * shadow;

                // Spuma la mal
                float foamNoise = ValueNoise(xz * 3.0 + t * 0.3);
                float foam = saturate(1.0 - waterDepth / max(_FoamDistance, 0.01));
                foam = step(0.55, foam * (0.6 + foamNoise * 0.8)) * 0.6;
                col = lerp(col, _FoamColor.rgb * (0.4 + 0.6 * shadow), foam);

                // Marginile se topesc in teren
                float edge = saturate(waterDepth / max(_EdgeFade, 0.01));

                col = MixFog(col, i.fogFactor);
                return half4(col, edge);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
