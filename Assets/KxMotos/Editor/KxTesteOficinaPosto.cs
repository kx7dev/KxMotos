using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public static class KxTesteOficinaPosto
    {
        static int testes;
        static readonly StringBuilder log = new StringBuilder();
        static void Conferir(bool ok, string nome)
        {
            testes++; log.AppendLine((ok ? "OK " : "FALHOU ") + nome);
            if (!ok) throw new Exception(nome);
        }
        [MenuItem("KxMotos/Teste da oficina e combustível")]
        public static void Rodar()
        {
            testes = 0; log.Clear();
            var t = new TanqueMoto(10f, 12f); Conferir(t.litros == 10f, "Capacidade limita o volume");
            t.Consumir(3600f, 1f); Conferir(Mathf.Abs(t.litros - 9f) < 0.0001f, "L/h convertido para segundos");
            t.Consumir(-100f, 30f); Conferir(t.litros == 9f, "Consumo negativo não cria combustível");
            t.Consumir(float.NaN, 3f); Conferir(t.litros == 9f, "Entrada não finita é ignorada");
            t.Consumir(360000f, 10f); Conferir(t.Vazio && t.litros == 0f, "Tanque não fica negativo");
            Conferir(t.Abastecer(20f) == 10f && t.litros == 10f, "Bomba não ultrapassa capacidade");
            Conferir(TanqueMoto.Vazao(0f, 0.1f, 0f, 13.2f, 0.3f, false) > 0f, "Marcha lenta consome");
            Conferir(TanqueMoto.Vazao(50f, 0.8f, 1f, 13.2f, 0.3f, false) > TanqueMoto.Vazao(50f, 0.8f, 0.2f, 13.2f, 0.3f, false), "Carga aumenta vazão");
            Conferir(TanqueMoto.Vazao(50f, 0.8f, 1f, 13.2f, 0.3f, true) == 0f, "Corte de combustível zera vazão");

            var a = new RemapAjuste().Copia(); var copia = a.Copia(); copia.mapaTorque[3] = 20;
            Conferir(a.mapaTorque[3] == 0 && !a.Igual(copia), "Rascunho do remap é independente e detecta células");
            Conferir(Mathf.Abs(RemapAjuste.FatorTorque(default, copia, 0.5f) / RemapAjuste.FatorTorque(default, a, 0.5f) - 1.2f) < 0.0001f, "Mapa editado altera torque na célula de giro/carga");
            Conferir(RemapAjuste.FatorTorque(default, copia, 0.5f, 0.25f) == RemapAjuste.FatorTorque(default, a, 0.5f, 0.25f), "Célula não altera outras cargas");
            copia.mapaTorque[3] = 999; Conferir(copia.Copia().mapaTorque[3] == 20, "Mapa sanitiza ganhos fora do limite");
            copia = a.Copia(); copia.mapaAvanco[7] = 3;
            Conferir(RemapAjuste.Avanco(copia, 0, 1f, 1f) - RemapAjuste.Avanco(a, 0, 1f, 1f) == 3f, "Avanço usa o mapa editado");
            var turbo = new MotoMods { turbo = 2 }; var pressao = a.Copia(); pressao.pressaoTurbo = 0.5f;
            Conferir(Mathf.Abs(RemapAjuste.FatorTurboCheio(turbo, pressao) - 1.3f) < 0.0001f, "Dinamômetro usa pressão parcial do turbo");
            Conferir(RemapAjuste.FatorTurboCheio(default, pressao) == 1f, "Sem turbo não perde torque ao baixar alvo de pressão");
            Conferir(RemapAjuste.FatorTorque(default, copia, 1f) != RemapAjuste.FatorTorque(default, a, 1f), "Mapa de avanço participa da combustão simulada");

            const int id = 9980, id2 = 9981;
            var chaves = new[] { "kx_combustivel_" + id, "kx_combustivel_" + id2, "kx_remapaj_" + id, "kx_remapmapa_" + id };
            var backup = new Dictionary<string, string>(); var existentes = new HashSet<string>();
            foreach (var k in chaves) if (PlayerPrefs.HasKey(k)) { existentes.Add(k); backup[k] = PlayerPrefs.GetString(k, ""); }
            float f0 = PlayerPrefs.GetFloat(chaves[0]), f1 = PlayerPrefs.GetFloat(chaves[1]); int legado = PlayerPrefs.GetInt(chaves[2]);
            var go = new GameObject("Teste combustível");
            try
            {
                RemapAjuste.Salvar(id, copia); var relido = RemapAjuste.Carregar(id);
                Conferir(relido.Igual(copia), "Mapa completo persiste sem perder células");
                var m = go.AddComponent<MotoController>(); m.enabled = false;
                typeof(MotoController).GetField("rb", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m, go.GetComponent<Rigidbody>());
                m.ConfigurarCombustivel(id); m.Tanque.Consumir(3600000f, 1f); m.DesligarMotor();
                Conferir(!m.LigarMotor(), "Tanque vazio impede partida");
                Conferir((float)typeof(MotoController).GetMethod("DriveForce", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, null) == 0f, "Motor desligado não aplica tração");
                m.ResetTo(Vector3.zero, Quaternion.identity); Conferir(m.Tanque.Vazio && !m.EngineOn, "Reset não abastece nem liga tanque vazio");
                var bomba = new Locais.Local { tipo = Locais.Tipo.Posto, centro = Vector3.zero, porta = Vector3.zero, dentro = Vector3.zero };
                Conferir(m.ComecarAbastecimento(bomba, 2f) == null, "Bomba inicia com moto parada");
                m.AvancarAbastecimento(0.5f); float entregue = m.Tanque.litros;
                Conferir(Mathf.Abs(entregue - 0.35f) < 0.0001f, "Bomba entrega vazão progressiva");
                m.PararAbastecimento(); Conferir(m.Tanque.litros == entregue && !m.Abastecendo, "Cancelamento conserva litros entregues");
                Conferir(m.LigarMotor(), "Partida funciona após abastecer");
                m.ConfigurarCombustivel(id2); m.ConfigurarCombustivel(id);
                Conferir(Mathf.Abs(m.Tanque.litros - entregue) < 0.0001f, "Troca de moto conserva tanque por identidade");
                m.DesligarMotor(); float antes = m.Tanque.litros;
                typeof(MotoController).GetMethod("PassoCombustivel", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, new object[] { 20f });
                Conferir(m.Tanque.litros == antes, "Motor desligado não drena tanque");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                foreach (var k in chaves) if (!existentes.Contains(k)) PlayerPrefs.DeleteKey(k);
                if (existentes.Contains(chaves[0])) PlayerPrefs.SetFloat(chaves[0], f0);
                if (existentes.Contains(chaves[1])) PlayerPrefs.SetFloat(chaves[1], f1);
                if (existentes.Contains(chaves[2])) PlayerPrefs.SetInt(chaves[2], legado);
                if (existentes.Contains(chaves[3])) PlayerPrefs.SetString(chaves[3], backup[chaves[3]]);
                PlayerPrefs.Save();
            }
            var antigos = new List<Locais.Local>(Locais.Todos); Locais.Todos.Clear();
            try
            {
                LocaisMapa.Montar(KxMapas.ProjetoGrau2);
                Conferir(Locais.Todos.FindAll(l => l.tipo == Locais.Tipo.Posto).Count == 4, "Quatro bombas registradas");
                Conferir(Locais.Todos.FindAll(l => l.noMapa).Count == 2, "Somente oficina e posto no mapa");
                var bombas = Locais.Todos.FindAll(l => l.tipo == Locais.Tipo.Posto);
                Vector3[] pos = { new Vector3(-113.9f,-2.5f,446.8f), new Vector3(-118.3f,-2.5f,443.5f), new Vector3(-113.2f,-2.5f,458.6f), new Vector3(-117.6f,-2.5f,455.2f) };
                float[] yaw = {117f,108f,301f,294f};
                for (int i = 0; i < 4; i++) Conferir(bombas[i].centro == pos[i] && bombas[i].yaw == yaw[i], "Posição e rotação da bomba " + (i+1));
            }
            finally
            {
                var raiz = GameObject.Find("LocaisDoMapa"); if (raiz != null) UnityEngine.Object.DestroyImmediate(raiz);
                Locais.Todos.Clear(); Locais.Todos.AddRange(antigos);
            }
            log.AppendLine(testes + " testes passaram.");
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/teste_oficina_posto.txt", log.ToString()); Debug.Log(log.ToString());
        }
        public static void Batch()
        {
            try { Rodar(); EditorApplication.Exit(0); }
            catch (Exception e) { Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/teste_oficina_posto.txt", log + "\n" + e); Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
