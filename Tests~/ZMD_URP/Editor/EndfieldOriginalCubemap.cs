using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldOriginalCubemap
    {
        const string Root="Assets/EndfieldLocal/CharInfoCubemap";
        [Serializable] public class Slice { public int face,mip,width,height,offset,bytes;public string faceName,sha256; }
        [Serializable] public class Payload
        {
            public string name,cab,bundle,relativePath,formatName,sha256;
            public long pathId;
            public int width,height,mipCount,imageCount,format,bytes,filter,aniso,wrapU,wrapV,wrapW;
            public float mipBias;public bool sRGB;
            public Slice[] slices;
        }
        [Serializable] public class Document { public string schema,input;public Payload[] cubemaps; }
        [Serializable] class Verification
        { public string asset,sourceManifest,sha256,graphicsFormat;public int faces,mips,verifiedSlices,bytes;public bool sRGB,payloadEqual; }
        public static void ValidateDocument(Document doc)
        {
            if(doc==null||doc.schema!="endfield-native-cubemap-payloads-v1"||doc.cubemaps?.Length!=1)
                throw new InvalidDataException("Exactly one audited native character cubemap is required.");
            var p=doc.cubemaps[0];
            if(p==null||p.format!=24||p.formatName!="BC6H"||p.imageCount!=6||p.width!=128||p.height!=128
                ||p.mipCount!=8||p.slices?.Length!=48||p.sRGB||p.bytes!=131232
                ||string.IsNullOrWhiteSpace(p.name)||Path.GetFileName(p.name)!=p.name
                ||string.IsNullOrWhiteSpace(p.relativePath)||!ValidHash(p.sha256))
                throw new InvalidDataException("Expected the complete linear BC6H 128-square, six-face/eight-mip character cube contract.");
            int offset=0;
            for(int i=0;i<p.slices.Length;i++)
            {
                var s=p.slices[i];int mip=i%p.mipCount,size=Math.Max(1,p.width>>mip);
                int bytes=Math.Max(1,(size+3)/4)*Math.Max(1,(size+3)/4)*16;
                if(s==null||s.face!=i/p.mipCount||s.mip!=mip||s.offset!=offset||s.width!=size||s.height!=size
                    ||s.bytes!=bytes||!ValidHash(s.sha256))
                    throw new InvalidDataException("Cubemap slice cardinality, order, range, dimensions or hash is invalid.");
                offset+=bytes;
            }
            if(offset!=p.bytes)throw new InvalidDataException("Cubemap slice bytes do not cover the full payload.");
        }
        public static void ValidatePayload(Payload p,byte[] bytes)
        {
            ValidateDocument(new Document{schema="endfield-native-cubemap-payloads-v1",cubemaps=new[]{p}});
            if(bytes==null||bytes.Length!=p.bytes||!EqualHash(Hash(bytes),p.sha256))
                throw new InvalidDataException("Native cubemap payload hash mismatch.");
            foreach(var s in p.slices)
                if(!EqualHash(Hash(bytes,s.offset,s.bytes),s.sha256))
                    throw new InvalidDataException("Native cubemap source slice hash mismatch.");
        }
        static bool ValidHash(string value)=>value!=null&&value.Length==64&&value.All(Uri.IsHexDigit);
        static bool EqualHash(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        static byte[] ReadPayload(Payload p)
        {
            string source=Path.GetFullPath(Path.Combine(Root,p.relativePath));
            if(!source.StartsWith(Path.GetFullPath(Root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Cubemap payload escaped isolated source directory.");
            byte[] bytes=File.ReadAllBytes(source);ValidatePayload(p,bytes);return bytes;
        }
        public static Cubemap Import(string results,out string evidence)
        {
            string manifest=Root+"/cubemap_payloads.json";
            evidence=null;
            if(!File.Exists(manifest))return null;
            var doc=JsonUtility.FromJson<Document>(File.ReadAllText(manifest));
            ValidateDocument(doc);
            var p=doc.cubemaps[0];
            if(!SystemInfo.SupportsTextureFormat((TextureFormat)p.format))throw new InvalidDataException("BC6H is unsupported on this device.");
            byte[] bytes=ReadPayload(p);
            var cube=new Cubemap(p.width,(TextureFormat)p.format,true){name=p.name,
                filterMode=(FilterMode)p.filter,anisoLevel=p.aniso,mipMapBias=p.mipBias,
                wrapModeU=(TextureWrapMode)p.wrapU,wrapModeV=(TextureWrapMode)p.wrapV,wrapModeW=(TextureWrapMode)p.wrapW};
            foreach(var s in p.slices)
                cube.SetPixelData(bytes,s.mip,(CubemapFace)s.face,s.offset);
            cube.Apply(false,false);
            string path=Root+"/"+p.name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if(existing!=null){EditorUtility.CopySerialized(cube,existing);Object.DestroyImmediate(cube);cube=existing;EditorUtility.SetDirty(cube);}
            else AssetDatabase.CreateAsset(cube,path);
            AssetDatabase.SaveAssets();
            Verify(cube,p);
            evidence="Native "+p.formatName+"; "+p.cab+"/"+p.pathId+"; 6 faces x "+p.mipCount+" authored mips; SHA256="+p.sha256+"; raw face order retained, no decode, recompression, resampling or mip generation.";
            File.WriteAllText(Path.Combine(results,"cubemap-payload-import.json"),JsonUtility.ToJson(new Verification{
                asset=path,sourceManifest=Path.GetFullPath(manifest),sha256=p.sha256,graphicsFormat=cube.graphicsFormat.ToString(),
                faces=6,mips=cube.mipmapCount,verifiedSlices=p.slices.Length,bytes=bytes.Length,sRGB=GraphicsFormatUtility.IsSRGBFormat(cube.graphicsFormat),payloadEqual=true},true));
            return cube;
        }
        static void Verify(Cubemap cube,Payload p)
        {
            ValidateDocument(new Document{schema="endfield-native-cubemap-payloads-v1",cubemaps=new[]{p}});
            if(cube==null||(int)cube.format!=p.format||cube.width!=p.width||cube.height!=p.height||cube.mipmapCount!=p.mipCount
                ||GraphicsFormatUtility.IsSRGBFormat(cube.graphicsFormat)!=p.sRGB
                ||(int)cube.filterMode!=p.filter||cube.anisoLevel!=p.aniso||cube.mipMapBias!=p.mipBias
                ||(int)cube.wrapModeU!=p.wrapU||(int)cube.wrapModeV!=p.wrapV||(int)cube.wrapModeW!=p.wrapW)
                throw new InvalidDataException("Cubemap format/mips/sRGB mismatch after native import.");
            var combined=new byte[p.bytes];int count=0;
            foreach(var s in p.slices)
            {
                var data=cube.GetPixelData<byte>(s.mip,(CubemapFace)s.face).ToArray();
                if(data.Length!=s.bytes||!EqualHash(Hash(data),s.sha256))throw new InvalidDataException("Saved native face/mip payload mismatch.");
                Buffer.BlockCopy(data,0,combined,s.offset,s.bytes);count++;
            }
            if(count!=48||!EqualHash(Hash(combined),p.sha256))throw new InvalidDataException("Saved full cubemap hash or verified slice count mismatch.");
        }
        public static void VerifySaved()
        {
            try
            {
                var doc=JsonUtility.FromJson<Document>(File.ReadAllText(Root+"/cubemap_payloads.json"));
                ValidateDocument(doc);var p=doc.cubemaps[0];ReadPayload(p);
                var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(Root+"/"+p.name+".asset");Verify(cube,p);
                string output=Path.GetFullPath("TestResults/Endfield");Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output,"cubemap-payload-saved-verify.json"),JsonUtility.ToJson(new Verification{
                    asset=Root+"/"+p.name+".asset",sourceManifest=Path.GetFullPath(Root+"/cubemap_payloads.json"),sha256=p.sha256,
                    graphicsFormat=cube.graphicsFormat.ToString(),faces=6,mips=8,verifiedSlices=48,bytes=p.bytes,sRGB=false,payloadEqual=true},true));
                Debug.Log("ZMD_NATIVE_CUBEMAP_SAVED_VERIFY PASS cubes=1 slices=48 bytes="+p.bytes+" SHA256="+p.sha256);EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static string Hash(byte[] bytes,int start=0,int count=-1)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes,start,count<0?bytes.Length:count)).Replace("-","");}
    }
}
