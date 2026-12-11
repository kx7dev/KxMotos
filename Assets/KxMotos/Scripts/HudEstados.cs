using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>Em que situação o jogador está, do ponto de vista do HUD.</summary>
    public enum EstadoHud { APe, Pilotando, Garupa, Montando, Descendo, Caido, MotoTombada, LevantandoMoto, Menu, Mapa, Local, Personalizando }

    /// <summary>Em quais grupos de estado um elemento do HUD aparece.</summary>
    [Flags]
    public enum VisHud
    {
        Nenhum = 0,
        Pilotando = 1,
        APe = 2,
        Garupa = 4,
        /// <summary>Subindo, descendo, caído, levantando a moto: só o essencial (minimapa, carteira, avisos).</summary>
        Transicao = 8,
        Todos = Pilotando | APe | Garupa | Transicao,
    }

    /// <summary>
    /// HUDStateController: decide o estado do jogador a cada quadro (Rider/MotoController/menus) e mostra só
    /// os controles daquele estado, com esmaecimento curto. Um elemento que some solta na hora qualquer dedo
    /// que estava nele (TouchButton.Soltar / VirtualStick.Soltar), então nada fica acelerado ou freado preso.
    /// Também solta tudo quando o app perde o foco ou vai para segundo plano (iOS).
    /// </summary>
    public partial class Hud
    {
        sealed class ItemEstado
        {
            public RectTransform rt;
            public VisHud vis;
            public CanvasGroup cg;
            /// <summary>Outro código liga/desliga o objeto (garupa, microfone, aviso): aqui só alfa e toque.</summary>
            public bool proprio;
            public TouchButton[] botoes;
            public VirtualStick[] sticks;
            public BotaoSegurar[] segurar;
            public bool visivel = true;
        }

        readonly List<ItemEstado> itensEstado = new List<ItemEstado>();
        /// <summary>Estado atual do HUD (atualizado no Update do HUD).</summary>
        public static EstadoHud Estado { get; private set; } = EstadoHud.Pilotando;
        /// <summary>Menu, mapa, garagem/oficina ou editor de HUD aberto: os comandos locais não valem (MotoInput).</summary>
        public static bool ComandosBloqueados { get; private set; }
        VisHud visAtual = VisHud.Pilotando;
        /// <summary>Editor de HUD: qual layout está sendo personalizado (pilotando, a pé ou garupa).</summary>
        VisHud visEdicao = VisHud.Pilotando;

        /// <summary>Registra um elemento no controle de estados.</summary>
        void PorEstado(RectTransform rt, VisHud vis, bool proprio = false)
        {
            if (rt == null) return;
            // sem "??": o GetComponent da Unity devolve um nulo falso no editor
            if (!rt.TryGetComponent(out CanvasGroup cg)) cg = rt.gameObject.AddComponent<CanvasGroup>();
            itensEstado.Add(new ItemEstado
            {
                rt = rt, vis = vis, cg = cg, proprio = proprio,
                botoes = rt.GetComponentsInChildren<TouchButton>(true),
                sticks = rt.GetComponentsInChildren<VirtualStick>(true),
                segurar = rt.GetComponentsInChildren<BotaoSegurar>(true),
            });
        }

        /// <summary>Em que grupo um elemento registrado aparece (o editor de HUD usa para filtrar).</summary>
        VisHud VisDe(RectTransform rt)
        {
            foreach (var i in itensEstado) if (i.rt == rt) return i.vis;
            return VisHud.Todos;
        }

        EstadoHud CalcularEstado()
        {
            if (layoutEditing) return EstadoHud.Personalizando;
            if (MenuAberto) return EstadoHud.Menu;
            if (BigMapOpen) return EstadoHud.Mapa;
            if (LocalOpen) return EstadoHud.Local;
            var r = Rider.Instance;
            if (r == null) return EstadoHud.Pilotando;
            if (r.IsPillion) return EstadoHud.Garupa;
            switch (r.Etapa)
            {
                case EtapaPiloto.Pilotando: return moto != null && moto.Fallen ? EstadoHud.Caido : EstadoHud.Pilotando;
                case EtapaPiloto.Montando: return EstadoHud.Montando;
                case EtapaPiloto.Descendo: return EstadoHud.Descendo;
                case EtapaPiloto.Caido: return EstadoHud.Caido;
                case EtapaPiloto.LevantandoMoto: return EstadoHud.LevantandoMoto;
                default: return moto != null && moto.Fallen ? EstadoHud.MotoTombada : EstadoHud.APe;
            }
        }

        static VisHud VisDoEstado(EstadoHud e)
        {
            switch (e)
            {
                case EstadoHud.Pilotando: return VisHud.Pilotando;
                case EstadoHud.APe:
                case EstadoHud.MotoTombada: return VisHud.APe;
                case EstadoHud.Garupa: return VisHud.Garupa;
                case EstadoHud.Menu:
                case EstadoHud.Mapa:
                case EstadoHud.Local: return VisHud.Nenhum;   // o HUD inteiro some (MenusPorCima)
                default: return VisHud.Transicao;
            }
        }

        void UpdateEstados()
        {
            var novo = CalcularEstado();
            if (novo != Estado)
            {
                Estado = novo;
                if (novo == EstadoHud.Menu || novo == EstadoHud.Mapa || novo == EstadoHud.Local) SoltarControles();
            }
            ComandosBloqueados = layoutEditing || MenuAberto || LocalOpen
                || OnlineOpen || CodigoOpen || MolejoOpen;
            // menus cobrem o HUD inteiro: mantém o último layout por baixo (sem piscar ao fechar)
            if (Estado == EstadoHud.Personalizando) visAtual = visEdicao;
            else
            {
                var v = VisDoEstado(Estado);
                if (v != VisHud.Nenhum) visAtual = v;
            }

            float passo = KxTema.ReduzirAnimacoes ? 1f : Time.unscaledDeltaTime / Mathf.Max(0.01f, KxTema.DurMedia);
            foreach (var it in itensEstado)
            {
                if (it.rt == null) continue;
                bool ver = (it.vis & visAtual) != 0;
                if (ver != it.visivel)
                {
                    it.visivel = ver;
                    if (!ver) Soltar(it);
                    else if (!it.proprio && !it.rt.gameObject.activeSelf) { it.cg.alpha = 0f; it.rt.gameObject.SetActive(true); }
                    it.cg.blocksRaycasts = it.cg.interactable = ver;
                }
                float alvo = ver ? 1f : 0f;
                if (!Mathf.Approximately(it.cg.alpha, alvo)) it.cg.alpha = Mathf.MoveTowards(it.cg.alpha, alvo, passo);
                if (!ver && !it.proprio && it.cg.alpha <= 0f && it.rt.gameObject.activeSelf) it.rt.gameObject.SetActive(false);
            }
        }

        static void Soltar(ItemEstado it)
        {
            foreach (var b in it.botoes) if (b != null) b.Soltar();
            foreach (var s in it.sticks) if (s != null) s.Soltar();
            foreach (var s in it.segurar) if (s != null) s.Soltar();
        }

        /// <summary>Solta todos os controles de toque (menu aberto, app em segundo plano, troca de moto...).</summary>
        void SoltarControles()
        {
            foreach (var it in itensEstado) Soltar(it);
            foreach (var b in GetComponentsInChildren<TouchButton>(true)) b.Soltar();
            if (stick != null) stick.Soltar();
        }

        void OnApplicationFocus(bool foco) { if (!foco) SoltarControles(); }
        void OnApplicationPause(bool pausado) { if (pausado) SoltarControles(); }

        /// <summary>Nome do estado em português (testes e editor de HUD).</summary>
        public static string NomeEstado(EstadoHud e) => e switch
        {
            EstadoHud.APe => "A pé",
            EstadoHud.Pilotando => "Pilotando",
            EstadoHud.Garupa => "Na garupa",
            EstadoHud.Montando => "Subindo na moto",
            EstadoHud.Descendo => "Descendo da moto",
            EstadoHud.Caido => "Caído",
            EstadoHud.MotoTombada => "Moto tombada",
            EstadoHud.LevantandoMoto => "Levantando a moto",
            EstadoHud.Menu => "Configurações",
            EstadoHud.Mapa => "Mapa",
            EstadoHud.Local => "Garagem / oficina",
            _ => "Personalizando HUD",
        };
    }
}
