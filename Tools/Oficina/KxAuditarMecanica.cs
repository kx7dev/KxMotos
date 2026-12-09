#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Executar somente na cópia de QA. Nunca altera os saves do produto.
public sealed class KxAuditarMecanica : MonoBehaviour
{
    const string Flag = "kx_auditar_mecanica";
    const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic;
    readonly StringBuilder log = new StringBuilder("moto;renderer;escala;erro_bake_false_m;erro_bake_true_m\n");
    [Serializable] sealed class Roda {public Vector3 centro,eixo;public float raio;}
    [Serializable] sealed class Pose {public string estado;public float heave,arfagem;public Roda[] rodas;}
    [Serializable]sealed class Preferencia{public string chave,valor;}
    [Serializable]sealed class Preferencias{public Preferencia[] dados;}
    static readonly Dictionary<Renderer,int> classes=new Dictionary<Renderer,int>();
    static string PastaEstados()
    {
        var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-pastaGeometria");return i>=0&&i+1<args.Length?Path.GetFullPath(args[i+1]):"Logs/mecanica/estados";
    }
    public static void Batch()
    {
        PlayerSettings.companyName = "kx-validacao-local";
        PlayerSettings.productName = "KxMotos-Mecanica-Codex";
        var args=Environment.GetCommandLineArgs();int pref=Array.IndexOf(args,"-xjPreferencias");
        if(pref>=0&&pref+1<args.Length)
        {
            // Copia apenas as duas escolhas da moto para o namespace de QA.
            // Não grava nem limpa as preferências do produto original.
            var dados=JsonUtility.FromJson<Preferencias>("{\"dados\":"+File.ReadAllText(args[pref+1])+"}");
            foreach(var p in dados.dados)if(p.chave=="kx_montagem_0"||p.chave=="kx_personalizacao_0")PlayerPrefs.SetString(p.chave,p.valor);
        }
        KxGame.ModoCidade = false; KxGame.MotoEscolhida = 0;
        SessionState.SetBool(Flag, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Inicio() { if (SessionState.GetBool(Flag, false)) new GameObject("Auditoria mecânica").AddComponent<KxAuditarMecanica>(); }
    static object Call(object o, string metodo, params object[] args) => o.GetType().GetMethod(metodo, B).Invoke(o, args);
    static void Set(object o, string campo, object valor) => o.GetType().GetField(campo, B).SetValue(o, valor);
    IEnumerator Start()
    {
        float prazo = Time.realtimeSinceStartup + 180f;
        while (KxGame.Instance == null || KxGame.Instance.LocalMoto == null)
        {
            if (Time.realtimeSinceStartup > prazo) { EditorApplication.Exit(2); yield break; }
            yield return null;
        }
        var enumerador = Rodar(); int erros = 0;
        while (true)
        {
            bool continua; object atual = null;
            try { continua = enumerador.MoveNext(); if (continua) atual = enumerador.Current; }
            catch (Exception e) { Debug.LogException(e); log.AppendLine("EXCECAO;" + e); erros++; break; }
            if (!continua) break;
            yield return atual;
        }
        Directory.CreateDirectory("Logs/mecanica");
        File.WriteAllText("Logs/mecanica/bake.csv", log.ToString());
        SessionState.EraseBool(Flag); EditorApplication.Exit(erros == 0 ? 0 : 1);
    }
    IEnumerator Rodar()
    {
        for (int tipo = 0; tipo < KxGame.MotoNomes.Length; tipo++)
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-auditarXJ")>=0&&tipo!=0)continue;
            var argumentos=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(argumentos,"-tiposAuditoria");if(tipos>=0&&tipos+1<argumentos.Length&&!(","+argumentos[tipos+1]+",").Contains(","+tipo+","))continue;
            Call(KxGame.Instance, "MontarMoto", tipo); yield return null;
            var m = KxGame.Instance.LocalMoto;
            classes.Clear();
            m.enabled = false; m.input.enabled = false; m.GetComponent<Rigidbody>().isKinematic = true;
            m.ResetTo(Vector3.zero, Quaternion.identity); m.SetParked(false);
            m.GetComponent<MotoMontagem>().RestaurarTudo();
            yield return null;
            RegistrarMovimentos(m,tipo);
            foreach (var r in m.leanPivot.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.GetComponentInParent<Rider>() != null || r.sharedMesh == null || !r.sharedMesh.isReadable) continue;
                var src = r.sharedMesh; var pesos = src.boneWeights; var v = src.vertices;
                var binds = src.bindposes; var bones = r.bones;
                if (pesos.Length != v.Length || binds.Length == 0) continue;
                var sem = new Mesh(); var com = new Mesh(); r.BakeMesh(sem, false); r.BakeMesh(com, true);
                var v0 = sem.vertices; var v1 = com.vertices; float e0 = 0f, e1 = 0f;
                for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 256))
                {
                    var w = pesos[i]; Vector3 p = Vector3.zero;
                    void Soma(int b, float peso) { if (peso > 0f && b < binds.Length && b < bones.Length && bones[b] != null) p += (bones[b].localToWorldMatrix * binds[b]).MultiplyPoint3x4(v[i]) * peso; }
                    Soma(w.boneIndex0, w.weight0); Soma(w.boneIndex1, w.weight1); Soma(w.boneIndex2, w.weight2); Soma(w.boneIndex3, w.weight3);
                    e0 = Mathf.Max(e0, Vector3.Distance(p, r.transform.TransformPoint(v0[i])));
                    e1 = Mathf.Max(e1, Vector3.Distance(p, r.transform.TransformPoint(v1[i])));
                }
                log.AppendLine(FormattableString.Invariant($"{tipo};{r.name};{r.transform.lossyScale:F5};{e0:F7};{e1:F7}"));
                Destroy(sem); Destroy(com);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-somenteBake") >= 0) continue;
            // Congelar o estado visual recebido, usando o mesmo caminho de uma moto remota.
            // Sem isso o filtro local suaviza heave para zero durante a captura.
            m.remote=true;
            // Pose real: chama as mesmas atualizações do jogo, incluindo a ordem dos componentes.
            foreach (float curso in new[] { 0f, -m.CompressaoVisualMaxima, m.ExtensaoVisualMaxima })
            foreach (float arfagem in new[] {0f,-5f,4f})
            foreach (float fracao in new[] { 0f, -1f, 1f })
            {
                Set(m, "heave", curso); Set(m, "suspArf", arfagem); Set(m, "forwardSpeed", 0f); Set(m, "wheelie", 0f);
                Call(m, "Update");
                m.steerPivot.localRotation = Quaternion.AngleAxis(fracao * m.batenteDirecao, m.steerAxis.normalized);
                Call(m, "AtualizarEixosSuspensao"); Call(m, "AtualizarBalanca");
                foreach (var c in m.GetComponentsInChildren<MotoCursoVisual>()) Call(c, "LateUpdate");
                foreach (var c in m.GetComponentsInChildren<MotoGarfoFlexivel>()) Call(c, "LateUpdate");
                foreach (var c in m.leanPivot.GetComponentsInChildren<PecaArticulada>()) Call(c, "LateUpdate");
                foreach (var c in m.leanPivot.GetComponentsInChildren<AmortecedorArticulado>()) Call(c, "LateUpdate");
                string estado = curso == 0f ? "neutro" : curso < 0f ? "comprimida" : "estendida";
                string lado = fracao == 0 ? "centro" : fracao < 0 ? "esq" : "dir";
                Exportar(m, tipo, estado + "_" + lado+(arfagem==0f?"":arfagem<0f?"_freada":"_aceleracao"));
            }
            m.remote=false;
            var montagem = m.GetComponent<MotoMontagem>();
            Set(m, "heave", 0f); Set(m,"suspArf",0f); Call(m, "Update"); m.steerPivot.localRotation = Quaternion.identity;
            montagem.Instalar(montagem.Encontrar(MotoSlot.Frente), "nenhuma");
            yield return null;
            Exportar(m, tipo, "sem_frente");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-incluirPiloto")>=0)
            {
                foreach(var slot in new[]{MotoSlot.Bolha,MotoSlot.Retrovisores}){var s=montagem.Encontrar(slot);if(s!=null)montagem.Instalar(s,"nenhuma");}
                yield return null;Exportar(m,tipo,"sem_frente_sem_espelhos");
            }
            var restantes = new StringBuilder();
            foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>())
                if (r.enabled && !r.forceRenderingOff && r.GetComponentInParent<Rider>() == null)
                    restantes.AppendLine(MotoOficinaPerfil.Caminho(r.transform, m.leanPivot) + " | " + m.leanPivot.InverseTransformPoint(r.bounds.center).ToString("F4"));
            File.WriteAllText(PastaEstados()+"/" + tipo + "/sem_frente.txt", restantes.ToString());
            montagem.RestaurarTudo();
        }
    }
    static void RegistrarMovimentos(MotoController m,int tipo)
    {
        var texto=new StringBuilder("Atualizações visuais do garfo; paths relativos ao corpo\n");
        foreach(var c in m.GetComponentsInChildren<MotoCursoVisual>())
        {
            foreach(var campo in new[]{"pecas","flexoes"})
            foreach(var item in (IEnumerable)typeof(MotoCursoVisual).GetField(campo,B).GetValue(c))
            {
                var t=(Transform)item.GetType().GetField("t").GetValue(item);var r=t.GetComponent<Renderer>();
                texto.AppendLine(campo+";"+MotoOficinaPerfil.Caminho(t,m.leanPivot)+";"+(r!=null?r.bounds.ToString("F4"):"osso"));
            }
        }
        string dir=PastaEstados()+"/"+tipo;Directory.CreateDirectory(dir);File.WriteAllText(dir+"/movimentos.txt",texto.ToString());
    }
    static void Str(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s ?? ""); w.Write(b.Length); w.Write(b); }
    static int Classe(Renderer r,MotoController m)
    {
        if(classes.TryGetValue(r,out int pronta))return pronta;
        int cls=r.transform.IsChildOf(m.wheelVisuals[0])?2:r.transform.IsChildOf(m.wheelVisuals[1])?3:m.BalancaTras!=null&&r.transform.IsChildOf(m.BalancaTras)?4:0;
        if(r is SkinnedMeshRenderer sk&&sk.sharedMesh!=null&&sk.sharedMesh.isReadable)
        {
            var bones=sk.bones;var grupos=new int[bones.Length];
            for(int i=0;i<bones.Length;i++)if(bones[i]!=null)grupos[i]=bones[i].IsChildOf(m.wheelVisuals[0])?2:bones[i].IsChildOf(m.wheelVisuals[1])?3:m.BalancaTras!=null&&bones[i].IsChildOf(m.BalancaTras)?4:0;
            var pesos=sk.sharedMesh.boneWeights;var soma=new float[5];
            void Soma(int b,float peso){if(b>=0&&b<grupos.Length)soma[grupos[b]]+=peso;}
            foreach(var p in pesos){Soma(p.boneIndex0,p.weight0);Soma(p.boneIndex1,p.weight1);Soma(p.boneIndex2,p.weight2);Soma(p.boneIndex3,p.weight3);}
            for(int i=2;i<5;i++)if(soma[i]>pesos.Length*.5f)cls=i;
        }
        classes[r]=cls;return cls;
    }
    public static void Exportar(MotoController m, int tipo, string estado)
    {
        string dir = PastaEstados()+"/" + tipo; Directory.CreateDirectory(dir);
        var pose=new Pose{estado=estado,heave=m.MovimentoSuspensao,arfagem=(float)typeof(MotoController).GetField("suspArf",B).GetValue(m),rodas=new Roda[2]};
        for(int i=0;i<2;i++)pose.rodas[i]=new Roda{centro=m.leanPivot.InverseTransformPoint(m.wheelVisuals[i].position),eixo=m.leanPivot.InverseTransformDirection(m.wheelVisuals[i].right),raio=m.wheelRadius};
        File.WriteAllText(dir+"/"+estado+".json",JsonUtility.ToJson(pose));
        var lista = new List<Renderer>();
        foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            if (r.enabled && !r.forceRenderingOff && (r.GetComponentInParent<Rider>() == null||Array.IndexOf(Environment.GetCommandLineArgs(),"-incluirPiloto")>=0) && (r is MeshRenderer || r is SkinnedMeshRenderer)) lista.Add(r);
        using (var w = new BinaryWriter(File.Create(dir + "/" + estado + ".bin")))
        {
            w.Write(0x4B584452); Str(w, KxGame.MotoNomes[tipo] + "/" + estado);
            var p = m.leanPivot.InverseTransformPoint(m.steerPivot.position); var a = m.steerAxis;
            w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(a.x); w.Write(a.y); w.Write(a.z); w.Write(m.batenteDirecao); w.Write(lista.Count);
            foreach (var r in lista)
            {
                var sk = r as SkinnedMeshRenderer; Mesh mesh = null;
                // Unity 6000.6: true compensa a escala do renderer. Comparado ao skinning
                // explícito bones * bindposes em bake.csv (não inferir pela versão antiga da API).
                if (sk != null) { mesh = new Mesh(); sk.BakeMesh(mesh, true); }
                else mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                Str(w, r.name); Str(w, MotoOficinaPerfil.Caminho(r.transform, m.leanPivot));
                var nomes = new List<string>(); foreach (var mat in r.sharedMaterials) nomes.Add(mat != null ? mat.name : ""); Str(w, string.Join("|", nomes));
                int cls=Classe(r,m);
                w.Write(cls);
                if (mesh == null || !mesh.isReadable) { w.Write(0); w.Write(0); if (sk != null && mesh != null) Destroy(mesh); continue; }
                var vs = mesh.vertices; var M = m.leanPivot.worldToLocalMatrix * r.transform.localToWorldMatrix; w.Write(vs.Length);
                foreach (var v in vs) { var q = M.MultiplyPoint3x4(v); w.Write(q.x); w.Write(q.y); w.Write(q.z); }
                // Os vértices já representam a pose avaliada; não aplicar uma segunda transformação no Blender.
                foreach (var v in vs) w.Write(0f);
                var tris = mesh.triangles; w.Write(tris.Length / 3); foreach (int i in tris) w.Write(i);
                if (sk != null) Destroy(mesh);
            }
        }
    }
}
#endif
