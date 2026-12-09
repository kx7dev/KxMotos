using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KxMotos
{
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

        static readonly int VelocidadeId = Animator.StringToHash(ParamVelocidadeAPe);
        static readonly int DireitaId = Animator.StringToHash(ParamDireitaAPe);
        static readonly int FrenteId = Animator.StringToHash(ParamFrenteAPe);
        static readonly int FaseId = Animator.StringToHash(ParamFaseAPe);
        static readonly int PosturaId = Animator.StringToHash(ParamPosturaAPe);
        static readonly int AcaoId = Animator.StringToHash(ParamAcaoAPe);
        static readonly int FaseAcaoId = Animator.StringToHash(ParamFaseAcaoAPe);

        AnimatorControllerPlayable animatorAPe;
        Avatar avatarAPeCriado;
        float repousoAPe;
        int ultimoQuadroAPe = -2;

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
            return true;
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

            bool parado = footAction == FootAction.Grounded && animSpeed < 0.16f;
            repousoAPe = parado ? repousoAPe + dt : 0f;
            float postura = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Mathf.Max(0, repousoAPe - 4f) / 3f, 1f));
            float direcao = moveAngle * Mathf.Deg2Rad;
            animatorAPe.SetFloat(VelocidadeId, animSpeed);
            animatorAPe.SetFloat(DireitaId, Mathf.Sin(direcao));
            animatorAPe.SetFloat(FrenteId, Mathf.Cos(direcao));
            animatorAPe.SetFloat(FaseId, gaitPhase);
            animatorAPe.SetFloat(PosturaId, postura * 0.55f);
            animatorAPe.SetInteger(AcaoId, (int)footAction);
            animatorAPe.SetFloat(FaseAcaoId, footActionPhase);
            graph.Evaluate(dt);
        }

        void AtualizarPoseAnimadaAPe(Vector3 posicao, Quaternion rumo)
        {
            bool noAr = FootActionInAir || FootActionTraversal;
            // O CharacterController já mede o nível correto, inclusive no ar e embaixo de uma laje.
            float y = animatorAPe.IsValid() || noAr ? posicao.y : GroundY(posicao, posicao.y);
            model.SetPositionAndRotation(new Vector3(posicao.x, y + originToSole, posicao.z), rumo * modelLocal0);

            bool contato = animatorAPe.IsValid() && !noAr && (remote || cc.isGrounded);
            if (contato) AtualizarContatosAPe(rumo * Vector3.forward);
            else SoltarContatosAPe();
        }
    }
}
