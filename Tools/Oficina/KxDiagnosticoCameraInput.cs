#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class KxDiagnosticoCameraInput
{
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,B).Invoke(o,v);
    static float Get(object o,string n)=>(float)o.GetType().GetField(n,B).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    public static void Batch()
    {
        bool verificar=Array.IndexOf(Environment.GetCommandLineArgs(),"-verificarCamera")>=0;
        var s=new StringBuilder();int falhas=0;var go=new GameObject("Câmera sob entrada de mouse");var c=go.AddComponent<ChaseCamera>();c.enabled=false;
        var mouse=InputSystem.AddDevice<Mouse>();var touch=InputSystem.AddDevice<Touchscreen>();Cursor.lockState=CursorLockMode.None;
        void Ler(Vector2 delta){InputSystem.QueueStateEvent(mouse,new MouseState{delta=delta}.WithButton(MouseButton.Right));InputSystem.Update();Call(c,"ReadOrbitInput",1f/60f,-10f,24f);}
        void Caso(string nome,bool ok){s.AppendLine(nome+": "+(ok?"PASSOU":"FALHOU"));if(!ok)falhas++;}
        try
        {
            Call(c,"OnApplicationFocus",true);Ler(new Vector2(1600,-1000));
            float aposFoco=Get(c,"orbitPitch");s.AppendLine("Inclinação após foco + delta (1600,-1000): "+aposFoco);
            Caso("Movimento de reposicionamento do cursor não gira a câmera",Mathf.Abs(aposFoco)<.001f);
            Ler(Vector2.zero);Ler(new Vector2(20,-10));Caso("Órbita intencional continua funcionando",Get(c,"orbitYaw")>0&&Get(c,"orbitPitch")>0);
            float antes=Get(c,"orbitPitch");Call(c,"OnApplicationFocus",false);Ler(new Vector2(0,-100));Caso("Janela sem foco não altera enquadramento",Mathf.Abs(Get(c,"orbitPitch")-antes)<.001f);
            Call(c,"OnApplicationFocus",true);Ler(Vector2.zero);Ler(Vector2.zero);Set(c,"orbitPitch",0f);Ler(new Vector2(0,-4000));Caso("Delta impossível de cursor é descartado",Mathf.Abs(Get(c,"orbitPitch"))<.001f);
            Set(c,"orbitPitch",60f);Ler(Vector2.zero);Caso("Estado antigo excessivo volta ao limite seguro",Get(c,"orbitPitch")<=24f);
            Set(c,"orbitPitch",0f);Hud.UiBloqueia=true;Call(c,"UpdateCursorLock");Ler(new Vector2(0,-300));Hud.UiBloqueia=false;Call(c,"UpdateCursorLock");Ler(new Vector2(1500,-1000));Caso("Fechar interface e prender cursor não muda a órbita",Mathf.Abs(Get(c,"orbitPitch"))<.001f);Ler(Vector2.zero);
            Set(c,"orbitPitch",0f);Set(c,"orbitYaw",0f);
            void Dedo(int id,UnityEngine.InputSystem.TouchPhase fase,float x,float y){InputSystem.QueueStateEvent(touch,new TouchState{touchId=id,phase=fase,position=new Vector2(x,y)});}
            float altura=Mathf.Max(400f,Screen.height);Dedo(1,UnityEngine.InputSystem.TouchPhase.Began,400,altura*.8f);Dedo(2,UnityEngine.InputSystem.TouchPhase.Began,600,altura*.8f);InputSystem.Update();Call(c,"ReadOrbitInput",1f/60f,-10f,24f);
            Dedo(1,UnityEngine.InputSystem.TouchPhase.Moved,300,altura*.6f);Dedo(2,UnityEngine.InputSystem.TouchPhase.Moved,700,altura*.6f);InputSystem.Update();Call(c,"ReadOrbitInput",1f/60f,-10f,24f);
            Caso("Pinça com dois dedos altera zoom sem inclinar órbita",Mathf.Abs(Get(c,"orbitPitch"))<.001f&&Mathf.Abs(Get(c,"orbitYaw"))<.001f&&Get(c,"zoom")<1f);
        }
        catch(Exception e){falhas++;s.AppendLine(e.ToString());}
        finally{Hud.UiBloqueia=false;InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(touch);UnityEngine.Object.DestroyImmediate(go);}
        Directory.CreateDirectory("Logs/jogabilidade");File.WriteAllText("Logs/jogabilidade/camera_input_"+(verificar?"depois":"antes")+".txt",s+"Falhas: "+falhas+"\nTeste usa eventos reais do Unity Input System, sem automação de Alt+Tab no Windows.\n");EditorApplication.Exit(verificar&&falhas>0?1:0);
    }
}
#endif
