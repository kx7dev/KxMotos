using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Contato de peças da moto com o chão: pedaleiras (cada lado por conta própria), rabeta, guidão e lateral na queda.
    /// Cada ponto sai da malha da peça montada. Só há contato quando um raio confirma o chão encostado nele; inclinação e grau
    /// servem apenas para não gastar raio à toa. Daqui saem as faíscas (ScrapeFx), o som e os metros de desgaste da rabeta.
    /// Vale para a moto local e para as remotas, que refazem tudo a partir da pose recebida.
    /// </summary>
    public sealed class MotoRaspagem : MonoBehaviour
    {
        public enum Peca { PedaleiraEsquerda, PedaleiraDireita, Rabeta, Guidao, Lateral }
        /// <summary>Última leitura de um ponto (testes e diagnóstico).</summary>
        public struct Leitura { public Peca peca; public bool tocando; public Vector3 contato, normal, ponta; public float separacao, velocidade, carga, metal, emissao, tempo; public int superficie; }

        // folga para começar e para largar o contato (histerese): sem piscar e sem segurar o efeito depois que a peça sai
        const float Toca = .014f, Solta = .026f, VelocidadeMinima = 1.2f, DobraMaxima = 62f;
        sealed class Ponto
        {
            public Peca peca; public int lado; public float metal; public readonly List<Vector3> pontas = new List<Vector3>();
            public bool tocando; public float tempo, dobra; public Leitura leitura; public Transform articulada; public Vector3 pivo; public MotoCorpo[] corpos;
        }
        struct MotoCorpo { public Transform t; public Vector3 pos; public Quaternion rot; }

        MotoController moto; readonly Ponto[] pontos = new Ponto[5]; Matrix4x4 anterior; bool temAnterior; uint reset; readonly List<Mesh> malhas = new List<Mesh>(); readonly List<GameObject> criados = new List<GameObject>();
        public Leitura Ler(Peca p) => pontos[(int)p] != null ? pontos[(int)p].leitura : default;
        public bool Raspando { get { foreach (var p in pontos) if (p != null && p.tocando) return true; return false; } }
        public float DobraDaPedaleira(bool direita) => pontos[direita ? 1 : 0]?.dobra ?? 0f;

        public void Configurar(MotoController m)
        {
            Limpar(); moto = m; temAnterior = false; reset = m.ResetSequence;
            pontos[0] = Pedaleira(-1); pontos[1] = Pedaleira(1); pontos[2] = new Ponto { peca = Peca.Rabeta };
            pontos[3] = new Ponto { peca = Peca.Guidao, metal = .55f }; pontos[4] = new Ponto { peca = Peca.Lateral, metal = .8f };
        }
        void Limpar() { foreach (var g in criados) if (g != null) Destroy(g); criados.Clear(); foreach (var m in malhas) if (m != null) Destroy(m); malhas.Clear(); }
        void OnDestroy() => Limpar();

        /// <summary>Pedaleira do piloto: ponta medida na malha e dobradiça no lado de dentro, como a peça real.</summary>
        Ponto Pedaleira(int lado)
        {
            var p = new Ponto { peca = lado < 0 ? Peca.PedaleiraEsquerda : Peca.PedaleiraDireita, lado = lado, metal = 1f }; var raiz = moto.leanPivot; var todos = new List<Vector3>(); var corpos = new List<MotoCorpo>();
            var partes = moto.GetComponent<MotoMontagem>()?.ComParte(lado < 0 ? "pedaleira_esq" : "pedaleira_dir");
            if (partes != null)
                foreach (var r in partes)
                {
                    var alvo = r; var M = raiz.worldToLocalMatrix * r.transform.localToWorldMatrix; Vector3[] v;
                    if (r is SkinnedMeshRenderer sk)
                    {
                        // presa ao quadro: vira malha comum para poder dobrar
                        v = MotoPecasSlots.PoseSkin(sk); var malha = Instantiate(sk.sharedMesh); malha.name = sk.sharedMesh.name + "_rigida"; malha.vertices = v; malha.boneWeights = System.Array.Empty<BoneWeight>(); malha.RecalculateNormals(); malha.RecalculateBounds(); malhas.Add(malha);
                        var g = new GameObject(r.name + "_dobravel"); g.layer = r.gameObject.layer; g.transform.SetParent(r.transform, false); g.AddComponent<MeshFilter>().sharedMesh = malha; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = r.sharedMaterials; mr.shadowCastingMode = r.shadowCastingMode; r.forceRenderingOff = true; alvo = mr; criados.Add(g);
                    }
                    else { var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue; v = mf.sharedMesh.vertices; }
                    foreach (var q in v) todos.Add(M.MultiplyPoint3x4(q));
                    corpos.Add(new MotoCorpo { t = alvo.transform, pos = alvo.transform.localPosition, rot = alvo.transform.localRotation });
                }
            if (todos.Count == 0) { p.pontas.Add(new Vector3(Mathf.Abs(moto.pegPoint.x) * lado, moto.pegPoint.y, moto.pegPoint.z)); return p; }
            var b = new Bounds(todos[0], Vector3.zero); foreach (var q in todos) b.Encapsulate(q);
            p.pivo = new Vector3(lado < 0 ? b.max.x : b.min.x, b.center.y, b.center.z); p.corpos = corpos.ToArray();
            // pontas que podem ser as primeiras a tocar, para várias inclinações e arfagens
            foreach (float incl in new[] { 34f, 42f, 50f, 58f, 70f, 84f })
                foreach (float arf in new[] { -8f, 0f, 10f, 30f })
                {
                    var cima = Quaternion.Inverse(Quaternion.Euler(-arf, 0f, -incl * lado)) * Vector3.up; float menor = float.MaxValue; Vector3 melhor = default;
                    foreach (var q in todos) { float h = Vector3.Dot(q, cima); if (h < menor) { menor = h; melhor = q; } }
                    if (!p.pontas.Exists(x => (x - melhor).sqrMagnitude < .000004f)) p.pontas.Add(melhor);
                }
            return p;
        }

        static bool Chao(Vector3 p, float acima, float abaixo, out RaycastHit hit) => Physics.Raycast(p + Vector3.up * acima, Vector3.down, out hit, acima + abaixo, ~(1 << 2), QueryTriggerInteraction.Ignore) && hit.normal.y > .35f;
        /// <summary>Quanto cada superfície arranca faísca do metal (asfalto seco = 1).</summary>
        public static float Faiscamento(int s) => s switch { SomSuperficie.Asfalto => 1f, SomSuperficie.Concreto => .95f, SomSuperficie.Calcada => .85f, SomSuperficie.Paralelepipedo => .9f, SomSuperficie.Metal => .75f, SomSuperficie.AsfaltoMolhado => .22f, SomSuperficie.Cascalho => .18f, _ => 0f };
        /// <summary>Quanto cada superfície come a peça.</summary>
        public static float Abrasao(int s) => s switch { SomSuperficie.Asfalto => 1f, SomSuperficie.Concreto => 1.1f, SomSuperficie.Calcada => 1f, SomSuperficie.Paralelepipedo => 1.15f, SomSuperficie.AsfaltoMolhado => .7f, SomSuperficie.Metal => .35f, SomSuperficie.Cascalho => .6f, SomSuperficie.Terra => .15f, SomSuperficie.Areia => .12f, _ => .05f };

        void Dobrar(Ponto p, float graus)
        {
            if (p.corpos == null) return; p.dobra = graus; var raiz = moto.leanPivot; var eixo = raiz.TransformDirection(Vector3.forward); var pivo = raiz.TransformPoint(p.pivo);
            foreach (var c in p.corpos) { if (c.t == null) continue; c.t.localPosition = c.pos; c.t.localRotation = c.rot; if (graus > .05f) c.t.RotateAround(pivo, eixo, graus * p.lado); }
        }
        Vector3 Girada(Ponto p, Vector3 q, float graus) => p.corpos == null || graus <= 0f ? q : p.pivo + Quaternion.AngleAxis(graus * p.lado, Vector3.forward) * (q - p.pivo);

        /// <summary>Chamado pelo MotoController logo depois de posar a moto no quadro.</summary>
        public void Atualizar(float dt)
        {
            if (moto == null || moto.leanPivot == null) return; var M = moto.leanPivot.localToWorldMatrix; if (dt <= 0f) return;
            // teletransporte, respawn ou troca: esquece a pose anterior e apaga o que estava no ar
            if (reset != moto.ResetSequence || temAnterior && ((Vector3)(M.GetColumn(3) - anterior.GetColumn(3))).magnitude > Mathf.Max(3f, moto.BodyVelocity.magnitude * dt * 4f + 2f)) { reset = moto.ResetSequence; Parar(); moto.scrapeFx?.Limpar(); }
            if (!temAnterior) { anterior = M; temAnterior = true; return; }
            if (moto.Guardada) { Parar(); return; }
            var cam = Camera.main; bool longe = moto.remote && cam != null && (cam.transform.position - moto.transform.position).sqrMagnitude > 70f * 70f; float incl = moto.Lean;
            for (int i = 0; i < 2; i++)
            {
                var p = pontos[i]; bool perto = !longe && (moto.Fallen ? Mathf.Sign(incl) == p.lado : incl * p.lado > 22f);
                if (!perto) { if (p.dobra > 0f) Dobrar(p, Mathf.MoveTowards(p.dobra, 0f, 420f * dt)); Largar(p); continue; }
                Raspar(p, M, dt);
            }
            var rab = pontos[2];
            if (!longe && moto.RabetaNoChao && moto.Rabeta != null) { rab.pontas.Clear(); rab.pontas.Add(moto.Rabeta.PontoApoio); rab.metal = moto.Rabeta.MetalNoApoio; Raspar(rab, M, dt); } else Largar(rab);
            for (int i = 3; i < 5; i++)
            {
                var p = pontos[i]; if (longe || !moto.Fallen) { Largar(p); continue; }
                float s = incl >= 0f ? 1f : -1f; var q = i == 3 ? moto.barEnd : moto.engineSide; p.pontas.Clear(); p.pontas.Add(new Vector3(Mathf.Abs(q.x) * s, q.y, q.z)); Raspar(p, M, dt);
            }
            anterior = M;
        }

        void Raspar(Ponto p, Matrix4x4 M, float dt)
        {
            // ponta mais baixa agora
            Vector3 local = p.pontas[0]; float menor = float.MaxValue; foreach (var q in p.pontas) { float y = M.MultiplyPoint3x4(q).y; if (y < menor) { menor = y; local = q; } }
            var ponta = M.MultiplyPoint3x4(local); var l = p.leitura; l.peca = p.peca; l.metal = p.metal; l.emissao = 0f; l.ponta = ponta;
            if (!Chao(ponta, .16f, .12f, out var hit)) { l.tocando = false; p.leitura = l; Dobrar(p, Mathf.MoveTowards(p.dobra, 0f, 420f * dt)); Largar(p); return; }
            float sep = Vector3.Dot(ponta - hit.point, hit.normal), afundou = Mathf.Max(0f, -sep);
            if (p.corpos != null)
            {
                // a pedaleira dobra na articulação até a ponta encostar no asfalto, sem atravessar
                float alvo = 0f; if (sep < 0f) { float a = 0f, b = DobraMaxima; for (int i = 0; i < 9; i++) { float m = (a + b) * .5f, s = float.MaxValue; foreach (var q in p.pontas) s = Mathf.Min(s, Vector3.Dot(M.MultiplyPoint3x4(Girada(p, q, m)) - hit.point, hit.normal)); if (s < 0f) a = m; else b = m; } alvo = b; }
                Dobrar(p, alvo > p.dobra ? alvo : Mathf.MoveTowards(p.dobra, alvo, 420f * dt));
                float menorS = float.MaxValue; foreach (var q in p.pontas) { var w = M.MultiplyPoint3x4(Girada(p, q, p.dobra)); float s = Vector3.Dot(w - hit.point, hit.normal); if (s < menorS) { menorS = s; ponta = w; local = q; } } sep = menorS;
            }
            bool toca = sep <= (p.tocando ? Solta : Toca) && sep > -.12f; l.separacao = sep; l.normal = hit.normal; l.ponta = ponta;
            if (!toca) { l.tocando = false; p.leitura = l; Largar(p); return; }
            // velocidade do próprio ponto (inclui guinada, inclinação e grau), sem a parte que entra no chão
            var antes = anterior.MultiplyPoint3x4(local); var agora = M.MultiplyPoint3x4(local); var vel = (agora - antes) / dt; var v = Vector3.ProjectOnPlane(vel, hit.normal); var corpo = Vector3.ProjectOnPlane(moto.BodyVelocity, hit.normal);
            if (moto.remote || (v - corpo).sqrMagnitude > 36f) v = corpo; float vt = v.magnitude;   // pose remota chega em passos: usa a velocidade da rede
            p.tempo = p.tocando ? p.tempo + dt : 0f; p.tocando = true; int sup = SomSuperficie.Classificar(hit.collider);
            if (EscapeAmbiente.Chuva > .3f && sup == SomSuperficie.Asfalto) sup = SomSuperficie.AsfaltoMolhado;
            float bate = Mathf.Clamp01(-Vector3.Dot(vel, hit.normal) / 3f), carga = p.peca == Peca.Rabeta ? Mathf.Clamp01(.42f + .30f * moto.Throttle + .4f * bate) : p.peca == Peca.Guidao || p.peca == Peca.Lateral ? .7f : Mathf.Clamp01(.28f + afundou / .035f * .6f + .3f * bate);
            l.tocando = true; l.contato = ponta - hit.normal * sep; l.velocidade = vt; l.carga = carga; l.superficie = sup; l.tempo = p.tempo;
            if (vt > VelocidadeMinima) l.emissao = moto.scrapeFx != null ? moto.scrapeFx.Contato(l.contato, hit.normal, v, carga, p.metal, Faiscamento(sup), Abrasao(sup), p.tempo) : 0f;
            if (p.peca == Peca.Rabeta && !moto.remote && vt > VelocidadeMinima) moto.Rabeta.Raspou(vt * dt, carga, Abrasao(sup));
            p.leitura = l;
        }
        static void Largar(Ponto p) { if (!p.tocando && !p.leitura.tocando) return; p.tocando = false; p.tempo = 0f; p.leitura.tocando = false; p.leitura.emissao = 0f; }
        public void Parar() { temAnterior = false; foreach (var p in pontos) if (p != null) { Largar(p); if (p.corpos != null) Dobrar(p, 0f); } }
        void OnDisable() => Parar();
    }
}
