using System;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    [CustomEditor(typeof(MotoErgonomia))]
    public sealed class KxErgonomiaEditor : Editor
    {
        TipoContatoErgonomico selecionado;

        public override void OnInspectorGUI()
        {
            var rig = (MotoErgonomia)target;
            var perfil = rig.PerfilEditor;
            if (perfil == null)
            {
                EditorGUILayout.HelpBox("Selecione uma moto montada no Play Mode.", MessageType.Info);
                return;
            }
            EditorGUILayout.ObjectField("Perfil da moto", perfil, typeof(MotoOficinaPerfil), false);
            selecionado = (TipoContatoErgonomico)EditorGUILayout.EnumPopup("Ponto", selecionado);
            var marcador = rig.Marcador(selecionado);
            if (marcador != null)
                EditorGUILayout.ObjectField("Peça ativa", marcador, typeof(ContatoErgonomico), true);
            if (GUILayout.Button("Enquadrar o ponto"))
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null) view.LookAt(rig.Ponto(selecionado), view.rotation, .36f);
            }
            if (GUILayout.Button("Verificar contatos"))
            {
                string erros = Validar(rig);
                if (erros.Length == 0) Debug.Log("Dez contatos finitos e distribuídos pelos dois lados.", rig);
                else Debug.LogError(erros, rig);
            }
            EditorGUILayout.HelpBox("Arraste o ponto na Scene View. Pontos originais gravam o ajuste no perfil da moto. Pontos com marcador ajustam a peça.", MessageType.Info);
        }

        void OnSceneGUI()
        {
            var rig = (MotoErgonomia)target;
            var perfil = rig.PerfilEditor;
            var moto = rig.GetComponent<MotoController>();
            if (perfil == null || moto == null) return;
            for (int i = 0; i <= (int)TipoContatoErgonomico.MaoGarupaDireita; i++)
            {
                var tipo = (TipoContatoErgonomico)i;
                Vector3 p = rig.Ponto(tipo);
                Handles.color = tipo == selecionado ? Color.cyan : Color.white;
                if (Handles.Button(p, Quaternion.identity, .019f, .022f, Handles.SphereHandleCap))
                {
                    selecionado = tipo;
                    Repaint();
                }
            }
            var contato = rig.Marcador(selecionado);
            var pai = contato != null ? contato.transform : moto.leanPivot;
            if (contato == null && (selecionado == TipoContatoErgonomico.ManoplaEsquerda
                || selecionado == TipoContatoErgonomico.ManoplaDireita) && moto.steerPivot != null)
                pai = moto.steerPivot;
            Vector3 atual = rig.Ponto(selecionado);
            Handles.Label(atual + Vector3.up * .035f, selecionado.ToString());
            EditorGUI.BeginChangeCheck();
            Vector3 novo = Handles.PositionHandle(atual, pai.rotation);
            if (!EditorGUI.EndChangeCheck()) return;
            if (contato != null)
            {
                Undo.RecordObject(contato.transform, "Ajustar marcador ergonômico");
                contato.transform.position = novo;
                PrefabUtility.RecordPrefabInstancePropertyModifications(contato.transform);
                return;
            }
            Undo.RecordObject(perfil, "Ajustar contato da moto");
            var ajustes = perfil.ajustesErgonomia;
            var ajuste = Array.Find(ajustes, item => item.contato == selecionado);
            if (ajuste == null)
            {
                ajuste = new MotoOficinaPerfil.AjusteErgonomia { contato = selecionado };
                Array.Resize(ref ajustes, ajustes.Length + 1);
                ajustes[ajustes.Length - 1] = ajuste;
                perfil.ajustesErgonomia = ajustes;
            }
            ajuste.deslocamento += pai.InverseTransformVector(novo - atual);
            EditorUtility.SetDirty(perfil);
            rig.SincronizarEditor();
        }

        internal static string Validar(MotoErgonomia rig)
        {
            var referencial = rig.GetComponent<MotoController>().leanPivot;
            for (int i = 0; i <= (int)TipoContatoErgonomico.MaoGarupaDireita; i++)
            {
                var tipo = (TipoContatoErgonomico)i;
                Vector3 p = referencial.InverseTransformPoint(rig.Ponto(tipo));
                if (!float.IsFinite(p.sqrMagnitude) || p.y < 0f || p.y > 2f)
                    return $"Contato inválido: {tipo} em {p}.";
                if (i >= 2 && (i % 2 == 0 ? p.x >= 0f : p.x <= 0f))
                    return $"Contato em lado incorreto: {tipo} em {p}.";
            }
            return "";
        }
    }
}
