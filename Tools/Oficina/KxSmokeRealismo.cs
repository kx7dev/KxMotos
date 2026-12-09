#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using KxMotos;
using UnityEngine;
public sealed class KxSmokeRealismo:MonoBehaviour
{
    const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    static bool Ativo=>Array.IndexOf(Environment.GetCommandLineArgs(),"-testeRealismo")>=0;
    static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]static void Antes(){if(Ativo){KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;}}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Depois(){if(Ativo)new GameObject("Smoke realismo player").AddComponent<KxSmokeRealismo>();}
    readonly StringBuilder log=new StringBuilder();int casos,falhas;string pasta;
    void Check(bool ok,string nome){casos++;if(!ok)falhas++;log.AppendLine((ok?"PASSOU ":"FALHOU ")+nome);}
    IEnumerator Start()
    {
        pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Logs/realismo/player"));Directory.CreateDirectory(pasta);while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var enumerador=Rodar();while(true){bool segue;object espera=null;try{segue=enumerador.MoveNext();if(segue)espera=enumerador.Current;}catch(Exception e){falhas++;log.AppendLine(e.ToString());break;}if(!segue)break;yield return espera;}
        log.AppendLine("RESULTADO: "+casos+" verificações; "+falhas+" falhas. Backend gráfico: "+SystemInfo.graphicsDeviceType+"; taxa áudio: "+AudioSettings.outputSampleRate);File.WriteAllText(Path.Combine(pasta,"resultado.txt"),log.ToString());Application.Quit(falhas==0?0:1);
    }
    IEnumerator Rodar()
    {
        Check(Resources.Load<TextAsset>("Piloto/contatos_mozo")!=null,"Calibração do calçado incluída no player");
        for(int tipo=0;tipo<6;tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;var r=Rider.Instance;r.ForceRide();m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);var mont=m.GetComponent<MotoMontagem>();mont.RestaurarTudo();r.enabled=false;var garupa=Rider.CreateRemote(m.leanPivot,m);garupa.SetPillion(m);garupa.enabled=false;var slot=mont.Encontrar(MotoSlot.Escape);
            foreach(var variante in slot.variantes)
            {
                mont.Instalar(slot,variante.id);Call(r,"LateUpdate");Call(garupa,"LateUpdate");bool valido=true;
                foreach(var pessoa in new[]{r,garupa})foreach(string lado in new[]{"L","R"}){var ft=(Transform)Get(pessoa,"foot"+lado);var args=new object[]{m,pessoa==garupa,lado=="L"?-1f:1f,null,null};pessoa.GetType().GetMethod("AlvoPe",B).Invoke(pessoa,args);valido&=Vector3.Distance(ft.position,(Vector3)args[3])<.015f&&float.IsFinite(ft.position.x)&&float.IsFinite(ft.position.y)&&float.IsFinite(ft.position.z);}
                Check(valido,"Moto "+tipo+" / "+variante.id+": quatro pés com pose do perfil no player");yield return null;
            }
            mont.Instalar(slot,"original");var tap=m.engineAudio.gameObject.AddComponent<KxAudioTapRealismo>();tap.Iniciar(AudioSettings.outputSampleRate*8);
            for(int fase=0;fase<4;fase++)
            {
                var a=m.engineAudio;var f=MotoFisica.Para(tipo);a.rpm=fase==0?f.Idle:f.Corte*.85f;a.throttle=fase==0?.02f:1;a.carga=1;a.combustao=true;a.master=1;a.ignicaoCortada=fase==2;int antes=tap.Amostras;yield return new WaitForSeconds(.45f);Check(tap.Amostras>antes&&tap.Pico>.001f&&tap.Invalidos==0,"Moto "+tipo+": callback real de áudio, fase "+fase+" (amostras="+(tap.Amostras-antes)+")");
            }
            m.engineAudio.GetComponent<AudioSource>().Stop();tap.Salvar(Path.Combine(pasta,"motor_"+tipo+"_callback.wav"),AudioSettings.outputSampleRate);
            mont.Instalar(slot,"br_curto");Call(r,"LateUpdate");Call(garupa,"LateUpdate");var alvoL=(Transform)Get(garupa,"pillionGrabL");var alvoR=(Transform)Get(garupa,"pillionGrabR");Check(Get(garupa,"pilotoDaGarupa")==r&&Vector3.Distance(((Transform)Get(garupa,"handL")).position,alvoL.position)<.025f&&Vector3.Distance(((Transform)Get(garupa,"handR")).position,alvoR.position)<.025f,"Moto "+tipo+": mãos da garupa na cintura do piloto");Foto(m,tipo);r.pillionHost=m;Call(garupa,"LateUpdate");Check(Get(garupa,"pilotoDaGarupa")==null,"Moto "+tipo+": cache rejeita piloto que virou passageiro");r.pillionHost=null;Destroy(garupa.gameObject);
        }
    }
    void Foto(MotoController m,int tipo)
    {
        var go=new GameObject("Foto do player");var c=go.AddComponent<Camera>();c.fieldOfView=40;c.transform.position=m.transform.position+new Vector3(3,1.1f,-1.1f);c.transform.LookAt(m.transform.position+Vector3.up*.7f);var rt=new RenderTexture(1200,800,24);c.targetTexture=rt;c.Render();var old=RenderTexture.active;RenderTexture.active=rt;var img=new Texture2D(1200,800,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,1200,800),0,0);img.Apply();File.WriteAllBytes(Path.Combine(pasta,"piloto_garupa_"+tipo+".png"),img.EncodeToPNG());RenderTexture.active=old;c.targetTexture=null;Destroy(img);Destroy(rt);Destroy(go);
    }
}
public sealed class KxAudioTapRealismo:MonoBehaviour
{
    float[] gravacao;int tamanho,invalidos;volatile float pico;
    public int Amostras=>Volatile.Read(ref tamanho);public int Invalidos=>Volatile.Read(ref invalidos);public float Pico=>pico;
    public void Iniciar(int capacidade){gravacao=new float[Math.Max(48000,capacidade)];}
    void OnAudioFilterRead(float[] data,int canais)
    {
        var buffer=gravacao;if(buffer==null||canais<1)return;int pos=tamanho;float max=pico;for(int i=0;i<data.Length;i+=canais){float soma=0;for(int c=0;c<canais;c++){float v=data[i+c];if(!float.IsFinite(v)){Interlocked.Increment(ref invalidos);v=0;}soma+=v;max=Math.Max(max,Math.Abs(v));}if(pos<buffer.Length)buffer[pos++]=soma/canais;}pico=max;Volatile.Write(ref tamanho,pos);
    }
    public void Salvar(string path,int hz){int n=Amostras;using(var w=new BinaryWriter(File.Create(path))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(hz);w.Write(hz*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);for(int i=0;i<n;i++)w.Write((short)(Mathf.Clamp(gravacao[i],-1,1)*32767));}}
}
#endif
