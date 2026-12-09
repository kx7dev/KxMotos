using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Locais marcados à mão nos mapas importados, com os códigos do botão LOCAL (HudCodigo.cs):
    /// X Y Z = posição no mundo, R = rumo em graus (0 = norte/+Z, 90 = leste/+X).
    /// Bairro KX (pg2): oficina de moto e remap de moto funcionando; oficina e remap de carro só reservados
    /// (os carros ainda não existem: o painel mostra "EM BREVE").
    /// Garagens (pg2): o ícone fica no ponto marcado e a moto puxada nasce no ponto "Nasce/Spawna aqui", virada para o
    /// rumo dele (o jogador mandou os dois códigos de cada garagem). Guardar a moto: trazer até o ícone.
    /// Cada ponto recebe um ícone compacto; o nome aparece no serviço próximo.
    /// Os marcadores do mapa agrupam baias e bombas. Os indicativos não têm colisão.
    /// </summary>
    public static class LocaisMapa
    {
        struct Ponto
        {
            public Locais.Tipo tipo;
            public float x, y, z, r;
            public string nome;
            public Vector3? nasce; public float rNasce;   // garagem: onde a moto aparece e para onde ela fica virada
            public Ponto(Locais.Tipo t, float x, float y, float z, float r, string nome)
            { tipo = t; this.x = x; this.y = y; this.z = z; this.r = r; this.nome = nome; nasce = null; rNasce = r; }
            public Ponto(string nome, float x, float y, float z, float r, float nx, float ny, float nz, float nr)
            { tipo = Locais.Tipo.Garagem; this.x = x; this.y = y; this.z = z; this.r = r; this.nome = nome; nasce = new Vector3(nx, ny, nz); rNasce = nr; }
        }

        // códigos mandados pelo jogador (botão LOCAL)
        static readonly Ponto[] BairroKX =
        {
            new Ponto(Locais.Tipo.Oficina,      107.2f, 13.1f, 390.0f, 272f, "Oficina de Motos KX"),
            new Ponto(Locais.Tipo.Remap,         92.7f, 13.0f, 375.7f, 359f, "KX Tune · Remap de Motos"),
            new Ponto(Locais.Tipo.OficinaCarro, 105.3f, 12.7f, 382.5f, 272f, "Oficina de Carros"),
            new Ponto(Locais.Tipo.RemapCarro,   105.2f, 12.7f, 374.8f, 270f, "Remap de Carros"),
            new Ponto(Locais.Tipo.Posto, -113.9f, -2.5f, 446.8f, 117f, "Bomba 1"),
            new Ponto(Locais.Tipo.Posto, -118.3f, -2.5f, 443.5f, 108f, "Bomba 2"),
            new Ponto(Locais.Tipo.Posto, -113.2f, -2.5f, 458.6f, 301f, "Bomba 3"),
            new Ponto(Locais.Tipo.Posto, -117.6f, -2.5f, 455.2f, 294f, "Bomba 4"),
            // garagens: ícone (X Y Z R) e onde a moto nasce (X Y Z R)
            new Ponto("Garagem KX",        204.3f, 12.7f, 366.3f, 165f,   204.5f, 12.6f, 361.9f, 252f),
            new Ponto("Garagem do Posto",  -99.4f, -2.7f, 436.1f, 259f,  -103.1f, -2.7f, 435.2f, 256f),
            new Ponto("Garagem Leste",     354.2f,  3.2f, 478.0f, 164f,   354.8f,  3.2f, 473.1f, 173f),
            // teste da favela Mineradora (temporário): na porta da favela, no anel viário leste
            new Ponto("Garagem Favela (teste)", 322.0f, -2.8f, -193.0f, 90f,  345.0f, -2.7f, -200.0f, 90f),
        };

        const float RaioPonto = 4.5f;   // os pontos ficam a ~8 m uns dos outros: o aviso só aparece bem em cima

        /// <summary>Cor de cada tipo de local (seta, anel, minimapa e painel usam a mesma).</summary>
        public static Color CorDe(Locais.Tipo t)
        {
            switch (t)
            {
                case Locais.Tipo.Garagem: return new Color(0.1f, 0.45f, 1f);
                case Locais.Tipo.Oficina: return new Color(1f, 0.5f, 0.08f);
                case Locais.Tipo.Remap: return new Color(0.72f, 0.32f, 1f);
                case Locais.Tipo.Posto: return new Color(0.2f, 0.85f, 0.58f);
                default: return new Color(0.15f, 0.85f, 0.75f);   // carros (em breve)
            }
        }

        /// <summary>Chamado pelo KxMapas.Montar logo depois de limpar os locais (antes da cena do mapa chegar).</summary>
        public static void Montar(string mapa)
        {
            if (mapa != KxMapas.ProjetoGrau2) return;
            var raiz = new GameObject("LocaisDoMapa").transform;
            for (int i = 0; i < BairroKX.Length; i++)
            {
                var p = BairroKX[i];
                var pos = new Vector3(p.x, p.y, p.z);
                var nasce = p.nasce ?? pos;
                var l = new Locais.Local
                {
                    tipo = p.tipo,
                    nome = p.nome,
                    centro = pos, porta = pos, saida = nasce, dentro = nasce,
                    yaw = p.nasce.HasValue ? p.rNasce : p.r,
                    raio = p.tipo == Locais.Tipo.Posto ? 3.6f : RaioPonto,
                    noMapa = p.tipo == Locais.Tipo.Oficina || p.tipo == Locais.Tipo.Garagem || (p.tipo == Locais.Tipo.Posto && p.nome == "Bomba 1"),
                    marcadorMapa = p.tipo == Locais.Tipo.Posto ? new Vector3(-115.75f, -2.5f, 451f) : (Vector3?)null,
                };
                Locais.Todos.Add(l);
                var seta = SetaLocal.Criar(raiz, l, i * 1.3f);
                // o ícone fica virado para o rumo do próprio ícone (a moto nasce no rumo do ponto de nascer)
                seta.transform.rotation = Quaternion.Euler(0f, p.r, 0f);
            }
        }
    }

    /// <summary>Indicativo de serviço compacto: ícone de biblioteca e identificação só no ponto próximo.</summary>
    public class SetaLocal : MonoBehaviour
    {
        CanvasGroup grupo, legenda;
        Transform placa;
        Locais.Local local;
        static Font texto, icones;
        public static char Icone(Locais.Tipo t) => t == Locais.Tipo.Posto ? '\ue546' : t == Locais.Tipo.Garagem ? '\ue88a'
            : t == Locais.Tipo.Remap || t == Locais.Tipo.RemapCarro ? '\ue429' : '\ue869';
        public static SetaLocal Criar(Transform pai, Locais.Local l, float fase)
        {
            var g = new GameObject("Indicativo · " + l.nome); g.transform.SetParent(pai, false);
            g.transform.SetPositionAndRotation(l.centro, Quaternion.Euler(0f, l.yaw, 0f));
            var s = g.AddComponent<SetaLocal>(); s.local = l;
            texto = texto ?? Resources.Load<Font>("Fonts/Rajdhani-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            icones = icones ?? Resources.Load<Font>("Fonts/MaterialIcons-Regular");
            var p = new GameObject("Serviço", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var rt = (RectTransform)p.transform; rt.SetParent(g.transform, false);
            rt.localPosition = Vector3.up * (l.tipo == Locais.Tipo.Posto ? 2.1f : 2.65f);
            rt.localScale = Vector3.one * 0.0045f; rt.sizeDelta = new Vector2(280f, 170f);
            p.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; s.grupo = p.GetComponent<CanvasGroup>();
            s.grupo.blocksRaycasts = false; s.placa = rt;
            Color cor = LocaisMapa.CorDe(l.tipo);
            Retangulo(rt, new Vector2(0f, 22f), new Vector2(116f, 116f), new Color(0.025f, 0.035f, 0.05f, 0.96f));
            Retangulo(rt, new Vector2(0f, -34f), new Vector2(116f, 3f), cor);
            Linha(rt, Icone(l.tipo).ToString(), icones, 74, new Vector2(0f, 24f), cor, new Vector2(112f, 100f));
            var label = new GameObject("Nome próximo", typeof(RectTransform), typeof(CanvasGroup));
            var lr = (RectTransform)label.transform; lr.SetParent(rt, false); lr.sizeDelta = new Vector2(300f, 70f);
            lr.anchoredPosition = new Vector2(0f, -78f); s.legenda = label.GetComponent<CanvasGroup>();
            Retangulo(lr, Vector2.zero, new Vector2(300f, 66f), new Color(0.025f, 0.035f, 0.05f, 0.96f));
            string nome = l.tipo == Locais.Tipo.Garagem ? "GARAGEM" : l.tipo == Locais.Tipo.Oficina ? "OFICINA · MOTOS" : l.tipo == Locais.Tipo.Remap ? "REMAP · MOTOS"
                : l.tipo == Locais.Tipo.Posto ? l.nome.ToUpperInvariant() : l.tipo == Locais.Tipo.OficinaCarro ? "OFICINA · CARROS" : "REMAP · CARROS";
            Linha(lr, nome, texto, 27, new Vector2(0f, 11f), Color.white, new Vector2(280f, 34f));
            Linha(lr, l.EmBreve ? "EM BREVE" : l.tipo == Locais.Tipo.Posto ? "GASOLINA" : "PARAR E INTERAGIR", texto, 18, new Vector2(0f, -16f), cor, new Vector2(280f, 24f));
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            return s;
        }
        static void Retangulo(RectTransform pai, Vector2 pos, Vector2 tam, Color cor)
        {
            var g = new GameObject("Fundo", typeof(RectTransform), typeof(Image)); var r = (RectTransform)g.transform;
            r.SetParent(pai, false); r.anchoredPosition = pos; r.sizeDelta = tam; g.GetComponent<Image>().color = cor; g.GetComponent<Image>().raycastTarget = false;
        }
        static void Linha(RectTransform pai, string valor, Font fonte, int tamanho, Vector2 pos, Color cor, Vector2 tam)
        {
            var g = new GameObject("Texto", typeof(RectTransform), typeof(Text)); var rt = (RectTransform)g.transform;
            rt.SetParent(pai, false); rt.anchoredPosition = pos; rt.sizeDelta = tam;
            var t = g.GetComponent<Text>(); t.font = fonte; t.text = valor; t.fontSize = tamanho; t.color = cor;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        }
        void LateUpdate()
        {
            var c = Camera.main; if (c == null || placa == null) return;
            placa.rotation = c.transform.rotation;
            float d = Vector3.Distance(c.transform.position, transform.position);
            grupo.alpha = 1f - Mathf.InverseLerp(65f, 90f, d);
            Vector3 p = KxGame.Instance != null && KxGame.Instance.LocalMoto != null ? KxGame.Instance.LocalMoto.transform.position : c.transform.position;
            var r = Rider.Instance; if (r != null && r.OnFoot && r.Walker != null) p = r.Walker.position;
            legenda.alpha = Locais.Perto(p, 7f) == local ? 1f : 0f;
        }
    }
}
