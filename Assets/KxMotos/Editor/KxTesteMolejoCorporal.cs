using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Validação numérica das molas em separado da bancada de pilotagem.</summary>
    public static class KxTesteMolejoCorporal
    {
        static readonly MolejoCorporal.Regiao[] regioes = (MolejoCorporal.Regiao[])Enum.GetValues(typeof(MolejoCorporal.Regiao));
        static readonly float[] limite = { 6f, 12f, 11f, 11f, 9f, 11f, 13f, 14f, 7f, 8f, 9f, 10f, 4f };
        static readonly float[] quadrosVariaveis = { 1f / 24f, 1f / 90f, 1f / 60f, 1f / 38f, 1f / 144f };
        static readonly PerfilMolejo padrao = PerfilMolejo.ObterPredefinido(PerfilMolejo.Padrao);
        const float Passo = 0.01f;

        [MenuItem("KxMotos/Molejo/Verificar molas")]
        public static void Menu() => Executar("Logs/Molejo/molas.txt");

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kxSaida");
            string caminho = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/Molejo/molas.txt";
            EditorApplication.Exit(Executar(caminho) ? 0 : 1);
        }

        static bool Executar(string caminho)
        {
            var relatorio = new StringBuilder();
            int falhas = 0;
            void Teste(string nome, Action caso)
            {
                try { caso(); relatorio.AppendLine($"OK {nome}"); }
                catch (Exception e) { falhas++; relatorio.AppendLine($"FALHOU {nome}: {e.Message}"); }
            }
            Teste($"{PerfilMolejo.QuantidadeControles} controles nos extremos e sete perfis em piloto/garupa", Extremos);
            Teste("30, 60, 90, 120 e FPS variável com passo físico a 100 Hz", Taxas);
            Teste("impacto, desaceleração e recuperação a zero", Recuperacao);
            Teste("troca de perfil preserva continuidade e reset limpa o estado", Continuidade);
            Teste("entrada inválida e pausa preservam estado", Invalidos);
            Teste("garupa com resposta própria e quebrões espelhados", Independencia);
            Teste("o passo do solver não aloca memória gerenciada após inicialização", Alocacoes);
            relatorio.AppendLine($"RESULTADO MOLEJO CORPORAL: {falhas} falha(s).");
            caminho = Path.GetFullPath(caminho);
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            File.WriteAllText(caminho, relatorio.ToString());
            Debug.Log(relatorio.ToString());
            return falhas == 0;
        }

        static void Extremos()
        {
            var perfis = new PerfilMolejo[9];
            for (int i = 0; i < 7; i++) perfis[i] = PerfilMolejo.ObterPredefinido((PredefinicaoMolejo)i);
            perfis[7] = perfis[8] = padrao;
            for (int i = 0; i < PerfilMolejo.QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                var faixa = PerfilMolejo.Faixa(item);
                perfis[7].Set(item, faixa.Minimo);
                perfis[8].Set(item, faixa.Maximo);
            }
            foreach (var perfil in perfis)
            for (int ocupante = 0; ocupante <= 1; ocupante++)
            {
                bool garupa = ocupante == 1;
                var corpo = new MolejoCorporal();
                for (int i = 0; i < 1800; i++)
                {
                    corpo.Passo(Entrada(i * Passo, 3f), perfil, 1.25f, garupa, Passo);
                    ConferirLimites(corpo, garupa);
                }
            }
        }

        static void Taxas()
        {
            var referencia = Amostrar(60);
            foreach (int fps in new[] { 30, 90, 120, 0 })
            {
                var amostra = Amostrar(fps);
                for (int i = 0; i < amostra.Length; i++)
                    Exigir(Vector3.Distance(amostra[i], referencia[i]) < .00001f, $"FPS {fps}, componente {i}");
            }
        }

        static Vector3[] Amostrar(int fps)
        {
            var corpo = new MolejoCorporal();
            var dados = new Vector3[10 * (regioes.Length + 1)];
            double acumulador = 0;
            int quadro = 0, passo = 0, escrita = 0;
            while (passo < 500)
            {
                // Mesmo clock fixo da Unity, qualquer agrupamento dos frames de render.
                acumulador += fps == 0 ? quadrosVariaveis[quadro % quadrosVariaveis.Length] : 1.0 / fps;
                quadro++;
                while (passo < 500 && acumulador + 1e-10 >= Passo)
                {
                    acumulador -= Passo;
                    corpo.Passo(Entrada(passo * Passo), padrao, 1f, false, Passo);
                    if (++passo % 50 != 0) continue;
                    dados[escrita++] = corpo.Quadril(1f);
                    foreach (var regiao in regioes) dados[escrita++] = corpo.Angulo(regiao, 1f);
                }
            }
            return dados;
        }

        static void Recuperacao()
        {
            var corpo = new MolejoCorporal();
            var impacto = new MolejoCorporal.Entrada { acel = new Vector3(0, 16f, -5f), impacto = 1.1f, freio = .7f };
            for (int i = 0; i < 35; i++) corpo.Passo(impacto, padrao, 1f, false, Passo);
            Exigir(corpo.Quadril(1f).y < -.005f && corpo.Quadril(1f).z > .003f, "A pelve precisa absorver o impacto e acompanhar a transferência de carga.");
            for (int i = 0; i < 400; i++) corpo.Passo(default, padrao, 1f, false, Passo);
            Exigir(corpo.Quadril(1f).magnitude <= .0001f, "Deslocamento residual da pelve superior a 0,1 mm.");
            foreach (var regiao in regioes)
                Exigir(corpo.Angulo(regiao, 1f).magnitude <= .02f, $"Oscilação residual em {regiao}.");
        }

        static void Continuidade()
        {
            var corpo = new MolejoCorporal();
            var entrada = Entrada(1.2f);
            for (int i = 0; i < 100; i++) corpo.Passo(entrada, padrao, 1f, false, Passo);
            var anterior = corpo.Angulo(MolejoCorporal.Regiao.Peito, 1f);
            corpo.Passo(entrada, PerfilMolejo.ObterPredefinido(PredefinicaoMolejo.UltraSolto), 1f, false, Passo);
            Exigir(Vector3.Distance(anterior, corpo.Angulo(MolejoCorporal.Regiao.Peito, 0f)) < .00001f, "A troca de perfil perdeu o estado anterior.");
            Exigir(Vector3.Distance(anterior, corpo.Angulo(MolejoCorporal.Regiao.Peito, 1f)) < 2f, "A troca de perfil produziu estalo no peito.");
            corpo.Reset();
            Exigir(corpo.Quadril(0f) == Vector3.zero && corpo.Quadril(1f) == Vector3.zero, "Reset deixou movimento na pelve.");
            foreach (var regiao in regioes)
                Exigir(corpo.Angulo(regiao, 0f) == Vector3.zero && corpo.Angulo(regiao, 1f) == Vector3.zero, $"Reset incompleto em {regiao}.");
        }

        static void Invalidos()
        {
            var corpo = new MolejoCorporal();
            var entrada = Entrada(1.2f);
            for (int i = 0; i < 30; i++) corpo.Passo(entrada, padrao, 1f, false, Passo);
            Vector3 antes = corpo.Quadril(1f);
            corpo.Passo(entrada, padrao, 1f, false, 0f);
            corpo.Passo(entrada, padrao, 1f, false, float.NaN);
            corpo.Passo(entrada, padrao, float.PositiveInfinity, false, Passo);
            entrada.impacto = float.NaN;
            corpo.Passo(entrada, padrao, 1f, false, Passo);
            entrada.impacto = 0f;
            entrada.giro.x = float.PositiveInfinity;
            corpo.Passo(entrada, padrao, 1f, false, Passo);
            Exigir(corpo.Quadril(1f) == antes, "Entrada inválida avançou o estado ou introduziu NaN.");
            ConferirLimites(corpo, false);
        }

        static void Independencia()
        {
            var esquerda = new MolejoCorporal();
            var direita = new MolejoCorporal();
            var garupa = new MolejoCorporal();
            var el = new MolejoCorporal.Entrada { grau = .8f, quebrao = -.7f, acel = Vector3.left * 4f };
            var er = new MolejoCorporal.Entrada { grau = .8f, quebrao = .7f, acel = Vector3.right * 4f };
            for (int i = 0; i < 24; i++)
            {
                esquerda.Passo(el, padrao, 1f, false, Passo);
                direita.Passo(er, padrao, 1f, false, Passo);
                garupa.Passo(er, padrao, 1f, true, Passo);
            }
            var r = MolejoCorporal.Regiao.Peito;
            var izq = esquerda.Angulo(r, 1f);
            var dir = direita.Angulo(r, 1f);
            Exigir(Mathf.Abs(izq.z + dir.z) < .001f && Mathf.Abs(dir.z) > 1f, "Quebrões não espelharam a rolagem do tronco.");
            Exigir(Vector3.Distance(dir, garupa.Angulo(r, 1f)) > .1f, "O garupa respondeu igual ao piloto.");
        }

        static void Alocacoes()
        {
            var corpo = new MolejoCorporal();
            var entrada = Entrada(.9f);
            for (int i = 0; i < 120; i++) corpo.Passo(entrada, padrao, 1f, false, Passo);
            long antes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 5000; i++) corpo.Passo(entrada, padrao, 1f, false, Passo);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - antes;
            Exigir(bytes == 0, $"Alocou {bytes} bytes em 5.000 passos do solver.");
        }

        static MolejoCorporal.Entrada Entrada(float t, float escala = 1f) => new()
        {
            acel = new Vector3(6f * Mathf.Sin(t * 5.1f), 4f * Mathf.Sin(t * 11f), 8f * Mathf.Cos(t * 2.8f)) * escala,
            giro = new Vector3(35f, 24f, -67f) * Mathf.Sin(t * 3.1f) * escala,
            acelAngular = new Vector3(-140f, 30f, 250f) * Mathf.Cos(t * 3.1f) * escala,
            grau = Mathf.PingPong(t, 1f), quebrao = Mathf.Sin(t * 3.2f),
            zerinho = Mathf.PingPong(t * 2f, 1f), acelerador = .8f, freio = .65f,
            impacto = 2.6f * Mathf.Max(0f, Mathf.Sin(t * 2.4f)), secundario = Mathf.Sin(t), vibracao = Mathf.Sin(t * 60f)
        };

        static void ConferirLimites(MolejoCorporal corpo, bool garupa)
        {
            Exigir(corpo.Quadril(1f).magnitude <= (garupa ? .02701f : .04201f), "Pelve fora do limite.");
            foreach (var regiao in regioes)
            {
                Vector3 angulo = corpo.Angulo(regiao, 1f);
                Exigir(angulo.magnitude <= limite[(int)regiao] + .0001f, $"{regiao} fora do limite ou inválida.");
                Exigir(Mathf.Abs(Quaternion.Dot(MolejoCorporal.Rotacao(angulo), MolejoCorporal.Rotacao(angulo)) - 1f) < .0001f,
                    $"Quaternion inválido em {regiao}.");
            }
        }

        static void Exigir(bool ok, string motivo)
        {
            if (!ok) throw new InvalidOperationException(motivo);
        }
    }
}
