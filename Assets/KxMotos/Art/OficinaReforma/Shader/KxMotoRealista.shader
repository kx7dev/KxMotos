// KxMotos — lataria, plásticos e metais das motos. URP 17, Forward/Forward+.
// Mesmas propriedades do Lit (as texturas do modelo continuam valendo) e, por cima: verniz, flocos metálicos, perolado, candy e
// os riscos da raspagem presos ao ponto que encostou no asfalto. Tudo por propriedade, sem palavra-chave nova: a oficina muda cor,
// acabamento e desgaste por MaterialPropertyBlock, sem criar material nem textura.
Shader "KxMotos/MotoRealista"
{
    Properties
    {
        [MainTexture] _BaseMap("Cor", 2D) = "white" {}
        [MainColor] _BaseColor("Tinta", Color) = (1,1,1,1)
        _MapaMistura("Textura de cor (1) ou só o sombreado dela (0)", Range(0,1)) = 1
        _Metallic("Metal", Range(0,1)) = 0
        _Smoothness("Lisura", Range(0,1)) = .5
        [Toggle] _UsaMascara("Usa máscara de metal e lisura", Float) = 0
        _MetallicGlossMap("Metal (R) e lisura (A)", 2D) = "white" {}
        [Normal] _BumpMap("Relevo", 2D) = "bump" {}
        _BumpScale("Força do relevo", Float) = 1
        _OcclusionMap("Oclusão", 2D) = "white" {}
        _OcclusionStrength("Força da oclusão", Range(0,1)) = 1
        [HDR] _EmissionColor("Emissão", Color) = (0,0,0,1)
        _EmissionMap("Mapa de emissão", 2D) = "white" {}
        _Verniz("Verniz", Range(0,1)) = 0
        _VernizLisura("Lisura do verniz", Range(0,1)) = .95
        _Flocos("Flocos metálicos", Range(0,2)) = 0
        _FlocoTam("Tamanho do floco (m)", Float) = .00045
        _Perola("Pigmento perolado (A = força)", Color) = (1,1,1,0)
        [HideInInspector] _PintarSo("Só troca esta cor da textura (A liga)", Color) = (1,0,0,0)
        [HideInInspector] _PbrDoMapa("Metal e lisura deduzidos do atlas", Float) = 0
        _Candy("Tinta translúcida", Range(0,1)) = 0
        [HideInInspector] _Raspa("Raspagem", Vector) = (0,.01,0,0)
        [HideInInspector] _RaspaPlano("Plano do asfalto", Vector) = (0,1,0,0)
        [HideInInspector] _RaspaSob("Material sob a tinta", Color) = (.16,.155,.15,1)
        _Cutoff("Recorte", Range(0,1)) = .5
        [HideInInspector] _Cull("Faces", Float) = 2
        [HideInInspector] _Surface("Superfície", Float) = 0
        [HideInInspector] _SrcBlend("", Float) = 1
        [HideInInspector] _DstBlend("", Float) = 0
        [HideInInspector] _ZWrite("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite] Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _CLEARCOAT
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "KxMotoInput.hlsl"
            #include "KxMoto.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "KxMotoInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "KxMotoInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "KxMotoInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
