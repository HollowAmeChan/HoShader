using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using LWGUI;
using LWGUI.Runtime.LwguiGradient;
using Object=UnityEngine.Object;

public sealed class ShadowRampCoreChecks : EditorWindow
{
 static readonly string Root="Assets/__ShadowRampCore_"+DateTime.UtcNow.Ticks;
 static int count; MaterialEditor inspector; int paints;
 static void Check(bool v,string m){++count;if(!v)throw new InvalidOperationException("SHADOW_RAMP_CORE "+m);}
 static LwguiGradient Gradient(float mul){var g=new LwguiGradient();for(int c=0;c<4;c++){var k=new[]{new Keyframe(0,mul*(c+.25f)),new Keyframe(1,mul*(c+.75f))};g.rawCurves[c]=new AnimationCurve(k){preWrapMode=WrapMode.PingPong,postWrapMode=WrapMode.ClampForever};AnimationUtility.SetKeyLeftTangentMode(g.rawCurves[c],0,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(g.rawCurves[c],0,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyLeftTangentMode(g.rawCurves[c],1,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(g.rawCurves[c],1,AnimationUtility.TangentMode.Linear);}return g;}
 static float Delta(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
 static string Hash(string p)=>BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p)));
 sealed class UndoSource:IShadowRampSource,IShadowRampUndoSource,IShadowRampEncodingSource
 {
  readonly Material owner;readonly Texture2D texture;public UndoSource(Material o,Texture2D t){owner=o;texture=t;}
  public Object Owner=>owner;public Texture2D Texture=>texture;public bool Editable=>true;
  public ShadowRampResponseEncoding ResponseEncoding=>ShadowRampResponseEncoding.Weights;
  public LwguiGradient ReadGradient(){var value=owner.GetFloat("_CurveValue");var g=new LwguiGradient();for(int c=0;c<4;c++)g.rawCurves[c]=AnimationCurve.Linear(0,value,1,value);return g;}
  public void WriteGradient(LwguiGradient g){owner.SetFloat("_CurveValue",g.Evaluate(0).r);owner.SetFloat("_CurveAuthority",1);RebuildAfterUndo();}
  public void Save(){AssetDatabase.SaveAssetIfDirty(owner);}
  public void RebuildAfterUndo(){float v=owner.GetFloat("_CurveValue");texture.SetPixels(new[]{new Color(v,v,v,v),new Color(v,v,v,v)});texture.Apply();}
 }
 public static void Run()
 {
  Check(Application.dataPath.StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase)||Application.dataPath.StartsWith("D:\\Temp\\",StringComparison.OrdinalIgnoreCase),"private host");
  Check(!AssetDatabase.IsValidFolder(Root),"unique root");AssetDatabase.CreateFolder("Assets",Path.GetFileName(Root));
  var baseline=Gradient(1.75f);var cloneCopy=new LwguiGradient(baseline);Check(cloneCopy.rawCurves[0].preWrapMode==WrapMode.PingPong,"runtime deep copy wrap");cloneCopy.DeepCopyFrom(cloneCopy);Check(cloneCopy.rawCurves[0].length==2,"self copy retains keys");
  var native=ShadowRampStorage.Create(Root+"/native.asset",baseline,1024,ShadowRampSampling.Endpoints);var texture=native.LookupTexture;
  Check(texture.format==TextureFormat.RGBAHalf&&!texture.isDataSRGB&&texture.mipmapCount==1,"native linear HDR no mips");
  Check(Delta(texture.GetPixel(0,0),baseline.Evaluate(0))<.004,"first endpoint");Check(Delta(texture.GetPixel(1023,0),baseline.Evaluate(1))<.004,"last endpoint");Check(texture.GetPixel(800,0).b>1,"HDR preserved");
  AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture,out string guid,out long local);
  ShadowRampStorage.Apply(texture,Gradient(2));Check(ShadowRampStorage.IsDirty(texture),"edit is dirty");ShadowRampStorage.Discard(texture);Check(ShadowRampStorage.Fingerprint(native.ReadGradient())==ShadowRampStorage.Fingerprint(baseline),"discard baseline");
  var accepted=Gradient(.75f);ShadowRampStorage.Apply(texture,accepted);ShadowRampStorage.Save(texture);Check(!ShadowRampStorage.IsDirty(texture),"save accepts baseline");ShadowRampStorage.Apply(texture,Gradient(3));ShadowRampStorage.Discard(texture);Check(ShadowRampStorage.Fingerprint(native.ReadGradient())==ShadowRampStorage.Fingerprint(accepted),"discard saved baseline");
  Undo.IncrementCurrentGroup();var before=ShadowRampStorage.Fingerprint(native.ReadGradient());ShadowRampStorage.Apply(texture,Gradient(5));Undo.FlushUndoRecordObjects();Undo.PerformUndo();Check(ShadowRampStorage.Fingerprint(native.ReadGradient())==before,"undo working curve");Check(Delta(texture.GetPixel(1023,0),accepted.Evaluate(1))<.004,"undo re-bakes pixels");
  AssetDatabase.TryGetGUIDAndLocalFileIdentifier(native.LookupTexture,out string againGuid,out long againLocal);Check(guid==againGuid&&local==againLocal&&texture==native.LookupTexture,"local id stable across edit save discard undo");
  ShadowRampStorage.Save(texture);EditorUtility.ClearDirty(native);EditorUtility.ClearDirty(texture);var disk=Hash(Root+"/native.asset");var meta=Hash(Root+"/native.asset.meta");for(int n=0;n<5;n++){ShadowRampStorage.Read(texture,ShadowRampSampling.Endpoints);native.Bake();}Check(!EditorUtility.IsDirty(native)&&!EditorUtility.IsDirty(texture),"passive read/bake clean");Check(Hash(Root+"/native.asset")==disk&&Hash(Root+"/native.asset.meta")==meta,"passive files unchanged");
  Check(AssetDatabase.CopyAsset(Root+"/native.asset",Root+"/copy.asset"),"copy owner");var copy=AssetDatabase.LoadAssetAtPath<LwguiShadowRampAsset>(Root+"/copy.asset");copy.Bake();Check(copy.LookupTexture!=native.LookupTexture&&AssetDatabase.GetAssetPath(copy.LookupTexture)==Root+"/copy.asset","copy owns own texture");
  Check(native.ResponseEncoding==ShadowRampResponseEncoding.Color&&ShadowRampStorage.ResolveSampling(texture,ShadowRampSampling.Centers)==ShadowRampSampling.Centers,"native color semantics unchanged");
  var weighted=ShadowRampStorage.CreateWeighted(Root+"/weights.asset",baseline,37,ShadowRampSampling.Centers);
  Check(weighted.ResponseEncoding==ShadowRampResponseEncoding.Weights&&weighted.Sampling==ShadowRampSampling.Endpoints,"weights always endpoint-baked");
  Check(weighted.LookupTexture.name==LwguiShadowRampAsset.WeightTextureName&&ShadowRampStorage.GetEncoding(weighted.LookupTexture)==ShadowRampResponseEncoding.Weights,"weight encoding marker");
  Check(Delta(weighted.LookupTexture.GetPixel(0,0),baseline.Evaluate(0))<.004&&Delta(weighted.LookupTexture.GetPixel(36,0),baseline.Evaluate(1))<.004,"weight HDR endpoints");
  var weightClone=ShadowRampStorage.Clone(weighted.LookupTexture,Root+"/weights-clone.asset",ShadowRampSampling.Centers);
  Check(weightClone.ResponseEncoding==ShadowRampResponseEncoding.Weights&&weightClone.LookupTexture.name==LwguiShadowRampAsset.WeightTextureName,"clone preserves native weight semantics");
  Check(weightClone.Sampling==ShadowRampSampling.Endpoints&&Delta(weightClone.LookupTexture.GetPixel(0,0),weighted.LookupTexture.GetPixel(0,0))<.001,"clone overrides family center mode");
  var markerTexture=new Texture2D(3,1,TextureFormat.RGBAFloat,false,true){name=LwguiShadowRampAsset.WeightTextureName};markerTexture.SetPixels(new[]{Color.red,Color.green,new Color(2,3,4,5)});markerTexture.Apply();
  Check(ShadowRampStorage.ResolveSampling(markerTexture,ShadowRampSampling.Centers)==ShadowRampSampling.Endpoints,"raw marker selection requests endpoint display");
  var markerClone=ShadowRampStorage.Clone(markerTexture,Root+"/marker-clone.asset",ShadowRampSampling.Centers);Check(markerClone.ResponseEncoding==ShadowRampResponseEncoding.Weights&&Delta(markerClone.LookupTexture.GetPixel(2,0),new Color(2,3,4,5))<.001,"raw marker clone semantics and HDR");Object.DestroyImmediate(markerTexture);
  var raw=new Texture2D(17,2,TextureFormat.RGBA32,false,true);var colors=Enumerable.Range(0,34).Select(i=>new Color((i%17)/16f,.2f,.7f,(16-i%17)/16f)).ToArray();raw.SetPixels(colors);raw.Apply(false,false);File.WriteAllBytes(Root+"/raw.png",raw.EncodeToPNG());Object.DestroyImmediate(raw);AssetDatabase.ImportAsset(Root+"/raw.png");var importer=(TextureImporter)AssetImporter.GetAtPath(Root+"/raw.png");importer.npotScale=TextureImporterNPOTScale.None;importer.sRGBTexture=false;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.isReadable=false;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.SaveAndReimport();var legacy=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/raw.png");var sourceHash=Hash(Root+"/raw.png");var sourceMeta=Hash(Root+"/raw.png.meta");
  Check(!ShadowRampStorage.CanEdit(legacy),"legacy texture readonly");foreach(var mode in new[]{ShadowRampSampling.Centers,ShadowRampSampling.Endpoints}){var recovered=ShadowRampStorage.Clone(legacy,Root+"/clone-"+mode+".asset",mode);var expected=ShadowRampStorage.FromTexture(legacy,mode);for(int x=0;x<legacy.width;x++){float t=mode==ShadowRampSampling.Centers?(x+.5f)/legacy.width:x/(float)(legacy.width-1);Check(Delta(recovered.LookupTexture.GetPixel(x,0),expected.Evaluate(t))<.001,"clone texel exact "+mode+" "+x);}}
  Check(Hash(Root+"/raw.png")==sourceHash&&Hash(Root+"/raw.png.meta")==sourceMeta,"legacy PNG/meta never changed");
  var twoD=new Texture2D(4,2,TextureFormat.RGBAFloat,false,true);twoD.SetPixels(new[]{Color.red,Color.red,Color.red,Color.red,Color.blue,Color.blue,Color.blue,Color.blue});twoD.Apply();Check(ShadowRampStorage.FromTexture(twoD,ShadowRampSampling.Centers)==null,"2D palette rejected");Object.DestroyImmediate(twoD);
  ShadowRampStorage.RegisterLibrary("Test",Root);Check(ShadowRampStorage.LibraryRoots("Unknown").Length==0,"unknown family does not scan all assets");
  RampHelper.CreateAndSaveNewGradientTexture(32,2,Root+"/original.png",true,Gradient(.1f));var png=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/original.png");Check(RampHelper.GetGradientFromTexture(png,out var pngDirty)!=null&&!pngDirty,"original PNG workflow read");var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/ShadowRampCoreFixture.shader");Check(shader&&!ShaderUtil.ShaderHasError(shader),"fixture shader");var material=new Material(shader);material.SetTexture("_Png",png);material.SetTexture("_Shadow",texture);material.SetTexture("_Legacy",legacy);InternalEditorUtility.SetIsInspectorExpanded(material,true);var window=CreateInstance<ShadowRampCoreChecks>();window.inspector=(MaterialEditor)Editor.CreateEditor(material);window.position=new Rect(0,0,750,650);window.ShowUtility();window.Paint();Check(window.paints>0,"real Inspector paints");var gui=window.inspector.customShaderGUI as LWGUI.LWGUI;Check(gui!=null&&gui.metaDatas!=null,"actual LWGUI metadata");
  var messages=ShaderUtil.GetShaderMessages(shader);Check(!messages.Any(m=>m.severity.ToString()=="Error"),"no shader errors");window.Close();Object.DestroyImmediate(window.inspector);Object.DestroyImmediate(material);
  var channelMaterial=new Material(shader);channelMaterial.SetTexture("_Shadow",weighted.LookupTexture);var channelProperty=MaterialEditor.GetMaterialProperties(new Object[]{channelMaterial}).Single(p=>p.name=="_Shadow");var drawer=new ShadowRampDrawer("GShadow","RGB","Centers","Test");var read=typeof(ShadowRampDrawer).GetMethod("GetLwguiGradient",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);read.Invoke(drawer,new object[]{channelProperty,false});Check(drawer.viewChannelMask==LwguiGradient.ChannelMask.All,"weights enable all four editor lanes");channelProperty.textureValue=texture;read.Invoke(drawer,new object[]{channelProperty,false});Check(drawer.viewChannelMask==LwguiGradient.ChannelMask.RGB,"color selection restores native channel view");Object.DestroyImmediate(channelMaterial);
  var externalOwner=new Material(shader);AssetDatabase.CreateAsset(externalOwner,Root+"/external.mat");var externalTexture=new Texture2D(2,1,TextureFormat.RGBAHalf,false,true){name="External semantic source"};AssetDatabase.AddObjectToAsset(externalTexture,externalOwner);var externalSource=new UndoSource(externalOwner,externalTexture);ShadowRampStorage.Register(t=>t==externalTexture?externalSource:null);externalSource.RebuildAfterUndo();
  var externalClone=ShadowRampStorage.Clone(externalTexture,Root+"/external-clone.asset",ShadowRampSampling.Centers);Check(externalClone.ResponseEncoding==ShadowRampResponseEncoding.Weights&&externalClone.Sampling==ShadowRampSampling.Endpoints,"provider encoding clone");
  Undo.IncrementCurrentGroup();ShadowRampStorage.Apply(externalTexture,Gradient(4));Undo.FlushUndoRecordObjects();Check(externalOwner.GetFloat("_CurveAuthority")==1,"provider edit becomes authoritative");Undo.PerformUndo();Check(externalOwner.GetFloat("_CurveAuthority")==0,"provider undo hook preserves original authority");Check(Mathf.Abs(externalTexture.GetPixel(0,0).r-.25f)<.001,"provider undo hook rebakes restored data");
  ShadowRampStorage.Save(texture);AssetDatabase.SaveAssets();File.WriteAllText("D:/Temp/ho-shadow-ramp-core-20261126.json","{\"assertions\":"+count+",\"passed\":true}");Debug.Log("SHADOW_RAMP_CORE_OK assertions="+count);
  AssetDatabase.DeleteAsset(Root);
 }
 void Paint(){for(int n=0;n<3;n++){SendEvent(new Event{type=EventType.Layout});SendEvent(new Event{type=EventType.Repaint});}}
 void OnGUI(){using(new EditorGUILayout.VerticalScope()){if(inspector)inspector.OnInspectorGUI();}if(Event.current.type==EventType.Repaint)paints++;}
}
