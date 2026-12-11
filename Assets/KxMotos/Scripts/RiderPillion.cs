using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Garupa (passageiro): um segundo piloto sentado no banco de trás da moto de um amigo, no modo online.
    /// É o mesmo personagem do Rider, só que sentado atrás do piloto, segurando na alça e com os pés nas
    /// pedaleiras traseiras. Quem decide se alguém está de garupa (e em qual moto) é o KxOnline, pela rede.
    /// O corpo NÃO vira filho da moto do amigo: a pose posiciona o modelo no mundo a cada quadro em relação
    /// ao leanPivot do host, então se o amigo trocar de moto (RebuildBike) a garupa não é destruída junto.
    /// </summary>
    public partial class Rider
    {
        [System.NonSerialized] public MotoController pillionHost;   // moto em que este piloto está de garupa (null = não está)
        Transform pillionGrabL, pillionGrabR;
        Rider pilotoDaGarupa;
        MotoController hostDaGarupa;
        float troncoGarupa, olharGarupa, apoioLateralGarupa, antecipacaoGarupa, misturaCintura;
        float aberturaEsqGarupa, aberturaDirGarupa;
        Vector3 ultimaCinturaEsq, ultimaCinturaDir;
        float maoNaCoxaEsq, maoNaCoxaDir;
        Quaternion ajusteTroncoGarupa = Quaternion.identity;
        readonly MolejoPG2 molejoGarupa = new MolejoPG2();
        uint resetGarupa;
        bool poseGarupaPronta;

        public bool IsPillion => pillionHost != null;

        /// <summary>Senta este piloto na garupa da moto host, ou tira da garupa com host = null.</summary>
        public void SetPillion(MotoController host)
        {
            if (host == pillionHost) return;
            LimparRe();
            ajusteTroncoGarupa=Quaternion.identity;
            molejoGarupa.Reset();
            LimparAmostragemCorporal();
            aberturaEsqGarupa = aberturaDirGarupa = 0f;
            maoNaCoxaEsq = maoNaCoxaDir = 0f;
            poseGarupaPronta = false;
            quadroPose = -1;

            if (host != null)
            {
                if (host.leanPivot == null) return;
                if (cc != null) cc.enabled = false;
                SetRagdoll(false, Vector3.zero);
                pillionHost = host;
                transform.SetParent(null, true);   // solto no mundo: a pose coloca o corpo no banco de trás do host
                SetState(State.Riding);
                tl = 0f;
                footDrag = 0f;
                return;
            }

            // desceu da garupa
            var oldHost = pillionHost;
            pillionHost = null;
            if (remote)
            {
                AttachToBike();          // amigo: volta para a própria moto e segue o que vier pela rede
                SetState(State.Riding);
                tl = 0f;
            }
            else
            {
                // jogador local: desce pelo lado esquerdo da moto do amigo e fica a pé ali mesmo
                // (antes voltava para o lado da própria moto, que podia estar longe)
                transform.SetParent(null, true);
                if (oldHost != null)
                {
                    Vector3 hf = Flat(oldHost.transform.forward).normalized;
                    if (hf.sqrMagnitude < 0.01f) hf = Vector3.forward;
                    Vector3 hr = Vector3.Cross(Vector3.up, hf);
                    Vector3 p = oldHost.transform.position - hr * 0.95f - hf * 0.35f;
                    p.y = GroundY(p, oldHost.transform.position.y);
                    BeginWalkingAt(p, Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg);
                }
                else BeginWalking();
            }
        }

        /// <summary>Pose sentado no banco de trás, em relação ao leanPivot da moto do host.</summary>
        void PillionPose()
        {
            Transform hp = pillionHost.leanPivot;
            if (hp == null) return;
            if (pillionGrabL == null)
            {
                pillionGrabL = new GameObject("GarupaAlcaEsq").transform;
                pillionGrabR = new GameObject("GarupaAlcaDir").transform;
                pillionGrabL.SetParent(transform, false);
                pillionGrabR.SetParent(transform, false);
            }

            // A garupa é solta da hierarquia para sobreviver à troca de moto; sua referência continua sendo o chassi atual.
            transform.rotation = hp.rotation;
            model.localRotation = modelLocal0;
            Vector3 up = hp.up, fwd = hp.forward, right = hp.right;
            float lean = pillionHost.Lean;
            float speed = pillionHost.SpeedKmh;
            float tuck = Mathf.InverseLerp(90f, 190f, speed);

            if(hostDaGarupa!=pillionHost||pilotoDaGarupa==null||pilotoDaGarupa.pillionHost!=null||pilotoDaGarupa.moto!=pillionHost||!pilotoDaGarupa.gameObject.activeInHierarchy)
            {hostDaGarupa=pillionHost;pilotoDaGarupa=null;foreach(var candidato in ativos)if(candidato!=null&&candidato!=this&&candidato.gameObject.activeInHierarchy&&candidato.pillionHost==null&&candidato.moto==pillionHost){pilotoDaGarupa=candidato;break;}}
            if (pilotoDaGarupa != null && pilotoDaGarupa.isActiveAndEnabled) pilotoDaGarupa.AtualizarPoseOcupante(true);
            var ergonomia = ErgonomiaDe(pillionHost);
            var alcaL = ergonomia?.Marcador(TipoContatoErgonomico.MaoGarupaEsquerda);
            var alcaR = ergonomia?.Marcador(TipoContatoErgonomico.MaoGarupaDireita);
            bool cintura = pilotoDaGarupa != null && !pilotoDaGarupa.OnFoot && !pillionHost.Fallen;
            Vector3 g = pillionHost.GarupaGrab;
            Vector3 baseL = ergonomia?.Ponto(TipoContatoErgonomico.MaoGarupaEsquerda)
                ?? hp.TransformPoint(new Vector3(-g.x, g.y, g.z));
            Vector3 baseR = ergonomia?.Ponto(TipoContatoErgonomico.MaoGarupaDireita)
                ?? hp.TransformPoint(g);
            if (alcaL == null) baseL += up * .025f;
            if (alcaR == null) baseR += up * .025f;
            misturaCintura = !poseGarupaPronta ? (cintura ? 1f : 0f)
                : Mathf.MoveTowards(misturaCintura, cintura ? 1f : 0f, Time.deltaTime * 5f);
            Vector3 centro = (baseL + baseR) * .5f;
            Vector3 cinturaDir = right;
            if (cintura)
            {
                var lombar = pilotoDaGarupa.spine1;
                var torax = pilotoDaGarupa.spine2 != null ? pilotoDaGarupa.spine2 : lombar;
                Vector3 acima = (torax.position - pilotoDaGarupa.pelvis.position).normalized;
                cinturaDir = Vector3.ProjectOnPlane(right, acima).normalized;
                float alturaCintura = ergonomia?.Perfil?.bancoGarupa != null ? .36f : .20f;
                if (pilotoDaGarupa.rigPG2) alturaCintura = .31f;
                float recuo = pilotoDaGarupa.rigPG2 ? .087f : .065f;
                centro = Vector3.Lerp(lombar.position, torax.position, alturaCintura) - fwd * recuo;
                ultimaCinturaEsq = hp.InverseTransformPoint(centro - cinturaDir * .250f);
                ultimaCinturaDir = hp.InverseTransformPoint(centro + cinturaDir * .250f);
            }
            // Ao perder a cintura, o último apoio permanece no referencial da moto durante a soltura.
            pillionGrabL.position = Vector3.Lerp(baseL, hp.TransformPoint(ultimaCinturaEsq), alcaL != null ? 0f : misturaCintura);
            pillionGrabR.position = Vector3.Lerp(baseR, hp.TransformPoint(ultimaCinturaDir), alcaR != null ? 0f : misturaCintura);

            // 1) sentado no banco de trás DESTA moto (ponto por moto; fallback deriva do quadril do piloto)
            float wh = Mathf.Max(0f, pillionHost.Wheelie);
            float whK = Mathf.Clamp01(wh / 65f);
            float dt = DeltaPoseMolejo;
            float resposta = 1f - Mathf.Exp(-8f * dt);
            float contra = Mathf.Clamp(-lean * .14f - pillionHost.Steering * whK * 5f, -12f, 12f);
            float arfagem = Mathf.Clamp(pillionHost.VelocidadeArfagemVisual * .075f, -8f, 8f);
            apoioLateralGarupa = poseGarupaPronta ? Mathf.Lerp(apoioLateralGarupa, contra, resposta) : contra;
            antecipacaoGarupa = poseGarupaPronta ? Mathf.Lerp(antecipacaoGarupa, arfagem, resposta) : arfagem;
            if (UsaMolejoLegado) molejoGarupa.Avancar(molejoGarupa.Entrada, dt, whK);
            else PrepararCorpo(pillionHost, true);
            Vector3 baseAssento = ergonomia?.Ponto(TipoContatoErgonomico.QuadrilGarupa) ?? hp.TransformPoint(pillionHost.GarupaHip);
            Vector3 respostaQuadril = UsaMolejoLegado ? molejoGarupa.Quadril : DeslocamentoCorporal;
            respostaQuadril.y = Mathf.Clamp(respostaQuadril.y, -.012f, .006f);
            respostaQuadril.y += AjusteBancoMotocaLoko(pillionHost).y;
            respostaQuadril.x += apoioLateralGarupa * .0015f;
            model.position += baseAssento + hp.TransformVector(respostaQuadril) - pelvis.position;

            // 2) tronco quase ereto, acompanhando a inclinação da moto; deita um pouco em alta velocidade
            Rot(pelvis, 6f, right);
            Rot(pelvis, apoioLateralGarupa * .28f, fwd);
            RodarCorpo(pelvis, hp, MolejoCorporal.Regiao.Pelve, .75f);
            float alvoTronco = Mathf.Clamp(Mathf.Lerp(8f, 20f, tuck) + wh * .48f + (UsaMolejoLegado ? molejoGarupa.Arfagem : 0f)
                + antecipacaoGarupa + pillionHost.FrontBrake * 5f, 4f, 61f);
            troncoGarupa = poseGarupaPronta ? Mathf.MoveTowards(troncoGarupa, alvoTronco, 100f * dt) : alvoTronco;
            Rot(spine1, troncoGarupa * .40f, right);
            Rot(spine2, troncoGarupa * .34f, right);
            Rot(spine3, troncoGarupa * .26f, right);
            Rot(spine1, apoioLateralGarupa * .42f, fwd);
            Rot(spine2, apoioLateralGarupa * .30f + molejoGarupa.Rolagem, fwd);
            RodarCorpo(spine1, hp, MolejoCorporal.Regiao.Lombar, .85f);
            RodarCorpo(spine2, hp, MolejoCorporal.Regiao.Coluna);
            RodarCorpo(spine3 != null ? spine3 : spine1, hp, MolejoCorporal.Regiao.Peito);
            RodarCorpo(clavL, hp, MolejoCorporal.Regiao.Clavicula);
            RodarCorpo(clavR, hp, MolejoCorporal.Regiao.Clavicula, .86f);

            AjustarTroncoGarupa((pillionGrabL.position + pillionGrabR.position) * .5f, hp);

            // 3) cabeça olhando para frente, mais nivelada que a moto
            Vector3 direcao=Vector3.Slerp((fwd-up*.15f).normalized,(pillionHost.transform.forward-Vector3.up*.15f).normalized,.75f*whK);
            Vector3 face=Vector3.ProjectOnPlane(head.TransformDirection(headFaceLocal),right),alvoOlhar=Vector3.ProjectOnPlane(direcao,right);float ajuste=face.sqrMagnitude>.001f&&alvoOlhar.sqrMagnitude>.001f?Vector3.SignedAngle(face,alvoOlhar,right):0;
            float alvoOlharGarupa = Mathf.Clamp(ajuste + molejoGarupa.Aceno, -45f, 45f);
            olharGarupa = poseGarupaPronta ? Mathf.MoveTowards(olharGarupa, alvoOlharGarupa, 110f * dt) : alvoOlharGarupa;
            if(neck!=null)Rot(neck,olharGarupa*.6f,right);
            Rot(head,olharGarupa*(neck!=null?.4f:1f),right);
            Rot(head,Mathf.Clamp(lean*.30f,-16f,16f),fwd);
            Rot(neck, pillionHost.Steering * 8f, up);
            Rot(head, pillionHost.Steering * 6f, up);
            float re = Mathf.InverseLerp(0f, -1.2f, pillionHost.ForwardSpeed);
            float visorRe = (pillionHost.Steering >= 0f ? 1f : -1f) * re;
            Rot(neck, visorRe * 12f, up);
            Rot(head, visorRe * 8f, up);
            RodarCorpo(neck, hp, MolejoCorporal.Regiao.Pescoco);
            RodarCorpo(head, hp, MolejoCorporal.Regiao.Cabeca);

            // 4) pernas: pés nas pedaleiras traseiras
            PillionLeg(-1f, fwd, right, cintura, ref aberturaEsqGarupa);
            PillionLeg(1f, fwd, right, cintura, ref aberturaDirGarupa);

            // 5) braços: mãos onde a garupa segura NESTA moto (alça traseira ou cintura do piloto, por moto)
            if (rigPG2)
            {
                pillionGrabL.position = ApoiarMaoNaCoxa(pillionGrabL.position, upL, loL, handL, thighL, calfL,
                    up, -right, ref maoNaCoxaEsq);
                pillionGrabR.position = ApoiarMaoNaCoxa(pillionGrabR.position, upR, loR, handR, thighR, calfR,
                    up, right, ref maoNaCoxaDir);
            }
            BracoGarupa(upL,loL,handL,pillionGrabL.position,-1f,palmLocalL,fingersL,thumbL,up,fwd,right,
                rigPG2 ? maoNaCoxaEsq : 0f);
            BracoGarupa(upR,loR,handR,pillionGrabR.position,1f,palmLocalR,fingersR,thumbR,up,fwd,right,
                rigPG2 ? maoNaCoxaDir : 0f);
            poseGarupaPronta = true;
        }

        Vector3 ApoiarMaoNaCoxa(Vector3 alvo, Transform ombro, Transform cotovelo, Transform pulso,
            Transform coxa, Transform joelho, Vector3 acima, Vector3 fora, ref float mistura)
        {
            float alcance = Vector3.Distance(ombro.position, cotovelo.position)
                + Vector3.Distance(cotovelo.position, pulso.position) - .026f;
            Vector3 apoio = Vector3.Lerp(coxa.position, joelho.position, .28f) + acima * .095f + fora * .04f;
            if ((apoio - ombro.position).sqrMagnitude >= alcance * alcance)
            {
                // Na reversão ou ao subir/descer o piloto, a garupa pode repousar a mão na própria cintura.
                apoio = spine1.position + fora * .145f + acima * .04f;
                if ((apoio - ombro.position).sqrMagnitude >= alcance * alcance)
                {
                    mistura = 0f;
                    return alvo;
                }
            }
            bool alcancavel = (alvo - ombro.position).sqrMagnitude < alcance * alcance;
            mistura = Mathf.MoveTowards(mistura, alcancavel ? 0f : 1f, Time.deltaTime * 7f);
            if (!alcancavel)
            {
                // Adianta a soltura o suficiente para manter o cotovelo dentro da faixa de alcance.
                float a = mistura, b = 1f;
                for (int i = 0; i < 6; i++)
                {
                    float t = (a + b) * .5f;
                    if ((Vector3.Lerp(alvo, apoio, t) - ombro.position).sqrMagnitude <= alcance * alcance) b = t;
                    else a = t;
                }
                mistura = b;
            }
            return Vector3.Lerp(alvo, apoio, mistura);
        }

        void AjustarTroncoGarupa(Vector3 cintura,Transform referencia)
        {
            if(spine1==null)return;
            // Resolve também a coluna: braços não podem alcançar uma cintura móvel com o tronco rígido.
            // O alvo é a cintura real; nenhum osso é alongado e o quadril continua apoiado no banco.
            Vector3 eixo=(upL.position+upR.position)*.5f-spine1.position,alvo=cintura-spine1.position;
            float h=eixo.magnitude,d=alvo.magnitude;
            Quaternion correcao=Quaternion.identity;
            if(h>.001f&&d>.001f)
            {
                float alcance=((loL.position-upL.position).magnitude+(handL.position-loL.position).magnitude+(loR.position-upR.position).magnitude+(handR.position-loR.position).magnitude)*.5f-.045f;
                float limite=Mathf.Acos(Mathf.Clamp((h*h+d*d-alcance*alcance)/(2*h*d),-1,1))*Mathf.Rad2Deg;
                float angulo=Mathf.Min(35f,Mathf.Max(0,Vector3.Angle(eixo,alvo)-limite));Vector3 axis=Vector3.Cross(eixo,alvo);
                if(axis.sqrMagnitude>.000001f)correcao=Quaternion.Inverse(referencia.rotation)*Quaternion.AngleAxis(angulo,axis.normalized)*referencia.rotation;
            }
            // O centro dos ombros não basta em curvas: cada braço possui sua esfera de alcance.
            Quaternion mundo=referencia.rotation*correcao*Quaternion.Inverse(referencia.rotation);
            for(int passo=0;passo<8;passo++)
            {
                Quaternion esq = LimitarAlcanceGarupa(mundo, spine1.position, upL, loL, handL, pillionGrabL.position);
                Quaternion dir = LimitarAlcanceGarupa(mundo, spine1.position, upR, loR, handR, pillionGrabR.position);
                mundo = Quaternion.Slerp(esq, dir, .5f);
            }
            correcao=Quaternion.Inverse(referencia.rotation)*mundo*referencia.rotation;
            ajusteTroncoGarupa = poseGarupaPronta
                ? Quaternion.Slerp(ajusteTroncoGarupa, correcao, 1f - Mathf.Exp(-14f * Time.deltaTime))
                : correcao;
            spine1.rotation=referencia.rotation*ajusteTroncoGarupa*Quaternion.Inverse(referencia.rotation)*spine1.rotation;
        }

        static Quaternion LimitarAlcanceGarupa(Quaternion rotacao,Vector3 origem,Transform braco,Transform antebraco,Transform mao,Vector3 alvo)
        {
            Vector3 eixo=rotacao*(braco.position-origem),destino=alvo-origem;
            float h=eixo.magnitude,d=destino.magnitude,raio=(antebraco.position-braco.position).magnitude+(mao.position-antebraco.position).magnitude-.012f;
            if(h<.001f||d<.001f||(eixo-destino).sqrMagnitude<=raio*raio)return rotacao;
            float limite=Mathf.Acos(Mathf.Clamp((h*h+d*d-raio*raio)/(2*h*d),-1,1))*Mathf.Rad2Deg;
            float angulo=Mathf.Max(0,Vector3.Angle(eixo,destino)-limite);Vector3 eixoRotacao=Vector3.Cross(eixo,destino);
            if(eixoRotacao.sqrMagnitude<.000001f)return rotacao;
            return Quaternion.RotateTowards(Quaternion.identity,Quaternion.AngleAxis(angulo,eixoRotacao.normalized)*rotacao,35f);
        }

        void BracoGarupa(Transform braco,Transform antebraco,Transform mao,Vector3 alvo,float lado,Vector3 palma,System.Collections.Generic.List<Transform[]> dedos,Transform[] polegar,Vector3 up,Vector3 fwd,Vector3 right,float coxa)
        {
            // A cintura/alça não é uma manopla: não aplica os offsets do guidão que colocavam o pulso dentro do quadril.
            Vector3 cotovelo = braco.position + right * lado * .30f - up * .20f - fwd * .08f
                + PoloCotoveloCorporal(pillionHost.leanPivot, lado);
            TwoBone(braco, antebraco, mao, alvo, cotovelo);
            var medio=dedos.Count>1?dedos[1][0]:null;Vector3 atual=medio!=null?medio.position-mao.position:mao.forward;
            Vector3 direcao=Vector3.Lerp(-up*.8f+fwd*.16f-right*lado*.10f,fwd-up*.2f,coxa).normalized;mao.rotation=Quaternion.FromToRotation(atual,direcao)*mao.rotation;
            Vector3 normal=Vector3.ProjectOnPlane(Vector3.Lerp(-right*lado,-up,coxa),direcao),palmWorld=Vector3.ProjectOnPlane(mao.TransformDirection(palma),direcao);if(normal.sqrMagnitude>.001f&&palmWorld.sqrMagnitude>.001f)mao.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(palmWorld,normal,direcao),direcao)*mao.rotation;
            float firmeza = Mathf.Clamp01(.35f + pillionHost.FrontBrake * .4f + Mathf.Abs(pillionHost.Wheelie) / 140f);
            CurlFingers(mao,palma,dedos,firmeza,16f,29f,18f);
            DobrarDedo(polegar, mao.TransformDirection(palma), firmeza, 9f, 24f, 17f);
        }

        /// <summary>Perna da garupa: pé na pedaleira traseira, joelho dobrado para frente.</summary>
        void PillionLeg(float side, Vector3 fwd, Vector3 right, bool comPiloto, ref float abertura)
        {
            bool esquerda = side < 0f;
            Transform thigh = esquerda ? thighL : thighR;
            Transform calf = esquerda ? calfL : calfR;
            Transform foot = esquerda ? footL : footR;
            AlvoPe(pillionHost, true, side, out var tornozelo, out var rotacao);
            Vector3 polo = JoelhoMontado(pillionHost, true, side);
            Vector3 direcao = right * side - fwd * .42f;
            float desejaAbrir = comPiloto ? EscolherAberturaGarupa(esquerda, thigh, calf, foot, tornozelo, polo, direcao) : 0f;
            abertura = poseGarupaPronta ? Mathf.MoveTowards(abertura, desejaAbrir, Time.deltaTime * 2.8f) : desejaAbrir;
            TwoBone(thigh, calf, foot, tornozelo, polo + direcao * abertura);
            foot.rotation = rotacao;
        }

        float EscolherAberturaGarupa(bool esquerda, Transform coxa, Transform perna, Transform pe,
            Vector3 alvo, Vector3 polo, Vector3 direcao)
        {
            Vector3 quadril = coxa.position;
            float superior = Vector3.Distance(quadril, perna.position);
            float inferior = Vector3.Distance(perna.position, pe.position);
            Vector3 coxaPiloto = (esquerda ? pilotoDaGarupa.thighL : pilotoDaGarupa.thighR).position;
            Vector3 joelhoPiloto = (esquerda ? pilotoDaGarupa.calfL : pilotoDaGarupa.calfR).position;
            Vector3 tornozeloPiloto = (esquerda ? pilotoDaGarupa.footL : pilotoDaGarupa.footR).position;
            float melhor = float.PositiveInfinity, abertura = 0f;

            for (int i = 0; i <= 6; i++)
            {
                float teste = i * .052f;
                ResolverDoisOssos(quadril, perna.position, coxa.forward, superior, inferior,
                    alvo, polo + direcao * teste, out var joelho, out var tornozelo);
                // Afasta joelho e canela das pernas do piloto. Os pés continuam nos mesmos apoios.
                float custo = Sobreposicao(joelho, coxaPiloto, joelhoPiloto, .155f)
                    + Sobreposicao(Vector3.Lerp(quadril, joelho, .70f), coxaPiloto, joelhoPiloto, .164f)
                    + Sobreposicao(Vector3.Lerp(joelho, tornozelo, .42f), coxaPiloto, joelhoPiloto, .145f)
                    + Sobreposicao(Vector3.Lerp(joelho, tornozelo, .75f), joelhoPiloto, tornozeloPiloto, .130f);
                custo += teste * .006f;
                if (custo < melhor) { melhor = custo; abertura = teste; }
                if (custo <= teste * .006f) break;
            }
            return abertura;
        }

        static float Sobreposicao(Vector3 p, Vector3 a, Vector3 b, float diametro)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, .0001f));
            return Mathf.Max(0f, diametro - Vector3.Distance(p, a + ab * t));
        }
    }
}
