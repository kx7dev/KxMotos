// KxMotos — painel das motos com dados reais (URP 17.6, Forward+).
// É o URP Lit da peça (mesmas propriedades e passes) com o visor desenhado por cima em KxPainel.hlsl:
// velocidade, marcha, giro (arco, trilha ou ponteiro), combustível e relógio. Os materiais são criados em
// tempo de jogo por KxPainelVivo.cs a partir do material original da peça (textura, cor e emissão).
Shader "KxMotos/PainelVivo"
{
    Properties
    {
        // ---------------- KxPainelVivo (preenchidas por KxPainelVivo.cs)
        [HideInInspector] _PvValores("_PvValores", Vector) = (0,0,0,0)
        [HideInInspector] _PvValores2("_PvValores2", Vector) = (0,0,0,0)
        [HideInInspector] _PvGeral("_PvGeral", Vector) = (0,0,0,0)
        [HideInInspector] _PvTexPx("_PvTexPx", Vector) = (0,0,0,0)
        [HideInInspector] _PvVel("_PvVel", Vector) = (0,0,0,0)
        [HideInInspector] _PvVelCor("_PvVelCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvVel2("_PvVel2", Vector) = (0,0,0,0)
        [HideInInspector] _PvVelCor2("_PvVelCor2", Vector) = (0,0,0,0)
        [HideInInspector] _PvMar("_PvMar", Vector) = (0,0,0,0)
        [HideInInspector] _PvMarCor("_PvMarCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvMar2("_PvMar2", Vector) = (0,0,0,0)
        [HideInInspector] _PvMarCor2("_PvMarCor2", Vector) = (0,0,0,0)
        [HideInInspector] _PvRel("_PvRel", Vector) = (0,0,0,0)
        [HideInInspector] _PvRelCor("_PvRelCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvComb("_PvComb", Vector) = (0,0,0,0)
        [HideInInspector] _PvCombCor("_PvCombCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvCombOff("_PvCombOff", Vector) = (0,0,0,0)
        [HideInInspector] _PvCombP("_PvCombP", Vector) = (0,0,0,0)
        [HideInInspector] _PvArco("_PvArco", Vector) = (0,0,0,0)
        [HideInInspector] _PvArcoModo("_PvArcoModo", Vector) = (0,0,0,0)
        [HideInInspector] _PvArcoCor("_PvArcoCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvArcoCorRed("_PvArcoCorRed", Vector) = (0,0,0,0)
        [HideInInspector] _PvArcoOff("_PvArcoOff", Vector) = (0,0,0,0)
        [HideInInspector] _PvEscA("_PvEscA", Vector) = (0,0,0,0)
        [HideInInspector] _PvEscB("_PvEscB", Vector) = (0,0,0,0)
        [HideInInspector] _PvEscC("_PvEscC", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaA("_PvLinhaA", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaB("_PvLinhaB", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaC("_PvLinhaC", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaD("_PvLinhaD", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaK0("_PvLinhaK0", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaK1("_PvLinhaK1", Vector) = (0,0,0,0)
        [HideInInspector] _PvLinhaP("_PvLinhaP", Vector) = (0,0,0,0)
        [HideInInspector] _PvPont("_PvPont", Vector) = (0,0,0,0)
        [HideInInspector] _PvPontCor("_PvPontCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvPontResto("_PvPontResto", Vector) = (0,0,0,0)
        [HideInInspector] _PvPontRestoCor("_PvPontRestoCor", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampa1("_PvTampa1", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampa2("_PvTampa2", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampa3("_PvTampa3", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampa4("_PvTampa4", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampaCor1("_PvTampaCor1", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampaCor2("_PvTampaCor2", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampaCor3("_PvTampaCor3", Vector) = (0,0,0,0)
        [HideInInspector] _PvTampaCor4("_PvTampaCor4", Vector) = (0,0,0,0)

        // ---------------- URP Lit (mesmos nomes do "Universal Render Pipeline/Lit")
        _WorkflowMode("WorkflowMode", Float) = 1.0
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment KxPainelFragment

            // KxMotos

            // Material (URP Lit)

            // URP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // Unity
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "KxPainelInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "KxPainel.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "KxPainelInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "KxPainelInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "KxPainelInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "KxPainelInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG

            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "KxPainelInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
