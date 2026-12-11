using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace KxMotos
{
    public partial class KxOnline
    {
        const string MsgOficina="kx_oficina_v1";
        sealed class SnapshotOficina {public uint revisao;public byte[] bytes;public ConfiguracaoMoto config;}
        readonly Dictionary<ulong,SnapshotOficina> configuracoes=new Dictionary<ulong,SnapshotOficina>();
        readonly Dictionary<ulong,uint> aplicadas=new Dictionary<ulong,uint>();
        byte[] ultimaConfiguracao;uint revisaoOficina;float proximaConfiguracao;
        MotoController ultimaMotoConfigurada;
        int revisaoMontagem=-1,revisaoCores=-1,revisaoEscape=-1;byte ultimosMods;RemapAjuste ultimoRemap;
        void AtualizarConfiguracao()
        {
            if(!Connected||localMoto==null||Time.unscaledTime<proximaConfiguracao)return;
            proximaConfiguracao=Time.unscaledTime+.20f;
            if(localMoto.GetComponent<MotoMontagem>()?.EmPrevia==true||localMoto.GetComponent<MotoPersonalizacao>()?.EmPrevia==true)return;
            var montagem=localMoto.GetComponent<MotoMontagem>();var pintura=localMoto.GetComponent<MotoPersonalizacao>();
            if(ultimaMotoConfigurada==localMoto&&revisaoMontagem==(montagem?.Revisao??0)&&revisaoCores==(pintura?.Revisao??0)&&revisaoEscape==EscapeSistema.Garantir(localMoto).Revisao&&ultimosMods==localMoto.mods.Pack()&&localMoto.ajusteRemap.Igual(ultimoRemap))return;
            revisaoMontagem=montagem?.Revisao??0;revisaoCores=pintura?.Revisao??0;revisaoEscape=EscapeSistema.Garantir(localMoto).Revisao;ultimosMods=localMoto.mods.Pack();ultimoRemap=localMoto.ajusteRemap.Copia();
            var config=ConfiguracaoMoto.Capturar(localMoto,KxGame.MotoAtual);byte[] bytes=config.Serializar();
            bool igual=ultimaMotoConfigurada==localMoto&&ultimaConfiguracao!=null&&ultimaConfiguracao.Length==bytes.Length;
            if(igual)for(int i=0;i<bytes.Length;i++)if(bytes[i]!=ultimaConfiguracao[i]){igual=false;break;}
            if(igual)return;ultimaConfiguracao=bytes;ultimaMotoConfigurada=localMoto;
            var snapshot=new SnapshotOficina{revisao=++revisaoOficina,bytes=bytes,config=config};configuracoes[nm.LocalClientId]=snapshot;
            EnviarConfiguracao(nm.LocalClientId,snapshot,ulong.MaxValue);
        }
        void EnviarConfiguracao(ulong dono,SnapshotOficina snapshot,ulong destino)
        {
            if(nm?.CustomMessagingManager==null)return;
            using(var w=new FastBufferWriter(snapshot.bytes.Length+20,Allocator.Temp))
            {
                w.WriteValueSafe(dono);w.WriteValueSafe(snapshot.revisao);w.WriteValueSafe(snapshot.bytes.Length);w.WriteBytesSafe(snapshot.bytes);
                if(nm.IsServer)
                {
                    foreach(ulong id in nm.ConnectedClientsIds)
                        if(id!=NetworkManager.ServerClientId&&id!=dono&&(destino==ulong.MaxValue||destino==id))
                            nm.CustomMessagingManager.SendNamedMessage(MsgOficina,id,w,NetworkDelivery.ReliableFragmentedSequenced);
                }
                else nm.CustomMessagingManager.SendNamedMessage(MsgOficina,NetworkManager.ServerClientId,w,NetworkDelivery.ReliableFragmentedSequenced);
            }
        }
        void ClienteEntrouOficina(ulong id)
        {
            if(nm==null||!nm.IsServer||id==NetworkManager.ServerClientId)return;
            foreach(var kv in configuracoes)EnviarConfiguracao(kv.Key,kv.Value,id);
        }
        void ReceberConfiguracao(ulong remetente,FastBufferReader r)
        {
            if(!Connected||(!nm.IsServer&&remetente!=NetworkManager.ServerClientId))return;
            try
            {
                r.ReadValueSafe(out ulong dono);r.ReadValueSafe(out uint revisao);r.ReadValueSafe(out int tamanho);
                if(tamanho<0||tamanho>ConfiguracaoMoto.MaxBytes||r.Length-r.Position!=tamanho)return;
                if(nm.IsServer)dono=remetente;if(dono==nm.LocalClientId)return;
                if(configuracoes.TryGetValue(dono,out var anterior)&&revisao<=anterior.revisao)return;
                byte[] bytes=new byte[tamanho];r.ReadBytesSafe(ref bytes,tamanho);
                if(!ConfiguracaoMoto.TentarLer(bytes,out var config))return;
                var snapshot=new SnapshotOficina{revisao=revisao,bytes=bytes,config=config};configuracoes[dono]=snapshot;
                if(nm.IsServer)EnviarConfiguracao(dono,snapshot,ulong.MaxValue);
                AplicarConfiguracao(dono);
            }catch(OverflowException){}catch(InvalidOperationException){}catch(IndexOutOfRangeException){}
        }
        void AplicarConfiguracao(ulong dono)
        {
            if(!configuracoes.TryGetValue(dono,out var s)||!remotes.TryGetValue(dono,out var remoto)||remoto.moto==null||remoto.bike!=s.config.tipo)return;
            if(aplicadas.TryGetValue(dono,out uint atual)&&atual==s.revisao)return;
            s.config.Aplicar(remoto.moto);aplicadas[dono]=s.revisao;
        }
        void LimparConfiguracoes(){configuracoes.Clear();aplicadas.Clear();ultimaConfiguracao=null;ultimaMotoConfigurada=null;revisaoOficina=0;proximaConfiguracao=0;revisaoMontagem=revisaoCores=revisaoEscape=-1;}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TesteIniciarLocal(bool host,ushort porta)
        {
            EnsureNetworkManager();LimparConfiguracoes();
            var transport=(Unity.Netcode.Transports.UTP.UnityTransport)nm.NetworkConfig.NetworkTransport;
            transport.SetConnectionData("127.0.0.1",porta,"127.0.0.1");
            State=host?Status.Host:Status.Client;bool ok=host?nm.StartHost():nm.StartClient();if(ok)RegisterHandlers();return ok;
        }
        public List<MotoController> TesteRemotos(){var a=new List<MotoController>();foreach(var r in remotes.Values)if(r.moto!=null)a.Add(r.moto);return a;}
#endif
    }
}
