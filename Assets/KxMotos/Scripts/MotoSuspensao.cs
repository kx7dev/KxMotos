using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Suspensão da moto local: modelo de 1/4 de carro em cada roda.
    ///
    ///  chassi (rigidbody, só sobe e desce; a arfagem física fica em "arf")
    ///     │  mola + amortecedor (SuspensaoFisica.Forca: frequência, curso e batente da ficha)
    ///  roda  (massa não suspensa: roda, pneu, disco, pinça, garfo/balança)
    ///     │  pneu (mola rígida com pouco amortecimento; só empurra)
    ///  chão  (envoltória do pneu: esfera do raio da roda varrida para baixo)
    ///
    /// Por que assim: com um único raio sem roda, a altura do chão mudava de uma vez na quina de uma lombada ou de um
    /// buraco; a mola empurrava o chassi para cima e, sem curso para a roda estender, o pneu largava o chão — a moto
    /// pulava ("sapo") e o desenho trocava de referência no ar. Com a roda separada, quem sobe na lombada é a roda; a
    /// mola filtra o golpe e a roda estende para continuar no chão na descida, como numa moto de verdade.
    ///
    /// A roda é integrada em subpassos (o pneu tem ~20 Hz com a massa da roda) e o chassi recebe a força média do
    /// passo. A arfagem do chassi é um grau de liberdade próprio (inércia m·k², k = raio de giração da ficha); o
    /// rigidbody continua com a rotação X/Z travada. No grau/RL a arfagem da mola segue a rua: quem gira a moto é o
    /// GrauPG2.
    /// Moto remota (online): não simula; usa o raio no chão e o movimento recebido pela rede.
    /// </summary>
    public partial class MotoController
    {
        float freqF=1.95f,freqR=2.05f,cursoF=0.14f,cursoR=0.15f,amortComp=0.35f,amortRet=0.55f,agilidade=1.1f;
        float massaF,massaR,sagBase,heave;
        readonly float[] compressaoSusp = new float[2];
        readonly bool[] contatoSusp = new bool[2];
        readonly Vector3[] eixosPos0 = new Vector3[2];
        Vector3 visualBasePos;
        Quaternion visualBaseRot=Quaternion.identity;
        public Vector3 DeltaSuspensaoFrente { get; private set; }
        public Vector3 DeltaSuspensaoTras { get; private set; }
        public float MovimentoSuspensao => heave;
        // A pose importada é a posição carregada. O sag já consome parte do
        // curso total; não somar outro curso completo a partir dessa pose.
        public float CompressaoVisualMaxima => Mathf.Min(Mathf.Max(0f,cursoF-sagBase)*Mathf.Max(.45f,steerAxis.normalized.y),Mathf.Max(0f,cursoR-sagBase));
        public float ExtensaoVisualMaxima => Mathf.Min(sagBase,.045f)*Mathf.Max(.45f,steerAxis.normalized.y);
        public float CompressaoFrente => compressaoSusp[0];
        public float CompressaoTras => compressaoSusp[1];
        public bool TemApoio {get;private set;}
        public float PlanoApoioY {get;private set;}

        // ---------------------------------------------------------------- modelo de 1/4 de carro
        // Massa não suspensa como fração da massa total (moto + piloto): roda, pneu, disco(s), pinça, metade do garfo
        // ou da balança. Numa naked de 200 kg fica ~12 kg na frente e ~17 kg atrás. Calibração, não medição.
        const float FracaoNaoSuspensaFrente = .045f, FracaoNaoSuspensaTras = .06f;
        // Rigidez vertical do pneu radial de rua calibrado (~2,3–2,5 bar), N/m. Calibração.
        const float RigidezPneuFrente = 150000f, RigidezPneuTras = 175000f;
        const float AmortPneu = .30f;          // fração do crítico do pneu (borracha + carcaça; .12 devolvia o pouso)
        const float TopoCurso = -.005f;        // garfo/balança totalmente estendidos (m, abaixo do zero da mola)
        const int Subpassos = 10;              // 1 ms por subpasso com a física a 100 Hz
        const float FracaoSag = .30f;          // sag de rua: ~30 % do curso; o resto da mola vira pré-carga
        // Amortecimento de arfagem dado pelo corpo do piloto (braços e pernas soltos sobre a moto), fração do
        // crítico da arfagem nas molas. Sem ele a moto "galopava" depois de uma lombada. Calibração.
        const float AmortArfagemPiloto = .30f;
        // Piloto como massa sobre as pernas (mola + amortecedor): é ele que absorve um pouso. Sem isso a moto inteira
        // quicava no pneu e no batente — numa queda de 1 m subia 20 cm de novo e ficava 0,4 s no ar. Calibração.
        const float MassaPiloto = 75f, FrequenciaPernas = 2.5f, AmortPernas = .6f;
        // Malha de terreno: o morro vira triângulos e cada aresta é uma quina de poucos graus que o chão real não tem.
        // A 130 km/h uma quina de 4° lançaria a moto 30 cm por meio segundo; as do gramado do mapa chegam a 10–15°
        // entre facetas de 10–20 m. Até este ângulo a quina é tratada como o chão arredondado que ela representa e a
        // moto segue o relevo; rampas de salto (mais íngremes), degraus e barrancos seguem a física sem ajuda.
        const float QuebraRelevoMax = 15f;
        const float FolgaRelevoMax = .60f;     // m: só perto do chão (não muda um salto de verdade no meio do voo)

        readonly float[] massaRoda = new float[2], massaMola = new float[2], sag = new float[2], precarga = new float[2];
        readonly float[] rigidezPneu = new float[2], deflexao0 = new float[2], deflexao = new float[2];
        readonly float[] rodaY = new float[2], rodaV = new float[2];          // centro da roda: altura (mundo) e velocidade
        readonly float[] chaoAnt = new float[2], chaoAtual = new float[2];    // altura do centro da roda encostando no chão
        readonly bool[] temChao = new bool[2], temChaoAnt = new bool[2];
        readonly Vector3[] normalChao = new Vector3[2], pontoChao = new Vector3[2];
        readonly float[] cursoAnt = new float[2], cursoAtual = new float[2];  // deslocamento da roda em relação ao repouso
        readonly float[] impulsoBatente = new float[2];
        float arf, arfVel, arfAnt, arfAtual;   // arfagem física do chassi (rad, + = frente sobe)
        float pilotoY, pilotoV, massaPiloto;   // corpo do piloto (mundo, vertical) e a parte dele na massa suspensa
        float offsetRepouso;                   // chão abaixo da origem do rigidbody em repouso (sag + pneu)
        bool rodasProntas;
        bool SimulandoRodas => !remote && rodasProntas;
        float ZCentroMassa => rearContactZ + cgFromRear;

        void ConfigurarSuspensao(MotoFisica f)
        {
            freqF=f.FrequenciaFrente;freqR=f.FrequenciaTras;cursoF=f.CursoFrente;cursoR=f.CursoTras;
            amortComp=f.AmortCompressao;amortRet=f.AmortRetorno;agilidade=f.Agilidade;
            float frente=Mathf.Clamp(cgFromRear/Mathf.Max(1f,wheelbase),0.25f,0.75f);
            massaRoda[0]=mass*FracaoNaoSuspensaFrente;massaRoda[1]=mass*FracaoNaoSuspensaTras;
            massaMola[0]=mass*frente-massaRoda[0];massaMola[1]=mass*(1f-frente)-massaRoda[1];
            massaF=massaMola[0];massaR=massaMola[1];
            rigidezPneu[0]=RigidezPneuFrente;rigidezPneu[1]=RigidezPneuTras;
            // O chassi (rigidbody) é a massa suspensa sem o piloto; as rodas e o piloto têm massa própria.
            massaPiloto=Mathf.Min(MassaPiloto,.35f*mass);
            if(rb!=null)rb.mass=Mathf.Max(1f,mass-massaRoda[0]-massaRoda[1]-massaPiloto);
            for(int i=0;i<2;i++)
            {
                float fr=i==0?freqF:freqR,cu=i==0?cursoF:cursoR;
                // mola na frequência da ficha; a pré-carga leva o sag para ~30 % do curso (moto de rua regulada)
                precarga[i]=Mathf.Max(0f,SuspensaoFisica.Sag(fr)-FracaoSag*cu);
                float lo=0f,hi=cu*1.3f;
                for(int k=0;k<24;k++)
                {
                    float c=(lo+hi)*0.5f;
                    if(SuspensaoFisica.Forca(c,0f,massaMola[i],fr,amortComp,amortRet,cu,precarga[i])>massaMola[i]*G)hi=c;else lo=c;
                }
                sag[i]=(lo+hi)*0.5f;
                deflexao0[i]=(massaMola[i]+massaRoda[i])*G/rigidezPneu[i];
            }
            sagBase=(sag[0]+sag[1])*0.5f;
            offsetRepouso=(sag[0]+deflexao0[0]+sag[1]+deflexao0[1])*0.5f;
            for(int i=0;i<2;i++)
                if(wheelVisuals!=null&&i<wheelVisuals.Length&&wheelVisuals[i]!=null)eixosPos0[i]=wheelVisuals[i].localPosition;
            ResetSuspensao();
        }
        void ResetSuspensao()
        {
            heave=0f;compressaoSusp[0]=compressaoSusp[1]=0f;contatoSusp[0]=contatoSusp[1]=false;TemApoio=false;
            DeltaSuspensaoFrente=DeltaSuspensaoTras=Vector3.zero;
            rodasProntas=false;arf=arfVel=arfAnt=arfAtual=0f;
            for(int i=0;i<2;i++){cursoAnt[i]=cursoAtual[i]=deflexao[i]=impulsoBatente[i]=0f;temChao[i]=temChaoAnt[i]=false;}
        }

        /// <summary>Fração entre o passo de física anterior e o atual (a mesma da interpolação do rigidbody).</summary>
        static float InterpFisica() => Mathf.Clamp01((Time.time-Time.fixedTime)/Mathf.Max(1e-4f,Time.fixedDeltaTime));

        /// <summary>
        /// Lê o chão embaixo de cada roda (envoltória do pneu), integra as duas rodas e a arfagem e aplica no chassi a
        /// força média das molas. Devolve a soma das normais de contato (para a inclinação da rua).
        /// </summary>
        Vector3 AmostrarSuspensao(float dt,int mask)
        {
            Vector3 normal=Vector3.zero;float somaAltura=0f;int apoios=0;TemApoio=false;
            if(massaRoda[0]<=0f||massaRoda[1]<=0f)ConfigurarSuspensao(fisica??MotoFisica.Para(KxGame.MotoXJ6F));
            float R=Mathf.Max(.15f,wheelRadius);
            Vector3 corpo=rb.position,vel=rb.linearVelocity;
            Vector3 avanco=new Vector3(vel.x,0f,vel.z)*dt;
            float zCg=ZCentroMassa;

            // 1) chão no fim do passo, embaixo de cada roda: a esfera do raio da roda desce até encostar.
            //    Encostar numa quina dá a altura que o centro da roda teria ao subir nela (a roda "rola" na quina).
            for(int i=0;i<2;i++)
            {
                float z=i==0?frontContactZ:rearContactZ;
                Vector3 xz=transform.TransformPoint(new Vector3(0f,0f,z))+avanco;
                // altura do chassi SOBRE esta roda (com a arfagem): numa ladeira de 16° o chão sob a roda de trás fica
                // 20 cm abaixo do chão sob o centro; medir pelo centro tirava a roda do alcance e a moto "decolava".
                float yPonto=corpo.y+(z-zCg)*Mathf.Tan(arf);
                float topo=yPonto+R+restLength;
                float fundo=yPonto+R+TopoCurso-.15f;   // abaixo disto a roda nem estendida alcança: está no ar
                temChaoAnt[i]=temChao[i];chaoAnt[i]=chaoAtual[i];
                temChao[i]=Physics.SphereCast(new Vector3(xz.x,topo,xz.z),R,Vector3.down,out var hit,topo-fundo,mask,QueryTriggerInteraction.Ignore)
                           &&hit.normal.y>0.45f;
                if(temChao[i]){chaoAtual[i]=topo-hit.distance;normalChao[i]=hit.normal;pontoChao[i]=hit.point;}
                if(!temChaoAnt[i])chaoAnt[i]=chaoAtual[i];
            }

            // roda nova (reset, troca de moto) ou chassi teleportado: roda assentada na posição de repouso
            for(int i=0;i<2;i++)
                if(!rodasProntas||Mathf.Abs(rodaY[i]-(corpo.y+R+sag[i]))>1f)
                {
                    float cu=i==0?cursoF:cursoR;
                    float s=temChao[i]?Mathf.Clamp(chaoAtual[i]-deflexao0[i]-R-corpo.y,TopoCurso,cu):TopoCurso;
                    rodaY[i]=corpo.y+R+s;rodaV[i]=vel.y;chaoAnt[i]=chaoAtual[i];
                    if(!rodasProntas){arf=arfVel=0f;pilotoY=corpo.y;pilotoV=vel.y;}
                    rodasProntas=true;
                }

            // 2) subpassos: roda (pneu + mola) e arfagem do chassi. O chassi sobe/desce com a velocidade do passo.
            float h=dt/Subpassos;
            if(Mathf.Abs(pilotoY-corpo.y)>.5f){pilotoY=corpo.y;pilotoV=vel.y;}
            float massaSuspensa=Mathf.Max(1f,rb.mass+massaPiloto);
            float inercia=massaSuspensa*Mathf.Max(.3f,raioGiro)*Mathf.Max(.3f,raioGiro);
            float wPernas=2f*Mathf.PI*FrequenciaPernas,kPernas=massaPiloto*wPernas*wPernas,cPernas=2f*massaPiloto*wPernas*AmortPernas;
            float rigidezArf=0f;
            for(int i=0;i<2;i++)
            {
                float w=2f*Mathf.PI*Mathf.Max(.5f,i==0?freqF:freqR),zi=(i==0?frontContactZ:rearContactZ)-ZCentroMassa;
                rigidezArf+=massaMola[i]*w*w*zi*zi;
            }
            float amortArf=2f*AmortArfagemPiloto*Mathf.Sqrt(rigidezArf*inercia);
            bool noGrau=Mathf.Abs(wheelie)>=2f;
            float arfRua=Mathf.Asin(Mathf.Clamp(senRua,-.6f,.6f));
            float forcaCorpo=0f;
            for(int i=0;i<2;i++){deflexao[i]=0f;impulsoBatente[i]=0f;}
            for(int n=1;n<=Subpassos;n++)
            {
                float t=n*h,a=n/(float)Subpassos;
                float momento=0f;
                for(int i=0;i<2;i++)
                {
                    bool apoiada=i==0?wheelie<2f:wheelie>-2f;
                    float fr=i==0?freqF:freqR,cu=i==0?cursoF:cursoR;
                    float zi=(i==0?frontContactZ:rearContactZ)-zCg;
                    float yPonto=corpo.y+vel.y*t+zi*arf,vPonto=vel.y+zi*arfVel;
                    float s=rodaY[i]-R-yPonto,sv=rodaV[i]-vPonto;   // sv > 0: comprimindo
                    float fMola=SuspensaoFisica.Forca(s,sv,massaMola[i],fr,amortComp,amortRet,cu,precarga[i]);
                    float fPneu=0f;
                    if(apoiada&&temChao[i])
                    {
                        float chao=Mathf.Lerp(chaoAnt[i],chaoAtual[i],a);
                        float d=chao-rodaY[i];
                        if(d>0f)
                        {
                            float cPneu=2f*AmortPneu*Mathf.Sqrt(rigidezPneu[i]*massaRoda[i]);
                            float dv=(chaoAtual[i]-chaoAnt[i])/dt-rodaV[i];
                            fPneu=Mathf.Max(0f,rigidezPneu[i]*d*normalChao[i].y+cPneu*dv);
                            if(n==Subpassos)deflexao[i]=d;
                        }
                    }
                    rodaV[i]+=((fPneu-fMola)/massaRoda[i]-G)*h;
                    rodaY[i]+=rodaV[i]*h;
                    // batentes: no topo a roda fica pendurada no chassi; no fim de curso o golpe passa ao chassi
                    s=rodaY[i]-R-yPonto;
                    if(s<TopoCurso||s>cu)
                    {
                        float vRel=rodaV[i]-vPonto;
                        rodaY[i]=yPonto+R+Mathf.Clamp(s,TopoCurso,cu);
                        if((s<TopoCurso&&vRel<0f)||(s>cu&&vRel>0f)){impulsoBatente[i]+=massaRoda[i]*vRel;rodaV[i]=vPonto;momento+=massaRoda[i]*vRel*zi/h;}
                    }
                    forcaCorpo+=fMola*h;
                    momento+=fMola*zi;
                }
                // pernas do piloto: sustentam o peso dele e passam ao chassi a reação (desvio em relação ao repouso)
                if(massaPiloto>0f)
                {
                    float yCorpo=corpo.y+vel.y*t;
                    float fPernas=massaPiloto*G-kPernas*(pilotoY-yCorpo)-cPernas*(pilotoV-vel.y);
                    pilotoV+=(fPernas/massaPiloto-G)*h;pilotoY+=pilotoV*h;
                    forcaCorpo-=fPernas*h;
                }
                if(noGrau)
                {
                    // grau/RL: o GrauPG2 gira a moto em volta do pneu apoiado; a arfagem da mola acompanha a rua
                    const float w=2f*Mathf.PI*3f;
                    arfVel+=(-2f*w*arfVel-w*w*(arf-arfRua))*h;
                }
                else arfVel+=(momento-amortArf*arfVel)/inercia*h;
                arf=Mathf.Clamp(arf+arfVel*h,-.35f,.35f);
            }
            forcaCorpo+=impulsoBatente[0]+impulsoBatente[1];
            rb.AddForce(Vector3.up*(forcaCorpo/dt),ForceMode.Force);

            // 3) saídas: contato, compressão, curso visual e plano de apoio
            for(int i=0;i<2;i++)
            {
                bool apoiada=i==0?wheelie<2f:wheelie>-2f;
                float zi=(i==0?frontContactZ:rearContactZ)-zCg;
                float s=rodaY[i]-R-(corpo.y+vel.y*dt+zi*arf);
                bool tocando=apoiada&&temChao[i]&&deflexao[i]>0f;
                contatoSusp[i]=tocando;compressaoSusp[i]=Mathf.Max(0f,s);
                cursoAnt[i]=cursoAtual[i];
                // o desenho mostra a borracha no chão: a deflexão do pneu além da de repouso sobe a roda junto
                cursoAtual[i]=s+deflexao[i]-offsetRepouso;
                if(tocando){normal+=normalChao[i];somaAltura+=pontoChao[i].y;apoios++;}
            }
            arfAnt=arfAtual;arfAtual=arf;
            if(apoios>0){PlanoApoioY=somaAltura/apoios;TemApoio=true;}
            grounded=apoios>0;
            if(apoios==0&&!fallen&&Mathf.Abs(wheelie)<2f)SeguirRelevo(corpo,R,mask);
            return normal;
        }

        /// <summary>
        /// No ar logo depois de uma quina pequena do relevo: tira só a parte da velocidade que afasta a moto do chão
        /// abaixo dela (a moto passa a correr paralela à nova inclinação, como num morro arredondado).
        /// </summary>
        void SeguirRelevo(Vector3 corpo,float R,int mask)
        {
            float topo=corpo.y+R+restLength;
            if(!Physics.SphereCast(new Vector3(corpo.x,topo,corpo.z),R,Vector3.down,out var hit,restLength+R+FolgaRelevoMax+.5f,mask,QueryTriggerInteraction.Ignore))return;
            Vector3 n=hit.normal;if(n.y<.8f)return;
            float chao=topo-hit.distance-R;              // superfície embaixo do chassi
            float folga=corpo.y-(chao-offsetRepouso);    // chassi acima da altura de repouso sobre este chão
            if(folga>FolgaRelevoMax)return;
            Vector3 v=rb.linearVelocity;
            float afasta=Vector3.Dot(v,n);
            // a quina explica até |v|·sen(15°) (+0,5 m/s do retorno da suspensão); mais que isso é rampa/salto de verdade
            if(afasta<=0f||afasta>v.magnitude*Mathf.Sin(QuebraRelevoMax*Mathf.Deg2Rad)+.5f)return;
            // corte imediato: suavizar (40 ms) deixava a moto subir de novo e os voos no gramado voltavam
            rb.linearVelocity=v-n*afasta;
        }

        void AtualizarCursoVisual(float dt)
        {
            if(remote)return;
            if(SimulandoRodas)
            {
                // Só para a rede e para a rabeta: o desenho local já segue o chassi físico.
                float d=(cursoAtual[0]+cursoAtual[1])*0.5f;
                heave=Mathf.Lerp(heave,Mathf.Clamp(-d,-CompressaoVisualMaxima,ExtensaoVisualMaxima),1f-Mathf.Exp(-18f*dt));
                return;
            }
            int n=(contatoSusp[0]?1:0)+(contatoSusp[1]?1:0);
            float comp=n>0?(compressaoSusp[0]+compressaoSusp[1])/n:0f;
            float alvo=n>0?Mathf.Clamp(sagBase-comp,-CompressaoVisualMaxima,ExtensaoVisualMaxima):0f;
            heave=Mathf.Lerp(heave,alvo,1f-Mathf.Exp(-18f*dt));
        }
        public void ReceberSuspensao(float movimento,float arfagem)
        {
            if(!remote)return;
            heave=float.IsFinite(movimento)?Mathf.Clamp(movimento,-CompressaoVisualMaxima,ExtensaoVisualMaxima):0f;
            suspArf=float.IsFinite(arfagem)?Mathf.Clamp(arfagem,-5f,4f):0f;
        }

        /// <summary>Altura (em relação à origem do rigidbody) do chão de repouso sob cada roda, com a arfagem física.</summary>
        void ReferenciaVisual(out float yf,out float yr)
        {
            float a=InterpFisica(),arfV=Mathf.Lerp(arfAnt,arfAtual,a),zCg=ZCentroMassa,tg=Mathf.Tan(arfV);
            yf=(frontContactZ-zCg)*tg+offsetRepouso;
            yr=(rearContactZ-zCg)*tg+offsetRepouso;
        }

        // A arfagem e o movimento vertical precisam caber JUNTOS no curso dos
        // dois eixos. Limitar só a roda depois faria o pneu abandonar o chão.
        Quaternion LimitarCursoVisual(Quaternion rotBase,Vector3 p,float slope,ref float mov)
        {
            mov=Mathf.Clamp(mov,-CompressaoVisualMaxima,ExtensaoVisualMaxima);
            Quaternion rot=Quaternion.Euler(slope-wheelie-suspArf,0f,-lean);
            // Em grau/RL uma roda deixou o apoio: não usar a roda suspensa
            // como uma segunda restrição sobre a rotação da moto inteira.
            if(Mathf.Abs(wheelie)>=2f||wheelVisuals==null||wheelVisuals.Length<2)return rot;
            Vector3 q0=Vector3.zero,q1=Vector3.zero;
            for(int i=0;i<2;i++)
            {
                var eixo=wheelVisuals[i];if(eixo==null||eixo.parent==null)return rot;
                var q=(leanPivot.worldToLocalMatrix*eixo.parent.localToWorldMatrix).MultiplyPoint3x4(eixosPos0[i]);
                if(i==0)q0=q;else q1=q;
            }
            Vector3 garfo=steerPivot!=null?leanPivot.InverseTransformDirection(steerPivot.TransformDirection(steerAxis)).normalized:Vector3.up;
            IntervaloCursoVisual(rotBase,rot,q0,q1,p,garfo,out float min,out float max);
            if(min>max)
            {
                float lo=0f,hi=1f,solicitada=suspArf;
                for(int i=0;i<12;i++)
                {
                    float t=(lo+hi)*.5f;var tentativa=Quaternion.Euler(slope-wheelie-solicitada*t,0f,-lean);
                    IntervaloCursoVisual(rotBase,tentativa,q0,q1,p,garfo,out float l,out float h);if(l<=h)lo=t;else hi=t;
                }
                suspArf=solicitada*lo;rot=Quaternion.Euler(slope-wheelie-suspArf,0f,-lean);
                IntervaloCursoVisual(rotBase,rot,q0,q1,p,garfo,out min,out max);
                // Remover apenas a velocidade que continuaria pressionando o batente.
                if(suspArfVel*solicitada>0f)suspArfVel=0f;
            }
            mov=Mathf.Clamp(mov,min,max);return rot;
        }
        void IntervaloCursoVisual(Quaternion rotBase,Quaternion rot,Vector3 q0,Vector3 q1,Vector3 p,Vector3 garfo,out float lo,out float hi)
        {
            float fator=Mathf.Max(.45f,(rot*garfo).y);
            float d0=(rotBase*(q0-p)-rot*(q0-p)).y,d1=(rotBase*(q1-p)-rot*(q1-p)).y;
            lo=Mathf.Max(d0-Mathf.Max(0f,cursoF-sagBase)*fator,d1-Mathf.Max(0f,cursoR-sagBase));
            hi=Mathf.Min(d0+Mathf.Min(sagBase,.045f)*fator,d1+Mathf.Min(sagBase,.045f));
        }

        void AtualizarEixosSuspensao()
        {
            if(leanPivot==null||wheelVisuals==null)return;
            float a=InterpFisica();
            for(int i=0;i<Mathf.Min(2,wheelVisuals.Length);i++)
            {
                Transform eixo=wheelVisuals[i];if(eixo==null||eixo.parent==null)continue;
                Matrix4x4 paiNoCorpo=leanPivot.worldToLocalMatrix*eixo.parent.localToWorldMatrix;
                Vector3 noCorpo=paiNoCorpo.MultiplyPoint3x4(eixosPos0[i]);
                // Moto local: a roda vai para onde a roda simulada está (sobe na lombada, estende no buraco), sobre a
                // pose sem a arfagem de aceleração/frenagem. Remota: a roda fica no chão da pose de base.
                float simulado=0f;
                if(SimulandoRodas)
                {
                    float cu=i==0?cursoF:cursoR;
                    simulado=Mathf.Clamp(Mathf.Lerp(cursoAnt[i],cursoAtual[i],a),-Mathf.Min(sagBase,.045f),Mathf.Max(0f,cu-sagBase));
                }
                Vector3 baseMundo=transform.TransformPoint(visualBasePos+visualBaseRot*(noCorpo+Vector3.up*simulado));
                Vector3 atual=leanPivot.TransformPoint(noCorpo);
                Vector3 delta=baseMundo-atual;
                if(i==0&&steerPivot!=null)
                {
                    Vector3 eixoGarfo=steerPivot.TransformDirection(steerAxis).normalized;
                    // A suspensão continua axial no grau/RL e em inclinação.
                    // O caminho antigo deslocava a roda na vertical do mundo
                    // quando wheelie >= 2°, tirando o slider de dentro do tubo.
                    // Com a frente apoiada, preservar a altura do contato;
                    // perto da horizontal, projetar sem dividir por quase zero.
                    float curso=wheelie<2f&&eixoGarfo.y>.45f?delta.y/eixoGarfo.y:Vector3.Dot(delta,eixoGarfo);
                    curso=Mathf.Clamp(curso,-Mathf.Min(sagBase,.045f),Mathf.Max(0f,cursoF-sagBase));
                    delta=eixoGarfo*curso;
                }
                else if(SimulandoRodas)
                {
                    // balança: o cubo sobe e desce no curso traseiro (o arco fica com AtualizarBalanca)
                    Vector3 local=leanPivot.InverseTransformVector(delta);
                    local.y=Mathf.Clamp(local.y,-Mathf.Min(sagBase,.045f),Mathf.Max(0f,cursoR-sagBase));
                    delta=leanPivot.TransformVector(local);
                }
                eixo.position=atual+delta;
                if(i==0)DeltaSuspensaoFrente=leanPivot.InverseTransformVector(delta);
                else DeltaSuspensaoTras=leanPivot.InverseTransformVector(delta);
            }
        }
    }
}
