// The scene's lit surfaces -- ground, walls, ruins and drawn props -- in plain diffuse light.
//
// The camera looks straight down at flat pixel art, so Standard's physically based shading buys
// next to nothing here, but it runs again for every torch touching a pixel, and the keep has
// dozens: Lambert is a fraction of the cost per light. Shadows from point lights are kept
// (fullforwardshadows), and the cutout variant casts shadows the shape of its drawing (addshadow).
Shader "Champ/Lit"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows exclude_path:deferred exclude_path:prepass nolightmap nodynlightmap nodirlightmap nometa
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
