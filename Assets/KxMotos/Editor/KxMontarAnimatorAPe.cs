using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Gera Resources/PG2Veiculos/Locomocao/LocomocaoPiloto.controller, o Animator a pé do piloto, a partir dos
    /// clipes Humanoid de Art/Locomocao (Mixamo no MotocaLoko + Vault/Climb).
    ///
    /// Parado: respiração com a variação "olhando em volta" (parâmetro Postura).
    /// Passos: velocidade 0 / 1,45 / 4,0 / 6,2 m/s (parado, andar, correr, sprint), cada um com frente, lados e
    ///   trás (2D direcional por Direita/Frente). O tempo vem do Rider (FasePasso), em fase com a cápsula.
    /// Ações (Acao = FootAction do Rider, na mesma ordem): salto (parado ↔ correndo por SaltoCorrida), queda em
    ///   laço, pouso (parado ↔ correndo por Velocidade), pouso pesado, transpor, escalar e giros de 90/180°.
    /// Levantar (Acao = Rider.AcaoLevantar): depois da queda com ragdoll.
    /// </summary>
    public static class KxMontarAnimatorAPe
    {
        const string Recursos = "Assets/KxMotos/Resources/";
        const string Arte = "Assets/KxMotos/Art/Locomocao";
        const string Destino = Recursos + Rider.RecursoAnimatorAPe + ".controller";

        // mesma ordem do enum FootAction (1 = Jump ... 10 = TurnRight180)
        static readonly (string nome, float transicao)[] Acoes =
        {
            ("Jump", .10f), ("Fall", .20f), ("LandSoft", .10f), ("LandHard", .08f),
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
                    {
                        if (clipes.ContainsKey(clipe.name))
                            throw new InvalidOperationException("Clipe repetido em " + Arte + ": " + clipe.name);
                        clipes.Add(clipe.name, clipe);
                    }

            AnimationClip C(string nome) => Obrigatorio(clipes, nome);
            var idle = C("Idle");
            var variante = C("IdleVariant");

            // sempre do zero: regenerar por cima deixava máquinas de estado antigas dentro do arquivo
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(Destino) != null) AssetDatabase.DeleteAsset(Destino);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Destino);
            controller.parameters = Array.Empty<AnimatorControllerParameter>();

            foreach (string nome in new[] { Rider.ParamVelocidadeAPe, Rider.ParamDireitaAPe, Rider.ParamFrenteAPe,
                Rider.ParamFaseAPe, Rider.ParamPosturaAPe, Rider.ParamFaseAcaoAPe, Rider.ParamFaseSaltoAPe,
                Rider.ParamFasePousoAPe, Rider.ParamFaseLevantarAPe, Rider.ParamSaltoCorridaAPe, Rider.ParamFaseMontarAPe })
                controller.AddParameter(nome, AnimatorControllerParameterType.Float);
            controller.AddParameter(Rider.ParamAcaoAPe, AnimatorControllerParameterType.Int);
            controller.AddParameter(Rider.ParamSaltoEspelhoAPe, AnimatorControllerParameterType.Bool);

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
            passos.AddChild(Direcoes(controller, "Caminhada", C("Walk"), C("WalkLeft"), C("WalkRight"), C("WalkBack")), 1.45f);
            passos.AddChild(Direcoes(controller, "Corrida", C("Run"), C("RunLeft"), C("RunRight"), C("RunBack")), 4.0f);
            passos.AddChild(Direcoes(controller, "Sprint", C("Sprint"), C("RunLeft"), C("RunRight"), C("RunBack")), 6.2f);
            movimento.motion = passos;
            movimento.timeParameter = Rider.ParamFaseAPe;
            movimento.timeParameterActive = true;
            EntrarNoChao(repouso, movimento, true);
            EntrarNoChao(movimento, repouso, false);

            var motivos = new Dictionary<string, Motion>(StringComparer.Ordinal)
            {
                ["Jump"] = Mistura(controller, "Salto parado ou correndo", Rider.ParamSaltoCorridaAPe, (C("Jump"), 0f), (C("JumpRun"), 1f)),
                ["Fall"] = C("Fall"),
                // pouso leve sempre com os pés plantados e o corpo freando (salto em movimento no plano emenda direto nos passos)
                ["LandSoft"] = C("LandSoft"),
                ["LandHard"] = C("LandHard"),
                // transpor e escalar com os saltos do Mixamo (os clipes antigos Vault/Climb viravam a perna no
                // retarget Humanoid: o pé pulava até 0,46 m num quadro). O Rider casa a subida da cápsula com a decolagem.
                ["Vault"] = C("JumpRun"),
                ["Climb"] = C("Jump"),
                ["TurnLeft90"] = C("TurnLeft90"),
                ["TurnRight90"] = C("TurnRight90"),
                ["TurnLeft180"] = C("TurnLeft180"),
                ["TurnRight180"] = C("TurnRight180"),
            };

            for (int i = 0; i < Acoes.Length; i++)
            {
                var (nome, transicao) = Acoes[i];
                var estado = maquina.AddState(nome, new Vector3(260f + (i % 2) * 240f, 20f + (i / 2) * 65f));
                estado.motion = motivos[nome];
                // a queda é um laço no tempo do relógio; as outras seguem a fase calculada no Rider
                estado.timeParameterActive = nome != "Fall";
                if (estado.timeParameterActive) estado.timeParameter = Rider.ParamFaseDaAcao(nome);
                if (nome == "Jump" || nome == "Vault" || nome == "Climb")
                {
                    estado.mirrorParameter = Rider.ParamSaltoEspelhoAPe;
                    estado.mirrorParameterActive = true;
                }
                Entrar(maquina, estado, i + 1, transicao);
                EntrarNoChao(estado, movimento, true);
                EntrarNoChao(estado, repouso, false);
            }

            var levantar = maquina.AddState("Levantar", new Vector3(740f, 20f));
            levantar.motion = C("GetUp");
            levantar.timeParameter = Rider.ParamFaseDaAcao("Levantar");
            levantar.timeParameterActive = true;
            Entrar(maquina, levantar, Rider.AcaoLevantar, 0f);
            EntrarNoChao(levantar, movimento, true);
            EntrarNoChao(levantar, repouso, false);

            // subir e descer da moto: clipes do Motorcycle Interaction Animset FREE (ver KxMontariaImport e RiderMontar)
            foreach (var (estadoMoto, caminho, acao) in new[] { (Rider.EstadoSubir, KxMontariaImport.Subir, Rider.AcaoSubir), (Rider.EstadoDescer, KxMontariaImport.Descer, Rider.AcaoDescer) })
            {
                var clipe = AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<AnimationClip>().FirstOrDefault(c => c.humanMotion && !c.name.StartsWith("__preview__", StringComparison.Ordinal));
                if (clipe == null) throw new InvalidOperationException("Falta " + caminho + " (pacote Motorcycle Interaction Animset FREE).");
                var estado = maquina.AddState(estadoMoto, new Vector3(740f, estadoMoto == Rider.EstadoSubir ? 90f : 155f));
                estado.motion = clipe;
                estado.timeParameter = Rider.ParamFaseMontarAPe;
                estado.timeParameterActive = true;
                Entrar(maquina, estado, acao, 0f);
                EntrarNoChao(estado, movimento, true);
                EntrarNoChao(estado, repouso, false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[KxMotos] Animator a pé salvo: parado, andar/correr/sprint em 4 direções, {Acoes.Length} ações e levantar ({clipes.Count} clipes). " + Destino);
        }

        static AnimationClip Obrigatorio(Dictionary<string, AnimationClip> clipes, string nome)
        {
            if (clipes.TryGetValue(nome, out var clip)) return clip;
            throw new InvalidOperationException("Falta o clipe Humanoid " + nome + " em " + Arte);
        }

        static BlendTree Arvore(AnimatorController controller, string nome, BlendTreeType tipo, string parametro)
        {
            var arvore = new BlendTree { name = nome, blendType = tipo, blendParameter = parametro, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(arvore, controller);
            return arvore;
        }

        static BlendTree Mistura(AnimatorController controller, string nome, string parametro, params (Motion m, float limite)[] filhos)
        {
            var arvore = Arvore(controller, nome, BlendTreeType.Simple1D, parametro);
            foreach (var (m, limite) in filhos) arvore.AddChild(m, limite);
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

        static void Entrar(AnimatorStateMachine maquina, AnimatorState estado, int acao, float transicao)
        {
            var entrar = maquina.AddAnyStateTransition(estado);
            Configurar(entrar, transicao);
            entrar.canTransitionToSelf = false;
            entrar.AddCondition(AnimatorConditionMode.Equals, acao, Rider.ParamAcaoAPe);
        }

        static void EntrarNoChao(AnimatorState de, AnimatorState para, bool emMovimento)
        {
            var transicao = de.AddTransition(para);
            Configurar(transicao, emMovimento ? .16f : .19f);
            transicao.AddCondition(AnimatorConditionMode.Equals, 0, Rider.ParamAcaoAPe);
            transicao.AddCondition(emMovimento ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less,
                .16f, Rider.ParamVelocidadeAPe);
        }

        static void Configurar(AnimatorStateTransition transicao, float duracao)
        {
            transicao.hasExitTime = false;
            transicao.hasFixedDuration = true;
            transicao.duration = duracao;
            // Sem interrupção: com "origem, depois destino" a própria transição (condição ainda verdadeira)
            // se interrompia a cada quadro e nunca terminava; a camada inteira congelava no começo da troca.
            // As transições são curtas (0,06–0,2 s); a próxima mudança entra logo depois.
            transicao.interruptionSource = TransitionInterruptionSource.None;
            transicao.orderedInterruption = true;
        }
    }
}
