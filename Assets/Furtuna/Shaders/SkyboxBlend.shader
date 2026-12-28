// Cer care trece lin intre apus, noapte si furtuna. Controlat de TimeOfDay si Weather.
Shader "Furtuna/SkyboxBlend"
{
    Properties
    {
        [NoScaleOffset] _SkyDusk ("Cer apus", Cube) = "grey" {}
        [NoScaleOffset] _SkyNight ("Cer noapte", Cube) = "black" {}
        [NoScaleOffset] _SkyStorm ("Cer furtuna", Cube) = "grey" {}
        _RotDusk ("Rotatie apus", Range(0, 360)) = 0
        _RotNight ("Rotatie noapte", Range(0, 360)) = 0
        _RotStorm ("Rotatie furtuna", Range(0, 360)) = 0
        _NightBlend ("Noapte (0-1)", Range(0, 1)) = 0
        _StormBlend ("Furtuna (0-1)", Range(0, 1)) = 0
        _ExpDusk ("Expunere apus", Float) = 1
        _ExpNight ("Expunere noapte", Float) = 0.6
        _ExpStorm ("Expunere furtuna", Float) = 0.5
        _Flash ("Fulger", Float) = 0
        _Tint ("Nuanta", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _SkyDusk, _SkyNight, _SkyStorm;
            half4 _SkyDusk_HDR, _SkyNight_HDR, _SkyStorm_HDR;
            float _RotDusk, _RotNight, _RotStorm;
            float _NightBlend, _StormBlend;
            float _ExpDusk, _ExpNight, _ExpStorm;
            float _Flash;
            half4 _Tint;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            float3 RotateY(float3 v, float deg)
            {
                float a = deg * UNITY_PI / 180.0;
                float s = sin(a), c = cos(a);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half3 dusk = DecodeHDR(texCUBE(_SkyDusk, RotateY(i.dir, _RotDusk)), _SkyDusk_HDR) * _ExpDusk;
                half3 night = DecodeHDR(texCUBE(_SkyNight, RotateY(i.dir, _RotNight)), _SkyNight_HDR) * _ExpNight;
                half3 storm = DecodeHDR(texCUBE(_SkyStorm, RotateY(i.dir, _RotStorm)), _SkyStorm_HDR) * _ExpStorm;
                half3 col = lerp(dusk, night, _NightBlend);
                col = lerp(col, storm, _StormBlend);
                col *= _Tint.rgb;
                col += _Flash * half3(0.75, 0.8, 1.0) * saturate(normalize(i.dir).y * 0.8 + 0.4);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
