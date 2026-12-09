using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KxMotos.EditorTools
{
    public static class KxMontarAnimatorAPe
    {
        const string Recursos = "Assets/KxMotos/Resources/";
        const string Arte = "Assets/KxMotos/Art/Locomocao";
        const string Pasta = Recursos + MotoImportadaPG2.Pasta + "Locomocao/";
        const string Destino = Recursos + Rider.RecursoAnimatorAPe + ".controller";
        static readonly (string nome, float transicao)[] Acoes =
        {
            ("Jump", .08f), ("Fall", .14f), ("LandSoft", .07f), ("LandHard", .07f),
            ("Vault", .12f), ("Climb", .14f), ("TurnLeft90", .10f), ("TurnRight90", .10f),
            ("TurnLeft180", .10f), ("TurnRight180", .10f),
        };

        [MenuItem("KxMotos/Locomoção/Gerar Animator a pé")]
        public static void Gerar()
        {
            var clipes = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Arte }))
                foreach (var clipe in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<AnimationClip>())
                    if (clipe.humanMotion && !clipe.name.StartsWith("__preview__", StringComparison.Ordinal))
                        clipes.Add(clipe.name, clipe);

            foreach (var (nome, _) in Acoes) Obrigatorio(clipes, nome);
            var sprint = Obrigatorio(clipes, "Sprint");
            var variante = Obrigatorio(clipes, "IdleVariant");
            var idle = Existente("Idle1");
            var andar = AssetDatabase.LoadAllAssetsAtPath(Pasta + "Walk.fbx").OfType<AnimationClip>()
                .FirstOrDefault(clip => clip.humanMotion && clip.name == "Walk") ?? Existente("WalkFwd");
            var andarE = Existente("WalkStrafeLeft");
            var andarD = Existente("WalkStrafeRight");
            var andarT = Existente("WalkBwd");
            var correr = Existente("RunFwd");
            var correrE = Existente("RunStrafeLeft");
            var correrD = Existente("RunStrafeRight");
            var correrT = Existente("RunBwd");

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Destino);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Destino);
            controller.layers = Array.Empty<AnimatorControllerLayer>();
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Destino))
                if (AssetDatabase.IsSubAsset(asset)) UnityEngine.Object.DestroyImmediate(asset, true);
            controller.AddLayer("Base Layer");

            foreach (string nome in new[] { Rider.ParamVelocidadeAPe, Rider.ParamDireitaAPe, Rider.ParamFrenteAPe,
                Rider.ParamFaseAPe, Rider.ParamPosturaAPe, Rider.ParamFaseAcaoAPe })
                controller.AddParameter(nome, AnimatorControllerParameterType.Float);
            controller.AddParameter(Rider.ParamAcaoAPe, AnimatorControllerParameterType.Int);

            var maquina = controller.layers[0].stateMachine;
            var repouso = maquina.AddState("Parado", new Vector3(260f, -60f));
            var movimento = maquina.AddState("Passos", new Vector3(500f, -60f));
            maquina.defaultState = repouso;

            var estilosParado = Arvore(controller, "Variações de postura", BlendTreeType.Simple1D, Rider.ParamPosturaAPe);
            estilosParado.AddChild(idle, 0f);
            estilosParado.AddChild(variante, 1f);
            repouso.motion = estilosParado;

            var passos = Arvore(controller, "Velocidade e direção", BlendTreeType.Simple1D, Rider.ParamVelocidadeAPe);
            passos.AddChild(idle, 0f);
            passos.AddChild(Direcoes(controller, "Caminhada", andar, andarE, andarD, andarT), 1.45f);
            passos.AddChild(Direcoes(controller, "Corrida", correr, correrE, correrD, correrT), 4.0f);
            passos.AddChild(Direcoes(controller, "Sprint", sprint, correrE, correrD, correrT), 6.2f);
            movimento.motion = passos;
            movimento.timeParameter = Rider.ParamFaseAPe;
            movimento.timeParameterActive = true;
            EntrarNoChao(repouso, movimento, true);
            EntrarNoChao(movimento, repouso, false);

            for (int i = 0; i < Acoes.Length; i++)
            {
                var (nome, transicao) = Acoes[i];
                var estado = maquina.AddState(nome, new Vector3(260f + (i % 2) * 240f, 20f + (i / 2) * 65f));
                estado.motion = clipes[nome];
                estado.timeParameter = Rider.ParamFaseAcaoAPe;
                estado.timeParameterActive = true;

                var entrar = maquina.AddAnyStateTransition(estado);
                Configurar(entrar, transicao);
                entrar.canTransitionToSelf = false;
                entrar.AddCondition(AnimatorConditionMode.Equals, i + 1, Rider.ParamAcaoAPe);
                EntrarNoChao(estado, movimento, true);
                EntrarNoChao(estado, repouso, false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[KxMotos] Animator a pé salvo com caminhada, corrida, sprint, postura e 10 ações. " + Destino);
        }

        static AnimationClip Obrigatorio(Dictionary<string, AnimationClip> clipes, string nome)
        {
            if (clipes.TryGetValue(nome, out var clip)) return clip;
            throw new InvalidOperationException("Falta o clipe Humanoid " + nome + " em " + Arte);
        }

        static AnimationClip Existente(string nome)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Pasta + nome + ".anim");
            if (clip == null || !clip.humanMotion) throw new InvalidOperationException("Clipe base ausente ou inválido: " + nome);
            return clip;
        }

        static BlendTree Arvore(AnimatorController controller, string nome, BlendTreeType tipo, string parametro)
        {
            var arvore = new BlendTree { name = nome, blendType = tipo, blendParameter = parametro, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(arvore, controller);
            return arvore;
        }

        static BlendTree Direcoes(AnimatorController controller, string nome, Motion frente, Motion esq, Motion dir, Motion tras)
        {
            var arvore = Arvore(controller, nome, BlendTreeType.SimpleDirectional2D, Rider.ParamDireitaAPe);
            arvore.blendParameterY = Rider.ParamFrenteAPe;
            arvore.AddChild(frente, Vector2.up);
            arvore.AddChild(esq, Vector2.left);
            arvore.AddChild(dir, Vector2.right);
            arvore.AddChild(tras, Vector2.down);
            return arvore;
        }

        static void EntrarNoChao(AnimatorState de, AnimatorState para, bool emMovimento)
        {
            var transicao = de.AddTransition(para);
            Configurar(transicao, emMovimento ? .16f : .19f);
            transicao.AddCondition(AnimatorConditionMode.Equals, 0, Rider.ParamAcaoAPe);
            transicao.AddCondition(emMovimento ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less,
                emMovimento ? .16f : .16f, Rider.ParamVelocidadeAPe);
        }

        static void Configurar(AnimatorStateTransition transicao, float duracao)
        {
            transicao.hasExitTime = false;
            transicao.hasFixedDuration = true;
            transicao.duration = duracao;
            transicao.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
            transicao.orderedInterruption = false;
        }
    }
}
