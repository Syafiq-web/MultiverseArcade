Shader "Elemental Isles/Starry Dusk"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.04, 0.07, 0.17, 1)
        _Horizon ("Horizon", Color) = (0.36, 0.25, 0.47, 1)
        _Below ("Below the islands", Color) = (0.08, 0.12, 0.25, 1)
        _StarTint ("Star tint", Color) = (0.82, 0.87, 1.0, 1)
        _StarBrightness ("Star brightness", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Below, _StarTint;
            half _StarBrightness;

            struct Varyings
            {
                float4 clipPosition : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings output;
                output.clipPosition = UnityObjectToClipPos(vertex);
                output.direction = vertex.xyz;
                return output;
            }

            float Hash(float3 cell)
            {
                float3 seed = frac(cell * float3(0.1031, 0.1030, 0.0973));
                seed += dot(seed, seed.yzx + 33.33);
                return frac((seed.x + seed.y) * seed.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float horizon = exp2(-4.5 * abs(direction.y));
                half3 sky = lerp(direction.y >= 0 ? _Zenith.rgb : _Below.rgb, _Horizon.rgb, horizon);

                // Sebar bintang di seluruh arah, termasuk di bawah pulau saat kamera mengorbit.
                float3 grid = direction * 48.0;
                float3 cell = floor(grid);
                float seed = Hash(cell);
                float3 center = 0.27 + 0.46 * float3(seed, Hash(cell + 17.0), Hash(cell + 53.0));
                float radius = lerp(0.035, 0.085, Hash(cell + 89.0));
                float distanceToStar = length(frac(grid) - center);
                float pixelWidth = max(length(fwidth(grid)) * 0.45, 0.001);
                float star = 1.0 - smoothstep(radius, radius + pixelWidth, distanceToStar);
                star *= step(0.77, seed) * (1.0 - 0.7 * horizon);
                return half4(sky + _StarTint.rgb * (star * _StarBrightness), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
