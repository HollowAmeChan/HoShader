using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using UnityEngine;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;
using Evidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.FrameEvidence;

namespace HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2
{
    /// <summary>Fresh research-only numeric codec. Decimal numbers are rounded
    /// directly to IEEE binary64 with integer rational nearest-even arithmetic;
    /// neither Unity's numeric parser nor platform Double.Parse rounds inputs.
    /// Every live exported double bit is verified before canonical GPU Require.</summary>
    public static class EndfieldNativeExactFrameJsonV2
    {
        [Serializable] public sealed class NumericDifference{public string path,liveValue,roundValue,liveBinary64,roundBinary64,liveFloat32,roundFloat32;}
        [Serializable] public sealed class ComponentDifference{public string path,liveSha256,roundSha256,liveWord,roundWord;public int bytes,firstDifferentByte=-1,differentBytes;public bool exact;}
        [Serializable] public sealed class StampInfo{public int camera;public long current,previous;public string packet,currentState,previousState,palette;}
        [Serializable] public sealed class Comparison
        {
            public StampInfo live,round;public bool canonicalExact,diagnosticStateEmitterExact;public int numericDoubleDifferences,otherValueDifferences;public NumericDifference firstNumericDifference;public List<NumericDifference> numericDifferences=new List<NumericDifference>();public List<ComponentDifference> canonicalComponents=new List<ComponentDifference>();public ComponentDifference firstCanonicalDifference;
        }
        [Serializable] public sealed class Diagnostic
        {
            public string schema="endfield-exact-json-roundtrip-diagnostic-v2",qualification="STRICT_JSON_NUMERIC_CODEC_AND_CANONICAL_GPU_STATE_ONLY_NOT_RENDERING_ACCEPTANCE",legacyJsonPath,exactJsonPath;
            public Comparison legacy,exact;public bool exactExportAllDoubleBitsPreserved,strictCanonicalRequirePassed;
        }
        public static void WriteExact(string path,Evidence evidence)
        {if(File.Exists(path))throw new IOException("Never overwrite prior exact JSON evidence.");File.WriteAllText(path,Serialize(evidence),new UTF8Encoding(false));}
        public static Evidence ParseEvidence(string text)=>(Evidence)new Reader(text).Read(typeof(Evidence));
        public static NativeAnimatedFramePacketV1 ReadExportedFrame(FileId file,out Evidence evidence)
        {
            byte[] json=HoShader.ZMDURP.ResearchAnimatedPipelineV2.EndfieldNativeSameCameraPacketV2.Read(file);evidence=ParseEvidence(Encoding.UTF8.GetString(json));
            if(evidence==null||evidence.schema!="endfield-real-animator-native-input-frame-v1"||evidence.importedBindings?.Length!=315)throw new InvalidDataException("Genuine complete exported natural packet required.");
            if(NativeGpuFrameStampV1.Hash(File.ReadAllBytes(evidence.sourceBindingPath))!=evidence.sourceBindingSha256)throw new InvalidDataException("Original source bone/bindpose contract changed.");
            byte[] palette=File.ReadAllBytes(evidence.palettePath);if(NativeGpuFrameStampV1.Hash(palette)!=evidence.paletteSha256||palette.Length!=evidence.paletteBytes)throw new InvalidDataException("Exported raw palette changed.");
            return Rehydrate(evidence,palette);
        }
        static NativeAnimatedFramePacketV1 Rehydrate(Evidence f,byte[] palette)
        {
            NativeFramePoseV1 Pose(EndfieldNativeAnimatedFrameBridgeV1.PoseEvidence e){var p=new NativeFramePoseV1{stamp=e.stamp,cameraIdentity=e.cameraIdentity,actorWorld=new NativeMatrixV1(e.actorWorldColumnMajor)};foreach(var b in e.bones)p.sourceBoneWorld.Add(b.identity,new NativeMatrixV1(b.worldColumnMajor));return p;}
            NativeCameraFrameV1 Camera(EndfieldNativeAnimatedFrameBridgeV1.CameraEvidence e)=>new NativeCameraFrameV1{stamp=e.stamp,cameraIdentity=e.cameraIdentity,relativeViewProjection=new NativeMatrixV1(e.relativeViewProjectionColumnMajor),origin=(double[])e.origin.Clone(),jitter=(double[])e.jitter.Clone()};
            return new NativeAnimatedFramePacketV1{current=Pose(f.current),previous=Pose(f.previous),currentCamera=Camera(f.currentCamera),previousCamera=Camera(f.previousCamera),packed=new NativePackedFrameV1{palette=palette,usedRows=f.usedRows,currentStamp=f.current.stamp,previousStamp=f.previous.stamp,cameraIdentity=f.current.cameraIdentity,renderers=f.renderers.Select(r=>new NativeRendererFrameV1{rendererName=r.rendererName,ready=r.ready,missingIdentities=r.missingIdentities,currentBaseRow=r.currentBaseRow,previousBaseRow=r.previousBaseRow,sourceBoneCount=r.sourceBoneCount}).ToArray()},unityFrame=f.unityFrame,realtime=f.realtime,animatorState=f.animatorState,animatorNormalizedTime=f.animatorNormalizedTime,animatorClips=f.animatorClips};
        }
        public static Diagnostic Diagnose(NativeAnimatedFramePacketV1 live,int camera,Evidence evidence,NativeAnimatedFramePacketV1 legacy,Evidence legacyEvidence,NativeAnimatedFramePacketV1 exact,Evidence exactEvidence,string legacyPath,string exactPath)
        {
            var d=new Diagnostic{legacyJsonPath=legacyPath,exactJsonPath=exactPath,legacy=Compare(live,legacy,camera,evidence,legacyEvidence),exact=Compare(live,exact,camera,evidence,exactEvidence)};
            d.exactExportAllDoubleBitsPreserved=d.exact.numericDoubleDifferences==0&&d.exact.otherValueDifferences==0;
            // This diagnosis returns before the caller's strict Require. A
            // failing exact codec report therefore survives a rejected frame.
            return d;
        }
        static Comparison Compare(NativeAnimatedFramePacketV1 a,NativeAnimatedFramePacketV1 b,int camera,Evidence ae,Evidence be)
        {
            var sa=NativeGpuFrameStampV1.Create(a,camera);var sb=NativeGpuFrameStampV1.Create(b,camera);var c=new Comparison{live=Info(sa),round=Info(sb),canonicalExact=sa.PacketSha256==sb.PacketSha256};
            Numeric(ae,be,"frame",c);c.firstNumericDifference=c.numericDifferences.FirstOrDefault();
            c.diagnosticStateEmitterExact=true;
            foreach(bool previous in new[]{false,true}){
                var ap=Parts(a,previous);var bp=Parts(b,previous);var ah=HashParts(ap);var bh=HashParts(bp);if(ah!=(previous?sa.PreviousGpuStateSha256:sa.CurrentGpuStateSha256)||bh!=(previous?sb.PreviousGpuStateSha256:sb.CurrentGpuStateSha256))c.diagnosticStateEmitterExact=false;
                if(ap.Count!=bp.Count)throw new InvalidDataException("Canonical diagnostic part count differs.");
                for(int i=0;i<ap.Count;i++){if(ap[i].Key!=bp[i].Key||ap[i].Value.Length!=bp[i].Value.Length)throw new InvalidDataException("Canonical diagnostic component identity/extent differs.");byte[] av=ap[i].Value,bv=bp[i].Value;var v=new ComponentDifference{path=(previous?"previous.":"current.")+ap[i].Key,bytes=av.Length,liveSha256=NativeGpuFrameStampV1.Hash(av),roundSha256=NativeGpuFrameStampV1.Hash(bv)};for(int j=0;j<av.Length;j++)if(av[j]!=bv[j]){v.differentBytes++;if(v.firstDifferentByte<0)v.firstDifferentByte=j;}v.exact=v.differentBytes==0;if(!v.exact){int offset=v.firstDifferentByte/4*4;int length=Math.Min(4,av.Length-offset);v.liveWord=BitConverter.ToString(av,offset,length);v.roundWord=BitConverter.ToString(bv,offset,length);if(c.firstCanonicalDifference==null)c.firstCanonicalDifference=v;}c.canonicalComponents.Add(v);}
            }
            if(!c.diagnosticStateEmitterExact)throw new InvalidDataException("Diagnostic component reconstruction differs from frozen canonical State emitter.");return c;
        }
        static StampInfo Info(NativeGpuFrameStampV1 s)=>new StampInfo{camera=s.CameraInstanceId,current=s.SourceFrame,previous=s.PreviousSourceFrame,packet=s.PacketSha256,currentState=s.CurrentGpuStateSha256,previousState=s.PreviousGpuStateSha256,palette=s.PaletteSha256};
        static byte[] Bytes(Action<BinaryWriter> write){using(var m=new MemoryStream())using(var w=new BinaryWriter(m,new UTF8Encoding(false),true)){write(w);w.Flush();return m.ToArray();}}
        static string HashParts(List<KeyValuePair<string,byte[]>> parts){using(var m=new MemoryStream()){foreach(var p in parts)m.Write(p.Value,0,p.Value.Length);return NativeGpuFrameStampV1.Hash(m.ToArray());}}
        static List<KeyValuePair<string,byte[]>> Parts(NativeAnimatedFramePacketV1 p,bool previous)
        {
            var parts=new List<KeyValuePair<string,byte[]>>();Action<string,byte[]> add=(k,v)=>parts.Add(new KeyValuePair<string,byte[]>(k,v));var pose=previous?p.previous:p.current;
            byte[] camera=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(new byte[1536],p.currentCamera,p.previousCamera);byte[] jitter=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(new byte[3328],previous?p.previousCamera:p.currentCamera);
            add("header",Bytes(w=>{w.Write("endfield-native-gpu-state-v1");w.Write(pose.stamp);w.Write(pose.cameraIdentity);}));add("camera.VP64",camera.Skip(previous?912:512).Take(64).ToArray());add("camera.origin12",camera.Skip(previous?1296:704).Take(12).ToArray());add("camera.jitter8",jitter.Skip(312).Take(8).ToArray());add("boneCount",Bytes(w=>w.Write(pose.sourceBoneWorld.Count)));
            foreach(var bone in pose.sourceBoneWorld.OrderBy(x=>x.Key,StringComparer.Ordinal)){var row=bone;add("bone["+bone.Key+"]",Bytes(w=>{w.Write(row.Key);foreach(float v in row.Value.FloatColumns())w.Write(v);}));}
            foreach(var renderer in p.packed.renderers.OrderBy(x=>x.rendererName,StringComparer.Ordinal)){var r=renderer;byte[] instance=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(new byte[256],r,p.current,p.previous);int begin=checked((int)(previous?r.previousBaseRow:r.currentBaseRow)*16),count=checked((3+3*r.sourceBoneCount)*16);add("renderer["+r.rendererName+"]",Bytes(w=>{w.Write(r.rendererName);w.Write(r.sourceBoneCount);w.Write(instance,previous?96:0,64);w.Write(p.packed.palette,begin,count);}));}return parts;
        }
        static void Numeric(object a,object b,string path,Comparison c)
        {
            if(a==null||b==null){if(a!=b)c.otherValueDifferences++;return;}Type t=a.GetType();if(t!=b.GetType()){c.otherValueDifferences++;return;}
            if(t==typeof(double)){double av=(double)a,bv=(double)b;long ab=BitConverter.DoubleToInt64Bits(av),bb=BitConverter.DoubleToInt64Bits(bv);if(ab!=bb){c.numericDoubleDifferences++;if(c.numericDifferences.Count<128)c.numericDifferences.Add(new NumericDifference{path=path,liveValue=DoubleToken(av),roundValue=DoubleToken(bv),liveBinary64=ab.ToString("X16"),roundBinary64=bb.ToString("X16"),liveFloat32=BitConverter.ToInt32(BitConverter.GetBytes((float)av),0).ToString("X8"),roundFloat32=BitConverter.ToInt32(BitConverter.GetBytes((float)bv),0).ToString("X8")});}return;}
            if(t.IsPrimitive||t==typeof(string)){if(!a.Equals(b))c.otherValueDifferences++;return;}
            if(t.IsArray){var aa=(Array)a;var ba=(Array)b;if(aa.Length!=ba.Length){c.otherValueDifferences++;return;}for(int i=0;i<aa.Length;i++)Numeric(aa.GetValue(i),ba.GetValue(i),path+"["+i+"]",c);return;}
            foreach(var f in t.GetFields(BindingFlags.Public|BindingFlags.Instance).OrderBy(f=>f.Name,StringComparer.Ordinal))Numeric(f.GetValue(a),f.GetValue(b),path+"."+f.Name,c);
        }
        public static string Serialize(object value){var s=new StringBuilder();Emit(s,value);return s.ToString()+"\n";}
        static string DoubleToken(double d){if(double.IsNaN(d)||double.IsInfinity(d))throw new InvalidDataException("Finite evidence numeric value required.");if(d==0&&BitConverter.DoubleToInt64Bits(d)<0)return "-0.0";return d.ToString("G17",CultureInfo.InvariantCulture);}
        static void Emit(StringBuilder s,object value)
        {
            if(value==null){s.Append("null");return;}if(value is string){Quote(s,(string)value);return;}if(value is double){s.Append(DoubleToken((double)value));return;}if(value is float){float f=(float)value;if(!float.IsFinite(f))throw new InvalidDataException("Finite camera configuration float required.");s.Append(f==0&&BitConverter.SingleToInt32Bits(f)<0?"-0":f.ToString("G9",CultureInfo.InvariantCulture));return;}if(value is bool){s.Append((bool)value?"true":"false");return;}Type t=value.GetType();if(t.IsPrimitive){s.Append(Convert.ToString(value,CultureInfo.InvariantCulture));return;}if(value is Array){s.Append('[');bool first=true;foreach(var v in (Array)value){if(!first)s.Append(',');Emit(s,v);first=false;}s.Append(']');return;}s.Append('{');bool f1=true;foreach(var f in t.GetFields(BindingFlags.Public|BindingFlags.Instance).OrderBy(f=>f.Name,StringComparer.Ordinal)){if(!f1)s.Append(',');Quote(s,f.Name);s.Append(':');Emit(s,f.GetValue(value));f1=false;}s.Append('}');
        }
        static void Quote(StringBuilder s,string v){s.Append('"');foreach(char c in v){switch(c){case '"':s.Append("\\\"");break;case '\\':s.Append("\\\\");break;case '\n':s.Append("\\n");break;case '\r':s.Append("\\r");break;case '\t':s.Append("\\t");break;default:if(c<32)s.Append("\\u"+((int)c).ToString("x4"));else s.Append(c);break;}}s.Append('"');}
        sealed class Reader
        {
            readonly string s;int i;public Reader(string text){s=text??throw new ArgumentNullException(nameof(text));}
            public object Read(Type t){object result=Value(t);White();if(i!=s.Length)throw Error("Trailing JSON content.");return result;}
            void White(){while(i<s.Length&&(s[i]==' '||s[i]=='\t'||s[i]=='\r'||s[i]=='\n'))i++;}
            Exception Error(string m)=>new InvalidDataException(m+" JSON offset "+i);
            bool At(string token){return i+token.Length<=s.Length&&string.CompareOrdinal(s,i,token,0,token.Length)==0;}
            bool Take(char c){White();if(i<s.Length&&s[i]==c){i++;return true;}return false;}
            void Need(char c){if(!Take(c))throw Error("Expected "+c);}
            object Value(Type t){White();if(i>=s.Length)throw Error("Unexpected end.");if(At("null")){i+=4;if(t.IsValueType)throw Error("Null scalar.");return null;}if(t==typeof(string))return String();if(t==typeof(bool)){if(At("true")){i+=4;return true;}if(At("false")){i+=5;return false;}throw Error("Boolean required.");}if(t.IsArray){Need('[');var values=new List<object>();if(!Take(']')){do{values.Add(Value(t.GetElementType()));}while(Take(','));Need(']');}Array a=Array.CreateInstance(t.GetElementType(),values.Count);for(int j=0;j<values.Count;j++)a.SetValue(values[j],j);return a;}if(t.IsPrimitive){string token=Number();if(t==typeof(double))return ParseExactDouble(token);if(t==typeof(int))return int.Parse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture);if(t==typeof(uint))return uint.Parse(token,NumberStyles.None,CultureInfo.InvariantCulture);if(t==typeof(long))return long.Parse(token,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture);throw Error("Unsupported numeric type "+t);}Need('{');object instance=Activator.CreateInstance(t);var fields=t.GetFields(BindingFlags.Public|BindingFlags.Instance).ToDictionary(f=>f.Name,StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.Ordinal);if(!Take('}')){do{string name=String();if(!seen.Add(name)||!fields.TryGetValue(name,out var field))throw Error("Duplicate or unknown field "+name);Need(':');field.SetValue(instance,Value(field.FieldType));}while(Take(','));Need('}');}if(seen.Count!=fields.Count)throw Error("Missing evidence fields in "+t.Name);return instance;}
            string String(){Need('"');var b=new StringBuilder();while(i<s.Length){char c=s[i++];if(c=='"')return b.ToString();if(c<32)throw Error("Control character in string.");if(c!='\\'){b.Append(c);continue;}if(i>=s.Length)throw Error("Incomplete escape.");char e=s[i++];switch(e){case '"':case '\\':case '/':b.Append(e);break;case 'b':b.Append('\b');break;case 'f':b.Append('\f');break;case 'n':b.Append('\n');break;case 'r':b.Append('\r');break;case 't':b.Append('\t');break;case 'u':if(i+4>s.Length)throw Error("Incomplete unicode escape.");b.Append((char)int.Parse(s.Substring(i,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture));i+=4;break;default:throw Error("Invalid string escape.");}}throw Error("Unterminated string.");}
            string Number(){White();int start=i;if(i<s.Length&&s[i]=='-')i++;if(i>=s.Length)throw Error("Incomplete number.");if(s[i]=='0')i++;else{if(s[i]<'1'||s[i]>'9')throw Error("JSON number required.");while(i<s.Length&&s[i]>='0'&&s[i]<='9')i++;}if(i<s.Length&&s[i]=='.'){i++;int p=i;while(i<s.Length&&s[i]>='0'&&s[i]<='9')i++;if(i==p)throw Error("Fraction digits required.");}if(i<s.Length&&(s[i]=='e'||s[i]=='E')){i++;if(i<s.Length&&(s[i]=='+'||s[i]=='-'))i++;int p=i;while(i<s.Length&&s[i]>='0'&&s[i]<='9')i++;if(i==p)throw Error("Exponent digits required.");}return s.Substring(start,i-start);}
        }
        public static double ParseExactDouble(string token)
        {
            bool negative=token[0]=='-';string v=negative?token.Substring(1):token;int ep=v.IndexOfAny(new[]{'e','E'});int exponent=ep>=0?int.Parse(v.Substring(ep+1),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture):0;string mantissa=ep>=0?v.Substring(0,ep):v;int point=mantissa.IndexOf('.');if(point>=0)exponent-=mantissa.Length-point-1;string digits=mantissa.Replace(".","");if(digits.Length>4096||Math.Abs((long)exponent)>4096)throw new InvalidDataException("Evidence numeric exponent/length exceeds bounded codec.");BigInteger n=BigInteger.Parse(digits,CultureInfo.InvariantCulture),d=BigInteger.One;ulong sign=negative?0x8000000000000000UL:0;if(n.IsZero)return BitConverter.Int64BitsToDouble(unchecked((long)sign));if(exponent>=0)n*=BigInteger.Pow(10,exponent);else d=BigInteger.Pow(10,-exponent);
            int binaryExponent=Bits(n)-Bits(d);if(binaryExponent>=0){if(n<(d<<binaryExponent))binaryExponent--;}else if((n<<-binaryExponent)<d)binaryExponent--;
            int scale=binaryExponent<-1022?1074:52-binaryExponent;BigInteger numerator=n,denominator=d;if(scale>=0)numerator<<=scale;else denominator<<=-scale;BigInteger quotient=BigInteger.DivRem(numerator,denominator,out var remainder);int round=(remainder<<1).CompareTo(denominator);if(round>0||round==0&&!quotient.IsEven)quotient++;
            ulong bits;if(binaryExponent<-1022)bits=(ulong)quotient;else{if(quotient==(BigInteger.One<<53)){quotient>>=1;binaryExponent++;}if(binaryExponent>1023)throw new InvalidDataException("Nonfinite double in evidence.");bits=((ulong)(binaryExponent+1023)<<52)|((ulong)quotient&0x000fffffffffffffUL);}return BitConverter.Int64BitsToDouble(unchecked((long)(sign|bits)));
        }
        static int Bits(BigInteger n){byte[] bytes=n.ToByteArray();int top=bytes.Length-1;while(top>0&&bytes[top]==0)top--;int bits=top*8;byte v=bytes[top];while(v>0){bits++;v>>=1;}return bits;}
    }
}
