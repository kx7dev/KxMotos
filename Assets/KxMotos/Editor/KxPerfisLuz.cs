using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using C = KxMotos.KxPerfilLuz.Cookie;
using E = KxMotos.KxPerfilLuz.Emergencia;
using X = KxMotos.KxPerfilLuz.Cancelamento;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Cria os perfis de iluminação de fábrica (Resources/Optica/Perfis/luz_N). Depois de criados, quem vale é o arquivo:
    /// rodar de novo só cria o que falta; "Refazer" volta tudo aos valores daqui.
    /// Fontes: ArtSources/Iluminacao/referencias.md e referencias_20261211.md.
    /// </summary>
    public static class KxPerfisLuz
    {
        const string Pasta = "Assets/KxMotos/Resources/Optica/Perfis";
        static readonly Color Frio = new Color(.84f, .92f, 1f), Halogeno = new Color(1f, .74f, .46f);

        [MenuItem("KxMotos/Iluminação/Criar perfis que faltam")] public static void Criar() => Gerar(false);
        [MenuItem("KxMotos/Iluminação/Refazer perfis de fábrica")] public static void Refazer() => Gerar(true);
        public static void Batch() { Gerar(true); EditorApplication.Exit(0); }

        static void Gerar(bool refazer)
        {
            Directory.CreateDirectory(Pasta);
            string[] leds = { "fume" }, seq = { "seq", "seq_drl" }, animadas = { "suave", "varredura" };

            Um(0, refazer, p =>
            {
                p.geracao = "Yamaha XJ6 (2010-2016). O conjunto óptico do modelo 3D é o da versão N.";
                p.confirmado = "Farol único halógeno H4 60/55 W, posição de 5 W, setas e lanterna de lâmpada, placa de 5 W; farol acende com o motor; setas sem cancelamento; pisca-alerta.";
                p.suposicoes = "A XJ6 F real tem o farol dentro da carenagem; o modelo do jogo não traz essa carenagem.";
                p.Farol = p.Posicao = p.Placa = Halogeno; p.Baixo = .80f; p.Alto = .85f; p.AlcanceBaixo = 60f; p.AlcanceAlto = 120f;
                p.CookieBaixo = C.HalogenoBaixo; p.CookieAlto = C.AltoHalogeno; p.LampadaFarol = p.LampadaTras = p.LampadaSeta = true;
                p.PlacaEm = new Vector3(0f, .80f, -.98f);
                p.KitsFarol = new[] { "led_h4", "projetor_drl" }; p.KitsSetas = new[] { "led", "seq", "seq_drl" }; p.KitsLanterna = new[] { "led", "integrada", "fume" };
                p.MedidaLanterna = new Vector4(7f, 0f, 9f, 0f);
            });
            Um(3, refazer, p =>
            {
                p.geracao = "Honda CB500X 2019-2021, farol de LED em dois andares.";
                p.confirmado = "Baixo em cima, alto embaixo, posição nas abas azuladas; setas de LED sem cancelamento; alerta; parada de emergência a partir de 50 km/h; placa de lâmpada.";
                p.suposicoes = "Facho simétrico.";
                p.Baixo = .85f; p.Alto = .95f; p.AlcanceBaixo = 65f; p.AlcanceAlto = 130f; p.CookieBaixo = C.LedSimetrico; p.Placa = Halogeno; p.PlacaEm = new Vector3(0f, .77f, -1.12f);
                p.FrenagemEmergencia = E.SetasRapidas;
                p.KitsFarol = leds; p.KitsSetas = seq; p.KitsLanterna = new[] { "integrada", "fume" }; p.KitsPartida = animadas; p.MedidaLanterna = new Vector4(-9f, .30f, 5.6f, 0f);
            });
            Um(4, refazer, p =>
            {
                p.geracao = "Honda CB 300F Twister 2023 (Brasil), Full LED.";
                p.confirmado = "Farol de lente cristal com dois andares; setas dianteiras semiacesas como posição; sem cancelamento; alerta; lanterna oval de LED.";
                p.suposicoes = "Andar de cima = baixo, andar de baixo = alto; facho simétrico. Não tem assinatura de DRL separada, por isso não há animação de partida na oficina.";
                p.Baixo = .80f; p.Alto = .85f; p.AlcanceBaixo = 60f; p.AlcanceAlto = 120f; p.CookieBaixo = C.LedSimetrico; p.SetaPosicao = .10f; p.PlacaEm = new Vector3(0f, .73f, -.99f);
                p.KitsFarol = leds; p.KitsSetas = seq; p.KitsLanterna = new[] { "integrada", "fume" }; p.MedidaLanterna = new Vector4(-1f, 0f, 6f, 0f);
            });
            Um(5, refazer, p =>
            {
                p.geracao = "BMW S 1000 RR K67, 2019-2022.";
                p.confirmado = "LED sem refletor, baixo e alto no mesmo elemento; guia de posição em L; setas dianteiras nos retrovisores; seta, posição e freio juntos atrás; cancelamento conforto; luz de freio pisca na freada forte acima de 50 km/h e alerta abaixo de 15 km/h.";
                p.suposicoes = "Sem animação de boas-vindas (nenhuma fonte confirmou). O farol adaptativo opcional não foi confirmado para esta geração e não foi usado.";
                p.Farol = p.Posicao = Frio; p.Baixo = 1.1f; p.Alto = 1.2f; p.CookieBaixo = C.LedSimetrico; p.AlcanceBaixo = 80f; p.AlcanceAlto = 170f; p.PlacaEm = new Vector3(0f, .88f, -1.03f);
                p.Cancelar = X.ConfortoBMW; p.FrenagemEmergencia = E.FreioPiscaEAlerta;
                p.KitsFarol = leds; p.KitsSetas = new[] { "seq" }; p.KitsLanterna = leds; p.KitsPartida = animadas;
            });
            Um(6, refazer, p =>
            {
                p.geracao = "MV Agusta Brutale 1000 Serie Oro, 2019-2020.";
                p.confirmado = "Full LED; anel de DRL; DRL traseiro; luz de curva comandada pela plataforma inercial.";
                p.suposicoes = "Refletor de cima = alto, laterais = módulos de curva; liga a 12° e desliga a 10° (a MV não publica o ângulo; a norma proíbe abaixo de 5°); setas e cancelamento seguem o modelo 3D e a regra da Ducati.";
                p.Farol = p.Posicao = Frio; p.Baixo = 1f; p.Alto = 1.1f; p.CurvaDeFabrica = true; p.CurvaFluxo = 1f;
                p.Cancelar = X.FimDaCurvaOuDistancia;
                p.KitsFarol = leds; p.KitsSetas = seq; p.KitsLanterna = leds; p.KitsPartida = animadas;
            });
            Um(7, refazer, p =>
            {
                p.geracao = "Honda Africa Twin CRF1100L standard, 2020-2023 (não é a Adventure Sports).";
                p.confirmado = "Farol duplo de LED; DRL automático (dia: DRL; noite: baixo e DRL vira posição); setas canceladas pela diferença das rodas; parada de emergência. Luz de curva só existe na Adventure Sports.";
                p.suposicoes = "Facho assimétrico; na lanterna, T = posição e blocos = freio.";
                p.Baixo = 1.1f; p.Alto = 1.15f; p.AlcanceBaixo = 80f; p.AlcanceAlto = 165f; p.DrlAutomatico = true; p.PosicaoComFarol = .35f; p.PlacaEm = new Vector3(0f, .86f, -1.06f);
                p.Cancelar = X.FimDaCurva; p.FrenagemEmergencia = E.SetasRapidas;
                p.CurvaLiga = new[] { 12f, 20f, 28f }; p.CurvaDesliga = new[] { 10f, 18f, 26f };   // só com os módulos da oficina
                p.KitsFarol = new[] { "curva", "fume" }; p.KitsSetas = seq; p.KitsLanterna = new[] { "integrada", "fume" }; p.KitsPartida = animadas; p.MedidaLanterna = new Vector4(0f, 0f, 7f, 0f);
            });
            Um(8, refazer, p =>
            {
                p.geracao = "Ducati Streetfighter V4 S, 2020-2022.";
                p.confirmado = "DRL em V; dois LEDs de baixo e dois de alto; DRL automático (dia: só DRL; noite: baixo sem DRL); 15 LEDs por seta dianteira; 18 + 18 LEDs atrás; cancelamento pela curva ou distância.";
                p.suposicoes = "Facho assimétrico; LED de fora = baixo, de dentro = alto.";
                p.Farol = p.Posicao = Frio; p.Baixo = 1.05f; p.Alto = 1.2f; p.AlcanceBaixo = 80f; p.AlcanceAlto = 170f; p.DrlAutomatico = p.DrlApagaDeNoite = true;
                p.Cancelar = X.FimDaCurvaOuDistancia;
                p.KitsFarol = leds; p.KitsSetas = seq; p.KitsLanterna = leds; p.KitsPartida = animadas;
            });
            Um(9, refazer, p =>
            {
                p.geracao = "Honda CG 160 Fan 2025 (Brasil).";
                p.confirmado = "Farol e lanterna/freio de LED; quatro setas de lâmpada 12 V 10 W; placa de lâmpada 5 W (manual D2203-MAN-1332, p. 112). Setas desligadas no próprio botão.";
                p.suposicoes = "Andar de cima = baixo, trapézio de baixo = alto; facho simétrico; arranjo dos LEDs da lanterna. O manual não lista pisca-alerta: aqui ele é função do jogo.";
                p.Baixo = .72f; p.Alto = .80f; p.AlcanceBaixo = 55f; p.AlcanceAlto = 110f; p.CookieBaixo = C.LedSimetrico; p.Placa = Halogeno; p.PlacaEm = new Vector3(0f, .735f, -1.035f);
                p.LampadaSeta = true; p.FrequenciaSeta = 1.42f; p.AlertaDeFabrica = false;
                p.KitsFarol = leds; p.KitsSetas = new[] { "led", "seq" }; p.KitsLanterna = new[] { "integrada", "fume" }; p.MedidaLanterna = new Vector4(0f, 0f, 7f, 0f);
            });
            AssetDatabase.SaveAssets();
        }

        static void Um(int moto, bool refazer, Action<KxPerfilLuz> preencher)
        {
            string arq = $"{Pasta}/luz_{moto}.asset";
            var p = AssetDatabase.LoadAssetAtPath<KxPerfilLuz>(arq); bool novo = p == null;
            if (!novo && !refazer) return;
            var limpo = ScriptableObject.CreateInstance<KxPerfilLuz>(); limpo.name = "luz_" + moto; limpo.moto = moto; preencher(limpo);
            if (novo) AssetDatabase.CreateAsset(limpo, arq);
            else { EditorUtility.CopySerialized(limpo, p); EditorUtility.SetDirty(p); UnityEngine.Object.DestroyImmediate(limpo); }
            Debug.Log("[KxPerfisLuz] " + arq);
        }
    }
}
