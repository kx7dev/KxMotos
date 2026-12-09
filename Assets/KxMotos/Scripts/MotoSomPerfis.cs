using System;

namespace KxMotos
{
    /// <summary>Parâmetros de síntese autoral. Não são gravações, homologações ou arquivos dos fabricantes.</summary>
    public static class MotoSomPerfis
    {
        public sealed class Motor
        {
            public readonly int tipo,cilindros;public readonly float cilindrada,pulso,metal,mecanico;public readonly float[] intervalos;
            public Motor(int t,int c,float cc,float p,float m,float mec,params float[] i){tipo=t;cilindros=c;cilindrada=cc;pulso=p;metal=m;mecanico=mec;intervalos=i;}
            public float Intervalo(int evento)=>intervalos[evento%intervalos.Length];
        }
        public sealed class Escape
        {
            public readonly string id;public readonly float grave,medio,agudo,abertura,ressonancia,ganho;
            public Escape(string i,float g,float m,float a,float aberto,float res,float gain){id=i;grave=g;medio=m;agudo=a;abertura=aberto;ressonancia=res;ganho=gain;}
        }
        static readonly Motor[] motores=
        {
            new Motor(0,4,600,1f,1f,3.1f,180,180,180,180),
            new Motor(1,1,124,.85f,.40f,1.8f,720),
            new Motor(2,1,125,.76f,.28f,2.4f,720),
            new Motor(3,2,471,1.05f,.67f,2.3f,180,540),
            new Motor(4,1,291,1.23f,.48f,2.1f,720),
            new Motor(5,4,999,1.12f,1.28f,3.8f,180,180,180,180),
            new Motor(6,4,998,1.18f,1.17f,3.3f,180,180,180,180),
            new Motor(7,2,1084,1.55f,.53f,1.9f,270,450),
            new Motor(8,4,1103,1.38f,.91f,2.8f,90,200,90,340)
        };
        public static Motor Para(int tipo)=>motores[Math.Max(0,Math.Min(motores.Length-1,tipo))];
        public static int Quantidade=>motores.Length;
        public static Motor ParaNome(string nome)
        {
            for(int i=0;i<KxGame.MotoNomes.Length;i++)if(KxGame.MotoNomes[i]==nome)return Para(i);
            string n=(nome??"").ToLowerInvariant();if(n.Contains("brutale"))return Para(6);if(n.Contains("africa")||n.Contains("crf1100"))return Para(7);if(n.Contains("streetfighter"))return Para(8);
            return n.Contains("cb300")?Para(4):Para(0);
        }
        public static readonly Escape Original=new Escape("original",.95f,.83f,.55f,.28f,.65f,.92f);
        static readonly Escape[] escapes=
        {
            Original,new Escape("nenhuma",.9f,1.13f,1.25f,1f,.10f,1.02f),
            new Escape("br_fortuna",1.16f,1.02f,.72f,.52f,.82f,.98f),
            new Escape("br_torbal",1.20f,1.10f,.87f,.66f,.78f,1.0f),
            new Escape("br_jeskap",.95f,1.17f,1.19f,.76f,.72f,1.01f),
            new Escape("br_coyote",1.12f,1.08f,1.01f,.66f,.73f,1f),
            new Escape("br_protork",1.19f,.98f,.90f,.62f,.86f,.99f),
            new Escape("br_dore",1.07f,1.20f,1.10f,.79f,.61f,1.01f),
            new Escape("br_gemoto",.94f,1.17f,1.25f,.86f,.55f,1.01f),
            new Escape("br_curto",1.02f,1.18f,1.16f,.85f,.48f,1.01f),
            new Escape("br_artesanal",1.13f,1.12f,1.07f,.75f,.74f,1f),
            new Escape("br_direto",.89f,1.16f,1.28f,.98f,.15f,1.01f),
            new Escape("br_cano",.83f,1.12f,1.32f,1f,.08f,1.01f)
        };
        public static Escape ParaEscape(string id){foreach(var e in escapes)if(e.id==id)return e;return Original;}
    }
}
