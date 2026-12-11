using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Curvas a pé com a câmera do jogo ligada (etapas 40 a 49, grava curvas.csv): segurar W+D, toques curtos de lado, ziguezague,
    /// meia-volta correndo e parede atrás da câmera. Mede por quadro:
    /// - tombo: inclinação lateral do corpo inteiro (modelo) e do tronco (bacia → pescoço, média de uma passada);
    /// - giro do corpo e da câmera (graus/s) e a aceleração do giro;
    /// - câmera: tremor (mudança de velocidade de um quadro para o outro) e posição do piloto na tela.
    /// </summary>
    public static partial class KxTesteAnimacoesMixamo
    {
        static bool CameraDoJogo => etapa >= 0 && etapa < roteiro.Count && roteiro[etapa].nome.StartsWith("4", StringComparison.Ordinal);

        static void LigarCamera(Vector3 onde, float yaw)
        {
            ColocarAPe(onde, yaw);
            var chase = Camera.main.GetComponent<ChaseCamera>();
            typeof(ChaseCamera).GetField("wasWalking", Privado).SetValue(chase, false);
            chase.walker = Campo<Transform>("walker");
            chase.enabled = true;
            curva.Clear();
        }

        static IEnumerable<Etapa> EtapasCurvas()
        {
            Etapa E(string nome, float dur, Action<float> roda, float[] fotos, Vector3? onde = null, float yaw = 0f) => new Etapa
            {
                nome = nome, duracao = dur, medir = "curva", aoComecar = () => LigarCamera(onde ?? new Vector3(-25f, 0f, 30f), yaw),
                aoRodar = roda, estadosEsperados = new[] { "Passos" }, fotos = fotos,
            };
            float D(float t, float a, float b) => t >= a && t < b ? 1f : 0f;
            yield return E("40_andar_W_WD", 6f, t => Mover(D(t, 2f, 4.5f), 1f), new[] { 2.4f, 3.5f });
            yield return E("41_correr_W_WD", 6.5f, t => Mover(D(t, 2f, 5f), 1f, true), new[] { 2.2f, 2.5f, 3.5f, 4.8f });
            yield return E("42_sprint_W_WD", 6.5f, t => Mover(D(t, 2f, 5f), 1f, true, true), new[] { 2.3f, 3f, 4.5f });
            yield return E("43_correr_toques", 6f, t => Mover(D(t, 1.6f, 1.85f) - D(t, 2.6f, 2.85f) + D(t, 3.4f, 3.6f) - D(t, 4.2f, 4.4f), 1f, true), new[] { 1.8f, 2.8f });
            yield return E("44_correr_ziguezague", 6.5f, t => Mover(t < 1.5f ? 0f : Mathf.Repeat(t, 1.2f) < .6f ? 1f : -1f, 1f, true), new[] { 2.2f, 2.8f });
            yield return E("45_correr_meia_volta", 5.5f, t => Mover(0f, t < 2f ? 1f : -1f, true), new[] { 2.2f, 2.5f, 2.9f });
            yield return E("46_correr_D", 5.5f, t => Mover(t < 1.5f ? 0f : 1f, t < 1.5f ? 1f : 0f, true), new[] { 1.8f, 3f });
            yield return E("47_correr_parar", 4.5f, t => Mover(0f, t < 2.2f ? 1f : 0f, true), new[] { .5f, 2.35f, 2.8f });
            yield return E("48_salto_correndo", 4.5f, t => { Mover(0f, 1f, true); if (t > 2f && t < 2.02f) Pular(); }, new[] { 2.3f });
            // parado de costas para o muro baixo não serve: usa a plataforma alta (3,5 m) atrás da câmera e sai correndo rente a ela
            yield return E("49_parede", 4.5f, t => Mover(t < .8f ? 0f : 1f, t < .8f ? 0f : .4f, true), new[] { .6f, 1.5f }, new Vector3(-24f, 0f, 14.2f));
            // olhar em volta com o mouse andando: sobe e desce a visão e gira a câmera
            yield return E("49b_olhar", 5f, t =>
            {
                Mover(0f, 1f);
                var chase = Camera.main.GetComponent<ChaseCamera>();
                typeof(ChaseCamera).GetField("idleTimer", Privado).SetValue(chase, 0f);
                typeof(ChaseCamera).GetField("orbitPitch", Privado).SetValue(chase, 10f - 38f * Mathf.Sin(t * 1.5f));
            }, new[] { 1.05f, 3.15f });
        }

        struct QuadroCurva { public float t, tomboModelo, tomboTronco, yaw, camYaw, vel, g; public Vector3 cam, tela; public Quaternion camRot; }
        static readonly List<QuadroCurva> curva = new List<QuadroCurva>();
        static readonly StringBuilder curvasCsv = new StringBuilder("etapa;t;vel;tomboModelo;tomboTronco;yaw;camYaw;telaX;telaY;camDist" + Environment.NewLine);

        static void MedirCurva(Etapa et, float t)
        {
            if (et.medir != "curva" || Estado() != "Walking") return;
            Transform w = Campo<Transform>("walker"), p = Campo<Transform>("pelvis"), n = Campo<Transform>("neck"), m = Campo<Transform>("model");
            var c = Camera.main;
            float yaw = Campo<float>("walkYaw");
            Quaternion desfaz = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            Quaternion corpo = desfaz * m.rotation * Quaternion.Inverse(Campo<Quaternion>("modelLocal0"));
            Vector3 cima = corpo * Vector3.up, tronco = desfaz * (n.position - p.position);
            var q = new QuadroCurva
            {
                t = t, vel = Campo<float>("animSpeed"), tomboModelo = Mathf.Atan2(cima.x, cima.y) * Mathf.Rad2Deg, tomboTronco = Mathf.Atan2(tronco.x, tronco.y) * Mathf.Rad2Deg,
                yaw = yaw, camYaw = c.transform.eulerAngles.y, cam = c.transform.position, camRot = c.transform.rotation, tela = c.WorldToViewportPoint(w.position + Vector3.up * 1.2f),
            };
            curva.Add(q);
            curvasCsv.AppendLine(string.Format(inv, "{0};{1:F3};{2:F2};{3:F2};{4:F2};{5:F1};{6:F1};{7:F3};{8:F3};{9:F2}", et.nome, t, q.vel, q.tomboModelo, q.tomboTronco, q.yaw, q.camYaw, q.tela.x, q.tela.y,
                Vector3.Distance(q.cam, w.position + Vector3.up * 1.5f)));
        }

        static void ConcluirCurva(Etapa et, StringBuilder linha)
        {
            if (et.medir != "curva" || curva.Count < 60) return;
            const int passada = 22;   // ~um ciclo de corrida: tira o balanço normal do tronco
            float modelo = 0f, tronco = 0f, giro = 0f, giroCam = 0f, acel = 0f, tremor = 0f, tremorRot = 0f, xMin = 9f, xMax = -9f, yMin = 9f, yMax = -9f;
            string onde = "";
            for (int i = 3; i < curva.Count; i++)
            {
                var a = curva[i - 1]; var b = curva[i];
                if (b.t < .5f) continue;
                if (Mathf.Abs(b.tomboModelo) > modelo) { modelo = Mathf.Abs(b.tomboModelo); onde = string.Format(inv, "t {0:F2}", b.t); }
                if (i >= passada) tronco = Mathf.Max(tronco, Mathf.Abs(curva.Skip(i - passada).Take(passada).Average(x => x.tomboTronco)));
                float w1 = Mathf.DeltaAngle(a.yaw, b.yaw) * 60f, w0 = Mathf.DeltaAngle(curva[i - 2].yaw, a.yaw) * 60f;
                giro = Mathf.Max(giro, Mathf.Abs(w1)); acel = Mathf.Max(acel, Mathf.Abs(w1 - w0) * 60f);
                float c1 = Mathf.DeltaAngle(a.camYaw, b.camYaw) * 60f, c0 = Mathf.DeltaAngle(curva[i - 2].camYaw, a.camYaw) * 60f;
                giroCam = Mathf.Max(giroCam, Mathf.Abs(c1)); tremorRot = Mathf.Max(tremorRot, Mathf.Abs(c1 - c0));
                tremor = Mathf.Max(tremor, ((b.cam - a.cam) - (a.cam - curva[i - 2].cam)).magnitude * 60f);
                xMin = Mathf.Min(xMin, b.tela.x); xMax = Mathf.Max(xMax, b.tela.x); yMin = Mathf.Min(yMin, b.tela.y); yMax = Mathf.Max(yMax, b.tela.y);
            }
            float volta = 0f; for (int i = 1; i < curva.Count; i++) volta += Mathf.DeltaAngle(curva[i - 1].yaw, curva[i].yaw);
            linha.Append(string.Format(inv, " | TOMBO corpo {0:F1}° ({1}), tronco {2:F1}° | giro corpo até {3:F0}°/s (arranque {4:F0}°/s²), total {5:F0}° | câmera gira até {6:F0}°/s, degrau {7:F0}°/s e {8:F2} m/s num quadro | piloto na tela x {9:F2}-{10:F2} y {11:F2}-{12:F2}",
                modelo, onde, tronco, giro, acel, volta, giroCam, tremorRot, tremor, xMin, xMax, yMin, yMax));
            if (modelo > 1.5f) problemas.Add(string.Format(inv, "{0}: corpo tomba {1:F1}° de lado sobre os pés", et.nome, modelo));
            if (tronco > 9f) problemas.Add(string.Format(inv, "{0}: tronco tomba {1:F1}° de lado", et.nome, tronco));
            if (tremor > 2.5f) problemas.Add(string.Format(inv, "{0}: câmera deu um tranco de {1:F2} m/s", et.nome, tremor));
            if (tremorRot > 12f) problemas.Add(string.Format(inv, "{0}: giro da câmera deu um tranco de {1:F0}°/s", et.nome, tremorRot));
        }

        static void GravarCurvas() { if (saida != null) File.WriteAllText(Path.Combine(saida, "curvas.csv"), curvasCsv.ToString()); }

        /// <summary>O que o jogador vê: a própria câmera do jogo.</summary>
        static void FotoDoJogo(string nome)
        {
            if (!CameraDoJogo) return;
            var c = Camera.main;
            FotoDe(c, nome + "_jogo", 960, 540);
        }
    }
}
