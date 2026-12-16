Shader "Hidden/SphericalFogPostProcess"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.01, 0.012, 0.016, 1)
        _FogStart ("Fog Start Distance", Float) = 2.5
        _FogEnd ("Fog End Distance", Float) = 10.0
        _MaxFogDensity ("Max Fog Density", Range(0, 1)) = 0.99
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _CameraDepthTexture;

            fixed4 _FogColor;
            float3 _PlayerCenterPos;
            float _FogStart;
            float _FogEnd;
            float _MaxFogDensity;

            float3 _CornerBL;
            float3 _CornerTL;
            float3 _CornerTR;
            float3 _CornerBR;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uvDepth : TEXCOORD1;
                float3 ray : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.uvDepth = v.uv;

                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0)
                    o.uvDepth.y = 1.0 - o.uvDepth.y;
                #endif

                float3 bottom = lerp(_CornerBL, _CornerBR, o.uvDepth.x);
                float3 top = lerp(_CornerTL, _CornerTR, o.uvDepth.x);
                o.ray = lerp(bottom, top, o.uvDepth.y);

                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 sceneCol = tex2D(_MainTex, i.uv);

                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvDepth);
                float depth01 = Linear01Depth(rawDepth);

                float fogFactor;
                if (depth01 >= 0.999)
                {
                    fogFactor = _MaxFogDensity;
                }
                else
                {
                    float3 worldPos = _WorldSpaceCameraPos + i.ray * depth01;
                    float dist = distance(worldPos, _PlayerCenterPos);

                    float range = max(0.001, _FogEnd - _FogStart);
                    float t = saturate((dist - _FogStart) / range);

                    // Laczymy smoothstep i znormalizowana krzywa wykladnicza, aby przy t=1 osiagnac pelne _MaxFogDensity
                    float smoothT = smoothstep(0.0, 1.0, t);
                    float expT = (1.0 - exp(-t * 2.8)) / (1.0 - exp(-2.8));
                    fogFactor = saturate(lerp(smoothT, expT, 0.35)) * _MaxFogDensity;
                }

                fixed3 finalRgb = lerp(sceneCol.rgb, _FogColor.rgb, fogFactor);
                return fixed4(finalRgb, sceneCol.a);
            }
            ENDCG
        }
    }
}
