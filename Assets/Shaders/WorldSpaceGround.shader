Shader "The Loom/World Space Ground"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Ground Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _TileSize ("Tile Size (World Units)", Float) = 2
        _BlendSharpness ("Projection Sharpness", Range(1, 16)) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float _TileSize;
        float _BlendSharpness;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        void surf(Input IN, inout SurfaceOutputStandard output)
        {
            float tileSize = max(_TileSize, 0.001);
            float3 position = IN.worldPos / tileSize;
            float3 blend = pow(abs(normalize(IN.worldNormal)), _BlendSharpness);
            blend /= max(blend.x + blend.y + blend.z, 0.001);

            fixed4 colorX = tex2D(_MainTex, position.zy);
            fixed4 colorY = tex2D(_MainTex, position.xz);
            fixed4 colorZ = tex2D(_MainTex, position.xy);
            fixed4 color = (colorX * blend.x + colorY * blend.y + colorZ * blend.z) * _Color;
            output.Albedo = color.rgb;
            output.Alpha = color.a;
            output.Metallic = 0;
            output.Smoothness = 0;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
