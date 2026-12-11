using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Perfil de iluminação de UMA moto (Resources/Optica/Perfis/luz_N): tecnologia, cores, fachos, setas, luz de curva,
    /// parada de emergência, cancelamento das setas e o que a oficina pode oferecer. Editável no Inspector.
    /// Os valores de fábrica vêm da pesquisa em ArtSources/Iluminacao/referencias*.md; a primeira versão de cada arquivo é
    /// criada por Editor/KxPerfisLuz.
    /// </summary>
    [CreateAssetMenu(menuName = "KxMotos/Perfil de iluminação")]
    public sealed class KxPerfilLuz : ScriptableObject
    {
        public enum Cookie { HalogenoBaixo, LedAssimetrico, LedSimetrico, AltoLed, AltoHalogeno, Curva }
        public enum Emergencia { Nenhuma, SetasRapidas, FreioPiscaEAlerta }
        public enum Cancelamento { Manual, ConfortoBMW, FimDaCurva, FimDaCurvaOuDistancia }

        [Header("Identificação")]
        public int moto;
        public string geracao = "";
        [TextArea(2, 6)] public string confirmado = "", suposicoes = "";

        [Header("Farol")]
        public Color Farol = new Color(.90f, .95f, 1f);
        public Color Posicao = new Color(.90f, .95f, 1f);
        [Tooltip("Fluxo relativo do facho")] public float Baixo = 1f, Alto = 1f;
        public float AlcanceBaixo = 75f, AlcanceAlto = 150f;
        public Cookie CookieBaixo = Cookie.LedAssimetrico, CookieAlto = Cookie.AltoLed;
        [Tooltip("Filamento: acende em ~50 ms e apaga em ~100 ms")] public bool LampadaFarol, LampadaTras, LampadaSeta;

        [Header("DRL e posição")]
        [Tooltip("De dia só o DRL; à noite o farol baixo")] public bool DrlAutomatico;
        [Tooltip("Com o baixo aceso o DRL apaga")] public bool DrlApagaDeNoite;
        [Tooltip("DRL como luz de posição com o farol aceso (1 = igual)")] public float PosicaoComFarol = 1f;
        [Tooltip("Segundos entre ligar a moto e acender o farol")] public float AtrasoFarol = .45f;

        [Header("Setas")]
        [Tooltip("Setas dianteiras semiacesas como posição")] public float SetaPosicao;
        public float FrequenciaSeta = 1.5f;
        [Range(.3f, .7f), Tooltip("Parte do ciclo em que a seta fica acesa")] public float FracaoAcesa = .5f;
        [Tooltip("Só nos conjuntos sequenciais: tempo até o último segmento acender")] public float DuracaoSequencia = .20f;
        [Tooltip("Progresso da sequência (tempo 0..1 → segmentos 0..1)")] public AnimationCurve CurvaSequencia = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Tooltip("Segundos até apagar")] public float ApagarSequencia = .03f;
        public Cancelamento Cancelar = Cancelamento.Manual;
        [Tooltip("A moto real tem pisca-alerta? Se não, ele existe como função do jogo")] public bool AlertaDeFabrica = true;

        [Header("Freio")]
        public Emergencia FrenagemEmergencia = Emergencia.Nenhuma;
        public float EmergenciaKmh = 50f, EmergenciaDesaceleracao = 6f, FrequenciaEmergencia = 4f;

        [Header("Luz de curva")]
        [Tooltip("Módulos próprios de fábrica")] public bool CurvaDeFabrica;
        [Tooltip("Inclinação (graus) em que cada estágio liga e desliga")] public float[] CurvaLiga = { 12f }, CurvaDesliga = { 10f };
        public float CurvaSobe = .20f, CurvaVelMin = 5f, CurvaRumo = 17f, CurvaAlcance = 30f, CurvaFluxo = 1f;

        [Header("Placa")]
        public Color Placa = new Color(.90f, .95f, 1f);
        public Vector3 PlacaEm;

        [Header("Oficina (ids de KxKitsLuz; só o que está aqui aparece)")]
        public string[] KitsFarol = Array.Empty<string>(), KitsSetas = Array.Empty<string>(), KitsLanterna = Array.Empty<string>(), KitsPartida = Array.Empty<string>();
        [Tooltip("Lanterna da oficina: altura do meio (mm), inclinação, meia distância entre fileiras")] public Vector4 MedidaLanterna = new Vector4(0f, 0f, 6f, 0f);

        static readonly Dictionary<int, KxPerfilLuz> todos = new Dictionary<int, KxPerfilLuz>();
        static KxPerfilLuz padrao;
        public static KxPerfilLuz Para(int tipo)
        {
            if (todos.TryGetValue(tipo, out var p) && p != null) return p;
            p = Resources.Load<KxPerfilLuz>("Optica/Perfis/luz_" + tipo);
            if (p == null) p = padrao != null ? padrao : padrao = CreateInstance<KxPerfilLuz>();   // moto sem perfil: LED comum, sem extras
            return todos[tipo] = p;
        }
        public string[] Kits(MotoSlot s) => s == MotoSlot.LuzFarol ? KitsFarol : s == MotoSlot.LuzSetas ? KitsSetas : s == MotoSlot.LuzLanterna ? KitsLanterna : s == MotoSlot.LuzPartida ? KitsPartida : Array.Empty<string>();
    }

    /// <summary>Catálogo dos conjuntos de luz da oficina. Cada moto só oferece os que estão no perfil dela.</summary>
    public static class KxKitsLuz
    {
        public sealed class Kit { public MotoSlot slot; public string id, nome, descricao; }
        public static readonly Kit[] Todos =
        {
            new Kit { slot = MotoSlot.LuzFarol, id = "led_h4", nome = "Lâmpada de LED", descricao = "LED branco no encaixe H4, refletor original" },
            new Kit { slot = MotoSlot.LuzFarol, id = "projetor_drl", nome = "Projetor com DRL", descricao = "Personalizado: projetor de LED e aro de luz diurna" },
            new Kit { slot = MotoSlot.LuzFarol, id = "fume", nome = "Lente fumê", descricao = "Personalizado: escurece a lente e o facho" },
            new Kit { slot = MotoSlot.LuzFarol, id = "curva", nome = "Luz de curva", descricao = "Módulos de 3 estágios como os da Adventure Sports" },
            new Kit { slot = MotoSlot.LuzSetas, id = "led", nome = "Setas de LED", descricao = "LED no lugar da lâmpada, sem mudar a lente" },
            new Kit { slot = MotoSlot.LuzSetas, id = "seq", nome = "Setas sequenciais", descricao = "Personalizado: os LEDs correm para fora" },
            new Kit { slot = MotoSlot.LuzSetas, id = "seq_drl", nome = "Sequenciais com DRL", descricao = "Personalizado: brancas na frente, âmbar ao sinalizar" },
            new Kit { slot = MotoSlot.LuzLanterna, id = "led", nome = "Lanterna de LED", descricao = "Personalizado: fileiras de LED, lente cristal" },
            new Kit { slot = MotoSlot.LuzLanterna, id = "integrada", nome = "Lanterna integrada", descricao = "Personalizado: freio e setas sequenciais juntos" },
            new Kit { slot = MotoSlot.LuzLanterna, id = "fume", nome = "Lente fumê", descricao = "Personalizado: lente escurecida" },
            new Kit { slot = MotoSlot.LuzPartida, id = "suave", nome = "Acender suave", descricao = "Personalizado: a luz sobe e desce aos poucos" },
            new Kit { slot = MotoSlot.LuzPartida, id = "varredura", nome = "Varredura", descricao = "Personalizado: a assinatura se desenha ao ligar" },
        };
        public static bool EhLuz(MotoSlot s) => s >= MotoSlot.LuzFarol && s <= MotoSlot.LuzPartida;
        public static string NomeOriginal(MotoSlot s, KxPerfilLuz p) =>
            s == MotoSlot.LuzPartida ? "Como sai de fábrica: acende direto, sem animação" :
            s == MotoSlot.LuzSetas ? (p.LampadaSeta ? "Lâmpadas de fábrica" : "Setas de LED de fábrica") :
            s == MotoSlot.LuzLanterna ? (p.LampadaTras ? "Lâmpada de fábrica" : "Lanterna de LED de fábrica") :
            p.LampadaFarol ? "Farol halógeno de fábrica" : "Farol de LED de fábrica";
    }
}
