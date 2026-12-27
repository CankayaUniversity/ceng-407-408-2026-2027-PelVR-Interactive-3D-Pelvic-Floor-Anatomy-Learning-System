Shader "PelVR/Anatomy/SelectionOutline"
{
    // Thin contour around the selected regions: the same mesh once more, grown along its normals, back faces only, so it
    // shows just beyond the silhouette and behind everything in front. Reads the region ids like RegionHighlight and draws the
    // selected ones only. The model's own materials are not involved. Single-pass instanced stereo ready, no texture, no light.
    Properties
    {
        _Color ("Color", Color) = (0.20, 0.09, 0.42, 1)
        _Width ("Width (radians, as seen by the eye)", Range(0, 0.01)) = 0.0022
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+20" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            float _PelvrSel[64];
            float _PelvrHide[64];

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 region : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int id = clamp((int)round(v.region.x), 0, 63);
                float3 world = TransformObjectToWorld(v.positionOS.xyz);
                world += TransformObjectToWorldNormal(v.normalOS) * (_Width * distance(world, GetCameraPositionWS()));
                o.positionCS = TransformWorldToHClip(world);
                // Region ids are constant per triangle, so a whole triangle leaves the view here instead of being discarded per pixel.
                if (_PelvrSel[id] < 0.5 || _PelvrHide[id] > 0.5) o.positionCS = float4(0, 0, 0, -1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
    FallBack Off
}
