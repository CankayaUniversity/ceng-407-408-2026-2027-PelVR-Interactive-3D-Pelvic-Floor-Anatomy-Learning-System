Shader "PelVR/Anatomy/RegionHighlight"
{
    // Neutral bone shading + yellow highlight of mesh-local atomic regions.
    // Region id per vertex: TEXCOORD2 (Unity uv3, Blender UV layer "RegionID"); constant per triangle, read with nointerpolation.
    // Selection masks: float arrays _PelvrSel / _PelvrHov (64 entries) set per renderer with a MaterialPropertyBlock.
    // Single-pass instanced stereo ready (instancing + stereo macros).
    Properties
    {
        _BaseColor ("Bone Color", Color) = (0.93, 0.90, 0.83, 1)
        _HighlightColor ("Highlight Color", Color) = (1, 0.76, 0, 1)
        _HoverColor ("Hover Color", Color) = (1, 0.88, 0.45, 1)
        _Ambient ("Ambient", Range(0, 1)) = 0.38
        _Alpha ("Alpha", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("_SrcBlend", Float) = 1
        [HideInInspector] _DstBlend ("_DstBlend", Float) = 0
        [HideInInspector] _ZWrite ("_ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (Back = default; Off = double-sided open sheets)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HighlightColor;
                half4 _HoverColor;
                half _Ambient;
                half _Alpha;
            CBUFFER_END

            float _PelvrSel[64];
            float _PelvrHov[64];
            float _PelvrHide[64];   // 1 = region hidden (V3.4); all zero unless set by RegionMeshBinding

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 region : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation float regionId : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.regionId = v.region.x;
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // back faces are only drawn when _Cull = Off; light them with the flipped normal
                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light mainLight = GetMainLight();
                half diffuse = saturate(dot(n, mainLight.direction)) * 0.55h;
                half headLight = saturate(dot(n, viewDir)) * 0.35h;        // keeps unlit sides readable
                half3 ambient = SampleSH(n) * _Ambient;
                half3 lighting = ambient + mainLight.color * diffuse + headLight;

                int id = clamp((int)round(i.regionId), 0, 63);
                if (_PelvrHide[id] > 0.5) discard;
                half sel = (half)_PelvrSel[id];
                half hov = (half)_PelvrHov[id];

                half3 bone = _BaseColor.rgb * lighting;
                half shade = 0.62h + 0.38h * saturate(diffuse * 1.6h + headLight);
                half3 col = lerp(bone, _HoverColor.rgb * shade, hov * 0.65h);
                col = lerp(col, _HighlightColor.rgb * shade, sel);
                half alpha = lerp(_Alpha, 1.0h, sel);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HighlightColor;
                half4 _HoverColor;
                half _Ambient;
                half _Alpha;
            CBUFFER_END

            float _PelvrHide[64];

            struct Attributes { float4 positionOS : POSITION; float2 region : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; nointerpolation float regionId : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.regionId = v.region.x;
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                if (_PelvrHide[clamp((int)round(i.regionId), 0, 63)] > 0.5) discard;
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
