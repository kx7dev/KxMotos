using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KxMotos
{
    /// <summary>
    /// Animator a pé do piloto (Resources/PG2Veiculos/Locomocao/LocomocaoPiloto.controller, gerado pelo menu
    /// KxMotos > Locomoção > Gerar Animator a pé) com os clipes do Mixamo feitos no próprio MotocaLoko.
    /// O Rider move a cápsula e avança as fases; aqui elas viram parâmetros do Animator e a pose é avaliada
    /// no mesmo quadro, antes do contato das solas com o chão.
    /// </summary>
    public partial class Rider
    {
        public const string RecursoAnimatorAPe = MotoImportadaPG2.Pasta + "Locomocao/LocomocaoPiloto";
        public const string ParamVelocidadeAPe = "Velocidade";
        public const string ParamDireitaAPe = "Direita";
        public const string ParamFrenteAPe = "Frente";
        public const string ParamFaseAPe = "FasePasso";
        public const string ParamPosturaAPe = "Postura";
        public const string ParamAcaoAPe = "Acao";
        public const string ParamFaseAcaoAPe = "FaseAcao";
        // cada grupo de ação tem o próprio relógio: na troca (salto → pouso) o estado que está saindo
        // continua no quadro em que estava, em vez de voltar ao começo do clipe junto com a ação nova
        public const string ParamFaseSaltoAPe = "FaseSalto";
        public const string ParamFasePousoAPe = "FasePouso";
        public const string ParamFaseLevantarAPe = "FaseLevantar";
        public const string ParamSaltoCorridaAPe = "SaltoCorrida";
        /// <summary>Espelha o salto: o clipe correndo decola com o pé direito; com o esquerdo no chão, espelha.</summary>
        public const string ParamSaltoEspelhoAPe = "SaltoEspelho";
        /// <summary>Valor de Acao para o estado Levantar (fora da faixa do FootAction, que vai à rede).</summary>
        public const int AcaoLevantar = 30;

        static readonly int VelocidadeId = Animator.StringToHash(ParamVelocidadeAPe);
        static readonly int DireitaId = Animator.StringToHash(ParamDireitaAPe);
        static readonly int FrenteId = Animator.StringToHash(ParamFrenteAPe);
        static readonly int FaseId = Animator.StringToHash(ParamFaseAPe);
        static readonly int PosturaId = Animator.StringToHash(ParamPosturaAPe);
        static readonly int AcaoId = Animator.StringToHash(ParamAcaoAPe);
        static readonly int FaseAcaoId = Animator.StringToHash(ParamFaseAcaoAPe);
        static readonly int SaltoCorridaId = Animator.StringToHash(ParamSaltoCorridaAPe);
        static readonly int FaseSaltoId = Animator.StringToHash(ParamFaseSaltoAPe);
        static readonly int FasePousoId = Animator.StringToHash(ParamFasePousoAPe);
        static readonly int FaseLevantarId = Animator.StringToHash(ParamFaseLevantarAPe);
        static readonly int SaltoEspelhoId = Animator.StringToHash(ParamSaltoEspelhoAPe);

        /// <summary>Parâmetro de tempo do estado de cada ação no Animator (o gerador usa o mesmo).</summary>
        public static string ParamFaseDaAcao(string estado)
        {
            switch (estado)
            {
                case "Jump": return ParamFaseSaltoAPe;
                case "LandSoft": case "LandHard": return ParamFasePousoAPe;
                case "Levantar": return ParamFaseLevantarAPe;
                case EstadoSubir: case EstadoDescer: return ParamFaseMontarAPe;
                default: return ParamFaseAcaoAPe;
            }
        }

        // ---- medidas dos clipes (ArtSources/KxBlender/Mixamo/medidas_clipes.json)
        // passada completa (dois passos), em metros, de cada ciclo: frente, lado e trás
        static readonly Vector3 PassadaAndar = new Vector3(1.685f, 1.634f, 1.241f);
        static readonly Vector3 PassadaCorrer = new Vector3(3.035f, 2.752f, 1.832f);
        const float PassadaSprintFrente = 2.755f;
        // salto: onde o pé sai do chão no recorte importado (0..1)
        const float DecolagemSaltoParado = 0.36f, DecolagemSaltoCorrendo = 0.12f;
        // transpor (salto correndo) e escalar (salto parado): fração da ação antes de a cápsula começar a subir
        public const float ImpulsoTranspor = 0.06f, ImpulsoEscalar = 0.15f;
        // altura das solas acima do chão no clipe do salto, quadro a quadro do recorte (o jogo já sobe a cápsula)
        static readonly float[] SolaSaltoParado = { 0.000f, 0.001f, 0.003f, 0.004f, 0.005f, 0.007f, 0.008f, 0.006f, 0.006f, 0.038f, 0.102f, 0.179f, 0.276f, 0.400f, 0.539f, 0.660f, 0.757f, 0.815f, 0.816f, 0.764f, 0.682f, 0.584f, 0.482f, 0.381f, 0.279f, 0.169f, 0.064f, 0.002f };
        static readonly float[] SolaSaltoCorrendo = { 0.002f, 0.000f, 0.028f, 0.073f, 0.134f, 0.242f, 0.366f, 0.468f, 0.545f, 0.596f, 0.615f, 0.609f, 0.584f, 0.547f, 0.455f, 0.334f, 0.225f, 0.115f, 0.009f };
        // levantar: no primeiro quadro os pés estão 10,6° à esquerda da frente da raiz; no fim o corpo olha 7° à esquerda
        const float LevantarPesEsquerda = 10.6f, LevantarRumoFinalEsquerda = 7f;
        // da pelve até a raiz do clipe no primeiro quadro (espaço do modelo, Z para a frente)
        static readonly Vector3 LevantarQuadrilInicial = new Vector3(-0.013f, 0f, 0.064f);
        // variação do parado: começa depois de 6 s parado e dura um ciclo do "olhando em volta" (6,3 s)
        const float PosturaEspera = 6f, PosturaDuracao = 6.33f, PosturaRampa = 0.6f, PosturaIntervalo = 9f;

        AnimatorControllerPlayable animatorAPe;
        Avatar avatarAPeCriado;
        float repousoAPe;
        int ultimoQuadroAPe = -2;
        FootAction acaoAnteriorAPe;
        bool levantarAnimado;
        bool levantarComecou;
        // subida das solas do clipe do salto que ainda está sendo descontada (sai suave depois do toque)
        float subidaDescontada;

        bool TentarAnimatorAPe(Dictionary<string, Transform> map)
        {
            var controller = Resources.Load<RuntimeAnimatorController>(RecursoAnimatorAPe);
            if (controller == null) return false;

            avatarAPeCriado = BuildAvatar(map);
            Avatar avatar = avatarAPeCriado != null ? avatarAPeCriado : anim != null ? anim.avatar : null;
            if (avatar == null || !avatar.isHuman || !avatar.isValid) return false;

            if (anim == null) anim = model.gameObject.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();

            graph = PlayableGraph.Create("Locomoção do piloto");
            // O Rider avalia a pose depois de mover a cápsula e antes de resolver o contato das solas.
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            animatorAPe = AnimatorControllerPlayable.Create(graph, controller);
            var output = AnimationPlayableOutput.Create(graph, "Piloto", anim);
            output.SetSourcePlayable(animatorAPe);
            graph.Play();
            anim.enabled = false;
            hasAnim = true;
            Debug.Log("[KxMotos] Piloto usando o Animator a pé (Mixamo no MotocaLoko).");
            return true;
        }

        /// <summary>Teleporte (ficar a pé num ponto): a pose a pé recomeça do parado, sem resto de salto.</summary>
        void ReiniciarAnimatorAPe()
        {
            ultimoQuadroAPe = -2;
            subidaDescontada = 0f;
            acaoAnteriorAPe = FootAction.Grounded;
        }

        /// <summary>Meio passo (m) que casa a cadência com a passada do clipe que está tocando, para os pés não patinarem.</summary>
        float PassoAtual(float v) => animatorAPe.IsValid() ? PassoMixamo(v, moveAngle) : StepLength(v);

        static float PassoMixamo(float v, float angulo)
        {
            // mesmas direções da árvore 2D (frente, lados, trás) e mesmos limites da árvore de velocidade
            float a = angulo * Mathf.Deg2Rad;
            float f = Mathf.Max(0f, Mathf.Cos(a)), t = Mathf.Max(0f, -Mathf.Cos(a)), l = Mathf.Abs(Mathf.Sin(a));
            float soma = Mathf.Max(1e-4f, f + t + l);
            float Dir(Vector3 p) => (f * p.x + l * p.y + t * p.z) / soma;
            float andar = Dir(PassadaAndar), correr = Dir(PassadaCorrer);
            float sprint = (f * PassadaSprintFrente + l * PassadaCorrer.y + t * PassadaCorrer.z) / soma;
            float passada;
            // perto de parar o clipe de andar se mistura com o parado e a perna abre menos: a cadência fica a mesma
            if (v <= 1.45f) passada = andar * Mathf.Max(v / 1.45f, 0.35f);
            else if (v <= 4f) passada = Mathf.Lerp(andar, correr, (v - 1.45f) / 2.55f);
            else passada = Mathf.Lerp(correr, sprint, Mathf.Clamp01((v - 4f) / 2.2f));
            return Mathf.Max(0.2f, passada * 0.5f);
        }

        void AtualizarAnimatorAPe()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Time.frameCount - ultimoQuadroAPe > 1)
            {
                // Montar, cair e trocar de piloto interrompem o relógio da postura a pé.
                repousoAPe = 0f;
                SoltarContatosAPe();
                animatorAPe.Play("Base Layer.Parado", 0, 0f);
            }
            ultimoQuadroAPe = Time.frameCount;

            // piloto remoto: a rede só manda a ação e a fase; o tipo de salto e o pé saem da velocidade e da passada dele
            if (remote && footAction != acaoAnteriorAPe && (footAction == FootAction.Jump || FootActionTraversal))
            {
                saltoCorrida = Mathf.InverseLerp(1.2f, 3.5f, animSpeed);
                saltoEspelho = EspelharSaltoAgora(gaitPhase, saltoCorrida);
            }
            acaoAnteriorAPe = footAction;

            bool parado = footAction == FootAction.Grounded && animSpeed < 0.16f;
            repousoAPe = parado ? repousoAPe + dt : 0f;
            float direcao = moveAngle * Mathf.Deg2Rad;
            animatorAPe.SetFloat(VelocidadeId, animSpeed);
            animatorAPe.SetFloat(DireitaId, Mathf.Sin(direcao));
            animatorAPe.SetFloat(FrenteId, Mathf.Cos(direcao));
            animatorAPe.SetFloat(FaseId, gaitPhase);
            animatorAPe.SetFloat(PosturaId, PesoVariacaoParado(repousoAPe));
            animatorAPe.SetFloat(SaltoCorridaId, saltoCorrida);
            animatorAPe.SetBool(SaltoEspelhoId, saltoEspelho);
            animatorAPe.SetInteger(AcaoId, (int)footAction);
            // só o relógio da ação atual anda; os outros ficam onde pararam (estado saindo na transição)
            float fase = FaseDoClipe();
            switch (footAction)
            {
                case FootAction.Jump: animatorAPe.SetFloat(FaseSaltoId, fase); break;
                case FootAction.LandSoft: case FootAction.LandHard: animatorAPe.SetFloat(FasePousoId, fase); break;
                case FootAction.Grounded: case FootAction.Fall: break;
                default: animatorAPe.SetFloat(FaseAcaoId, fase); break;
            }
            // no salto a subida das solas segue o clipe quadro a quadro; depois do toque sai em ~0,08 s,
            // junto com a transição do salto para o pouso (o estado que sai ainda mostra os pés levantados)
            subidaDescontada = footAction == FootAction.Jump || FootActionTraversal ? SubidaDoClipeNoAr() : Mathf.MoveTowards(subidaDescontada, 0f, 1.6f * dt);
            graph.Evaluate(dt);
        }

        /// <summary>Parado por um tempo: olha em volta (um ciclo inteiro do clipe) e volta a respirar.</summary>
        static float PesoVariacaoParado(float parado)
        {
            if (parado < PosturaEspera) return 0f;
            float t = Mathf.Repeat(parado - PosturaEspera, PosturaDuracao + PosturaIntervalo);
            if (t > PosturaDuracao) return 0f;
            float entra = Mathf.InverseLerp(0f, PosturaRampa, t), sai = Mathf.InverseLerp(PosturaDuracao, PosturaDuracao - PosturaRampa, t);
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(entra, sai));
        }

        /// <summary>
        /// Fase do jogo → tempo normalizado do clipe. No salto o impulso (no chão) e o voo têm durações diferentes
        /// das do clipe: cada trecho é esticado separadamente para a sola sair do chão no quadro em que a cápsula sai.
        /// </summary>
        float FaseDoClipe()
        {
            float p = footActionPhase;
            switch (footAction)
            {
                case FootAction.Jump:
                    return Esticar(p, Mathf.Clamp(FracaoImpulsoSalto, 0.01f, 0.9f), Mathf.Lerp(DecolagemSaltoParado, DecolagemSaltoCorrendo, saltoCorrida));
                case FootAction.Vault: return Esticar(p, ImpulsoTranspor, DecolagemSaltoCorrendo);
                case FootAction.Climb: return Esticar(p, ImpulsoEscalar, DecolagemSaltoParado);
                default: return p;
            }
        }

        /// <summary>Até "ate" (fase do jogo) cobre o clipe até "decola"; o resto cobre o voo.</summary>
        static float Esticar(float p, float ate, float decola) =>
            p < ate ? p / ate * decola : decola + (p - ate) / (1f - ate) * (1f - decola);

        /// <summary>
        /// Fim do apoio (empurrão) de cada pé na passada (0 = toque do pé esquerdo): andando o apoio dura ~55% do ciclo,
        /// correndo ~30%. k = 0 andando, 1 correndo.
        /// </summary>
        static void Empurroes(float k, out float esquerdo, out float direito)
        {
            esquerdo = Mathf.Lerp(0.55f, 0.30f, k);
            direito = Mathf.Repeat(Mathf.Lerp(1.03f, 0.78f, k), 1f);
        }

        /// <summary>
        /// Salto imediato: o clipe começa no fim do empurrão, com o pé de trás ainda no chão e o outro joelho à frente.
        /// O pé que casa com isso é o que empurrou por último. true = pé esquerdo (clipe espelhado).
        /// </summary>
        static bool EspelharSaltoAgora(float fase, float k)
        {
            Empurroes(k, out float e, out float d);
            return Mathf.Repeat(fase - e, 1f) < Mathf.Repeat(fase - d, 1f);
        }

        /// <summary>No ar, o clipe do salto também levanta as solas: tira essa subida, que a cápsula já faz.</summary>
        float SubidaDoClipeNoAr()
        {
            float n = FaseDoClipe();
            switch (footAction)
            {
                case FootAction.Jump: return Mathf.Lerp(Amostrar(SolaSaltoParado, n), Amostrar(SolaSaltoCorrendo, n), saltoCorrida);
                case FootAction.Vault: return Amostrar(SolaSaltoCorrendo, n);
                case FootAction.Climb: return Amostrar(SolaSaltoParado, n);
                default: return 0f;
            }
        }

        void AtualizarPoseAnimadaAPe(Vector3 posicao, Quaternion rumo)
        {
            bool noAr = FootActionInAir || FootActionTraversal;
            // O CharacterController já mede o nível correto, inclusive no ar e embaixo de uma laje.
            float y = animatorAPe.IsValid() || noAr ? posicao.y : GroundY(posicao, posicao.y);
            if (animatorAPe.IsValid()) y -= subidaDescontada;
            model.SetPositionAndRotation(new Vector3(posicao.x, y + originToSole, posicao.z), rumo * modelLocal0);

            bool impulso = footAction == FootAction.Jump && footJumpPrep > 0f;
            bool contato = animatorAPe.IsValid() && (!noAr || impulso) && (remote || cc.isGrounded);
            if (contato) AtualizarContatosAPe(rumo * Vector3.forward);
            else SoltarContatosAPe();
        }

        /// <summary>Até aqui (fração do levantar) o corpo sai do ragdoll e senta; depois o clipe corre no tempo gravado.</summary>
        const float LevantarSenta = 0.24f;
        static float FaseLevantar(float g) => g < LevantarSenta ? g / LevantarSenta * 0.04f
            : Mathf.Lerp(0.04f, 1f, (g - LevantarSenta) / (1f - LevantarSenta));

        /// <summary>Levantando do chão com o clipe: sai da pose em que o ragdoll parou, senta e fica em pé.</summary>
        void PoseLevantarAnimada(float g)
        {
            float fase = FaseLevantar(Mathf.Clamp01(g));
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (g <= 0f || Time.frameCount - ultimoQuadroAPe > 1 || !levantarComecou)
            {
                animatorAPe.Play("Base Layer.Levantar", 0, 0f);
                levantarComecou = true;
            }
            ultimoQuadroAPe = Time.frameCount;
            repousoAPe = 0f;
            acaoAnteriorAPe = FootAction.Grounded;
            animatorAPe.SetFloat(VelocidadeId, 0f);
            animatorAPe.SetFloat(DireitaId, 0f);
            animatorAPe.SetFloat(FrenteId, 1f);
            animatorAPe.SetFloat(PosturaId, 0f);
            animatorAPe.SetInteger(AcaoId, AcaoLevantar);
            animatorAPe.SetFloat(FaseLevantarId, fase);
            subidaDescontada = 0f;
            graph.Evaluate(dt);

            // o clipe termina olhando um pouco à esquerda da raiz: gira o modelo para terminar olhando para walkYaw
            Quaternion rumo = Quaternion.Euler(0f, walkYaw + LevantarRumoFinalEsquerda, 0f);
            Vector3 w = walker.position;
            model.SetPositionAndRotation(new Vector3(w.x, w.y + originToSole, w.z), rumo * modelLocal0);
            // sentado e levantando: as solas vão apoiando no chão aos poucos (piso inclinado, meio-fio); antes disso o corpo
            // ainda está saindo da pose do ragdoll e os pés não estão apoiados
            float apoio = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.42f, fase));
            if (apoio > 0f) AtualizarContatosAPe(rumo * Vector3.forward, apoio);
            else SoltarContatosAPe();

            // começo: da pose do ragdoll para a do clipe (sentado), como quem se ajeita antes de levantar
            MisturarDoRagdoll(Seg(g, 0f, 0.36f));
            MaosForaDoChao(Seg(g, 0f, 0.045f));
        }
    }
}
