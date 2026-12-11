using System;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Catálogo central de identidade e compatibilidade. Encaixes são individuais nos perfis das motos.</summary>
    public static class OficinaCatalogo
    {
        [Serializable] public sealed class Peca
        {
            public string id,nome,finish;public float length,r,tip,cut,body;public int shape;public int[] compat;
            public bool Aceita(int moto)=>compat!=null&&Array.IndexOf(compat,moto)>=0;
        }
        [Serializable] sealed class Arquivo {public int versao;public Peca[] pecas;}
        static Peca[] pecas;
        public static Peca[] Escapes
        {
            get{if(pecas==null){var a=Resources.Load<TextAsset>("Pecas/catalogo_rua");pecas=a!=null?JsonUtility.FromJson<Arquivo>(a.text).pecas:Array.Empty<Peca>();}return pecas;}
        }
        public static Peca Escape(string id){foreach(var p in Escapes)if(p.id==id)return p;return null;}
        public static string MigrarEscape(string id,int moto)
        {
            if(id=="br_cano"&&EscapeModelos.TemCano(moto))return "nenhuma";   // "Somente cano" genérico virou o "Só o cano" de cada moto
            if(id==null||!id.StartsWith("escape_",StringComparison.Ordinal))return id;
            string novo=id.Contains("racing")?"br_curto":id.Contains("torpedo")?"br_torbal":id.Contains("4c")?"br_jeskap":id.Contains("cano")?"br_cano":id.Contains("150")?"br_fortuna":id.Contains("start")?"br_dore":"br_artesanal";
            return Escape(novo)?.Aceita(moto)==true?novo:"br_artesanal";
        }
    }
}
