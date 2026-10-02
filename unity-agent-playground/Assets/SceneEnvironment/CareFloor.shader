Shader "X2/Care Lounge Oak"
{
    Properties
    {
        _Color ("Light oak", Color) = (0.59, 0.50, 0.39, 1)
        _SeamColor ("Board seams", Color) = (0.49, 0.39, 0.27, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _Color, _SeamColor;
        struct Input { float3 worldPos; float3 worldNormal; };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.worldPos.xz;
            float aa = max(length(fwidth(p)), 0.001);
            float row = floor(p.x / 0.22);
            float stagger = frac(row * 0.618) * 1.4;
            float2 board = float2(p.x / 0.22, (p.y + stagger) / 1.4);
            float2 distanceToSeam = min(frac(board), 1 - frac(board)) * float2(0.22, 1.4);
            float seams = 1 - smoothstep(0.001, 0.001 + aa, min(distanceToSeam.x, distanceToSeam.y));
            float variation = frac(sin(row * 12.9898 + floor(board.y) * 78.233) * 43758.5453);
            float grain = sin(p.x * 180 + sin(p.y * 3 + row) * 2) * 0.015 * saturate(1 - aa * 90);
            float3 wood = _Color.rgb * (0.94 + variation * 0.10 + grain);
            o.Albedo = lerp(wood, _SeamColor.rgb, seams * 0.5 * saturate(IN.worldNormal.y));
            o.Metallic = 0;
            o.Smoothness = 0.2;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
