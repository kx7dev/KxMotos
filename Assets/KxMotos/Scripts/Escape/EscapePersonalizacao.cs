using System;
using System.IO;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Efeitos de escapamento escolhidos na oficina, por moto. A cor só muda a aparência da chama: não entra em temperatura,
    /// potência nem torque. O perfil decide quanto de mistura o mapa deixa no escape (EscapeCombustao), dentro do que o motor e o
    /// escapamento instalados permitem.
    /// </summary>
    [Serializable]
    public struct EfeitoEscape : IEquatable<EfeitoEscape>
    {
        public const int Fabrica = 0, Esportivo = 1, PopsBangs = 2, Personalizado = 3;
        public static readonly string[] Perfis = { "ORIGINAL DE FÁBRICA", "ESPORTIVO", "POPS & BANGS", "PERSONALIZADO" };
        public int perfil; public bool colorida; public Color32 corA, corB;
        public float intensidade;   // brilho da chama, 0,5 a 1,25
        public float frequencia;    // personalizado: mistura do mapa, 0 a 1,5
        public float timbre;        // personalizado: -1 grave · +1 agudo
        public float volume;        // personalizado: 0,4 a 1,1

        public static EfeitoEscape Padrao => new EfeitoEscape { perfil = Fabrica, corA = new Color32(40, 110, 255, 255), corB = new Color32(20, 40, 220, 255), intensidade = 1f, frequencia = 1f, timbre = 0f, volume = 1f };

        public static readonly (string nome, Color32 a, Color32 b)[] Cores =
        {
            ("NATURAL", default, default), ("AZUL", C(30, 95, 255), C(10, 30, 210)), ("AZUL-CLARO", C(90, 205, 255), C(20, 120, 240)), ("VERMELHO", C(255, 40, 24), C(170, 8, 6)), ("LARANJA", C(255, 140, 25), C(245, 95, 10)),
            ("AMARELO", C(255, 225, 50), C(255, 180, 20)), ("ROXO", C(185, 45, 235), C(130, 15, 175)), ("VIOLETA", C(205, 130, 255), C(150, 80, 250)), ("VERDE", C(50, 255, 90), C(5, 160, 50)), ("ROSA", C(255, 85, 190), C(215, 20, 120)), ("BRANCO", C(255, 250, 240), C(170, 190, 225))
        };
        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        public EfeitoEscape Limitado()
        {
            var e = this; e.perfil = Mathf.Clamp(perfil, 0, 3); e.intensidade = F(intensidade, .5f, 1.25f, 1f); e.frequencia = F(frequencia, 0f, 1.5f, 1f); e.timbre = F(timbre, -1f, 1f, 0f); e.volume = F(volume, .4f, 1.1f, 1f); e.corA.a = e.corB.a = 255; return e;
        }
        static float F(float v, float a, float b, float p) => float.IsNaN(v) || float.IsInfinity(v) ? p : Mathf.Clamp(v, a, b);
        /// <summary>Perfil que entra na combustão (o personalizado é um mapa de pops com a quantidade escolhida).</summary>
        public int PerfilMotor => perfil == Personalizado ? PopsBangs : perfil;
        public float Quantidade => perfil == Personalizado ? frequencia : 1f;
        public bool UsaMapaPops => perfil >= PopsBangs;
        public bool Equals(EfeitoEscape o) => perfil == o.perfil && colorida == o.colorida && I(corA, o.corA) && I(corB, o.corB) && intensidade == o.intensidade && frequencia == o.frequencia && timbre == o.timbre && volume == o.volume;
        static bool I(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        // ------------------------------------------------------------------ aparelho
        static string Chave(int moto) => "kx_escapefx_" + moto;
        public static EfeitoEscape Carregar(int moto)
        {
            string s = PlayerPrefs.GetString(Chave(moto), "");
            if (s.Length > 0) try { return JsonUtility.FromJson<EfeitoEscape>(s).Limitado(); } catch (ArgumentException) { }
            // saves de antes deste sistema: quem já tinha props and bangs instalado continua com ele
            var e = Padrao; if (MotoMods.Carregar(moto).propsBangs) e.perfil = PopsBangs; return e;
        }
        public static void Salvar(int moto, EfeitoEscape e) { PlayerPrefs.SetString(Chave(moto), JsonUtility.ToJson(e.Limitado())); PlayerPrefs.Save(); }

        // ------------------------------------------------------------------ rede: 11 bytes
        public const int Bytes = 11;
        public void Escrever(BinaryWriter w)
        {
            var e = Limitado(); w.Write((byte)(e.perfil | (e.colorida ? 8 : 0))); w.Write(e.corA.r); w.Write(e.corA.g); w.Write(e.corA.b); w.Write(e.corB.r); w.Write(e.corB.g); w.Write(e.corB.b);
            w.Write((byte)Mathf.RoundToInt(e.intensidade * 100f)); w.Write((byte)Mathf.RoundToInt(e.frequencia * 100f)); w.Write((sbyte)Mathf.RoundToInt(e.timbre * 100f)); w.Write((byte)Mathf.RoundToInt(e.volume * 100f));
        }
        public static EfeitoEscape Ler(BinaryReader r)
        {
            byte b = r.ReadByte(); if ((b & ~11) != 0) throw new InvalidDataException("Perfil de escapamento inválido.");
            var e = new EfeitoEscape { perfil = b & 3, colorida = (b & 8) != 0, corA = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255), corB = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), 255) };
            e.intensidade = r.ReadByte() / 100f; e.frequencia = r.ReadByte() / 100f; e.timbre = r.ReadSByte() / 100f; e.volume = r.ReadByte() / 100f;
            return e.Limitado();   // cliente modificado não passa dos limites da oficina
        }
    }

    /// <summary>Marcas de uso que ficam no metal: óxido colorido e fuligem, por moto e escapamento instalado.</summary>
    [Serializable]
    public sealed class UsoEscape
    {
        public string variante = "original"; public float fuligem = .35f; public float[] oxido = new float[EscapeTermica.N];
        static string Chave(int moto) => "kx_escapeuso_" + moto;
        public static UsoEscape Carregar(int moto)
        {
            try { var u = JsonUtility.FromJson<UsoEscape>(PlayerPrefs.GetString(Chave(moto), "")); if (u != null && u.oxido != null && u.oxido.Length == EscapeTermica.N) { u.fuligem = Mathf.Clamp01(u.fuligem); for (int i = 0; i < u.oxido.Length; i++) u.oxido[i] = Mathf.Clamp(u.oxido[i], 0f, 1000f); return u; } }
            catch (ArgumentException) { }
            return new UsoEscape();
        }
        public void Salvar(int moto) => PlayerPrefs.SetString(Chave(moto), JsonUtility.ToJson(this));
    }

    /// <summary>Ambiente visto pelo escapamento. O mapa ainda não tem chuva: Chuva fica em 0 até existir um clima que a escreva.</summary>
    public static class EscapeAmbiente
    {
        public static float Chuva;
        static readonly int idVento = Shader.PropertyToID("_KxVento");
        public static float Temperatura => KxMotoEletronica.Ambiente() - 2f * Chuva;
        /// <summary>Umidade relativa aproximada: mais alta de madrugada (o oposto da temperatura).</summary>
        public static float Umidade => Mathf.Clamp01(.92f - (KxMotoEletronica.Ambiente() - 19f) * .035f + .3f * Chuva);
        /// <summary>Vento do jogo (o mesmo das árvores): brisa ~2 m/s, ventando ~4 m/s perto do chão.</summary>
        public static Vector3 Vento { get { var v = Shader.GetGlobalVector(idVento); return new Vector3(v.x, 0f, v.y) * (v.z * 2.8f); } }
    }

    /// <summary>Qualidade dos efeitos. Só muda o desenho: a simulação térmica e os eventos são iguais em todos os níveis.</summary>
    public static class EscapeQualidade
    {
        public static readonly string[] Nomes = { "Baixo", "Médio", "Alto", "Ultra", "Extremo" };
        static int nivel = 3;
        public static int Nivel { get => nivel; set => nivel = Mathf.Clamp(value, 0, 4); }
        static bool Celular => Application.isMobilePlatform;
        static T E<T>(T a, T b, T c, T d, T e) => nivel switch { 0 => a, 1 => b, 2 => c, 3 => d, _ => e };
        public static int Passos => Celular ? E(6, 9, 12, 16, 20) : E(9, 14, 20, 28, 40);
        public static int Luzes => Celular ? E(1, 1, 2, 2, 3) : E(1, 2, 4, 6, 8);
        public static float DistanciaMetal => Celular ? E(5f, 8f, 12f, 18f, 25f) : E(8f, 14f, 24f, 34f, 50f);
        public static float DistanciaChama => E(45f, 70f, 110f, 150f, 200f);
        public static float DistanciaGases => E(0f, 12f, 20f, 30f, 45f);
        public static int Particulas => E(6, 12, 24, 36, 60);
        public static int ChamasPorMoto => E(4, 6, 8, 10, 12);
        public static bool Reflexo => nivel >= 2;
        public static bool SombraDaChama => nivel >= 4 && !Celular;
        /// <summary>Com profundidade a chama some atrás das peças ponto a ponto; sem ela, vale o teste da frente do volume.</summary>
        public static bool Profundidade => nivel >= 2 && Pipeline != null && Pipeline.supportsCameraDepthTexture;
        /// <summary>Refração de verdade só onde a URP já copia a tela (PC); no celular entram as ondas sem cópia.</summary>
        public static bool Tela => nivel >= 1 && Pipeline != null && Pipeline.supportsCameraOpaqueTexture;
        static UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset Pipeline => UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
    }
}
