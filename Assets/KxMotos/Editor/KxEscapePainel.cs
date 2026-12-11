using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Diagnóstico ao vivo do escapamento (só no editor, com o jogo em Play): calor por região, mistura, eventos, emissores e custo.</summary>
    public sealed class KxEscapePainel : EditorWindow
    {
        Vector2 rol; float energia = .8f; int indice;
        [MenuItem("KxMotos/Escapamento/Diagnóstico ao vivo")] static void Abrir() => GetWindow<KxEscapePainel>("Escapamento");
        void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }
        void OnGUI()
        {
            if (!Application.isPlaying || EscapeSistema.Todos.Count == 0) { EditorGUILayout.HelpBox("Entre em Play com uma moto na rua.", MessageType.Info); return; }
            var nomes = new string[EscapeSistema.Todos.Count]; for (int i = 0; i < nomes.Length; i++) nomes[i] = i + ": " + EscapeSistema.Todos[i].name; indice = EditorGUILayout.Popup("Moto", Mathf.Clamp(indice, 0, nomes.Length - 1), nomes); var s = EscapeSistema.Todos[indice]; var m = s.Moto; if (m == null || s.Ficha == null) return;
            rol = EditorGUILayout.BeginScrollView(rol); EditorGUILayout.LabelField("Escapamento", s.Ficha.variante + " · " + m.exhaust.Bocas.Count + " saída(s)"); EditorGUILayout.LabelField("Giro / corte", m.Rpm.ToString("F0") + " / " + m.RedlineRpm.ToString("F0"));
            foreach (RegiaoEscape r in System.Enum.GetValues(typeof(RegiaoEscape))) { int i = (int)r; if (i >= EscapeTermica.N) continue; float t = s.Termica[r]; var b = EditorGUILayout.GetControlRect(false, 17f); EditorGUI.ProgressBar(b, t / 950f, r + "  " + t.ToString("F0") + " °C · óxido " + s.Termica.Oxido[i].ToString("F0")); }
            var c = m.CombustaoNoEscape; EditorGUILayout.LabelField("Mistura no escape", c.Mistura.ToString("F2")); EditorGUILayout.LabelField("Ignições esperadas", c.ChancePorSegundo.ToString("F1") + " /s"); EditorGUILayout.LabelField("Eventos", m.exhaust.popCount + " · último há " + c.TempoDesdeUltimo.ToString("F1") + " s"); EditorGUILayout.LabelField("Chamas ativas", s.Chamas.Ativas + " · última na saída " + (s.Chamas.UltimaBoca + 1));
            EditorGUILayout.LabelField("Desenhos de metal / partículas", s.MetaisDesenhados + " / " + s.Particulas); EditorGUILayout.LabelField("Simulação", s.CustoMs.ToString("F3") + " ms por passo"); EditorGUILayout.LabelField("Ar quente boca / metal", s.ForcaArBoca.ToString("F2") + " / " + s.ForcaArMetal.ToString("F2")); EditorGUILayout.LabelField("Água / vapor / fuligem", s.Agua.ToString("F1") + " g / " + s.VaporVisivel.ToString("F2") + " / " + s.Uso.fuligem.ToString("F2"));
            energia = EditorGUILayout.Slider("Energia do teste", energia, .05f, 1f); EditorGUILayout.BeginHorizontal(); for (int i = -1; i < m.exhaust.Bocas.Count; i++) if (GUILayout.Button(i < 0 ? "Todas" : "Saída " + (i + 1))) m.exhaust.Disparar(new EventoEscape { energia = energia, tipo = (TipoEstouro)Mathf.Min(3, (int)(energia * 4f)), pulsos = 1, chama = Mathf.Clamp01((energia - .2f) * 1.25f), riqueza = .2f + .6f * energia, duracao = .05f + .1f * energia, semente = (ushort)Random.Range(0, 4096) }, i, true); EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();
        }
    }
}
