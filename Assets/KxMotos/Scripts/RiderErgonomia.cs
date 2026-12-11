using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        Vector2 AjusteBancoMotocaLoko(MotoController motoDoBanco)
        {
            if (!rigPG2 || motoDoBanco == null) return Vector2.zero;
            // Diferença de altura entre a pelve do MotocaLoko e o contato
            // da roupa com os bancos já calibrados para o personagem anterior.
            return motoDoBanco.tipoModelo switch
            {
                3 => new Vector2(.082f, .106f), // CB500X
                4 => new Vector2(.088f, .120f), // Twister
                6 => new Vector2(.092f, .102f), // Brutale
                8 => new Vector2(.094f, .043f), // Streetfighter
                9 => new Vector2(.088f, .110f), // CG 160
                _ => Vector2.zero
            };
        }

        // Ajuste fino do piloto MotocaLoko por moto, medido na matriz de ergonomia (malha da calça contra
        // o banco e largura real da moto na altura do joelho, revisão 2026-12-07):
        //   x = metros a mais na altura do quadril (soma ao AjusteBancoMotocaLoko.x),
        //   y = metros para a frente (+) ou para trás (-) no banco,
        //   z = distância lateral do centro do joelho até o plano central da moto quando ele encosta no
        //       tanque/carenagem (meia-largura da moto ali + ~6,5 cm de joelho com calça). 0 = sem ajuste.
        float joelhoRelax, joelhoGrau;   // partes do kneeOpen (passeio relaxado e grau), separadas para o joelho no tanque
        static float InclinacaoPelveMotocaLoko(int tipo) => tipo switch
        {
            0 => -2f,  // XJ6F
            1 => -8f,  // CG 125
            2 => -10f, // PCX
            3 => -14f, // CB500X
            4 => -8f,  // Twister
            5 => -2f,  // S1000 RR
            6 => -12f, // Brutale
            7 => -16f, // Africa Twin
            8 => -12f, // Streetfighter
            9 => -8f,  // CG 160
            _ => 0f
        };

        static float LimiteLateralBancoMotocaLoko(int tipo) => tipo switch
        {
            0 or 2 => .046f,
            1 or 3 or 7 => .040f,
            4 or 6 => .034f,
            5 => .043f,
            8 => .036f,
            9 => .038f,
            _ => .040f
        };

        static float AvancoNoQuebra(int tipo) => tipo switch
        {
            5 => .115f,
            6 => .072f,
            _ => .028f
        };

        void AjustarAlcanceQuebra(float intensidade)
        {
            Vector3 alvoL = AlvoMaoGuidao(gripL, -1f, handLenL).pulso;
            Vector3 alvoR = AlvoMaoGuidao(gripR, 1f, handLenR).pulso;
            float bracoL = Vector3.Distance(upL.position, loL.position) + Vector3.Distance(loL.position, handL.position);
            float bracoR = Vector3.Distance(upR.position, loR.position) + Vector3.Distance(loR.position, handR.position);
            Transform pescoco = neck != null ? neck : head;
            float alturaMin = pivot.InverseTransformPoint((gripL.position + gripR.position) * .5f).y + .11f;
            float Erro()
            {
                float l = Mathf.Max(0f, Vector3.Distance(upL.position, alvoL) - bracoL);
                float r = Mathf.Max(0f, Vector3.Distance(upR.position, alvoR) - bracoR);
                float altura = Mathf.Max(0f, alturaMin - pivot.InverseTransformPoint(pescoco.position).y);
                return Mathf.Max(l, r) + (l + r) * .25f + altura * 2f;
            }

            // Mantém a pelve apoiada. A coluna encontra a menor flexão que torna
            // alcançável o pulso mais afastado, dentro do limite de altura do pescoço.
            Quaternion cabeca = head.rotation;
            float passo = 3f * intensidade;
            float erro = Erro();
            for (int i = 0; i < 9 && erro > .025f; i++)
            {
                Quaternion inicio = spine1.rotation;
                Quaternion melhor = inicio;
                float inicial = erro;
                for (int eixo = 0; eixo < 3; eixo++)
                {
                    Vector3 direcao = eixo == 0 ? pivot.right : eixo == 1 ? pivot.up : pivot.forward;
                    for (int lado = -1; lado <= 1; lado += 2)
                    {
                        spine1.rotation = Quaternion.AngleAxis(lado * passo, direcao) * inicio;
                        float candidato = Erro();
                        if (candidato >= erro) continue;
                        erro = candidato;
                        melhor = spine1.rotation;
                    }
                }
                spine1.rotation = melhor;
                if (inicial - erro < .0005f) break;
            }
            head.rotation = cabeca;
        }

        Vector3 EncaixePilotoMotocaLoko(MotoController motoDoBanco)
        {
            if (!rigPG2 || motoDoBanco == null) return Vector3.zero;
            return motoDoBanco.tipoModelo switch
            {
                0 => new Vector3(-.030f, -.085f, .225f), // XJ6F
                1 => new Vector3(.075f, -.040f, .189f),  // CG 125
                2 => new Vector3(.060f, -.025f, .179f),  // PCX
                3 => new Vector3(0f, -.055f, .241f),    // CB500X
                4 => new Vector3(.012f, -.098f, .190f), // Twister
                5 => new Vector3(-.027f, -.004f, .200f), // S1000 RR
                6 => new Vector3(.050f, -.083f, .215f), // Brutale
                7 => new Vector3(-.015f, .003f, .238f), // Africa Twin
                8 => new Vector3(0f, -.018f, .251f),    // Streetfighter
                9 => new Vector3(.010f, -.060f, .188f), // CG 160
                _ => Vector3.zero
            };
        }

        // ------------------------------------------------------------------ assento no banco
        // Os glúteos determinam o apoio. A virilha e o contorno das coxas entram como
        // limite de penetração para que um contato dianteiro não seja contado como
        // apoio da bacia. Cada amostra recebe a mesma deformação linear da calça.
        BancosMedidos.Mapa mapaBanco;
        int mapaBancoTipo = int.MinValue;
        Transform[] ossosApoio;          // ossos que movem a pele do fundo do quadril (mesmos pesos da malha)
        Matrix4x4[] matrizApoio;
        const float CompressaoBanco = .003f;
        // A face interna das coxas assenta na espuma e no tecido mole: comprime mais que o fundo dos glúteos.
        // Com o corpo de proporção nova (coxa mais longa) 14 mm deixava os glúteos 5–30 mm acima do bolso do banco;
        // espuma de banco cede 2–3 cm sob o piloto.
        const float CompressaoContorno = .026f;

        float AlturaBanco(float x, float z)
        {
            var m = mapaBanco;
            float fx = (x - BancosMedidos.X0) / BancosMedidos.Passo, fz = (z - m.z0) / BancosMedidos.Passo;
            int ix = Mathf.FloorToInt(fx), iz = Mathf.FloorToInt(fz);
            if (ix < 0 || iz < 0 || ix + 1 >= BancosMedidos.NX || iz + 1 >= m.nz) return float.NaN;
            int i0 = iz * BancosMedidos.NX + ix, i1 = i0 + BancosMedidos.NX;
            short a = m.mm[i0], b = m.mm[i0 + 1], c = m.mm[i1], d = m.mm[i1 + 1];
            if (a == BancosMedidos.Vazio || b == BancosMedidos.Vazio || c == BancosMedidos.Vazio || d == BancosMedidos.Vazio)
                return float.NaN;
            float tx = fx - ix, tz = fz - iz;
            return (Mathf.Lerp(a, b, tx) * (1f - tz) + Mathf.Lerp(c, d, tx) * tz) * .001f;
        }

        float AssentoNoBanco(float folgaExtra)
        {
            if (!MedirApoioBanco(out var folgas)) return 0f;
            float gluteos = Mathf.Min(folgas.x, folgas.y);
            float correcaoContorno = -(FichaPiloto != null ? CompressaoContorno : CompressaoBanco) - folgas.z;
            float correcaoApoio = float.IsFinite(gluteos) ? folgaExtra - gluteos : 0f;
            return Mathf.Clamp(Mathf.Max(correcaoApoio, correcaoContorno), -.10f, .13f);
        }

        float ApoioInicialGluteos(float folgaExtra)
        {
            if (!MedirApoioBanco(out var folgas)) return 0f;
            float apoio = Mathf.Min(folgas.x, folgas.y);
            // Nesta etapa a perna ainda não está na pose final. Usá-la para erguer
            // a bacia antes do IK pode prender o solver na postura de perna reta.
            return float.IsFinite(apoio) ? Mathf.Clamp(folgaExtra - apoio, -.10f, .13f) : 0f;
        }

        // Folgas assinadas em metros no referencial do chassi: glúteo E, glúteo D e contorno.
        // +Infinity assinala uma região que ficou fora da superfície medida.
        bool MedirApoioBanco(out Vector3 folgas)
        {
            folgas = Vector3.positiveInfinity;
            if (!rigPG2 || moto == null || pelvis == null) return false;
            if (mapaBancoTipo != moto.tipoModelo)
            {
                mapaBancoTipo = moto.tipoModelo;
                mapaBanco = BancosMedidos.De(moto.tipoModelo);
            }
            if (mapaBanco == null) return false;
            if (ossosApoio == null)
            {
                var nomes = BancosMedidos.OssosApoio;
                ossosApoio = new Transform[nomes.Length];
                matrizApoio = new Matrix4x4[nomes.Length];
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    for (int i = 0; i < nomes.Length; i++)
                        if (ossosApoio[i] == null && t.name == nomes[i]) ossosApoio[i] = t;
                for (int i = 0; i < nomes.Length; i++) if (ossosApoio[i] == null) { ossosApoio = new Transform[0]; break; }
            }
            if (ossosApoio.Length == 0) return false;
            Matrix4x4 paraChassi = pivot.worldToLocalMatrix;
            for (int i = 0; i < ossosApoio.Length; i++) matrizApoio[i] = paraChassi * ossosApoio[i].localToWorldMatrix;
            folgas = new Vector3(FolgaBanco(BancosMedidos.GluteoEsquerdo),
                                 FolgaBanco(BancosMedidos.GluteoDireito),
                                 FolgaBanco(BancosMedidos.ApoioQuadril));
            return float.IsFinite(folgas.x) || float.IsFinite(folgas.y) || float.IsFinite(folgas.z);
        }

        float FolgaBanco(BancosMedidos.Influencia[][] apoio)
        {
            float menor = float.PositiveInfinity;
            for (int i = 0; i < apoio.Length; i++)
            {
                var inf = apoio[i];
                Vector3 p = Vector3.zero;
                for (int k = 0; k < inf.Length; k++) p += inf[k].peso * matrizApoio[inf[k].osso].MultiplyPoint3x4(inf[k].local);
                float h = AlturaBanco(p.x, p.z);
                if (!float.IsNaN(h)) menor = Mathf.Min(menor, p.y - h);
            }
            return menor;
        }

        readonly List<(Vector3 p, float f)> amostrasGluteos = new(24);

        /// <summary>
        /// Centro do contato dos glúteos no referencial do chassi: média das amostras dos dois glúteos que ficam
        /// até 12 mm acima da amostra mais baixa em relação ao banco (as que de fato apoiam). folga = menor folga.
        /// Usa as matrizes da última chamada de MedirApoioBanco.
        /// </summary>
        bool CentroGluteos(out Vector3 centro, out float folga)
        {
            centro = Vector3.zero;
            folga = float.PositiveInfinity;
            if (!MedirApoioBanco(out _)) return false;
            amostrasGluteos.Clear();
            for (int l = 0; l < 2; l++)
            {
                var lado = l == 0 ? BancosMedidos.GluteoEsquerdo : BancosMedidos.GluteoDireito;
                for (int i = 0; i < lado.Length; i++)
                {
                    var inf = lado[i];
                    Vector3 p = Vector3.zero;
                    for (int k = 0; k < inf.Length; k++) p += inf[k].peso * matrizApoio[inf[k].osso].MultiplyPoint3x4(inf[k].local);
                    float h = AlturaBanco(p.x, p.z);
                    float f = float.IsNaN(h) ? float.PositiveInfinity : p.y - h;
                    amostrasGluteos.Add((p, f));
                    folga = Mathf.Min(folga, f);
                }
            }
            if (amostrasGluteos.Count == 0) return false;
            int n = 0;
            foreach (var a in amostrasGluteos)
                if (!float.IsFinite(folga) || a.f <= folga + .012f) { centro += a.p; n++; }
            centro /= Mathf.Max(1, n);
            return true;
        }

