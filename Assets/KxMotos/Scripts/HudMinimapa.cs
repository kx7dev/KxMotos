using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// MinimapController: minimapa quadrado (1:1, cantos arredondados) no canto superior esquerdo.
    /// Mostra a textura real da cidade (CityBuilder.MapTexture), gira com o jogador (ou fica com o norte para
    /// cima, opção em Configurações > Interface), aproxima a pé e afasta com a velocidade da moto.
    /// Amigos, garagens/oficinas/postos e o destino do GPS ficam presos na borda quadrada quando estão longe.
    /// Tocar no minimapa abre o mapa grande dentro do menu (HudConfig.cs).
    /// </summary>
    public partial class Hud
    {
        const float MiniSize = 236f, MiniRaio = 26f;
        const float MiniX = 24f + MiniSize * 0.5f, MiniY = -(20f + MiniSize * 0.5f);
        /// <summary>Escala do conteúdo do minimapa: 1 = 260 m de lado; menor = mostra mais área.</summary>
        float miniEscala = 1f;
        /// <summary>Rotação aplicada às posições (graus): o rumo do jogador, ou 0 com o norte fixo.</summary>
        float miniYaw;
        RectTransform miniSeta;

        static bool MiniNorteFixo
        {
            get => PlayerPrefs.GetInt("kx_mini_norte", 0) == 1;
            set { PlayerPrefs.SetInt("kx_mini_norte", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Pixels do minimapa por metro, já com o zoom atual.</summary>
        float MiniPpm => MiniSize / MiniMeters * miniEscala;

        /// <summary>Posição no minimapa de um ponto a (dx, dz) metros do jogador; longe = preso na borda quadrada.</summary>
        Vector2 MiniPos(float dx, float dz, float margem, out bool longe)
        {
            Vector2 d = Quaternion.Euler(0f, 0f, miniYaw) * new Vector3(dx * MiniPpm, dz * MiniPpm, 0f);
            float lim = MiniSize * 0.5f - margem;
            float m = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y));
            longe = m > lim;
            if (longe) d *= lim / m;
            return d;
        }

        void BuildMinimapa(Transform canvas)
        {
            var frame = Rect(canvas, "Minimapa", new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(MiniX, MiniY), new Vector2(MiniSize, MiniSize));
            var sombra = Img(frame, KxTema.Sombra, new Vector2(0f, -6f), Vector2.one * (MiniSize + 52f), new Color(0f, 0f, 0f, 0.5f), Image.Type.Sliced);
            sombra.raycastTarget = false;
            var mask = Img(frame, KxTema.RR, Vector2.zero, Vector2.one * MiniSize, CityMap.ForestColor, Image.Type.Sliced);   // cor da mata do mapa
            KxTema.Fatiar(mask, KxTema.RR, MiniRaio);
            mask.raycastTarget = true;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.gameObject.AddComponent<TapHandler>().onTap = AbrirMapaGrande;
            mask.gameObject.AddComponent<HudToque>().escala = 0.97f;

            miniRotator = Rect(mask.transform, "Rotator", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            miniImage = Rect(miniRotator, "Mapa", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * mapSize * (MiniSize / MiniMeters));
            var ri = miniImage.gameObject.AddComponent<RawImage>();
            ri.texture = mapTex; ri.raycastTarget = false; ri.color = Color.white;

            // moldura: borda fina clara + detalhe azul no canto de baixo
            var borda = Img(frame, KxTema.RRBorda, Vector2.zero, Vector2.one * MiniSize, KxTema.ComAlfa(Color.Lerp(KxTema.Branco, KxTema.Azul2, 0.45f), 0.6f), Image.Type.Sliced);
            KxTema.Fatiar(borda, KxTema.RRBorda, MiniRaio); borda.raycastTarget = false;
            // detalhe azul discreto: faixa curta centrada na borda de baixo
            var detalhe = Img(frame, KxTema.Pilula, new Vector2(0f, -MiniSize * 0.5f + 1.5f), new Vector2(72f, 3f), KxTema.Azul, Image.Type.Sliced);
            KxTema.Fatiar(detalhe, KxTema.Pilula, 1.5f); detalhe.raycastTarget = false;

            // jogador: brilho azul + seta (gira só com o norte fixo)
            var seta = Rect(frame, "Jogador", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Img(seta, KxTema.Brilho, Vector2.zero, new Vector2(64f, 64f), KxTema.ComAlfa(KxTema.Azul, 0.45f)).raycastTarget = false;
            Img(seta, sArrow, new Vector2(0f, 2f), new Vector2(30f, 34f), Color.white).raycastTarget = false;
            Img(seta, sArrow, new Vector2(0f, 2f), new Vector2(22f, 25f), KxTema.Azul).raycastTarget = false;
            miniSeta = seta;

            // N: anda no perímetro quadrado, sempre apontando para o norte do mundo
            var nBg = Img(frame, KxTema.Circulo, Vector2.zero, new Vector2(32f, 32f), KxTema.ComAlfa(KxTema.Preto, 0.92f));
            Img(nBg.transform, KxTema.AnelFino, Vector2.zero, new Vector2(32f, 32f), KxTema.ComAlfa(KxTema.Azul2, 0.8f)).raycastTarget = false;
            northMarker = nBg.rectTransform;
            Txt(nBg.transform, "N", fontBold, 20, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 30f);
            BuildMiniExtras(frame);   // rota do GPS, alfinete, nome da rua e aviso de curva (HudMapa.cs)
            CamadaPropria(frame);   // gira e anda todo quadro
            Reg(frame, "Minimapa", "Minimapa"); PorEstado(frame, VisHud.Todos);
        }

        /// <summary>Posição, rotação e zoom do minimapa (chamado todo quadro pelo Update do Hud).</summary>
        void AtualizarMinimapa()
        {
            if (mapTex == null || miniImage == null || moto == null) return;
            var r = Rider.Instance;
            // a pé o mapa acompanha o piloto, montado/na garupa acompanha a moto
            Transform who = r != null && r.IsPillion && r.pillionHost != null ? r.pillionHost.transform
                : r != null && r.OnFoot && r.Walker != null ? r.Walker : moto.transform;
            Vector3 p = who.position;
            float yaw = who.eulerAngles.y;

            // zoom inteligente: perto a pé, afasta conforme a velocidade (vê a curva antes de chegar)
            float alvo = r != null && r.OnFoot && !r.IsPillion ? 1.35f : Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(30f, 130f, moto.SpeedKmh));
            miniEscala = Mathf.Lerp(miniEscala, alvo, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f));

            bool norte = MiniNorteFixo;
            miniYaw = norte ? 0f : yaw;
            Vector2 rel = (new Vector2(p.x, p.z) - mapCenter) / mapSize;
            miniImage.anchoredPosition = -rel * mapSize * (MiniSize / MiniMeters);
            miniRotator.localRotation = Quaternion.Euler(0f, 0f, miniYaw);
            miniRotator.localScale = new Vector3(miniEscala, miniEscala, 1f);
            if (miniSeta != null) miniSeta.localRotation = norte ? Quaternion.Euler(0f, 0f, -yaw) : Quaternion.identity;

            // "N" no perímetro do quadrado
            Vector2 n = Quaternion.Euler(0f, 0f, miniYaw) * Vector3.up;
            float lim = MiniSize * 0.5f - 20f;   // dentro da moldura, sem invadir os botões ao lado
            northMarker.anchoredPosition = n * (lim / Mathf.Max(Mathf.Abs(n.x), Mathf.Abs(n.y)));
            UpdateMapa(who);   // GPS, nome da rua e mapa grande (HudMapa.cs)
        }
    }
}
