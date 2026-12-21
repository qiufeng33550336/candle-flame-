Shader "Interactions/StockingCandy"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.54
        [HideInInspector] _RimPlane ("Rim plane", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow
        #pragma target 3.0
        fixed4 _Color;
        half _Glossiness;
        float4 _RimPlane;
        struct Input { float heightAboveRim; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.heightAboveRim = dot(v.vertex, _RimPlane);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            clip(IN.heightAboveRim);
            o.Albedo = _Color.rgb;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
}
