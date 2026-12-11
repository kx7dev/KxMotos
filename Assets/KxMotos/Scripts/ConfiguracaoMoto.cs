using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Snapshot limitado e independente de PlayerPrefs. IDs estáveis, sem caminhos recebidos pela rede.</summary>
    public sealed class ConfiguracaoMoto
    {
        public const int MaxBytes=16384,MaxCores=1024,MaxSlots=16;
        public struct CorPeca {public ulong chave;public Color32 cor;public byte acabamento;public bool pintada,retirada;}
        public int tipo;public byte mods;public RemapAjuste remap;public EfeitoEscape escape=EfeitoEscape.Padrao;public byte fuligem=90;
        public List<MotoMontagem.Montagem> montagens=new List<MotoMontagem.Montagem>();
        public List<CorPeca> cores=new List<CorPeca>();
        public static ulong Hash(string texto){ulong h=14695981039346656037UL;foreach(char c in texto){h^=c;h*=1099511628211UL;}return h;}
        public static ConfiguracaoMoto Capturar(MotoController m,int tipo)
        {
            return new ConfiguracaoMoto{tipo=tipo,mods=m.mods.Pack(),remap=m.ajusteRemap.Copia(),montagens=m.GetComponent<MotoMontagem>()?.Capturar()??new List<MotoMontagem.Montagem>(),cores=m.GetComponent<MotoPersonalizacao>()?.CapturarCores()??new List<CorPeca>(),escape=EscapeSistema.Garantir(m).EfeitoSalvo,fuligem=(byte)Mathf.RoundToInt(EscapeSistema.Garantir(m).Uso.fuligem*255f)};
        }
        public void Aplicar(MotoController m)
        {
            if(m==null||!m.remote||m.GetComponent<MotoMontagem>()?.Tipo!=tipo)return;
            m.GetComponent<MotoMontagem>().Receber(montagens);m.GetComponent<MotoPersonalizacao>()?.ReceberCores(cores);
            m.ajusteRemap=remap.Copia();m.AplicarMods(MotoMods.Unpack(mods));
            var sistema=EscapeSistema.Garantir(m);sistema.Atualizar();sistema.DefinirEfeito(escape,false);sistema.Uso.fuligem=fuligem/255f;
        }
        public byte[] Serializar()
        {
            if(tipo<0||tipo>=KxGame.MotoNomes.Length||montagens.Count>MaxSlots||cores.Count>MaxCores)throw new InvalidDataException("Configuração fora dos limites.");
            using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream))
            {
                // formato 2 só quando há efeito escolhido: quem está na versão anterior continua lendo o formato 1
                bool comEscape=!escape.Equals(EfeitoEscape.Padrao);
                // formato 3: peças da oficina além das sete antigas ou acabamento novo. Sem isso, sai no formato que todos leem.
                bool novo=montagens.Exists(s=>s.slot>6&&s.variante!="original")||cores.Exists(c=>c.acabamento>2);
                var lista=novo?montagens.FindAll(s=>s.slot<=(int)MotoSlot.Carenagem||s.variante!="original"):montagens.FindAll(s=>s.slot<=6);   // luz de fábrica não vai no pacote
                w.Write((byte)(novo?3:comEscape?2:1));w.Write((byte)tipo);w.Write(mods);w.Write((byte)lista.Count);
                foreach(var s in lista){w.Write((byte)s.slot);EscreverId(w,s.variante);}
                w.Write((ushort)cores.Count);
                foreach(var c in cores){w.Write(c.chave);w.Write(c.cor.r);w.Write(c.cor.g);w.Write(c.cor.b);w.Write((byte)(novo?(c.acabamento&7)|(c.pintada?8:0)|(c.retirada?16:0):(c.acabamento&3)|(c.pintada?4:0)|(c.retirada?8:0)));}
                var a=remap.Copia();w.Write((ushort)a.Pack());w.Write(a.afrDelta);w.Write(a.RespostaGas);w.Write(a.PressaoTurbo);w.Write(a.LargadaRpm);
                for(int i=0;i<RemapAjuste.Celulas;i++)w.Write((sbyte)a.mapaTorque[i]);
                for(int i=0;i<RemapAjuste.Celulas;i++)w.Write((sbyte)a.mapaAvanco[i]);
                if(comEscape||novo){escape.Escrever(w);w.Write(fuligem);}
                if(stream.Length>MaxBytes)throw new InvalidDataException("Configuração grande demais.");return stream.ToArray();
            }
        }
        static void EscreverId(BinaryWriter w,string id)
        {
            if(string.IsNullOrEmpty(id)||id.Length>40)throw new InvalidDataException("ID inválido.");
            w.Write((byte)id.Length);foreach(char c in id){if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'))throw new InvalidDataException("ID inválido.");w.Write((byte)c);}
        }
        static string LerId(BinaryReader r)
        {
            int n=r.ReadByte();if(n<1||n>40)throw new InvalidDataException();var cc=new char[n];
            for(int i=0;i<n;i++){char c=(char)r.ReadByte();if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'))throw new InvalidDataException();cc[i]=c;}return new string(cc);
        }
        static float LerFloat(BinaryReader r){float x=r.ReadSingle();if(float.IsNaN(x)||float.IsInfinity(x))throw new InvalidDataException();return x;}
        public static bool TentarLer(byte[] bytes,out ConfiguracaoMoto config)
        {
            config=null;if(bytes==null||bytes.Length<120||bytes.Length>MaxBytes)return false;
            try
            {
                using(var stream=new MemoryStream(bytes,false))using(var r=new BinaryReader(stream))
                {
                    byte formato=r.ReadByte();if(formato<1||formato>3)return false;bool novo=formato==3;var c=new ConfiguracaoMoto();c.tipo=r.ReadByte();c.mods=r.ReadByte();if(c.tipo>=KxGame.MotoNomes.Length||(c.mods&128)!=0)return false;
                    int n=r.ReadByte();if(n>(novo?MaxSlots:7))return false;var slots=new HashSet<int>();
                    for(int i=0;i<n;i++){int slot=r.ReadByte();if(slot>(novo?(int)MotoSlot.LuzPartida:6)||!slots.Add(slot))return false;c.montagens.Add(new MotoMontagem.Montagem{slot=slot,variante=LerId(r)});}
                    n=r.ReadUInt16();if(n>MaxCores)return false;var chaves=new HashSet<ulong>();
                    for(int i=0;i<n;i++){ulong hash=r.ReadUInt64();if(!chaves.Add(hash))return false;var cor=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),255);byte bits=r.ReadByte();if(novo?bits>31:bits>15||(bits&3)>2)return false;c.cores.Add(novo?new CorPeca{chave=hash,cor=cor,acabamento=(byte)(bits&7),pintada=(bits&8)!=0,retirada=(bits&16)!=0}:new CorPeca{chave=hash,cor=cor,acabamento=(byte)(bits&3),pintada=(bits&4)!=0,retirada=(bits&8)!=0});}
                    c.remap=RemapAjuste.Unpack(r.ReadUInt16());c.remap.afrDelta=LerFloat(r);c.remap.respostaGas=LerFloat(r);c.remap.pressaoTurbo=LerFloat(r);c.remap.largadaRpm=LerFloat(r);
                    c.remap.mapaTorque=new int[RemapAjuste.Celulas];c.remap.mapaAvanco=new int[RemapAjuste.Celulas];
                    for(int i=0;i<RemapAjuste.Celulas;i++){int v=r.ReadSByte();if(v< -20||v>20)return false;c.remap.mapaTorque[i]=v;}
                    for(int i=0;i<RemapAjuste.Celulas;i++){int v=r.ReadSByte();if(v< -6||v>6)return false;c.remap.mapaAvanco[i]=v;}
                    if(formato>=2){c.escape=EfeitoEscape.Ler(r);c.fuligem=r.ReadByte();}
                    if(stream.Position!=stream.Length)return false;c.remap=c.remap.Copia();config=c;return true;
                }
            }catch(InvalidDataException){return false;}catch(IOException){return false;}catch(ArgumentException){return false;}
        }
    }
}
