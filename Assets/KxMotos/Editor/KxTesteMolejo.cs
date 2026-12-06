using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Compara o código ativo com a execução ARM64 original e verifica entradas físicas.</summary>
    public static class KxTesteMolejo
    {
        [Serializable] sealed class Amostra { public int frame; public float[] x, v, quadril, rotacao; }
        [Serializable] sealed class Ensaios { public Amostra[] aceleracao, freada, curva, impacto; }
        [Serializable] sealed class Contrapeso { public int frame; public float roll, rate, body; }
        [Serializable] sealed class Golden { public Ensaios ensaios; public Contrapeso[] contrapeso; }
        static StringBuilder log;
        static int passou, falhou;

        [MenuItem("KxMotos/Teste do molejo do piloto")]
        public static void Menu() => Executar(false);
        public static void Batch() => Executar(true);
        static void Executar(bool batch)
        {
            log = new StringBuilder("KxMotos — molejo do piloto\n"); passou = falhou = 0;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            try
            {
                var g = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(root, "Tools/AnalisePG2/golden_molejo_arm64.json")));
                Teste("aceleração: paridade ARM64", () => Comparar(Vector3.forward * 5f, g.ensaios.aceleracao));
                Teste("freada: paridade ARM64", () => Comparar(Vector3.back * 7f, g.ensaios.freada));
                Teste("curva: paridade ARM64", () => Comparar(Vector3.right * 6f, g.ensaios.curva));
                Teste("impacto: paridade ARM64", () => Comparar(Vector3.up * 15f, g.ensaios.impacto));
                Teste("troca de contrapeso no grau: paridade ARM64", () =>
                {
                    var c = new ContrapesoPilotoPG2(); float prev = 0f; int j = 0;
                    for (int frame = 1; frame <= 150; frame++)
                    {
                        float roll = frame <= 50 ? 12f * Mathf.Min(frame / 25f, 1f) : 12f - 24f * Mathf.Min((frame-50) / 60f, 1f);
                        float result = c.Passo(roll, (roll-prev)/0.01f, 0f, frame<=50?1f:-1f, 1f, 0.01f);
                        prev = roll;
                        if (j < g.contrapeso.Length && frame == g.contrapeso[j].frame)
                            Perto(result, g.contrapeso[j++].body, 0.0002f, "contrapeso");
                    }
                    Exigir(j == g.contrapeso.Length, "faltaram amostras nativas");
                });
                Teste("mola estável em 30/60/120 FPS", () =>
                {
                    Vector3 referencia = Vector3.zero;
                    foreach (int fps in new[] { 30, 60, 120 })
                    {
                        var m = new MolejoPG2();
                        for (int i = 0; i < fps; i++) m.Avancar(new Vector3(6f,12f,-7f),1f/fps);
                        if (fps == 30) referencia = m.X;
                        else Perto(Vector3.Distance(m.X,referencia),0f,0.00001f,"posição por FPS");
                    }
                });
                Teste("aceleração no chassi e retorno em curva constante", () =>
                {
                    var m = new MolejoPG2(); Vector3 v = Vector3.zero;
                    Quaternion q = Quaternion.Euler(0f,90f,0f);
                    m.Amostrar(v,q,true,Vector3.up,0.01f);
                    for (int i = 0; i < 50; i++) { v += q * new Vector3(0f,0f,0.05f); m.Amostrar(v,q,true,Vector3.up,0.01f); }
                    Exigir(m.Entrada.z > 4.9f && Mathf.Abs(m.Entrada.x) < 0.001f,"aceleração mudou com a orientação da moto");
                    m.Reset(); v = Vector3.zero; m.Amostrar(v,Quaternion.identity,true,Vector3.up,0.01f);
                    for (int i = 0; i < 800; i++) { v.x += 0.06f; m.Amostrar(v,Quaternion.identity,true,Vector3.up,0.01f); }
                    Exigir(Mathf.Abs(m.Entrada.x)<0.001f,"força centrípeta deixou o piloto permanentemente empurrado");
                });
                Teste("queda livre e amortecimento do pouso", () =>
                {
                    var m = new MolejoPG2(); Vector3 v=Vector3.zero;
                    m.Amostrar(v,Quaternion.identity,true,Vector3.up,0.01f);
                    for (int i=0;i<50;i++) { v.y -= 0.0981f; m.Amostrar(v,Quaternion.identity,false,Vector3.up,0.01f); }
                    Perto(m.Entrada.y,0f,0.0001f,"queda livre");
                    m.Amostrar(Vector3.zero,Quaternion.identity,true,Vector3.up,0.01f);
                    Exigir(m.V.y<0f,"pouso não comprimiu o corpo");
                    for(int i=0;i<300;i++)m.Avancar(Vector3.zero,0.01f);
                    Exigir(m.X.magnitude<0.0001f,"corpo não assentou após pousar");
                });
                Teste("reset, pausa e parada sem oscilação artificial", () =>
                {
                    var m = new MolejoPG2();
                    for(int i=0;i<30;i++)m.Avancar(Vector3.forward*8f,0.01f);
                    Vector3 antes=m.X; m.Avancar(Vector3.back*8f,0f);
                    Exigir(m.X==antes,"pausa avançou a mola"); m.Reset();
                    for(int i=0;i<1200;i++)m.Avancar(Vector3.zero,1f/60f);
                    Exigir(m.Quadril==Vector3.zero && m.X==Vector3.zero && m.Arfagem==0f,"balanço inventado em repouso");
                });
                Teste("reduções no grau e na primeira pessoa", () =>
                {
                    var normal=new MolejoPG2();var grau=new MolejoPG2();var fp=new MolejoPG2();
                    for(int i=0;i<50;i++) { normal.Avancar(Vector3.back*7f,0.01f);grau.Avancar(Vector3.back*7f,0.01f,1f);fp.Avancar(Vector3.back*7f,0.01f,0f,true); }
                    Perto(grau.Arfagem,normal.Arfagem*0.25f,0.00001f,"grau");
                    Perto(fp.Arfagem,normal.Arfagem*0.4f,0.00001f,"primeira pessoa");
                });
            }
            catch(Exception e) { falhou++; log.AppendLine(e.ToString()); }
            log.AppendLine($"RESULTADO: {passou} passaram; {falhou} falharam.");
            Directory.CreateDirectory(Path.Combine(root,"Logs"));
            File.WriteAllText(Path.Combine(root,"Logs/teste_molejo.txt"),log.ToString()); Debug.Log(log.ToString());
            if(batch)EditorApplication.Exit(falhou==0?0:1);
        }
        static void Comparar(Vector3 entrada, Amostra[] samples)
        {
            var m = new MolejoPG2(); int j=0;
            for(int frame=1;frame<=150;frame++)
            {
                m.Avancar(frame<=50?entrada:Vector3.zero,0.01f);
                if(j>=samples.Length || frame!=samples[j].frame)continue;
                var s=samples[j++];
                for(int axis=0;axis<3;axis++)
                {
                    Perto(m.X[axis],s.x[axis],0.00001f,"mola"); Perto(m.V[axis],s.v[axis],0.00001f,"velocidade");
                    Perto(m.Quadril[axis],s.quadril[axis],0.00001f,"quadril");
                }
                Perto(m.Arfagem,s.rotacao[0],0.0002f,"arfagem");Perto(m.Rolagem,s.rotacao[1],0.0002f,"rolagem");Perto(m.Aceno,s.rotacao[2],0.0002f,"cabeça");
            }
            Exigir(j==samples.Length,"faltaram amostras da mola");
        }
        static void Teste(string nome,Action run) { try { run();passou++;log.AppendLine("OK "+nome); } catch(Exception e) { falhou++;log.AppendLine("FALHOU "+nome+": "+e.Message); } }
        static void Exigir(bool ok,string msg) { if(!ok)throw new InvalidOperationException(msg); }
        static void Perto(float value,float expected,float tolerance,string label) => Exigir(!float.IsNaN(value)&&Mathf.Abs(value-expected)<=tolerance,$"{label}: {value} != {expected}");
    }
}
