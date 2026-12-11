using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Monta Resources/Pecas/Particoes/moto_N a partir de ArtSources/Oficina/Reforma/moto_N.bin (Tools/Oficina/Reforma/gerar.py):
    /// reparte as malhas de cada moto entre os slots da oficina e cria os prefabs das peças novas. Precisa montar cada moto para
    /// ler as malhas já repartidas pelo perfil antigo, por isso roda em Play, numa cópia de testes (KxTesteReforma -kxModo importar).
    /// </summary>
    public static class KxReformaImportar
    {
        const string Base = "Assets/KxMotos/Resources/Pecas/Particoes/", Arte = "Assets/KxMotos/Art/OficinaReforma/";
        public static string Origem => Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtSources/Oficina/Reforma"));
        static string S(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        static string[] L(string s) { if (s.Length == 0) return Array.Empty<string>(); var a = s.Split('|'); for (int i = 0; i < a.Length; i++) if (a[i] == "*") a[i] = ""; return a; }

        static Dictionary<string, Material> Materiais()
        {
            Directory.CreateDirectory(Arte + "Materiais"); Directory.CreateDirectory(Arte + "Malhas"); Directory.CreateDirectory(Arte + "Prefabs"); Directory.CreateDirectory(Base); string px = Arte + "Materiais/kx_ref_placa.png"; File.Copy(Path.Combine(Origem, "kx_ref_placa.png"), px, true); AssetDatabase.Refresh();
            var ti = (TextureImporter)AssetImporter.GetAtPath(px); ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); var lit = Shader.Find("Universal Render Pipeline/Lit"); var d = new Dictionary<string, Material>();
            Material M(string nome, Color cor, float metal, float lisura, Color? emissao = null, Texture2D mapa = null, bool vidro = false)
            {
                string p = Arte + "Materiais/" + nome + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); bool novo = m == null; if (novo) m = new Material(lit); m.shader = lit; m.SetColor("_BaseColor", cor); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", lisura); m.SetTexture("_BaseMap", mapa); m.enableInstancing = true;
                if (emissao.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emissao.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; } if (vidro) KxShaders.MakeTransparent(m); if (novo) AssetDatabase.CreateAsset(m, p); EditorUtility.SetDirty(m); d[nome] = m; return m;
            }
            M("kx_ref_preto", new Color(.034f, .034f, .036f), .1f, .46f); M("kx_ref_assento", new Color(.045f, .043f, .042f), 0f, .30f, null, null); M("kx_ref_metal", new Color(.62f, .62f, .63f), 1f, .66f); M("kx_ref_cromo", new Color(.86f, .87f, .88f), 1f, .93f); M("kx_ref_vidro", new Color(.9f, .94f, .97f, .13f), 0f, .97f, null, null, true);
            M("kx_ref_refletor", new Color(.80f, .81f, .83f), 1f, .88f); M("kx_ref_luz_frente", new Color(.82f, .84f, .86f), 0f, .7f, Color.black); M("kx_ref_luz_tras", new Color(.30f, .008f, .006f), 0f, .82f, Color.black); M("kx_ref_placa", Color.white, 0f, .38f, null, AssetDatabase.LoadAssetAtPath<Texture2D>(px)); return d;
        }
        static GameObject Modelo(BinaryReader r, string nome, Dictionary<string, Material> mats)
        {
            if (r.ReadByte() == 0) return null; int n = r.ReadInt32(); var v = new Vector3[n]; var nn = new Vector3[n]; var uv = new Vector2[n]; for (int i = 0; i < n; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < n; i++) nn[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            string pm = Arte + "Malhas/" + nome + ".asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(pm); bool novo = m == null; if (novo) m = new Mesh(); else m.Clear(); m.name = nome; m.indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16; m.vertices = v; m.normals = nn; m.uv = uv; int ns = r.ReadByte(); m.subMeshCount = ns; var lm = new Material[ns];
            for (int s = 0; s < ns; s++) { lm[s] = mats[S(r)]; var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32(); m.SetTriangles(t, s); } m.RecalculateTangents(); m.RecalculateBounds(); if (novo) AssetDatabase.CreateAsset(m, pm); EditorUtility.SetDirty(m);
            var g = new GameObject(nome) { layer = 2 }; g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = lm; var info = g.AddComponent<MotoPecaModelo>(); info.id = nome; info.volume = m.bounds; info.origem = "Modelado para esta moto (Tools/Oficina/Reforma)"; var pf = PrefabUtility.SaveAsPrefabAsset(g, Arte + "Prefabs/" + nome + ".prefab"); Object.DestroyImmediate(g); return pf;
        }
        /// <summary>Chamado com a moto recém-montada e ainda sem partição (MotoMontagem.AntesDaParticao).</summary>
        public static string Importar(MotoController m, int k)
        {
            string f = Path.Combine(Origem, "moto_" + k + ".bin"); if (!File.Exists(f)) return "sem arquivo"; var mats = Materiais(); string pa = Base + "moto_" + k + ".asset"; var a = AssetDatabase.LoadAssetAtPath<MotoParticao>(pa); if (a == null) { a = ScriptableObject.CreateInstance<MotoParticao>(); AssetDatabase.CreateAsset(a, pa); } a.moto = k;
            string pm = Arte + "Malhas/partes_" + k + ".asset"; AssetDatabase.DeleteAsset(pm); bool existe = false; int cortes = 0;
            using (var r = new BinaryReader(File.OpenRead(f)))
            {
                if (r.ReadInt32() != k) throw new InvalidDataException("moto errada"); var pecas = new MotoParticao.Peca[r.ReadInt32()];
                for (int i = 0; i < pecas.Length; i++)
                {
                    string caminho = S(r); int nt = r.ReadInt32(); int np = r.ReadByte(); var partes = new MotoParticao.Parte[np]; for (int j = 0; j < np; j++) partes[j] = new MotoParticao.Parte { slot = r.ReadSByte(), parte = S(r) }; var rot = r.ReadBytes(nt); var t = MotoOficinaPerfil.Resolver(m.leanPivot, caminho); var rd = t != null ? t.GetComponent<Renderer>() : null; if (rd == null) throw new InvalidDataException("peça ausente " + caminho);
                    var src = rd is SkinnedMeshRenderer sk ? sk.sharedMesh : rd.GetComponent<MeshFilter>().sharedMesh; int total = 0; for (int s = 0; s < src.subMeshCount; s++) total += (int)src.GetIndexCount(s) / 3; if (total != nt) throw new InvalidDataException($"malha mudou em {caminho}: {total} triângulos, esperados {nt}");
                    if (np > 1)
                    {
                        var ind = new List<int>[np][]; for (int j = 0; j < np; j++) { ind[j] = new List<int>[src.subMeshCount]; for (int s = 0; s < src.subMeshCount; s++) ind[j][s] = new List<int>(); } int q = 0;
                        for (int s = 0; s < src.subMeshCount; s++) { var tri = src.GetTriangles(s); for (int x = 0; x < tri.Length; x += 3, q++) { var l = ind[rot[q]][s]; l.Add(tri[x]); l.Add(tri[x + 1]); l.Add(tri[x + 2]); } }
                        for (int j = 0; j < np; j++) { var me = MotoPecasSlots.Recortar(src, ind[j], "m" + k + "_" + i + "_" + j); partes[j].malha = me; if (!existe) { AssetDatabase.CreateAsset(me, pm); existe = true; } else AssetDatabase.AddObjectToAsset(me, pm); cortes++; }
                    }
                    pecas[i] = new MotoParticao.Peca { caminho = caminho, partes = partes };
                }
                a.pecas = pecas; var op = new MotoParticao.Opcao[r.ReadInt32()];
                for (int i = 0; i < op.Length; i++) { var o = new MotoParticao.Opcao { slot = r.ReadSByte(), id = S(r), nome = S(r), descricao = S(r) }; o.mantem = L(S(r)); o.naDirecao = r.ReadByte() != 0; o.modelo = Modelo(r, "moto_" + k + "_" + (MotoSlot)o.slot + "_" + o.id, mats); op[i] = o; }
                a.opcoes = op; var dp = new MotoParticao.Dependencia[r.ReadInt32()]; for (int i = 0; i < dp.Length; i++) dp[i] = new MotoParticao.Dependencia { slot = r.ReadSByte(), variantes = L(S(r)), requer = r.ReadSByte(), aceita = L(S(r)) }; a.dependencias = dp;
                var ap = new MotoParticao.Apoio[r.ReadInt32()];
                for (int i = 0; i < ap.Length; i++) { var x = new MotoParticao.Apoio { nome = S(r), naDirecao = r.ReadByte() != 0, mover = r.ReadSByte() }; var cs = S(r).Split(';'); x.quando = Array.ConvertAll(cs, c => { var z = c.Split('='); return new MotoParticao.Condicao { slot = int.Parse(z[0]), variantes = z[1].Split('|') }; }); x.modelo = Modelo(r, "moto_" + k + "_" + x.nome, mats); ap[i] = x; }
                a.apoios = ap; var nm = new MotoParticao.NomeSlot[r.ReadInt32()]; for (int i = 0; i < nm.Length; i++) nm[i] = new MotoParticao.NomeSlot { slot = r.ReadSByte(), nome = S(r) }; a.nomes = nm; var tr = new string[r.ReadInt32()]; for (int i = 0; i < tr.Length; i++) tr[i] = S(r); a.trocas = tr; if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("sobrou dado");
            }
            EditorUtility.SetDirty(a); AssetDatabase.SaveAssets(); return $"moto {k}: {a.pecas.Length} peças, {cortes} malhas, {a.opcoes.Length} variantes";
        }
    }
}
