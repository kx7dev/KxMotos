using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    public partial class Hud
    {
        MotoSlot categoriaMontagem=MotoSlot.Escape;
        bool focoPeca;
        float rolagemVariantes=1f;
        ScrollRect listaVariantes;
        static readonly char[] IconesSlots={'\ue869','\ue8f5','\ue9f9','\ue8d1','\ue870','\ue417','\ue9f9','\ue9e4','\ue0f0','\ue0f0','\ue8f9','\ue8f5','\ue25f','\ue0f0','\ue1ac','\ue8ac'};
        void BuildMontagemContent(RectTransform card)
        {
            var montagem=moto.GetComponent<MotoMontagem>();if(montagem==null)return;
            var slot=montagem.Encontrar(categoriaMontagem);if(slot==null&&montagem.Slots.Count>0)slot=montagem.Slots[0];
            if(slot==null){Txt(card,"Catálogo indisponível para este modelo.",fontSemi,28,Vector2.zero,TextAnchor.MiddleCenter,Color.white,900);return;}
            categoriaMontagem=slot.tipo;
            // duas listas: peças da moto e conjuntos de luz
            bool luzes=KxKitsLuz.EhLuz(slot.tipo);var grupo=montagem.Slots.FindAll(x=>KxKitsLuz.EhLuz(x.tipo)==luzes);bool temLuzes=montagem.Slots.Exists(x=>KxKitsLuz.EhLuz(x.tipo));
            Color fundo=new Color(.055f,.07f,.09f),muted=new Color(.76f,.81f,.86f);
            TxtEsq(card,"PERSONALIZE SUA MOTO",fontBold,25,new Vector2(-712,296),Color.white,550);
            TxtDir(card,KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant(),fontSemi,22,new Vector2(710,296),muted,500);
            float topo=259f;
            if(temLuzes)
            {
                topo=207f;
                void Aba(string texto,float x,bool luz){Botao(card,texto,new Vector2(x,236f),new Vector2(107f,42f),luz==luzes?CorOficina:fundo,luz==luzes?Color.black:Color.white,20,()=>{if(luz==luzes)return;montagem.CancelarPrevia();categoriaMontagem=montagem.Slots.Find(z=>KxKitsLuz.EhLuz(z.tipo)==luz).tipo;focoPeca=luz;rolagemVariantes=1f;RefreshLocalPanel();});}
                Aba("PEÇAS",-660.5f,false);Aba("LUZES",-545.5f,true);
            }
            float passo=Mathf.Min(76f,(topo+387f)/grupo.Count),alto=passo-8f;int letra=passo<62f?17:20;
            for(int i=0;i<grupo.Count;i++)
            {
                var s=grupo[i];bool ativa=s==slot;var pos=new Vector2(-603,topo-passo*.5f-i*passo);
                var b=Botao(card,"",pos,new Vector2(222,alto),ativa?CorOficina:fundo,Color.white,22,()=>{montagem.CancelarPrevia();categoriaMontagem=s.tipo;rolagemVariantes=1f;RefreshLocalPanel();});
                Icon(b.transform,IconesSlots[(int)s.tipo],passo<62f?22:27,new Vector2(-85,0),ativa?Color.black:muted);
                TxtEsq(b.transform,s.nome.ToUpperInvariant(),fontBold,letra,new Vector2(-61,passo<62f?8:7),ativa?Color.black:Color.white,168);
                var instalada=s.variantes.Find(v=>v.id==s.instalada);
                TxtEsq(b.transform,s.suprimida?"Saiu com outra peça":instalada?.nome??"Original",fontSemi,letra-3,new Vector2(-61,passo<62f?-11:-17),ativa?new Color(.22f,.14f,.02f):muted,168);
            }
            var rt=Rect(card,"Visualizador de montagem",new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-80,0),new Vector2(785,510));
            rt.gameObject.AddComponent<RawImage>();var preview=rt.gameObject.AddComponent<OficinaPreview>();preview.Preparar(moto);if(focoPeca)preview.Focar(slot);if(luzes)preview.luz=slot.tipo;
            TxtEsq(card,"ARRASTE PARA GIRAR · USE +/− PARA ZOOM",fontSemi,17,new Vector2(-465,247),muted,770);
            Botao(card,focoPeca?"VER MOTO INTEIRA":"FOCAR PEÇA",new Vector2(-80,-284),new Vector2(290,42),fundo,Color.white,20,()=>{focoPeca=!focoPeca;RefreshLocalPanel();});
            Botao(card,"−",new Vector2(-263,-284),new Vector2(46,46),fundo,Color.white,25,()=>preview.Zoom(.25f));
            Botao(card,"+",new Vector2(103,-284),new Vector2(46,46),fundo,Color.white,25,()=>preview.Zoom(-.25f));
            TxtEsq(card,slot.nome.ToUpperInvariant(),fontBold,29,new Vector2(342,239),Color.white,368);
            TxtEsq(card,slot.variantes.Count+" OPÇÕES PARA ESTA MOTO",fontSemi,18,new Vector2(342,207),muted,368);
            var viewport=Rect(card,"Catálogo compatível",new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(526,-59),new Vector2(370,484));
            viewport.gameObject.AddComponent<Image>().color=fundo;viewport.gameObject.AddComponent<RectMask2D>();
            listaVariantes=viewport.gameObject.AddComponent<ScrollRect>();listaVariantes.viewport=viewport;listaVariantes.horizontal=false;listaVariantes.movementType=ScrollRect.MovementType.Clamped;listaVariantes.scrollSensitivity=42;
            var content=Rect(viewport,"Modelos",new Vector2(.5f,1),new Vector2(.5f,1),Vector2.zero,new Vector2(370,Mathf.Max(484,slot.variantes.Count*91)));
            listaVariantes.content=content;
            foreach(var v in slot.variantes)
            {
                int i=slot.variantes.IndexOf(v);bool selecionada=v.id==slot.exibida;bool instalada=v.id==slot.instalada;
                var b=Botao(content,"",new Vector2(0,-45-i*91),new Vector2(354,84),selecionada?new Color(.21f,.15f,.07f):new Color(.085f,.105f,.13f),Color.white,22,()=>{montagem.Prever(slot,v.id);RefreshLocalPanel();});
                bool compativel=montagem.Compativel(slot,v.id);b.interactable=compativel;
                var br=(RectTransform)b.transform;br.anchorMin=br.anchorMax=new Vector2(.5f,1);
                TxtEsq(b.transform,v.nome,fontBold,24,new Vector2(-162,18),selecionada?CorOficina:Color.white,290);
                TxtEsq(b.transform,!compativel?"PRECISA DE: "+(montagem.Falta(slot,v.id)??"Frente").ToUpperInvariant()+" ORIGINAL":instalada?"INSTALADA":selecionada?"EM PRÉVIA":"TOQUE PARA CONFERIR",fontSemi,15,new Vector2(-162,-10),instalada?new Color(.3f,.9f,.53f):muted,300);
                if(instalada)Icon(b.transform,'\ue5ca',23,new Vector2(145,19),new Color(.3f,.9f,.53f));
            }
            Canvas.ForceUpdateCanvases();listaVariantes.verticalNormalizedPosition=rolagemVariantes;
            var listaAtual=listaVariantes;listaAtual.onValueChanged.AddListener(_=>{if(listaAtual!=null)rolagemVariantes=listaAtual.verticalNormalizedPosition;});
            var variante=slot.variantes.Find(v=>v.id==slot.exibida);
            bool pendente=slot.exibida!=slot.instalada;
            TxtEsq(card,variante?.nome??slot.nome,fontBold,32,new Vector2(-464,-347),Color.white,760);
            var junto=montagem.SaemJunto(slot,slot.exibida);TxtEsq(card,junto.Count>0?"Sai junto: "+string.Join(", ",junto):slot.suprimida?"Não está montada: a peça que a segura foi retirada":variante?.descricao??"",fontSemi,20,new Vector2(-464,-382),junto.Count>0||slot.suprimida?CorOficina:muted,770);
            bool online=KxOnline.Instance!=null&&(KxOnline.Instance.State==KxOnline.Status.Host||KxOnline.Instance.State==KxOnline.Status.Client);
            TxtEsq(card,pendente?"Prévia local · instale para salvar e mostrar na sala":online?"Instalada · salva por moto e visível na sala":"Instalada · salva nesta moto · pronta para o multiplayer",fontSemi,19,new Vector2(-464,-423),pendente?CorOficina:new Color(.3f,.9f,.53f),770);
            var instalar=Botao(card,pendente?"INSTALAR PEÇA":"PEÇA INSTALADA",new Vector2(526,-355),new Vector2(370,62),pendente?CorOficina:fundo,pendente?Color.black:muted,26,()=>{montagem.Instalar(slot,slot.exibida);RefreshLocalPanel();});instalar.interactable=pendente;
            Botao(card,pendente?"CANCELAR PRÉVIA":"RESTAURAR CATEGORIA",new Vector2(526,-423),new Vector2(370,47),fundo,Color.white,20,()=>{if(pendente)montagem.CancelarPrevia();else montagem.Instalar(slot,"original");RefreshLocalPanel();});
            Botao(card,"FECHAR",new Vector2(-603,-449),new Vector2(222,48),Accent,Color.white,21,CloseLocalPanel);
        }
    }
}
