using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Apoios e esqueleto medidos no Play Mode sem criar objetos de jogo.</summary>
    public sealed class KxDiagnosticoMolejo : EditorWindow
    {
        static readonly Color Osso = new(.25f, .83f, 1f);
        static readonly Color Alvo = new(.48f, 1f, .54f);
        static readonly Color Distante = new(1f, .55f, .26f);
        static readonly FieldInfo Legado = typeof(Rider).GetField("MolejoLegadoNaBancada", BindingFlags.Public | BindingFlags.Static);
        static readonly FieldInfo TipoMoto = typeof(MotoController).GetField("tipoModelo", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly int[] Pais = { -1, 0, 1, 2, 3, 4, 3, 3, 6, 7, 8, 9, 10, 11, 0, 0, 14, 15, 16, 17 };
        Rider observado, anterior;
        Transform[] ossos;
        bool esqueleto = true, contatos = true;

        [MenuItem("KxMotos/Molejo/Diagnóstico no Play Mode")]
        static void Abrir() => GetWindow<KxDiagnosticoMolejo>("Molejo");

        void OnEnable() => SceneView.duringSceneGui += Desenhar;
        void OnDisable() => SceneView.duringSceneGui -= Desenhar;
        void OnInspectorUpdate()
        {
            if (!EditorApplication.isPlaying) return;
            Repaint();
            SceneView.RepaintAll();
        }

        Rider Pessoa => observado != null ? observado : Rider.Instance;
        MotoController Moto(Rider pessoa) => pessoa.IsPillion ? pessoa.pillionHost : KxTesteCorpoSolto.Valor<MotoController>(pessoa, "moto");

        void OnGUI()
        {
            observado = (Rider)EditorGUILayout.ObjectField("Ocupante", observado, typeof(Rider), true);
            esqueleto = EditorGUILayout.Toggle("Esqueleto", esqueleto);
            contatos = EditorGUILayout.Toggle("Alvos e erros de apoio", contatos);
            if (Legado != null && EditorApplication.isPlaying)
            {
                bool antes = (bool)Legado.GetValue(null);
                bool depois = EditorGUILayout.Toggle("Pose anterior", antes);
                if (antes != depois) Legado.SetValue(null, depois);
            }
            var pessoa = Pessoa;
            if (!EditorApplication.isPlaying || pessoa == null || pessoa.OnFoot || Moto(pessoa) == null)
            {
                EditorGUILayout.HelpBox("Durante o Play Mode, selecione um ocupante montado ou acompanhe o piloto local.", MessageType.Info);
                return;
            }
            AtualizarOssos(pessoa);
            var moto = Moto(pessoa);
            int tipo = (int)TipoMoto.GetValue(moto);
            string nome = tipo >= 0 && tipo < KxGame.MotoNomes.Length ? KxGame.MotoNomes[tipo] : moto.name;
            EditorGUILayout.LabelField(nome, pessoa.IsPillion ? "Garupa" : "Piloto");
            if (Legado != null && !(bool)Legado.GetValue(null)) InformacoesCorpo(pessoa);
            EditorGUILayout.LabelField("Velocidade / grau", $"{moto.SpeedKmh:F1} km/h / {moto.Wheelie:F1}°");
            EditorGUILayout.LabelField("Suspensão dianteira / traseira", $"{moto.CompressaoFrente:F2} / {moto.CompressaoTras:F2}");
            EditorGUILayout.LabelField("Taxa de arfagem", $"{moto.PitchRate:F1}°/s");
            if (!pessoa.IsPillion && pessoa.CentroGluteosEditor(out _, out float folga) && float.IsFinite(folga))
                EditorGUILayout.LabelField("Folga dos glúteos", $"{folga * 1000f:F1} mm");

            if (ossos[12] != null && ObterMao(pessoa, 0, out var maoL)) Linha("Pulso esquerdo", ossos[12], maoL);
            if (ossos[13] != null && ObterMao(pessoa, 1, out var maoR)) Linha("Pulso direito", ossos[13], maoR);
            if (ossos[18] != null && Apoiado(pessoa, 0)) Linha("Tornozelo esquerdo", ossos[18], KxTesteCorpoSolto.PosicaoAlvoPe(pessoa, moto, pessoa.IsPillion, -1f));
            if (ossos[19] != null && Apoiado(pessoa, 1)) Linha("Tornozelo direito", ossos[19], KxTesteCorpoSolto.PosicaoAlvoPe(pessoa, moto, pessoa.IsPillion, 1f));
        }

        static void InformacoesCorpo(Rider pessoa)
        {
            var entrada = KxTesteCorpoSolto.Valor<MolejoCorporal.Entrada>(pessoa, "entradaCorporalAtual");
            var corpo = KxTesteCorpoSolto.Valor<MolejoCorporal>(pessoa, "corpo");
            var interpolacao = KxTesteCorpoSolto.Valor<float>(pessoa, "interpolacaoCorporal");
            EditorGUILayout.LabelField("Aceleração no chassi", $"{entrada.acel.ToString("F2")} m/s²");
            EditorGUILayout.LabelField("Velocidade angular", $"{entrada.giro.ToString("F2")} °/s");
            EditorGUILayout.LabelField("Impacto / grau / quebrão", $"{entrada.impacto:F2} / {entrada.grau:F2} / {entrada.quebrao:F2}");
            EditorGUILayout.LabelField("Pelve procedural", $"{(corpo.Quadril(interpolacao) * 1000f).ToString("F1")} mm");
            EditorGUILayout.LabelField("Peito procedural", $"{corpo.Angulo(MolejoCorporal.Regiao.Peito, interpolacao).ToString("F1")}°");
        }

        static bool Apoiado(Rider pessoa, int lado) => pessoa.IsPillion ||
            KxTesteCorpoSolto.Valor<float>(pessoa, "reverseU") <= .001f &&
            KxTesteCorpoSolto.Valor<float>(pessoa, lado == 0 ? "apoioParado" : "footDrag") <= .001f;

        static bool ObterMao(Rider pessoa, int lado, out Vector3 alvo)
        {
            if (pessoa.IsPillion)
            {
                var alca = KxTesteCorpoSolto.Valor<Transform>(pessoa, lado == 0 ? "pillionGrabL" : "pillionGrabR");
                alvo = alca != null ? alca.position : default;
                return alca != null;
            }
            alvo = KxTesteCorpoSolto.Valor<Vector3>(pessoa, lado == 0 ? "alvoPulsoL" : "alvoPulsoR");
            return true;
        }

        static void Linha(string nome, Transform osso, Vector3 alvo) =>
            EditorGUILayout.LabelField(nome, $"{Vector3.Distance(osso.position, alvo) * 1000f:F1} mm");

        void AtualizarOssos(Rider pessoa)
        {
            if (anterior == pessoa && ossos != null) return;
            anterior = pessoa;
            ossos = KxTesteCorpoSolto.OssosDe(pessoa);
        }

        void Desenhar(SceneView _)
        {
            var pessoa = Pessoa;
            if (!EditorApplication.isPlaying || Event.current.type != EventType.Repaint || pessoa == null || pessoa.OnFoot) return;
            var moto = Moto(pessoa);
            if (moto == null) return;
            AtualizarOssos(pessoa);
            Color antes = Handles.color;
            if (esqueleto)
            {
                Handles.color = Osso;
                for (int i = 0; i < ossos.Length; i++)
                {
                    var osso = ossos[i];
                    if (osso == null) continue;
                    var pai = Pais[i] >= 0 ? ossos[Pais[i]] : null;
                    if (pai != null) Handles.DrawLine(pai.position, osso.position, 2f);
                    Handles.SphereHandleCap(0, osso.position, Quaternion.identity, .026f, EventType.Repaint);
                }
            }
            if (contatos)
            {
                for (int lado = 0; lado < 2; lado++)
                {
                    if (ObterMao(pessoa, lado, out var mao)) Ponto(ossos[12 + lado], mao);
                    if (Apoiado(pessoa, lado)) Ponto(ossos[18 + lado], KxTesteCorpoSolto.PosicaoAlvoPe(pessoa, moto, pessoa.IsPillion, lado == 0 ? -1f : 1f));
                }
            }
            Handles.color = antes;
        }

        static void Ponto(Transform osso, Vector3 alvo)
        {
            if (osso == null) return;
            Handles.color = (osso.position - alvo).sqrMagnitude > .0001f ? Distante : Alvo;
            Handles.DrawLine(osso.position, alvo, 2f);
            Handles.SphereHandleCap(0, alvo, Quaternion.identity, .023f, EventType.Repaint);
        }
    }
}
