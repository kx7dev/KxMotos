using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Importa as animações a pé de Art/Locomocao como Humanoid. O Avatar destino é criado pelo Rider
    /// (BuildAvatar) e faz o retarget para o esqueleto do MotocaLoko no jogo.
    ///
    /// Os clipes do Mixamo (esqueleto mixamorig, baixados no próprio MotocaLoko) têm recorte, laço e raiz
    /// definidos na tabela abaixo, a partir das medidas em ArtSources/KxBlender/Mixamo/medidas_clipes.json
    /// (medir_clipes_mixamo.py). Quadros são os da Unity: o primeiro quadro do arquivo é 0, a 30 fps.
    ///
    /// Raiz:
    /// - Ciclo: no lugar (XZ pelo centro de massa, não assado: o jogo move a cápsula), rumo e altura como
    ///   gravados (assados, pela raiz original). O laço começa no contato do pé esquerdo (cycleOffset), para
    ///   que andar, correr, lados e trás fiquem no mesmo passo dentro da árvore de mistura.
    /// - Acao: igual ao ciclo, sem laço.
    /// - Giro: o giro do corpo é extraído (não assado, pela orientação do corpo) e descartado; o Rider gira o
    ///   piloto com a curva medida do próprio clipe, então os pés continuam plantados no chão.
    /// </summary>
    public sealed class KxLocomocaoImport : AssetPostprocessor
    {
        const string Pasta = "Assets/KxMotos/Art/Locomocao/";
        bool Locomocao => assetPath.StartsWith(Pasta, StringComparison.Ordinal);

        enum Raiz { Ciclo, Acao, Giro }

        readonly struct Clipe
        {
            public readonly string nome;
            public readonly int primeiro, ultimo;
            public readonly bool laco;
            public readonly float fase;
            public readonly Raiz raiz;

            public Clipe(string nome, int primeiro, int ultimo, bool laco, Raiz raiz, float fase = 0f)
            {
                this.nome = nome; this.primeiro = primeiro; this.ultimo = ultimo;
                this.laco = laco; this.raiz = raiz; this.fase = fase;
            }
        }

        // arquivo (sem extensão) -> clipes. Fase = contato do pé esquerdo medido no ciclo (0..1).
        static readonly Dictionary<string, Clipe[]> Mixamo = new Dictionary<string, Clipe[]>(StringComparer.Ordinal)
        {
            ["Idle"] = new[] { new Clipe("Idle", 0, 298, true, Raiz.Ciclo) },
            ["IdleVariant"] = new[] { new Clipe("IdleVariant", 0, 190, true, Raiz.Ciclo) },
            ["Walk"] = new[] { new Clipe("Walk", 0, 31, true, Raiz.Ciclo, .2258f) },
            ["WalkBack"] = new[] { new Clipe("WalkBack", 0, 36, true, Raiz.Ciclo, .1944f) },
            ["WalkLeft"] = new[] { new Clipe("WalkLeft", 0, 31, true, Raiz.Ciclo, .1935f) },
            ["WalkRight"] = new[] { new Clipe("WalkRight", 0, 31, true, Raiz.Ciclo, .1935f) },
            ["Run"] = new[] { new Clipe("Run", 0, 21, true, Raiz.Ciclo, .2381f) },
            ["RunBack"] = new[] { new Clipe("RunBack", 0, 19, true, Raiz.Ciclo, .2632f) },
            ["RunLeft"] = new[] { new Clipe("RunLeft", 0, 20, true, Raiz.Ciclo, .30f) },
            ["RunRight"] = new[] { new Clipe("RunRight", 0, 20, true, Raiz.Ciclo, .30f) },
            ["Sprint"] = new[] { new Clipe("Sprint", 0, 16, true, Raiz.Ciclo, .1875f) },
            // salto parado: do fundo do agachamento (15) ao toque no chão (42); decola no 25
            ["Jump"] = new[] { new Clipe("Jump", 15, 42, false, Raiz.Acao) },
            // salto correndo: decola no 3, toca no 18 (no plano, o toque emenda direto na corrida)
            ["JumpRun"] = new[] { new Clipe("JumpRun", 0, 18, false, Raiz.Acao) },
            ["Fall"] = new[] { new Clipe("Fall", 0, 21, true, Raiz.Ciclo) },
            // pouso: do toque (8) até ficar em pé (26)
            ["LandSoft"] = new[] { new Clipe("LandSoft", 8, 26, false, Raiz.Acao) },
            // pouso pesado: toque (1), agacha até 0,50 m e levanta (47)
            ["LandHard"] = new[] { new Clipe("LandHard", 1, 47, false, Raiz.Acao) },
            ["TurnLeft90"] = new[] { new Clipe("TurnLeft90", 0, 28, false, Raiz.Giro) },
            ["TurnRight90"] = new[] { new Clipe("TurnRight90", 0, 28, false, Raiz.Giro) },
            ["TurnLeft180"] = new[] { new Clipe("TurnLeft180", 1, 49, false, Raiz.Giro) },
            ["TurnRight180"] = new[] { new Clipe("TurnRight180", 1, 49, false, Raiz.Giro) },
            // levantar: sentado no chão (0) até em pé e parado (56)
            ["GetUp"] = new[] { new Clipe("GetUp", 0, 56, false, Raiz.Acao) },
        };

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!Locomocao) return;
            var modelo = (ModelImporter)assetImporter;
            modelo.animationType = ModelImporterAnimationType.Human;
            modelo.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelo.importAnimation = true;
            modelo.importCameras = false;
            modelo.importLights = false;
            modelo.importBlendShapes = false;
            modelo.importVisibility = false;
            modelo.materialImportMode = ModelImporterMaterialImportMode.None;
            modelo.animationCompression = ModelImporterAnimationCompression.Optimal;
            modelo.animationRotationError = 0.25f;
            modelo.animationPositionError = 0.25f;
            modelo.animationScaleError = 0.25f;

            if (!Mixamo.ContainsKey(Path.GetFileNameWithoutExtension(assetPath))) return;
            // a mesma pose T de referência em todos os clipes (ver KxPoseReferenciaMixamo): sem ela, nos FBX sem malha
            // o Unity toma o primeiro quadro da animação como pose T e o retarget entorta pernas e pés
            context.DependsOnSourceAsset(KxPoseReferenciaMixamo.Arquivo);
            var pose = KxPoseReferenciaMixamo.Ler();
            if (pose == null)
            {
                Debug.LogError($"[KxMotos] Falta {KxPoseReferenciaMixamo.Arquivo}: menu KxMotos > Locomoção > Gerar pose T de referência do Mixamo.");
                return;
            }
            modelo.humanDescription = KxPoseReferenciaMixamo.Aplicar(modelo.humanDescription,
                Path.GetFileNameWithoutExtension(assetPath) + "(Clone)", pose);
        }

        void OnPreprocessAnimation()
        {
            if (!Locomocao) return;
            var modelo = (ModelImporter)assetImporter;
            var padrao = modelo.defaultClipAnimations;
            if (padrao.Length < 1) return;
            string arquivo = Path.GetFileNameWithoutExtension(assetPath);

            if (!Mixamo.TryGetValue(arquivo, out var tabela))
            {
                // animações antigas (Vault, Climb): um clipe, no lugar, como foram feitas
                if (padrao.Length != 1) return;
                var antigo = padrao[0];
                antigo.name = arquivo;
                antigo.loopTime = antigo.loopPose = false;
                antigo.lockRootRotation = antigo.lockRootHeightY = antigo.lockRootPositionXZ = true;
                antigo.keepOriginalOrientation = antigo.keepOriginalPositionY = antigo.keepOriginalPositionXZ = true;
                modelo.clipAnimations = padrao;
                return;
            }

            var origem = padrao[0];
            var clipes = new ModelImporterClipAnimation[tabela.Length];
            for (int i = 0; i < tabela.Length; i++)
            {
                var t = tabela[i];
                float fim = Mathf.Min(t.ultimo, origem.lastFrame);
                if (t.primeiro >= fim)
                    Debug.LogError($"[KxMotos] {assetPath}: recorte {t.nome} ({t.primeiro}-{t.ultimo}) fora do clipe (0-{origem.lastFrame}).");
                var c = new ModelImporterClipAnimation
                {
                    takeName = origem.takeName,
                    name = t.nome,
                    firstFrame = t.primeiro,
                    lastFrame = fim,
                    loopTime = t.laco,
                    loopPose = false,
                    cycleOffset = t.fase,
                    wrapMode = t.laco ? WrapMode.Loop : WrapMode.ClampForever,
                    // XZ: no lugar (o jogo move a cápsula), extraído pelo centro de massa
                    lockRootPositionXZ = false,
                    keepOriginalPositionXZ = false,
                    // altura do quadril como foi gravada (agachar, pousar, sentar no chão)
                    lockRootHeightY = true,
                    keepOriginalPositionY = true,
                    heightFromFeet = false,
                    // rumo: gravado (de lado o quadril vira e a cabeça olha para a frente); no giro, extraído
                    lockRootRotation = t.raiz != Raiz.Giro,
                    keepOriginalOrientation = t.raiz != Raiz.Giro,
                    mirror = false,
                };
                clipes[i] = c;
            }
            modelo.clipAnimations = clipes;
        }

        void OnPostprocessModel(GameObject raiz)
        {
            if (!Locomocao) return;
            var modelo = (ModelImporter)assetImporter;
            if (modelo.animationType != ModelImporterAnimationType.Human) return;
            string arquivo = Path.GetFileNameWithoutExtension(assetPath);
            if (Mixamo.ContainsKey(arquivo) && modelo.humanDescription.human != null && modelo.humanDescription.human.Length < 15)
                Debug.LogError($"[KxMotos] {assetPath}: o esqueleto do Mixamo não virou Humanoid ({modelo.humanDescription.human.Length} ossos ligados).");
        }
    }
}