#if UNITY_EDITOR
        public bool CentroGluteosEditor(out Vector3 centro, out float folga) => CentroGluteos(out centro, out folga);

        /// <summary>Amostra mais baixa (em relação ao banco) de cada grupo: 0 glúteo E, 1 glúteo D, 2 contorno.</summary>
        public bool AmostraCriticaEditor(int grupo, out Vector3 ponto, out float folga)
        {
            ponto = Vector3.zero; folga = float.PositiveInfinity;
            if (!MedirApoioBanco(out _)) return false;
            var apoio = grupo == 0 ? BancosMedidos.GluteoEsquerdo : grupo == 1 ? BancosMedidos.GluteoDireito : BancosMedidos.ApoioQuadril;
            for (int i = 0; i < apoio.Length; i++)
            {
                var inf = apoio[i];
                Vector3 p = Vector3.zero;
                for (int k = 0; k < inf.Length; k++) p += inf[k].peso * matrizApoio[inf[k].osso].MultiplyPoint3x4(inf[k].local);
                float h = AlturaBanco(p.x, p.z);
                if (float.IsNaN(h) || p.y - h >= folga) continue;
                folga = p.y - h; ponto = p;
            }
            return float.IsFinite(folga);
        }
#endif

        // ------------------------------------------------------------------ ficha ergonômica da moto
        /// <summary>Ficha da moto do piloto (só no rig MotocaLoko). Null mantém a calibração antiga.</summary>
        FichaErgonomica FichaPiloto => rigPG2 && moto != null && pillionHost == null
            ? (ergonomiaPiloto != null ? ergonomiaPiloto.Ficha : null) ?? ErgonomiaFichas.De(moto.tipoModelo) : null;

        // Abdução das coxas (m de joelho para fora) que a coxa precisou para contornar a borda do banco.
        float aberturaAssento;
        // Avanço medido do quadril no banco (m, frente = +), somado ao ponto de assento desta moto.
        float encaixeLongitudinal;
        MotoController motoEncaixe;

        /// <summary>Ângulo do tronco (quadril → base do pescoço) a partir do "para cima" do chassi, graus (+ = para a frente).</summary>
        float AnguloTronco()
        {
            Vector3 d = pivot.InverseTransformDirection((neck != null ? neck : head).position - pelvis.position);
            return Mathf.Atan2(d.z, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>Quanto (m) o pulso mais afastado fica além do braço esticado até o alvo na manopla.</summary>
        float FaltaAlcancePulso()
        {
            float bracoL = Vector3.Distance(upL.position, loL.position) + Vector3.Distance(loL.position, handL.position);
            float bracoR = Vector3.Distance(upR.position, loR.position) + Vector3.Distance(loR.position, handR.position);
            float l = Vector3.Distance(upL.position, AlvoMaoGuidao(gripL, -1f, handLenL).pulso) - bracoL;
            float r = Vector3.Distance(upR.position, AlvoMaoGuidao(gripR, 1f, handLenR).pulso) - bracoR;
            return Mathf.Max(l, r);
        }

        // ------------------------------------------------------------------ forma "sentado" das nádegas
        // A malha vem com as nádegas na forma de pé: sentado, a dobra glútea encostava no banco e o resto do fundo da
        // calça ficava 7–10 cm no ar. O blendshape KxSentado (gerado por KxProporcaoMotocaLoko) achata o fundo das
        // nádegas até o plano da dobra, como o tecido mole sentado. Montado/garupa = 100; a pé e na queda = 0.
        SkinnedMeshRenderer peleSentado;
        int formaSentado = -2;
        float pesoSentado;

        void AtualizarFormaSentado()
        {
            if (formaSentado == -2)
            {
                formaSentado = -1;
                if (rigPG2 && model != null)
                    foreach (var pele in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        int indice = pele.sharedMesh != null ? pele.sharedMesh.GetBlendShapeIndex("KxSentado") : -1;
                        if (indice < 0) continue;
                        peleSentado = pele;
                        formaSentado = indice;
                        break;
                    }
            }
            if (formaSentado < 0 || peleSentado == null) return;
            bool montado = pillionHost != null || state == State.Riding;
            float alvo = montado ? 1f
                : state == State.Mounting || state == State.Dismounting ? Mathf.Clamp01(1f - tl) : 0f;
            pesoSentado = montado ? 1f : Mathf.MoveTowards(pesoSentado, alvo, Time.deltaTime * 4f);
            peleSentado.SetBlendShapeWeight(formaSentado, pesoSentado * 100f);
        }

        /// <summary>Flexão (graus, 0 = reto) que o cotovelo mais dobrado terá para o pulso chegar ao alvo na manopla.</summary>
        float CotoveloPrevisto()
        {
            float Lado(Transform up, Transform lo, Transform mao, Transform grip, float lado, float comprimentoMao)
            {
                float a = Vector3.Distance(up.position, lo.position), b = Vector3.Distance(lo.position, mao.position);
                float d = Mathf.Clamp(Vector3.Distance(up.position, AlvoMaoGuidao(grip, lado, comprimentoMao).pulso),
                    Mathf.Abs(a - b) + 1e-4f, a + b);
                return Mathf.Acos(Mathf.Clamp((d * d - a * a - b * b) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            }
            return Mathf.Max(Lado(upL, loL, handL, gripL, -1f, handLenL), Lado(upR, loR, handR, gripR, 1f, handLenR));
        }

        float FaltaAlcanceLado(bool direita)
        {
            Transform up = direita ? upR : upL, lo = direita ? loR : loL, mao = direita ? handR : handL;
            float braco = Vector3.Distance(up.position, lo.position) + Vector3.Distance(lo.position, mao.position);
            var alvo = AlvoMaoGuidao(direita ? gripR : gripL, direita ? 1f : -1f, direita ? handLenR : handLenL).pulso;
            return Vector3.Distance(up.position, alvo) - braco;
        }

        /// <summary>
        /// Guidão esterçado (batente): a manopla de um lado vai para longe. A coluna gira para esse lado
        /// (até 24°, em passos de 3°) e a clavícula desse lado avança, antes de a mão soltar da manopla.
        /// </summary>
        void GirarTroncoParaManopla(Vector3 up)
        {
            float giro = 0f;
            for (int i = 0; i < 8; i++)
            {
                float l = FaltaAlcanceLado(false), r = FaltaAlcanceLado(true);
                float pior = Mathf.Max(l, r);
                if (pior < .03f) break;
                var clav = r > l ? clavR : clavL;
                if (clav != null) Ombro(clav, r > l ? upR : upL, r > l ? gripR.position : gripL.position);
                float melhorPasso = 0f, melhor = Mathf.Max(FaltaAlcanceLado(false), FaltaAlcanceLado(true));
                for (int sentido = 1; sentido >= -1; sentido -= 2)
                {
                    float passo = sentido * 3f;
                    if (Mathf.Abs(giro + passo) > 24f) continue;
                    Rot(spine1, passo * .6f, up); Rot(spine2 != null ? spine2 : spine1, passo * .4f, up);
                    float m = Mathf.Max(FaltaAlcanceLado(false), FaltaAlcanceLado(true));
                    Rot(spine2 != null ? spine2 : spine1, -passo * .4f, up); Rot(spine1, -passo * .6f, up);
                    if (m < melhor - .002f) { melhor = m; melhorPasso = passo; }
                }
                if (melhorPasso == 0f) continue;
                Rot(spine1, melhorPasso * .6f, up); Rot(spine2 != null ? spine2 : spine1, melhorPasso * .4f, up);
                giro += melhorPasso;
            }
        }

        /// <summary>Primeira passada das pernas até as pedaleiras: deixa a pele das coxas onde ela vai ficar.</summary>
        void PernasNasPedaleiras()
        {
            AlvoPe(moto, false, -1f, out var preL, out _);
            AlvoPe(moto, false, 1f, out var preR, out _);
            TwoBone(thighL, calfL, footL, preL, JoelhoMontado(moto, false, -1f));
            TwoBone(thighR, calfR, footR, preR, JoelhoMontado(moto, false, 1f));
        }

        /// <summary>Knee hint da ficha (joelho no tanque); sem ficha, o contato antigo do EncaixePilotoMotocaLoko.</summary>
        float JoelhoLateralPiloto(MotoController m)
        {
            var ficha = m == moto ? FichaPiloto : null;
            return ficha != null && ficha.joelhoLateral > 0f ? ficha.joelhoLateral : EncaixePilotoMotocaLoko(m).z;
        }

        /// <summary>Z (chassi) do assento da ficha: o Seat Anchor da moto, ou o alvo calculado do mapa do banco.</summary>
        bool AlvoAssento(out float z)
        {
            var ancora = ergonomiaPiloto != null ? ergonomiaPiloto.AncoraAssento : null;
            if (ancora != null) { z = pivot.InverseTransformPoint(ancora.position).z; return true; }
            return ErgonomiaFichas.AlvoGluteos(moto.tipoModelo, out z);
        }

        /// <summary>
        /// Leva o centro do contato dos glúteos ao Seat Anchor da ficha (bolso do piloto, à frente da rampa do
        /// garupa), deslocando o corpo para a frente/trás no chassi com os pés presos nos apoios. O
        /// deslocamentoDinamico é a parte do quadril vinda do molejo/comando de corpo/grau; ela continua valendo,
        /// limitada a -6/+5 cm. A parte estática vai para encaixeLongitudinal (integrar = true), então HipPoint
        /// (tronco, joelhos, pé no chão, transições) já parte do quadril assentado nos quadros seguintes.
        /// Devolve true se moveu o corpo.
        /// </summary>
        bool AncorarGluteos(float deslocamentoDinamico, bool integrar)
        {
            if (FichaPiloto == null) return false;
            if (motoEncaixe != moto) { motoEncaixe = moto; encaixeLongitudinal = 0f; }
            if (!AlvoAssento(out float alvo) || !CentroGluteos(out var centro, out _)) return false;
            float dinamico = Mathf.Clamp(deslocamentoDinamico, -.06f, .05f);
            float erro = Mathf.Clamp(alvo + dinamico - centro.z, -.20f, .20f);
            if (integrar)
            {
                // Integra por tempo (constante de 0,1 s), não 60 % do erro por quadro: o ganho alto por quadro
                // entrava em ciclo com a báscula da pelve e dependia do FPS.
                float ganho = 1f - Mathf.Exp(-Mathf.Max(0f, Time.deltaTime) / .1f);
                encaixeLongitudinal = Mathf.Clamp(encaixeLongitudinal + ganho * (erro - (dinamico - deslocamentoDinamico)), -.30f, .30f);
            }
            if (Mathf.Abs(erro) < .001f) return false;
            Vector3 passo = pivot.forward * erro;
            Vector3 peL = footL.position, peR = footR.position;
            Vector3 joL = calfL.position + passo, joR = calfR.position + passo;
            Quaternion rotL = footL.rotation, rotR = footR.rotation;
            model.position += passo;
            TwoBone(thighL, calfL, footL, peL, joL);
            TwoBone(thighR, calfR, footR, peR, joR);
            footL.rotation = rotL;
            footR.rotation = rotR;
            return true;
        }

        /// <summary>
        /// Com a ficha da moto: se o apoio ficou na face interna das coxas e os glúteos flutuam acima do banco
        /// (pernas quase esticadas até a pedaleira/plataforma), desce o corpo refazendo as pernas a cada passo:
        /// o joelho dobra, a coxa deita e sai de cima do banco. Se a coxa ainda apoia, bascula a pelve para trás
        /// (retroversão, até 15°). É assim que o piloto senta no bolso e não fica "em pé" sobre as coxas.
        /// </summary>
        void BasculaPelveNoBanco(float folgaExtra, Vector3 right)
        {
            // Piloto remoto longe da câmera: o ajuste fino do assento não aparece; poupa o custo (iOS).
            if (FichaPiloto == null || ReduzirDetalheDosDedos()) { aberturaAssento = 0f; basculaPelve = 0f; return; }
            float dt = Mathf.Max(0f, Time.deltaTime);
            float compressao = CompressaoContorno + .002f;
            // A pose é refeita do zero a cada quadro. Abdução e báscula partem do quadro anterior e aliviam POR
            // SEGUNDO: antes a abdução caía 2 mm por quadro e a báscula voltava a zero, e a busca em degraus de 2,5°
            // alternava entre "abre a coxa" e "bascula a pelve" — o quadril pulava 3–4 cm para trás num quadro e
            // voltava no seguinte (o piloto "resetando" na curva).
            aberturaAssento = Mathf.Max(0f, aberturaAssento - .03f * dt);
            if (aberturaAssento > 0f) PernasNasPedaleiras();
            float anterior = basculaPelve;
            float basculado = Mathf.MoveTowards(basculaPelve, 0f, 6f * dt);
            if (basculado < 0f)
            {
                Rot(pelvis, basculado, right);
                PernasNasPedaleiras();
                float c = AssentoNoBanco(folgaExtra);
                if (c != 0f) model.position += pivot.up * c;
            }
            BuscarApoioGluteos(folgaExtra, right, compressao, ref basculado);
            // A busca anda em degraus de 2,5°; o corpo acompanha no máximo a 25°/s.
            float aplicado = Mathf.MoveTowards(anterior, basculado, 25f * dt);
            if (Mathf.Abs(aplicado - basculado) > .01f)
            {
                Rot(pelvis, aplicado - basculado, right);
                PernasNasPedaleiras();
                float c = AssentoNoBanco(folgaExtra);
                if (c != 0f) model.position += pivot.up * c;
            }
            basculaPelve = aplicado;
        }

        float basculaPelve;   // retroversão da pelve no banco (graus, ≤ 0), mantida entre quadros

        void BuscarApoioGluteos(float folgaExtra, Vector3 right, float compressao, ref float basculado)
        {
            for (int passo = 0; passo < 14; passo++)
            {
                if (!MedirApoioBanco(out var folgas)) return;
                float gluteos = Mathf.Min(folgas.x, folgas.y);
                if (!float.IsFinite(gluteos) || gluteos <= folgaExtra + .003f) return;
                // 1) desce até 2 cm e refaz as pernas; aceita se a coxa não afundar além da compressão do contorno
                float desce = Mathf.Min(gluteos - folgaExtra - .002f, .02f);
                Vector3 antes = model.position;
                model.position -= pivot.up * desce;
                PernasNasPedaleiras();
                if (MedirApoioBanco(out var depois) && !(depois.z < -compressao)) continue;
                model.position = antes;
                // 2) a face interna da coxa segura: abre as coxas no quadril (abdução ~2–4°: joelho até 2,5 cm para fora)
                if (aberturaAssento < .025f)
                {
                    aberturaAssento = Mathf.Min(.025f, aberturaAssento + .0063f);
                    PernasNasPedaleiras();
                    continue;
                }
                PernasNasPedaleiras();
                // 3) ainda segura: bascula a pelve para trás e assenta de novo
                if (basculado <= -15f) return;
                Rot(pelvis, -2.5f, right);
                basculado -= 2.5f;
                PernasNasPedaleiras();
                float correcao = AssentoNoBanco(folgaExtra);
                if (correcao != 0f) model.position += pivot.up * correcao;
            }
        }

        void ReassentarPiloto(float folga)
        {
            if (!rigPG2) return;
            Vector3 peL = footL.position, peR = footR.position;
            Vector3 joL = calfL.position, joR = calfR.position;
            Quaternion rotL = footL.rotation, rotR = footR.rotation;
            float total = 0f;
            for (int i = 0; i < 3; i++)
            {
                float correcao = Mathf.Clamp(total + AssentoNoBanco(folga), -.10f, .13f) - total;
                if (Mathf.Abs(correcao) <= .0005f) break;
                total += correcao;
                model.position += pivot.up * correcao;
                TwoBone(thighL, calfL, footL, peL, joL);
                TwoBone(thighR, calfR, footR, peR, joR);
                footL.rotation = rotL;
                footR.rotation = rotR;
            }
        }

        // Quanto o pé do piloto escorrega para fora ao longo da pedaleira (metros), medido na matriz: nas pedaleiras
        // recuadas o lado de dentro do calçado e a panturrilha entravam 1-2,5 cm no suporte/protetor de calcanhar.
        // As pedaleiras têm 10-12 cm; o pé continua apoiado com a bola do pé sobre elas.
        float DeslizePePilotoMotocaLoko(MotoController motoDoBanco)
        {
            if (!rigPG2 || motoDoBanco == null) return 0f;
            return motoDoBanco.tipoModelo switch { 4 => .027f, 5 => .023f, 6 => .046f, 8 => .015f, _ => 0f };   // Streetfighter: .045 tirava a sola da ponta da barra
        }

        // Quanto a pedaleira fica atrás da bola do pé, no arco (metros). Na Streetfighter e na Brutale, com a bola do
        // pé na pedaleira a panturrilha ficava sobre o suporte da pedaleira do garupa e o protetor de calcanhar.
        float ArcoPePilotoMotocaLoko(MotoController motoDoBanco)
        {
            if (!rigPG2 || motoDoBanco == null) return 0f;
            return motoDoBanco.tipoModelo switch { 6 => .03f, 8 => .04f, _ => 0f };
        }

        // Graus que o calçado gira em volta da bola do pé (sobre a pedaleira) levando o calcanhar para fora,
        // para a panturrilha não entrar no protetor de calcanhar das pedaleiras recuadas.
        float GiroCalcanharPilotoMotocaLoko(MotoController motoDoBanco, float lado)
        {
            if (!rigPG2 || motoDoBanco == null) return 0f;
            return motoDoBanco.tipoModelo switch { 4 when lado > 0f => 8f, 6 or 8 => 9f, _ => 0f };
        }

        /// <summary>
        /// Polo do joelho do piloto para a perna dobrar para a frente e encostar o joelho no tanque, sem abrir
        /// para fora nem atravessar a carenagem. O joelho fica num círculo em volta do eixo quadril-tornozelo;
        /// escolhe o ponto mais à frente desse círculo cuja distância lateral não fica abaixo do contato medido.
        /// </summary>
        Vector3 PoloJoelhoNoTanque(MotoController m, float lado, Transform thigh, Transform calf, Transform foot,
                                   Vector3 tornozelo, Vector3 poloPadrao)
        {
            float contato = JoelhoLateralPiloto(m);
            if (contato <= 0f) return poloPadrao;
            var raiz = m.leanPivot;
            Vector3 H = thigh.position;
            float l1 = Vector3.Distance(H, calf.position), l2 = Vector3.Distance(calf.position, foot.position);
            Vector3 toT = tornozelo - H;
            if (toT.sqrMagnitude < 1e-6f) return poloPadrao;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(l1 - l2) + .001f, l1 + l2 - .001f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 C = H + dir * (cosA * l1);
            float r = Mathf.Sqrt(1f - cosA * cosA) * l1;
            Vector3 f = Vector3.ProjectOnPlane(raiz.forward, dir);
            if (r < .01f || f.sqrMagnitude < 1e-4f) return poloPadrao;
            f.Normalize();
            Vector3 lat = raiz.right * lado;
            Vector3 s = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(lat, dir), f).normalized;
            // abertura nas curvas e no grau continua valendo (o joelho de dentro sai do tanque)
            // no passeio o joelho só descola ~1 cm do tanque (antes abria ~6 cm e parecia perna aberta)
            float alvo = contato + .28f * Mathf.Max(0f, lado * kneeLean) + .16f * joelhoGrau + .012f * joelhoRelax
                + aberturaAssento + AberturaJoelhoCorporal(lado) + (lado < 0f && m == moto ? FichaPiloto?.joelhoAjusteEsquerdo ?? 0f : 0f);
            float lat0 = Vector3.Dot(C - raiz.position, lat);
            float fR = Vector3.Dot(f, lat), sR = Vector3.Dot(s, lat);
            float amp = r * Mathf.Sqrt(fR * fR + sR * sR);
            float theta = 0f;
            if (amp > 1e-4f)
            {
                float phi = Mathf.Atan2(sR, fR);
                theta = phi - Mathf.Acos(Mathf.Clamp((alvo - lat0) / amp, -1f, 1f));
            }
            // A varredura da calça contra as malhas de cada chassi determina a folga
            // no plano do joelho. O pé continua preso ao apoio durante a rotação.
            float folga = m.tipoModelo switch
            {
                0 or 3 => lado < 0f ? 12f : 6f,
                4 => lado < 0f ? 18f : 12f,
                5 => lado < 0f ? 12f : 6f,
                6 or 8 => 6f,
                7 => lado < 0f ? 18f : 12f,
                _ => 0f
            };
            theta = Mathf.Clamp(theta + folga * Mathf.Deg2Rad, -25f * Mathf.Deg2Rad, 85f * Mathf.Deg2Rad);
            return C + (f * Mathf.Cos(theta) + s * Mathf.Sin(theta)) * .5f;
        }

        MotoErgonomia ergonomiaPiloto, ergonomiaGarupa;
        ContatoErgonomico contatoManoplaL, contatoManoplaR;
        MotoController motoErgonomiaGarupa;
        int revisaoErgonomia = -1;
        Vector3 gripBaseL, gripBaseR;
        Vector3 eixoMedidoL, eixoMedidoR;
        float raioMedidoL, raioMedidoR;
        float apoioParado, pressaoPedal, posicaoCambio;
        Vector3 apoioParadoMundo, normalApoioParado;
        bool apoioParadoFixado;
        uint resetApoio;
        Camera cameraDoRig;
        int proximaConsultaCamera;
        bool longeDaCamera;
        [System.Serializable] sealed class Falanges
        {
            public float[] esquerda, direita;
        }
        static readonly Dictionary<string, Falanges> falangesPorRig = new Dictionary<string, Falanges>();
        Falanges falanges;
        readonly List<TorcaoRig> torcoes = new List<TorcaoRig>(4);

        readonly struct TorcaoRig
        {
            public readonly Transform auxiliar, origem, ponta;
            public readonly Vector3 referenciaOrigem, referenciaPonta;
            public readonly float peso, limite;

            public TorcaoRig(Transform auxiliar, Transform origem, Transform ponta, Vector3 referencia, float peso, float limite)
            {
                this.auxiliar = auxiliar;
                this.origem = origem;
                this.ponta = ponta;
                referenciaOrigem = origem.InverseTransformDirection(referencia);
                referenciaPonta = ponta.InverseTransformDirection(referencia);
                this.peso = peso;
                this.limite = limite;
            }

            public void Distribuir(float fracao = 1f)
            {
                Vector3 eixo = (ponta.position - origem.position).normalized;
                Vector3 antes = Vector3.ProjectOnPlane(origem.TransformDirection(referenciaOrigem), eixo);
                Vector3 depois = Vector3.ProjectOnPlane(ponta.TransformDirection(referenciaPonta), eixo);
                if (antes.sqrMagnitude < .001f || depois.sqrMagnitude < .001f) return;
                float angulo = Mathf.Clamp(Vector3.SignedAngle(antes, depois, eixo) * peso, -limite, limite) * fracao;
                Rot(auxiliar, angulo, eixo);
            }
        }

        void VincularTorcoes(Dictionary<string, Transform> mapa)
        {
            void Vincular(string nome, Transform origem, Transform ponta, Vector3 referencia, float peso, float limite)
            {
                if (mapa.TryGetValue(nome, out var osso) && osso.parent == origem && osso.childCount == 0)
                    torcoes.Add(new TorcaoRig(osso, origem, ponta, referencia, peso, limite));
            }
            Vincular("lowerarm_twist_01_l", loL, handL, handL.TransformDirection(palmLocalL), .48f, 32f);
            Vincular("lowerarm_twist_01_r", loR, handR, handR.TransformDirection(palmLocalR), .48f, 32f);
            Vincular("calf_twist_01_l", calfL, footL, pivot.right, .26f, 13f);
            Vincular("calf_twist_01_r", calfR, footR, pivot.right, .26f, 13f);
            if (rigPG2) membrosAPe = TorcaoMembro.Criar(n => mapa.TryGetValue(n, out var o) ? o : null, pivot.right);
        }

        // A pé, caindo, levantando, montando e descendo: regra completa nos 4 membros (RiderTorcoes.cs). Pilotando e de garupa
        // continua a regra antiga, com a qual as fichas de ergonomia (joelho no tanque, luva na manopla) foram medidas.
        List<TorcaoMembro> membrosAPe;
        float pesoTorcaoAPe;
        Vector3 frenteCanelaL, frenteCanelaR;

        void DistribuirTorcoes()
        {
            if (membrosAPe == null || membrosAPe.Count == 0)
            {
                // a pé, o rig antigo toca clipes no próprio esqueleto e não passa por aqui com os auxiliares no descanso
                if (!UsesAnim(state) && state != State.Thrown) foreach (var torcao in torcoes) torcao.Distribuir();
                return;
            }
            float alvo = state == State.Riding || pillionHost != null ? 0f
                : state == State.Mounting || state == State.Dismounting ? 1f - pilotandoAgora : 1f;
            pesoTorcaoAPe = Mathf.MoveTowards(pesoTorcaoAPe, alvo, Time.deltaTime / .25f);
            foreach (var membro in membrosAPe) membro.Aplicar(pesoTorcaoAPe);
            if (pesoTorcaoAPe < 1f) foreach (var torcao in torcoes) torcao.Distribuir(1f - pesoTorcaoAPe);
        }

        void CarregarFalanges(GameObject prefab)
        {
            string recurso = rigPG2 ? "Piloto/falanges_motoca" : "Piloto/falanges_mozo";
            if (prefab.name != "Mozo_x" && !rigPG2) return;
            if (!falangesPorRig.TryGetValue(recurso, out falanges))
            {
                var dados = Resources.Load<TextAsset>(recurso);
                falanges = dados != null ? JsonUtility.FromJson<Falanges>(dados.text) : null;
                falangesPorRig.Add(recurso, falanges);
            }
        }

        float ComprimentoPonta(bool direita, int dedo)
        {
            var medidas = direita ? falanges?.direita : falanges?.esquerda;
            return medidas != null && medidas.Length == 5 ? medidas[dedo] : .85f;
        }

#if UNITY_EDITOR
        [System.Serializable] sealed class OssoExportado
        {
            public string nome;
            public Vector3 posicao;
            public Quaternion delta;
        }
        [System.Serializable] sealed class PoseExportada { public OssoExportado[] ossos; }
        [System.Serializable] sealed class OssoNoChassi
        {
            public string nome;
            public int pai;
            public Vector3 posicao;
            public Quaternion rotacao;
        }

        [System.Serializable] sealed class PeleMotocaEditor
        {
            public OssoNoChassi[] ossos;
            public Vector3[] vertices;
            public int[] triangulos, indices;
            public float[] pesos;
        }

        OssoNoChassi OssoNoChassiEditor(Transform osso) => new OssoNoChassi
        {
            nome = osso.name,
            pai = bones.IndexOf(osso.parent),
            posicao = pivot.InverseTransformPoint(osso.position),
            rotacao = Quaternion.Inverse(pivot.rotation) * osso.rotation
        };

        public string PeleMotocaBlenderEditor()
        {
            if (!rigPG2) throw new System.InvalidOperationException("O rig ativo não é o MotocaLoko.");
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var malha = skin.sharedMesh;
            var pesos = malha.boneWeights;
            var referencia = Object.Instantiate(model.gameObject);
            var temporaria = new Mesh();
            try
            {
                referencia.transform.SetParent(pivot, false);
                referencia.transform.SetLocalPositionAndRotation(Vector3.zero, modelLocal0);
                var transforms = referencia.GetComponentsInChildren<Transform>(true);
                var pele = referencia.GetComponentInChildren<SkinnedMeshRenderer>();
                var dados = new PeleMotocaEditor
                {
                    ossos = new OssoNoChassi[bones.Count],
                    triangulos = malha.triangles,
                    indices = new int[pesos.Length * 4],
                    pesos = new float[pesos.Length * 4]
                };
                for (int i = 0; i < bones.Count; i++)
                    transforms[i + 1].SetLocalPositionAndRotation(restPos[i], rest[i]);
                for (int i = 0; i < bones.Count; i++)
                {
                    var osso = transforms[i + 1];
                    dados.ossos[i] = OssoNoChassiEditor(osso);
                    dados.ossos[i].pai = bones.IndexOf(bones[i].parent);
                }
                pele.BakeMesh(temporaria, false);
                dados.vertices = temporaria.vertices;
                var paraChassi = pivot.worldToLocalMatrix * Matrix4x4.TRS(
                    pele.transform.position, pele.transform.rotation, Vector3.one);
                for (int i = 0; i < dados.vertices.Length; i++)
                    dados.vertices[i] = paraChassi.MultiplyPoint3x4(dados.vertices[i]);
                var mapa = System.Array.ConvertAll(skin.bones, bones.IndexOf);
                for (int i = 0; i < pesos.Length; i++)
                {
                    int offset = i * 4;
                    BoneWeight w = pesos[i];
                    dados.indices[offset] = mapa[w.boneIndex0];
                    dados.indices[offset + 1] = mapa[w.boneIndex1];
                    dados.indices[offset + 2] = mapa[w.boneIndex2];
                    dados.indices[offset + 3] = mapa[w.boneIndex3];
                    dados.pesos[offset] = w.weight0;
                    dados.pesos[offset + 1] = w.weight1;
                    dados.pesos[offset + 2] = w.weight2;
                    dados.pesos[offset + 3] = w.weight3;
                }
                return JsonUtility.ToJson(dados);
            }
            finally
            {
                Object.Destroy(temporaria);
                Object.Destroy(referencia);
            }
        }

        [System.Serializable] sealed class RigNoChassiEditor { public OssoNoChassi[] ossos; }
        public string RigNoChassiBlenderEditor() => JsonUtility.ToJson(new RigNoChassiEditor
        {
            ossos = bones.ConvertAll(OssoNoChassiEditor).ToArray()
        });

        readonly List<Quaternion> descansoMundo = new List<Quaternion>();

        public string PoseBlenderEditor()
        {
            var pose = new PoseExportada { ossos = new OssoExportado[bones.Count] };
            for (int i = 0; i < bones.Count; i++)
                pose.ossos[i] = new OssoExportado { nome = bones[i].name, posicao = bones[i].position,
                    delta = bones[i].rotation * Quaternion.Inverse(descansoMundo[i]) };
            return JsonUtility.ToJson(pose);
        }

        readonly Vector3[] linhaManeteEditorL = new Vector3[3], linhaManeteEditorR = new Vector3[3];
        public Vector3[] LinhaManeteEditor(bool direita)
            => (Vector3[])(direita ? linhaManeteEditorR : linhaManeteEditorL).Clone();

        public void ManoplaEditor(out Vector3 centro, out Vector3 eixo, out float raio)
            => ManoplaEditor(true, out centro, out eixo, out raio);

        public void ManoplaEditor(bool direita, out Vector3 centro, out Vector3 eixo, out float raio)
        {
            var grip = direita ? gripR : gripL;
            var contato = direita ? contatoManoplaR : contatoManoplaL;
            float medido = direita ? raioMedidoR : raioMedidoL;
            if (contato != null || medido > 0f)
            {
                centro = grip.position;
                eixo = contato != null ? contato.transform.right : direita ? eixoMedidoR : eixoMedidoL;
                raio = contato != null ? contato.raio : medido;
                return;
            }
            eixo = grip.parent.TransformDirection(direita ? barAxisR : barAxisL).normalized;
            var barra = direita ? eixo : -eixo;
            var frente = Vector3.Cross(barra, pivot.up).normalized;
            var cima = Vector3.Cross(frente, barra).normalized;
            var ajuste = (direita ? moto.maos?.centroDir : moto.maos?.centroEsq) ?? Vector2.zero;
            centro = grip.position + frente * ajuste.x + cima * ajuste.y;
            raio = moto.maos?.raioManopla ?? .016f;
        }
#endif

        void AtualizarErgonomiaPiloto()
        {
            if (ergonomiaPiloto == null) ergonomiaPiloto = moto.GetComponent<MotoErgonomia>();
            if (ergonomiaPiloto == null || ergonomiaPiloto.Revisao == revisaoErgonomia) return;
            revisaoErgonomia = ergonomiaPiloto.Revisao;
            contatoManoplaL = ergonomiaPiloto.Marcador(TipoContatoErgonomico.ManoplaEsquerda);
            contatoManoplaR = ergonomiaPiloto.Marcador(TipoContatoErgonomico.ManoplaDireita);
        }

        void AtualizarAlvosGuidao()
        {
            AtualizarAlvoGuidao(false, gripL, gripBaseL, contatoManoplaL, out eixoMedidoL, out raioMedidoL);
            AtualizarAlvoGuidao(true, gripR, gripBaseR, contatoManoplaR, out eixoMedidoR, out raioMedidoR);
        }

        void AtualizarAlvoGuidao(bool direita, Transform grip, Vector3 posicaoBase, ContatoErgonomico contato,
            out Vector3 eixo, out float raio)
        {
            eixo = Vector3.zero;
            raio = 0f;
            if (contato != null)
            {
                grip.position = contato.transform.position;
                return;
            }
            var tipo = direita ? TipoContatoErgonomico.ManoplaDireita : TipoContatoErgonomico.ManoplaEsquerda;
            grip.localPosition = posicaoBase;
            if (ergonomiaPiloto == null) return;
            if (ergonomiaPiloto.ManoplaMedida(direita, grip.position, out var centro, out eixo, out raio))
                grip.position = centro;
            grip.localPosition += ergonomiaPiloto.Deslocamento(tipo);
        }

        MotoErgonomia ErgonomiaDe(MotoController m)
        {
            if (m == moto) return ergonomiaPiloto != null ? ergonomiaPiloto : ergonomiaPiloto = m.GetComponent<MotoErgonomia>();
            if (motoErgonomiaGarupa != m)
            {
                motoErgonomiaGarupa = m;
                ergonomiaGarupa = m.GetComponent<MotoErgonomia>();
            }
            return ergonomiaGarupa;
        }

        void AtualizarPedais()
        {
            float dt = Time.deltaTime;
            float freio = moto.Automatica ? 0f : moto.RearBrakeLever;
            if (!moto.Automatica && moto.Wheelie > 2f) freio = Mathf.Max(freio, moto.FrontBrake);
            pressaoPedal = Mathf.MoveTowards(pressaoPedal, freio, dt * 10f);
            posicaoCambio = Mathf.MoveTowards(posicaoCambio, moto.Automatica ? 0f : moto.SentidoCambioVisual, dt * 16f);
        }

        void SoltarApoioParado()
        {
            apoioParado = 0f;
            apoioParadoFixado = false;
        }

        bool ApoiarPeParado()
        {
            if (semApoioParado) return false;
            if (resetApoio != moto.ResetSequence)
            {
                apoioParadoFixado = false;
                apoioParado = 0f;
                resetApoio = moto.ResetSequence;
            }
            float velocidade = moto.SpeedKmh;
            bool podeApoiar = moto.Grounded && !moto.Crashed && Mathf.Abs(moto.Wheelie) < 4f
                && velocidade < (apoioParadoFixado ? 3.5f : 1.4f) && moto.Throttle < .19f;
            var chao = moto.transform;
            Vector3 busca = chao.TransformPoint(new Vector3(-Mathf.Max(.32f, moto.riderPeg.x + .12f), .6f, HipPoint.z + .12f));
            if (podeApoiar && !apoioParadoFixado && Physics.Raycast(busca, Vector3.down, out var hit,
                1.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .6f)
            {
                apoioParadoMundo = hit.point + hit.normal * .003f;
                normalApoioParado = hit.normal;
                apoioParadoFixado = true;
            }
            if (apoioParadoFixado && (Vector3.ProjectOnPlane(busca - apoioParadoMundo, Vector3.up).sqrMagnitude > .16f || !moto.Grounded))
                podeApoiar = false;
            if (!apoioParadoFixado && apoioParado <= 0f) return false;
            var fwd = Vector3.ProjectOnPlane(chao.forward - chao.right * .18f, normalApoioParado);
            var rotSolo = fwd.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(fwd, normalApoioParado) * Quaternion.Inverse(calcadoL.baseLocal)
                : footL.rotation;
            Vector3 peSolo = apoioParadoMundo - rotSolo * calcadoL.sola;
            float alcance = Vector3.Distance(thighL.position, calfL.position) + Vector3.Distance(calfL.position, footL.position);
            // A perna fica na pedaleira se a sola alcançar apenas o ar acima do asfalto.
            podeApoiar &= Vector3.Distance(thighL.position, peSolo) < alcance - .02f;
            apoioParado = Mathf.MoveTowards(apoioParado, podeApoiar && apoioParadoFixado ? 1f : 0f, Time.deltaTime * 4.8f);
            if (apoioParado <= 0f)
            {
                apoioParadoFixado = false;
                return false;
            }

            AlvoPe(moto, false, -1f, out var tornozelo, out var rotacao);
            float mistura = Smooth(apoioParado);
            var alvo = Vector3.Lerp(tornozelo, peSolo, mistura);
            alvo += Vector3.up * (.055f * Mathf.Sin(mistura * Mathf.PI));
            var joelho = JoelhoMontado(moto, false, -1f);
            // com o pé ainda perto da pedaleira o joelho é o mesmo de pilotar (trocar de uma vez dava um pulo de 13 cm)
            Vector3 poloTanque = JoelhoLateralPiloto(moto) > 0f ? PoloJoelhoNoTanque(moto, -1f, thighL, calfL, footL, alvo, joelho) : joelho;
            TwoBone(thighL, calfL, footL, alvo, Vector3.Lerp(poloTanque, joelho - pivot.right * .12f, mistura));
            footL.rotation = Quaternion.Slerp(rotacao, rotSolo, mistura);
            return true;
        }

        Vector3 JoelhoMontado(MotoController m, bool garupa, float lado)
        {
            var raiz = m.leanPivot;
            Vector3 assento = garupa ? m.GarupaHip : HipPoint;
            var tipo = (TipoContatoErgonomico)((int)TipoContatoErgonomico.PePilotoEsquerdo
                + (garupa ? 2 : 0) + (lado > 0f ? 1 : 0));
            Vector3 apoio = raiz.InverseTransformPoint(ErgonomiaDe(m)?.Ponto(tipo) ?? raiz.TransformPoint(ContatoPe(m, garupa, lado)));
            float abertura = garupa ? Mathf.Abs(m.Lean) * .0008f
                : .28f * Mathf.Max(0f, lado * kneeLean) + .16f * kneeOpen + aberturaAssento;
            var coxa = AnguloCorporal(MolejoCorporal.Regiao.Coxa);
            var joelho = AnguloCorporal(MolejoCorporal.Regiao.Joelho);
            abertura += AberturaJoelhoCorporal(lado);
            float frente = Mathf.Max(assento.z + .38f, apoio.z + .34f);
            frente += Mathf.Clamp((joelho.x + coxa.y) * .0035f, -.03f, .03f);
            return raiz.TransformPoint(new Vector3((Mathf.Max(.19f, Mathf.Abs(apoio.x) * .92f) + abertura) * lado,
                Mathf.Lerp(assento.y, apoio.y, .25f), frente));
        }

        float AberturaJoelhoCorporal(float lado)
        {
            Vector3 coxa = AnguloCorporal(MolejoCorporal.Regiao.Coxa);
            Vector3 joelho = AnguloCorporal(MolejoCorporal.Regiao.Joelho);
            return Mathf.Clamp((lado * joelho.z + coxa.x * .6f) * .003f, 0f, .028f);
        }

        bool ReduzirDetalheDosDedos()
        {
            if (!remote) return false;
            if (Time.frameCount >= proximaConsultaCamera)
            {
                if (cameraDoRig == null) cameraDoRig = Camera.main;
                float distancia = Application.isMobilePlatform ? 22f : 38f;
                longeDaCamera = cameraDoRig != null && (cameraDoRig.transform.position - model.position).sqrMagnitude
                    > distancia * distancia * (longeDaCamera ? .8f : 1f);
                proximaConsultaCamera = Time.frameCount + 12;
            }
            return longeDaCamera;
        }

        static void DobrarDedo(Transform[] chain, Vector3 palma, float k, float c0, float c1, float c2)
        {
            if (chain == null || chain[0] == null || chain[1] == null) return;
            Vector3 eixo = Vector3.Cross(chain[1].position - chain[0].position, palma).normalized;
            if (eixo.sqrMagnitude < 1e-6f) return;
            Rot(chain[0], c0 * k, eixo);
            Rot(chain[1], c1 * k, eixo);
            Rot(chain[2], c2 * k, eixo);
        }

        static void FecharBasePolegar(Transform[] polegar, Vector3 centro, Vector3 eixoManopla, float peso)
        {
            var basePolegar = polegar[0];
            if (basePolegar == null) return;
            var meio = polegar[1].position;
            var alvo = centro + Vector3.Project(meio - centro, eixoManopla);
            var giro = Quaternion.FromToRotation(meio - basePolegar.position, alvo - basePolegar.position);
            basePolegar.rotation = Quaternion.RotateTowards(Quaternion.identity, giro, 18f * peso) * basePolegar.rotation;
        }
    }
}
