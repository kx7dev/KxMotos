using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Validação estrutural repetível. Não aprova gameplay nem dispositivos que não executou.</summary>
    public static class KxValidarOficina
    {
        [MenuItem("KxMotos/Oficina/Validar catálogo e referências")]
        public static void Menu(){Executar();}
        public static void Batch(){int erros=Executar();if(Application.isBatchMode)EditorApplication.Exit(erros==0?0:1);}
        public static int Executar()
        {
            Directory.CreateDirectory("Logs/oficina_auditoria");var csv=new StringBuilder("moto;categoria;peca;resultado;problemas\n");int erros=0,total=0;
            for(int tipo=0;tipo<6;tipo++)
            {
                var perfil=MotoOficinaPerfil.Para(tipo);if(perfil==null){csv.AppendLine(tipo+";;perfil;FALHOU;Perfil ausente");erros++;continue;}
                if(perfil.pesOriginais?.configurado!=true||perfil.pesSemEscape?.configurado!=true||perfil.interiorEscape==null||Resources.Load<TextAsset>("Piloto/contatos_mozo")==null){csv.AppendLine(tipo+";;apoios;FALHOU;Calibração de pés/interior original ausente");erros++;}
                if(perfil.contatosIndividuais==null||perfil.contatosIndividuais.Length!=4||Array.Exists(perfil.contatosIndividuais,c=>!Finito(c))||(tipo!=0&&perfil.suportesPes==null)){csv.AppendLine(tipo+";;apoios;FALHOU;Suportes/contatos individuais ausentes");erros++;}
                var ids=new HashSet<string>();
                foreach(var e in perfil.encaixes)
                {
                    total++;var problemas=new List<string>();string chave=e.slot+"/"+e.variante;if(!ids.Add(chave))problemas.Add("ID duplicado");
                    if(!Finito(e.posicao)||!Finito(e.escala)||!Finito(new Vector3(e.rotacao.x,e.rotacao.y,e.rotacao.z))||!float.IsFinite(e.rotacao.w))problemas.Add("Transformação não finita");
                    if(e.escala.x<=0||e.escala.y<=0||e.escala.z<=0||e.escala.magnitude>20f)problemas.Add("Escala inválida");
                    var prefab=Resources.Load<GameObject>(e.recurso);
                    if(prefab==null)problemas.Add("Prefab ausente");
                    else
                    {
                        if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab)>0)problemas.Add("Script ausente");
                        var info=prefab.GetComponent<MotoPecaModelo>();if(info==null)problemas.Add("Metadados da peça ausentes");
                        foreach(var t in prefab.GetComponentsInChildren<Transform>(true))if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)problemas.Add("Script ausente em filho");
                        foreach(var r in prefab.GetComponentsInChildren<Renderer>(true))
                        {
                            if(!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;var mf=r.GetComponent<MeshFilter>();Mesh m=mf!=null?mf.sharedMesh:(r as SkinnedMeshRenderer)?.sharedMesh;
                            if(m==null||m.vertexCount==0){problemas.Add("Malha ausente/vazia");continue;}
                            for(int s=0;s<m.subMeshCount;s++)foreach(int index in m.GetIndices(s))if(index<0||index>=m.vertexCount){problemas.Add("Índice fora da malha");break;}
                            var mats=r.sharedMaterials;for(int i=0;i<m.subMeshCount;i++)if(m.GetIndexCount(i)>0&&(i>=mats.Length||mats[i]==null||mats[i].shader==null||mats[i].shader.name.Contains("Error")))problemas.Add("Material/shader ausente");
                        }
                        if(e.slot==MotoSlot.Escape)
                        {
                            if(e.pes?.configurado!=true)problemas.Add("Poses do calçado não assadas");else for(int i=0;i<4;i++)if(!float.IsFinite(e.pes.angulos[i])||!float.IsFinite(e.pes.deslizes[i])||!float.IsFinite(e.pes.inclinacoes[i])||e.pes.angulos[i]<-24||e.pes.angulos[i]>22||e.pes.deslizes[i]<0||e.pes.deslizes[i]>.02f||e.pes.inclinacoes[i]<0||e.pes.inclinacoes[i]>8)problemas.Add("Pose do calçado inválida");
                            var som=MotoSomPerfis.ParaEscape(e.variante);if(som.id!=e.variante)problemas.Add("Perfil sonoro ausente");
                            if(OficinaCatalogo.Escape(e.variante)?.Aceita(tipo)!=true)problemas.Add("Moto incompatível");
                            if(info!=null&&(info.saida-info.entrada).sqrMagnitude<.001f)problemas.Add("Saída/entrada inválidas");
                            var lod=prefab.GetComponent<LODGroup>();if(lod==null||lod.GetLODs().Length!=3)problemas.Add("LODs ausentes");
                        }
                    }
                    foreach(var p in perfil.originais){if(string.IsNullOrEmpty(p.caminho))problemas.Add("Origem sem caminho");if(p.fixa!=null)ValidarIndices(p.fixa,problemas);foreach(var f in p.fragmentos){if(f.malha==null)problemas.Add("Fragmento original sem malha");else ValidarIndices(f.malha,problemas);}}
                    if(problemas.Count>0)erros++;csv.AppendLine(tipo+";"+e.slot+";"+e.variante+";"+(problemas.Count==0?"ESTRUTURA_OK":"FALHOU")+";"+string.Join(" | ",problemas));
                }
            }
            File.WriteAllText("Logs/oficina_auditoria/catalogo.csv",csv.ToString());File.WriteAllText("Logs/oficina_auditoria/catalogo_resumo.txt",total+" configurações estruturais verificadas; "+erros+" falhas.\nESTRUTURA_OK não significa aprovação de gameplay ou de licença comercial.\n");
            Debug.Log("[Oficina/QA] "+total+" configurações; "+erros+" falhas estruturais.");return erros;
        }
        static bool Finito(Vector3 p)=>float.IsFinite(p.x)&&float.IsFinite(p.y)&&float.IsFinite(p.z);
        static void ValidarIndices(Mesh mesh,List<string> problemas){for(int s=0;s<mesh.subMeshCount;s++)foreach(int i in mesh.GetIndices(s))if(i<0||i>=mesh.vertexCount){problemas.Add("Índice inválido: "+mesh.name);return;}}
    }
}
