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
            /// <summary>Cano aberto (0 = há silencioso). ida/ida2: tempo da onda até a boca e de volta (s), um por banco de
            /// cilindros; reflexao: quanto volta da boca; aspero: frente de choque com carga e giro.</summary>
            public readonly float cano,ida,ida2,reflexao,aspero;
            public Escape(string i,float g,float m,float a,float aberto,float res,float gain,float aberto2=0f,float t1=0f,float t2=0f,float refl=0f,float asp=0f){id=i;grave=g;medio=m;agudo=a;abertura=aberto;ressonancia=res;ganho=gain;cano=aberto2;ida=t1;ida2=t2;reflexao=refl;aspero=asp;}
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
            new Motor(8,4,1103,1.38f,.91f,2.8f,90,200,90,340),
            new Motor(9,1,162.7f,.84f,.56f,2.9f,720)   // CG 160: um cilindro a ar, duas válvulas, comando por corrente
        };
        public static Motor Para(int tipo)=>motores[Math.Max(0,Math.Min(motores.Length-1,tipo))];
        public static int Quantidade=>motores.Length;
        public static Motor ParaNome(string nome)
        {
            for(int i=0;i<KxGame.MotoNomes.Length;i++)if(KxGame.MotoNomes[i]==nome)return Para(i);
            string n=(nome??"").ToLowerInvariant();if(n.Contains("brutale"))return Para(6);if(n.Contains("africa")||n.Contains("crf1100"))return Para(7);if(n.Contains("streetfighter"))return Para(8);if(n.Contains("cg 160"))return Para(9);
            return n.Contains("cb300")?Para(4):Para(0);
        }
        public static readonly Escape Original=new Escape("original",.95f,.83f,.55f,.28f,.65f,.92f);
        /// <summary>Voz do escapamento de fábrica de cada moto: posição, câmaras e catalisador mudam o timbre, não só o volume.
        /// Estimativas pela construção (docs/escape/ESCAPAMENTOS.md); índice = tipo da moto.</summary>
        static readonly Escape[] originais=
        {
            new Escape("original",.90f,.86f,.52f,.28f,.55f,.90f),   // XJ6F: central de três estágios, sob o motor
            Original,Original,
            new Escape("original",1.0f,.80f,.50f,.25f,.70f,.92f),   // CB500X: duas câmaras, duas saídas
            new Escape("original",1.02f,.78f,.42f,.20f,.78f,.90f),  // Twister: câmara com catalisador + ponteira curta
            new Escape("original",.88f,.95f,.66f,.34f,.50f,.96f),   // S1000RR: dianteiro + traseiro com válvula
            new Escape("original",.86f,.98f,.72f,.36f,.42f,.97f),   // Brutale: quatro saídas curtas
            new Escape("original",1.12f,.80f,.45f,.27f,.80f,.94f),  // Africa Twin: volume grande, duas saídas
            new Escape("original",1.04f,.93f,.62f,.36f,.48f,.97f),  // Streetfighter V4 S: dois curtos sob o motor
            new Escape("original",.90f,.74f,.34f,.14f,.66f,.90f)   // CG 160 2025 (PROMOT M5): silencioso grande, saída de 16 mm; 81,6 dB(A) a 4.000 rpm
        };
        public static Escape OriginalDe(int tipo)=>tipo>=0&&tipo<originais.Length?originais[tipo]:Original;
        static readonly Escape[] escapes=
        {
            Original,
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
            new Escape("br_cano",.83f,1.12f,1.32f,1f,.08f,1.01f),
            // sistemas modelados por moto: titânio fino abre os agudos, carbono amortece, redutor de ruído fecha a boca
            new Escape("xj_4x1",1.02f,1.14f,1.10f,.74f,.50f,1.01f),new Escape("xj_curto",.94f,1.12f,1.02f,.62f,.40f,.99f),
            new Escape("bmw_titanio",.92f,1.16f,1.20f,.76f,.46f,1.02f),new Escape("bmw_curto",.98f,1.15f,1.06f,.70f,.34f,1.0f),
            new Escape("africa_titanio",1.16f,1.08f,.98f,.68f,.62f,1.01f),new Escape("africa_curto",1.10f,1.12f,.94f,.60f,.46f,.99f),
            new Escape("mv_titanio",.88f,1.15f,1.26f,.84f,.36f,1.02f),new Escape("mv_carbono",.95f,1.17f,1.12f,.78f,.38f,1.01f),
            new Escape("ducati_alto",1.08f,1.14f,1.12f,.78f,.52f,1.02f),new Escape("ducati_direto",1.02f,1.18f,1.22f,.90f,.24f,1.02f),
            // CG 160: estralador = tubo reto longo, seco e metálico; mini = cone curto, mais médio; curto por baixo = câmara gorda, mais grave e abafado
            new Escape("cg160_estralador",1.02f,1.20f,1.14f,.80f,.74f,1.02f),new Escape("cg160_mini",.93f,1.16f,1.02f,.68f,.52f,.99f),new Escape("cg160_curto",1.18f,.98f,.74f,.52f,.64f,.96f)
        };
        /// <summary>
        /// "Só o cano" de cada moto. Sem silencioso, o que separa uma da outra é o motor (intervalos e pulso, em motores[]) e o
        /// tubo: comprimento da válvula à boca (tempo de ida e volta com gás a ~700 K, ~530 m/s), diâmetro (tubo grosso devolve
        /// menos e tira agudo) e quantos canos há. Comprimentos medidos nos modelos cano_N; o resto é calibração.
        /// </summary>
        static readonly Escape[] canos=
        {
            new Escape("nenhuma",.90f,1.16f,1.40f,1f,.10f,1.04f,1f,.0037f,0f,.56f,1.05f),      // XJ6F: 4x1, 0,98 m, 2 pol
            new Escape("nenhuma",1.05f,1.02f,.95f,1f,.12f,1.0f,1f,.0030f,0f,.62f,.45f),new Escape("nenhuma",1.0f,.98f,.86f,1f,.12f,.98f,1f,.0028f,0f,.60f,.35f),
            new Escape("nenhuma",1.10f,1.10f,1.06f,1f,.14f,1.18f,1f,.0044f,0f,.60f,.62f),     // CB500X: bicilíndrica a 180°, 1,16 m
            new Escape("nenhuma",1.20f,1.06f,.96f,1f,.16f,1.10f,1f,.0033f,0f,.66f,.58f),      // Twister: um cilindro, cano curto e fino
            new Escape("nenhuma",.86f,1.17f,1.44f,1f,.06f,1.05f,1f,.0043f,0f,.50f,1.15f),     // S1000RR: 60 mm, 14 mil rpm
            new Escape("nenhuma",.92f,1.15f,1.36f,1f,.08f,1.04f,1f,.0045f,.0049f,.52f,1.0f),  // Brutale: 4x1x4, lados com caminhos diferentes
            new Escape("nenhuma",1.22f,1.10f,1.02f,1f,.16f,1.04f,1f,.0041f,0f,.48f,.78f),      // Africa Twin: 270°, pulso longo
            new Escape("nenhuma",1.06f,1.15f,1.22f,1f,.08f,.90f,1f,.0033f,.0026f,.54f,1.0f), // V4: banco dianteiro e traseiro em canos separados
            new Escape("nenhuma",1.12f,1.08f,1.02f,1f,.14f,1.02f,1f,.0035f,0f,.68f,.60f)     // CG 160: um cilindro, tubo fino de 0,93 m até a pedaleira
        };
        public static Escape ParaEscape(string id,int tipo)=>id=="original"||string.IsNullOrEmpty(id)?OriginalDe(tipo):id=="nenhuma"?canos[Math.Max(0,Math.Min(canos.Length-1,tipo))]:ParaEscape(id);
        public static Escape ParaEscape(string id){if(id=="nenhuma")return canos[0];foreach(var e in escapes)if(e.id==id)return e;return Original;}
    }
}
