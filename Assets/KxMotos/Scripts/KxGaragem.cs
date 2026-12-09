using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Garagem e oficina do lado do jogo (o painel fica no Hud, HudLocais.cs):
    ///  - guardar a moto: ela some dentro da garagem e o piloto fica a pé na porta;
    ///  - puxar uma moto: qualquer moto do jogo sai pela porta da garagem com o piloto montado
    ///    (se a sua estava na rua, ela é recolhida);
    ///  - oficina: instala as peças (MotoMods) na moto que está lá. Por enquanto tudo é de graça.
    /// Cor e peças ficam salvas no aparelho, separadas para cada moto.
    /// </summary>
    public partial class KxGame
    {
        const float RaioGuardar = 14f;    // a moto precisa estar perto da porta para guardar
        const float RaioOficina = 16f;    // e perto da oficina para mexer nela

        /// <summary>A moto do jogador está guardada numa garagem.</summary>
        public bool MotoGuardada => moto != null && moto.Guardada;

        // ---------------------------------------------------------------- cor salva por moto
        /// <summary>Cor escolhida para esta moto (posição em Hud.Cores); sem escolha, a de fábrica.</summary>
        public static int IndiceCor(int kind) =>
            Mathf.Clamp(PlayerPrefs.GetInt("kx_cor_" + kind, IndiceCorDeFabrica(kind)), 0, Hud.Cores.Length - 1);

        public static Color CorSalva(int kind) => Hud.Cores[IndiceCor(kind)].cor;

        public static void SalvarCor(int kind, int indice)
        {
            PlayerPrefs.SetInt("kx_cor_" + kind, indice);
            PlayerPrefs.Save();
        }

        static float Chao(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        // ---------------------------------------------------------------- garagem
        /// <returns>null se der para guardar agora; senão, o motivo (aparece no painel).</returns>
        public string PodeGuardar(Locais.Local g)
        {
            if (moto == null || g == null) return "Sem moto.";
            if (moto.Guardada) return "Sua moto já está guardada.";
            var r = Rider.Instance;
            if (r != null && r.IsPillion) return "Desça da garupa primeiro.";
            if (moto.Fallen) return "Levante a moto primeiro.";
            if (Chao(moto.transform.position, g.porta) > RaioGuardar && Locais.Distancia(g, moto.transform.position) > RaioGuardar)
                return "Traga a moto até a porta da garagem para guardar.";
            if (moto.SpeedKmh > 8f) return "Pare a moto para guardar.";
            return null;
        }

        /// <summary>Guarda a moto: ela fica escondida dentro da garagem e o piloto fica a pé na porta.</summary>
        public string GuardarMoto(Locais.Local g)
        {
            string erro = PodeGuardar(g);
            if (erro != null) return erro;
            var r = Rider.Instance;
            // montado (ou subindo/descendo): desce na porta. Já a pé andando: continua onde está.
            if (r != null && !r.AndandoAPe) r.FicarAPe(g.porta, g.yaw + 180f);
            moto.ResetTo(g.dentro + Vector3.up * 0.1f, Quaternion.Euler(0f, g.yaw + 180f, 0f));
            moto.SetGuardada(true);
            return null;
        }

        /// <summary>
        /// Puxa a moto kind pela porta da garagem, com o piloto montado. Se for outra moto, troca o modelo
        /// (como na pausa); a que estava na rua é recolhida. pronto: chamado quando a moto já está na porta.
        /// </summary>
        public string PuxarMoto(Locais.Local g, int kind, System.Action pronto = null)
        {
            if (moto == null || g == null) return "Sem moto.";
            if (TrocandoMoto) return "Carregando a moto...";
            var r = Rider.Instance;
            if (r != null && r.IsPillion) return "Desça da garupa primeiro.";
            if (moto.Guardada) moto.SetGuardada(false);
            if (kind != MotoAtual)
            {
                TrocarMoto(kind, () => { NaPorta(g); pronto?.Invoke(); });
                return null;
            }
            NaPorta(g);
            pronto?.Invoke();
            return null;
        }

        void NaPorta(Locais.Local g)
        {
            Rider.Instance?.ForceRide();
            moto.ResetTo(g.saida + Vector3.up * 0.1f, Quaternion.Euler(0f, g.yaw, 0f));
            chase?.Snap();
        }

        // ---------------------------------------------------------------- oficina
        /// <returns>null se a moto está na oficina (dá para mexer); senão, o motivo.</returns>
        public string PodeMexer(Locais.Local o)
        {
            if (moto == null || o == null) return "Sem moto.";
            if (moto.Guardada) return "Sua moto está guardada: puxe ela numa garagem e traga até aqui.";
            if (moto.Fallen) return "Levante a moto primeiro.";
            if (moto.SpeedKmh > 1f) return "Pare a moto para usar a oficina.";
            if (Locais.Distancia(o, moto.transform.position) > RaioOficina) return "Traga a sua moto até a oficina.";
            return null;
        }

        /// <summary>Instala as peças na moto do jogador (salva para esta moto; o online manda para os amigos).</summary>
        public void InstalarMods(MotoMods m)
        {
            if (moto == null) return;
            MotoMods.Salvar(MotoAtual, m);
            moto.AplicarMods(m);
        }

        /// <summary>Grava o remap (estágio + ajuste fino) e as peças juntos: chamado no fim do "GRAVAR NA ECU" e no "original".</summary>
        public void InstalarRemap(MotoMods m, RemapAjuste a)
        {
            if (moto == null) return;
            RemapAjuste.Salvar(MotoAtual, a);
            moto.ajusteRemap = a.Copia();
            InstalarMods(m);
        }
    }
}
