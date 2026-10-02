Shader "X2/Soft Daylight"
{
    Properties
    {
        _Zenith ("Upper background", Color) = (0.58, 0.73, 0.78, 1)
        _Horizon ("Horizon", Color) = (0.9, 0.9, 0.81, 1)
        _Ground ("Lower background", Color) = (0.69, 0.73, 0.59, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Zenith, _Horizon, _Ground;
            struct v2f { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.position = UnityObjectToClipPos(vertex);
                o.direction = vertex.xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float elevation = normalize(i.direction).y;
                float blend = pow(saturate(abs(elevation)), 0.55);
                return lerp(_Horizon, elevation > 0 ? _Zenith : _Ground, blend);
            }
            ENDCG
        }
    }
    FallBack Off
}
