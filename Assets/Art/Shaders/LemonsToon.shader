// Iluminación toon de From Lemons to Billions (§16.1): rampa de 3 tonos, luz de borde suave,
// especular de un tono y contorno por casco invertido con grosor constante en pantalla.
// El contorno usa normales suavizadas guardadas en TEXCOORD3 por MeshFactory, si existen.
Shader "Lemons/Toon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _ShadowTint ("Tono de sombra", Color) = (0.55, 0.5, 0.75, 1)
        _RampLit ("Umbral luz", Range(0, 1)) = 0.45
        _RampShadow ("Umbral sombra", Range(0, 1)) = 0.1
        _RampSmooth ("Suavizado de rampa", Range(0.001, 0.2)) = 0.03
        _Ambient ("Luz ambiente", Range(0, 1)) = 0.35
        _RimColor ("Color de borde", Color) = (1, 1, 1, 1)
        _RimStrength ("Fuerza de borde", Range(0, 1)) = 0.2
        _RimPower ("Anchura de borde", Range(0.5, 8)) = 3
        _SpecStrength ("Brillo", Range(0, 1)) = 0.15
        _SpecSize ("Tamaño del brillo", Range(0.8, 0.999)) = 0.97
        _OutlineColor ("Color de contorno", Color) = (0.06, 0.05, 0.08, 1)
        _OutlineWidth ("Grosor de contorno (px a 1080p)", Range(0, 8)) = 2.2
        [HDR] _EmissionColor ("Emisión (ventanas y farolas de noche)", Color) = (0, 0, 0, 1)
        _Water ("Destellos de agua", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowTint;
            half _RampLit;
            half _RampShadow;
            half _RampSmooth;
            half _Ambient;
            half4 _RimColor;
            half _RimStrength;
            half _RimPower;
            half _SpecStrength;
            half _SpecSize;
            half4 _OutlineColor;
            half _OutlineWidth;
            half4 _EmissionColor;
            half _Water;
        CBUFFER_END
        // Global: 0 de día, 1 de noche (lo pone DayNightCycle). Las ventanas y farolas solo brillan de noche.
        half _LemonsNight;
        // Global: fuerza del viento en metros (la pone DayNightCycle según el clima).
        half _LemonsWind;

        // Vaivén con el viento: solo los vértices con alfa de color < 0,5 (copas de árboles, palmeras).
        float3 LemonsSway(float3 ws, half alpha)
        {
            half w = saturate((0.5 - alpha) * 2.0) * _LemonsWind;
            float ph = _Time.y * 1.7 + ws.x * 0.13 + ws.z * 0.09;
            ws.x += sin(ph) * w;
            ws.z += sin(ph * 0.8 + 1.3) * w * 0.6;
            return ws;
        }

        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = LemonsSway(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                o.positionCS = TransformWorldToHClip(ws);
                o.positionWS = ws;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Las mallas generadas por código traen color de vértice blanco; las de fuera, también lo tratamos así.
                half3 albedo = _BaseColor.rgb * i.color.rgb;
                half ndl = saturate(dot(n, light.direction)) * light.shadowAttenuation;

                // Rampa de 3 tonos: sombra, medio y luz.
                half toLit = smoothstep(_RampLit - _RampSmooth, _RampLit + _RampSmooth, ndl);
                half toMid = smoothstep(_RampShadow - _RampSmooth, _RampShadow + _RampSmooth, ndl);
                half3 shadowCol = albedo * _ShadowTint.rgb;
                half3 midCol = lerp(shadowCol, albedo, 0.6);
                half3 col = lerp(shadowCol, lerp(midCol, albedo, toLit), toMid) * light.color;

                col += albedo * SampleSH(n) * _Ambient;

                half3 h = normalize(light.direction + v);
                half spec = smoothstep(_SpecSize - 0.005, _SpecSize + 0.005, saturate(dot(n, h))) * toLit;
                col += spec * _SpecStrength * light.color;

                half rim = pow(1.0 - saturate(dot(n, v)), _RimPower) * toMid;
                col += rim * _RimStrength * _RimColor.rgb;
                col += _EmissionColor.rgb * i.color.rgb * _LemonsNight;

                // Agua: destellos que se mueven con el oleaje.
                if (_Water > 0)
                {
                    float2 q = i.positionWS.xz;
                    half wave = sin(q.x * 0.35 + _Time.y * 1.3 + sin(q.y * 0.22 + _Time.y * 0.9) * 2.2)
                              * sin(q.y * 0.41 - _Time.y * 1.1 + sin(q.x * 0.17) * 1.7);
                    half glint = smoothstep(0.82, 0.97, wave);
                    col = lerp(col, col * 0.9, saturate(-wave) * 0.4) + glint * _Water * light.color * 0.6;
                }

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 smoothNormal : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                // Normal suavizada (sin huecos en aristas duras) si la malla la trae; si no, la normal normal.
                float3 nOS = dot(v.smoothNormal.xyz, v.smoothNormal.xyz) > 0.01 ? v.smoothNormal.xyz : v.normalOS;
                float4 posCS = TransformWorldToHClip(LemonsSway(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
                float3 nWS = TransformObjectToWorldNormal(nOS);
                float2 nCS = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy;
                float len = max(length(nCS), 1e-4);
                // Grosor constante en píxeles (referencia 1080p), independiente de la distancia.
                float2 px = (nCS / len) * _OutlineWidth * 2.0 / float2(_ScreenParams.x * (1080.0 / _ScreenParams.y), 1080.0);
                posCS.xy += px * posCS.w;
                o.positionCS = posCS;
                o.fog = ComputeFogFactor(posCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = LemonsSway(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                return ApplyShadowClamping(positionCS);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return TransformWorldToHClip(LemonsSway(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
            }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformWorldToHClip(LemonsSway(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
