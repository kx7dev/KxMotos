using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public static class MotoImportadaPG2
    {
        public const string Pasta = "PG2Veiculos/";

        public static GameObject Modelo(int tipo)
        {
            string nome = tipo switch { 0 => "ZJ6", 5 => "s1000rr", 7 => "AfricaTwin", _ => null };
            return nome != null ? Resources.Load<GameObject>(Pasta + nome) : null;
        }

        public static Transform[] Encaixar(GameObject modelo, MotoController moto,
            ref Vector3 escape, ref Vector3 rumoEscape)
        {
            var chassi = moto.leanPivot;
            var raiz = modelo.transform;
            var coluna = raiz.Find("Bike Steering Parent");
            var direcaoOriginal = coluna?.Find("Bike Steering");
            var rodaFrente = direcaoOriginal?.Find("Front Wheel Parent/Front Wheel");
            var rodaTras = raiz.Find("Rear Wheel Parent/Rear Wheel");
            var alvos = raiz.Find("Rider Targets");
            var quadril = alvos?.Find("Seat Target");
            var peEsq = alvos?.Find("Left Foot Target");
            var peDir = alvos?.Find("Right Foot Target");
            var maoEsq = direcaoOriginal?.Find("Left Hand Target");
            var maoDir = direcaoOriginal?.Find("Right Hand Target");
            if (quadril == null || peEsq == null || peDir == null || maoEsq == null || maoDir == null
                || !MedirRoda(rodaFrente, chassi, out var frente) || !MedirRoda(rodaTras, chassi, out var tras))
                return null;

            var baseFrente = new Vector3(frente.center.x, frente.min.y, frente.center.z);
            var baseTras = new Vector3(tras.center.x, tras.min.y, tras.center.z);
            var sentido = baseFrente - baseTras;
            if (sentido.z < 1f || sentido.z > 2f) return null;
            raiz.localRotation = Quaternion.FromToRotation(sentido, Vector3.forward) * raiz.localRotation;
            if (!MedirRoda(rodaFrente, chassi, out frente) || !MedirRoda(rodaTras, chassi, out tras)) return null;
            var ajuste = new Vector3(-(frente.center.x + tras.center.x) * .5f,
                -Mathf.Min(frente.min.y, tras.min.y), -(frente.center.z + tras.center.z) * .5f);
            raiz.localPosition += ajuste;

            Vector3 Local(Transform t) => chassi.InverseTransformPoint(t.position);
            var direcao = new GameObject("Direcao").transform;
            direcao.SetParent(chassi, false);
            direcao.localPosition = Local(coluna);
            direcaoOriginal.SetParent(direcao, true);
            moto.steerPivot = direcao;
            moto.steerAxis = chassi.InverseTransformDirection(coluna.up).normalized;
            var eixoFrente = Eixo("Eixo_wheel_lf", direcao, rodaFrente, frente.center + ajuste, chassi);
            var eixoTras = Eixo("Eixo_wheel_lr", raiz, rodaTras, tras.center + ajuste, chassi);
            moto.frontContactZ = frente.center.z + ajuste.z;
            moto.rearContactZ = tras.center.z + ajuste.z;
            moto.wheelbase = moto.frontContactZ - moto.rearContactZ;
            moto.wheelRadius = tras.extents.y;
            moto.tireCrown = Mathf.Clamp(tras.extents.x, .04f, .1f);

            moto.riderHip = Local(quadril);
            moto.riderGrip = Local(maoDir);
            moto.riderGripLeft = Local(maoEsq);
            moto.gripAxis = Vector3.right;
            moto.gripAxisLeft = Vector3.left;
            moto.barEnd = moto.riderGrip + Vector3.right * .065f;
            moto.riderPeg = Local(peDir);
            moto.pegPoint = moto.riderPeg + new Vector3(.065f, -.08f, .035f);
            moto.maos = null;
            moto.maoManete = new Vector3(.01f, .01f, .025f);
            moto.garupaHip = moto.garupaPeg = moto.garupaGrab = Vector3.zero;
            moto.riderTailGrab = new Vector3(.14f, moto.riderHip.y - .08f, moto.riderHip.z - .30f);
            if (!ContatosMedidos(modelo, moto))
            {
                Contato(peEsq.parent, chassi, Local(peEsq) + new Vector3(0f, -.08f, .035f), TipoContatoErgonomico.PePilotoEsquerdo);
                Contato(peDir.parent, chassi, Local(peDir) + new Vector3(0f, -.08f, .035f), TipoContatoErgonomico.PePilotoDireito);
            }

            foreach (var t in raiz.GetComponentsInChildren<Transform>())
                if (t.name == "Ponteira do Escapamento")
                {
                    escape = Local(t);
                    var eixo = chassi.InverseTransformDirection(t.forward);
                    rumoEscape = eixo.z > 0f ? -eixo : eixo;
                    break;
                }

            moto.MontarBalanca(chassi, eixoTras, raiz, new[] { "balança", "QuadroElastico" },
                Vector3.zero, moto.wheelRadius, "Swing_Arm");
            // O conjunto de direção foi reparentado ao chassi antes do ajuste de camada de KxGame.
            return new[] { eixoFrente, eixoTras };
        }

        static bool ContatosMedidos(GameObject modelo, MotoController moto)
        {
            // Centros e apoios medidos nas malhas montadas no Blender, em metros no chassi.
            Vector3 maoL, maoR, eixoL, eixoR, peL, peR, garupaL, garupaR, quadrilGarupa, alcaGarupa;
            float elevarQuadril, raio;
            switch (modelo.name)
            {
                case "ZJ6":
                    maoL = new Vector3(-.3220f, 1.0426f, .3224f); maoR = new Vector3(.3176f, 1.0426f, .3256f);
                    eixoL = new Vector3(-.9447f, -.0579f, -.3227f); eixoR = new Vector3(.9479f, -.0579f, -.3132f);
                    raio = .0156f;
                    peL = new Vector3(-.282f, .341f, -.278f); peR = new Vector3(.284f, .341f, -.275f);
                    garupaL = new Vector3(-.281f, .483f, -.601f); garupaR = new Vector3(.296f, .482f, -.606f);
                    quadrilGarupa = new Vector3(0f, 1.182f, -.692f); elevarQuadril = .051f;
                    alcaGarupa = new Vector3(.141f, .932f, -.681f);
                    break;
                case "s1000rr":
                    maoL = new Vector3(-.2975f, .9275f, .3697f); maoR = new Vector3(.2869f, .9275f, .3724f);
                    eixoL = new Vector3(-.8631f, -.2897f, -.4136f); eixoR = new Vector3(.8670f, -.2897f, -.4054f);
                    raio = .0150f;
                    peL = new Vector3(-.257f, .450f, -.248f); peR = new Vector3(.251f, .450f, -.246f);
                    garupaL = new Vector3(-.222f, .699f, -.372f); garupaR = new Vector3(.216f, .699f, -.370f);
                    quadrilGarupa = new Vector3(0f, 1.248f, -.706f); elevarQuadril = .041f;
                    alcaGarupa = new Vector3(.117f, 1.056f, -.666f);
                    break;
                case "AfricaTwin":
                    maoL = new Vector3(-.3891f, 1.1992f, .1981f); maoR = new Vector3(.3996f, 1.2003f, .1963f);
                    eixoL = new Vector3(-.9370f, -.0386f, -.3472f); eixoR = new Vector3(.9427f, -.0461f, -.3305f);
                    raio = .020f;
                    peL = new Vector3(-.295f, .366f, -.181f); peR = new Vector3(.293f, .366f, -.180f);
                    garupaL = new Vector3(-.347f, .520f, -.437f); garupaR = new Vector3(.346f, .520f, -.437f);
                    quadrilGarupa = new Vector3(0f, 1.267f, -.722f); elevarQuadril = .045f;
                    alcaGarupa = new Vector3(.174f, 1.029f, -.677f);
                    break;
                default: return false;
            }
            var chassi = moto.leanPivot;
            moto.riderHip += Vector3.up * elevarQuadril;
            moto.riderGrip = maoR;
            moto.riderGripLeft = maoL;
            moto.gripAxis = eixoR.normalized;
            moto.gripAxisLeft = eixoL.normalized;
            moto.barEnd = maoR + moto.gripAxis * .052f;
            moto.riderPeg = peR + Vector3.up * .073f;
            moto.pegPoint = peR + Vector3.right * .048f;
            moto.garupaHip = quadrilGarupa;
            moto.garupaPeg = garupaR;
            moto.garupaGrab = alcaGarupa;
            Contato(modelo.transform, chassi, peL, TipoContatoErgonomico.PePilotoEsquerdo);
            Contato(modelo.transform, chassi, peR, TipoContatoErgonomico.PePilotoDireito);
            Contato(modelo.transform, chassi, garupaL, TipoContatoErgonomico.PeGarupaEsquerdo);
            Contato(modelo.transform, chassi, garupaR, TipoContatoErgonomico.PeGarupaDireito);
            Manopla(moto.steerPivot, chassi, maoL, eixoL, raio, TipoContatoErgonomico.ManoplaEsquerda);
            Manopla(moto.steerPivot, chassi, maoR, eixoR, raio, TipoContatoErgonomico.ManoplaDireita);
            return true;
        }

        static void Manopla(Transform direcao, Transform chassi, Vector3 ponto, Vector3 eixo, float raio, TipoContatoErgonomico tipo)
        {
            var contato = Contato(direcao, chassi, ponto, tipo);
            contato.transform.rotation = chassi.rotation * Quaternion.FromToRotation(Vector3.right, eixo);
            contato.raio = raio;
        }

        static ContatoErgonomico Contato(Transform pai, Transform chassi, Vector3 ponto, TipoContatoErgonomico tipo)
        {
            var contato = new GameObject(tipo.ToString()).AddComponent<ContatoErgonomico>();
            contato.tipo = tipo;
            contato.transform.SetParent(pai, false);
            contato.transform.SetPositionAndRotation(chassi.TransformPoint(ponto), chassi.rotation);
            return contato;
        }

        static Transform Eixo(string nome, Transform pai, Transform roda, Vector3 cubo, Transform chassi)
        {
            var eixo = new GameObject(nome).transform;
            eixo.SetParent(pai, false);
            eixo.SetPositionAndRotation(chassi.TransformPoint(cubo), chassi.rotation);
            roda.SetParent(eixo, true);
            return eixo;
        }

        static bool MedirRoda(Transform roda, Transform chassi, out Bounds b)
        {
            b = default;
            if (roda == null) return false;
            bool mediu = false;
            foreach (var r in roda.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var atual = MotoMontagem.VolumeLocal(r, chassi);
                if (mesh.isReadable && mesh.vertexCount > 0)
                {
                    // Nas rodas importadas com a orientação do Blender, a caixa local
                    // rotacionada inclui os cantos vazios e superestima o raio.
                    var matriz = chassi.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    var vertices = mesh.vertices;
                    atual = new Bounds(matriz.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                    foreach (var v in vertices) atual.Encapsulate(matriz.MultiplyPoint3x4(v));
                }
                if (!mediu) { b = atual; mediu = true; }
                else b.Encapsulate(atual);
            }
            return mediu && b.size.y > .4f && b.size.y < .90f;
        }

        internal static void GruposOficina(MotoController moto, Dictionary<MotoSlot, List<Renderer>> grupos)
        {
            foreach (MotoSlot slot in Enum.GetValues(typeof(MotoSlot))) grupos[slot] = new List<Renderer>();
            foreach (var r in moto.leanPivot.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.GetComponentInParent<Rider>() != null) continue;
                string nome = r.name.ToLowerInvariant();
                if (nome == "escape" || nome == "escapeoriginal")
                    grupos[MotoSlot.Escape].Add(r);
                else if (nome == "bolha") grupos[MotoSlot.Bolha].Add(r);
                else if (nome.StartsWith("retro", StringComparison.Ordinal)) grupos[MotoSlot.Retrovisores].Add(r);
                else if (r.transform.IsChildOf(moto.steerPivot) && nome.StartsWith("paralama", StringComparison.Ordinal))
                    grupos[MotoSlot.Paralama].Add(r);
            }
        }

        internal static Dictionary<string, GameObject[]> RetrovisoresDaOrigem(MotoController moto)
        {
            const string prefixo = "Acessorio (oficina) retrovisor ";
            var encontrados = new Dictionary<string, (GameObject esquerda, GameObject direita)>();
            foreach (var t in moto.steerPivot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(prefixo, StringComparison.Ordinal) || t.gameObject.activeSelf) continue;
                var partes = t.name.Substring(prefixo.Length).Split(' ');
                if (partes.Length != 2 || partes[0].Length != 1 || partes[0][0] < 'a' || partes[0][0] > 'g') continue;
                encontrados.TryGetValue(partes[0], out var par);
                if (partes[1] == "dir") par.direita = t.gameObject;
                else if (partes[1] == "esq") par.esquerda = t.gameObject;
                encontrados[partes[0]] = par;
            }
            var pares = new Dictionary<string, GameObject[]>();
            foreach (var id in new[] { "a", "b", "c", "d", "e", "f", "g" })
                if (encontrados.TryGetValue(id, out var par) && par.esquerda != null && par.direita != null)
                    pares.Add("pg2_retrovisor_" + id, new[] { par.esquerda, par.direita });
            return pares;
        }
    }
}
