using System;
using System.Linq;
using System.Reflection;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedConfiguredBridgeV2;
using UnityEngine;

namespace HoShader.ZMDURP.ResearchAnimatedDoFPreviewV2
{
    public interface INativeAnimatedDoFPreviewSessionV2:IDisposable
    {
        Texture CurrentHdr{get;}string EvidenceDirectory{get;}string LastFailure{get;}
        int RecordedFrames{get;}int CompletedFrames{get;}int ExportedConsecutiveFrames{get;}
        bool EvidenceComplete{get;}bool IsGpuUsePending{get;}
        void StopInput();
    }
    /// <summary>Attachable runtime host with no UnityEditor or Editor-assembly
    /// stage types. The isolated Editor session factory owns actual native GPU
    /// resources and subscribes directly to this same camera's FrameReady event.
    /// Display is current raw R11 through GUI with no recovered original post.</summary>
    [DefaultExecutionOrder(32500),DisallowMultipleComponent]
    public sealed class EndfieldNativeAnimatedDoFPreviewV2:MonoBehaviour
    {
        public EndfieldNativeConfiguredFrameBridgeV2 bridge;
        public string configurationPath,configurationSha256;
        public string sessionFactoryType="HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2c.EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c";
        public bool drawNativePreview=true,showQualification=true;
        public string qualification="CURRENT_NATIVE_R11_NOPOST_RESEARCH_NOT_ORIGINAL_FINAL_SCENE_ACCEPTANCE";
        INativeAnimatedDoFPreviewSessionV2 session;string failure;
        public INativeAnimatedDoFPreviewSessionV2 Session=>session;
        public string LastFailure=>failure??session?.LastFailure;
        void OnEnable(){if(Application.isPlaying)StartSession();}
        void OnDisable()=>CloseSession();
        public void StartSession()
        {
            if(!Application.isPlaying||session!=null)return;
            try{if(bridge==null)throw new InvalidOperationException("Same-camera real Animator provider is required.");var found=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(sessionFactoryType,false)).Where(t=>t!=null).ToArray();if(found.Length!=1)throw new InvalidOperationException("Install the one pinned isolated Editor native-stage session factory before Play.");var method=found[0].GetMethod("OpenSession",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(EndfieldNativeAnimatedDoFPreviewV2)},null);if(method==null)throw new InvalidOperationException("Pinned native-stage session factory signature is missing.");session=method.Invoke(null,new object[]{this})as INativeAnimatedDoFPreviewSessionV2;if(session==null)throw new InvalidOperationException("Factory returned no real native-stage session.");}
            catch(Exception ex){failure=ex.ToString();Debug.LogError("Native configured DoF preview did not start: "+failure,this);}
        }
        public void CloseSession(){if(session==null)return;try{session.StopInput();session.Dispose();session=null;}catch(Exception ex){failure=ex.ToString();Debug.LogError("Native configured DoF preview retained pending resources after cleanup failure: "+failure,this);}}
        void OnGUI()
        {
            if(!drawNativePreview||!Application.isPlaying)return;int oldDepth=GUI.depth;Color old=GUI.color;GUI.depth=-100;GUI.color=Color.white;
            try{GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture,ScaleMode.StretchToFill,false);if(session?.CurrentHdr!=null)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),session.CurrentHdr,ScaleMode.ScaleToFit,false,1.6f);if(showQualification){GUI.Box(new Rect(12,12,Mathf.Min(Screen.width-24,900),50),"Native material + original wall / configured DoF research\n"+(LastFailure??("GPU completed "+(session?.CompletedFrames??0)+"; source export "+(session?.ExportedConsecutiveFrames??0)+" / original full-scene parity pending")));}}
            finally{GUI.color=old;GUI.depth=oldDepth;}
        }
    }
}
