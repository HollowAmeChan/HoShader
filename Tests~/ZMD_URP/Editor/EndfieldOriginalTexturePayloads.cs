using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Original compressed blocks and authored mips remain local game assets.
    // Never decode/recompress them or generate replacement mips during import.
    public static class EndfieldOriginalTexturePayloads
    {
        static string Root="Assets/EndfieldLocal/Original";
        static string Generated=>Root+"/NativeTextures";
        [Serializable] public sealed class Mip
        { public int level,width,height,offset,bytes; public string sha256; }
        [Serializable] public sealed class Payload
        {
            public string name,status,relativePath,format,sha256;
            public int width,height,mipCount,formatId,bytes;
            public bool sRGB;
            public Mip[] mips;
        }
        [Serializable] public sealed class Document
        { public string schema,sourceBuild; public int exported,failures; public Payload[] textures; }
        [Serializable] sealed class Verification
        {
            public string name,asset,format,graphicsFormat,sha256;
            public int mipCount,bytes,verifiedMipHashes;
            public bool sRGB,rawBytesEqual;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-original-texture-payload-import-v1",sourceBuild;
            public List<Verification> textures=new List<Verification>();
        }
        static Document document;
        public static bool Available=>EndfieldOriginalMaterials.Enabled&&File.Exists(Root+"/unity_texture_payloads.json");
        public static void Reset(string sourceRoot=null)
        {
            if(sourceRoot!=null)Root=sourceRoot;
            document=null;
        }
        public static void PrepareAndVerify()
        {
            try
            {
                EndfieldOriginalMaterials.BeginImport("TestResults/TexturePayloads");
                EndfieldOriginalMaterials.ImportTextures();
                VerifySaved();
            }
            catch(Exception error){Debug.LogException(error);EditorApplication.Exit(1);}
        }
        public static void VerifySaved()
        {
            try
            {
                Reset();var manifest=Read();
                if(manifest==null)throw new InvalidDataException("No original payload manifest.");
                int count=0;
                foreach(var payload in manifest.textures.Where(p=>p.status=="exported"))
                {
                    var texture=Load(payload.name);
                    var bytes=texture.GetRawTextureData<byte>().ToArray();
                    if(Hash(bytes)!=payload.sha256||bytes.Length!=payload.bytes
                        ||texture.width!=payload.width||texture.height!=payload.height
                        ||texture.mipmapCount!=payload.mipCount||(int)texture.format!=payload.formatId
                        ||GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat)!=payload.sRGB)
                        throw new InvalidDataException("Saved GPU payload differs: "+payload.name);
                    count++;
                }
                Debug.Log("ZMD_NATIVE_TEXTURE_SAVED_VERIFY PASS count="+count);
                EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);EditorApplication.Exit(1);}
        }
        static Document Read()
        {
            if(document!=null)return document;
            if(!Available)return null;
            document=JsonUtility.FromJson<Document>(File.ReadAllText(Root+"/unity_texture_payloads.json"));
            if(document==null||document.schema!="endfield-unity-texture-payloads-v1"||document.failures!=0)
                throw new InvalidDataException("Original texture payload manifest is invalid or has required failures.");
            return document;
        }
        public static Texture2D Load(string name)
        {
            var manifest=Read();
            if(manifest==null||!manifest.textures.Any(p=>p.name==name&&p.status=="exported"))return null;
            string path=Generated+"/"+name+".asset";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(texture==null)throw new InvalidDataException("Original GPU texture must be prepared first: "+path);
            return texture;
        }
        public static void Import(EndfieldOriginalMaterials.TextureSettings[] settings,string output)
        {
            var manifest=Read();if(manifest==null)return;
            var report=new Report{sourceBuild=manifest.sourceBuild};
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh();
            foreach(var payload in manifest.textures.Where(p=>p.status=="exported"))
            {
                var source=settings.Single(s=>s.name==payload.name);
                if(source.width!=payload.width||source.height!=payload.height||source.sourceMipCount!=payload.mipCount
                    ||source.sourceFormat!=payload.format||source.sRGB!=payload.sRGB)
                    throw new InvalidDataException("Payload/header mismatch for "+payload.name);
                if(!Enum.TryParse(payload.format,out TextureFormat format)||(int)format!=payload.formatId
                    ||!SystemInfo.SupportsTextureFormat(format))
                    throw new NotSupportedException("Original GPU format unavailable: "+payload.format);
                string path=Path.GetFullPath(Path.Combine(Root,payload.relativePath));
                if(!path.StartsWith(Path.GetFullPath(Root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Texture payload escaped local source root.");
                byte[] bytes=File.ReadAllBytes(path);
                if(bytes.Length!=payload.bytes||Hash(bytes)!=payload.sha256)
                    throw new InvalidDataException("Payload hash mismatch: "+payload.name);
                int offset=0,mipHashes=0;
                foreach(var mip in payload.mips.OrderBy(m=>m.level))
                {
                    if(mip.level!=mipHashes||mip.offset!=offset||mip.offset+mip.bytes>bytes.Length
                        ||Hash(bytes,mip.offset,mip.bytes)!=mip.sha256)
                        throw new InvalidDataException("Authored mip hash/range mismatch: "+payload.name);
                    mipHashes++;offset+=mip.bytes;
                }
                if(mipHashes!=payload.mipCount||offset!=bytes.Length)
                    throw new InvalidDataException("Incomplete authored mip chain: "+payload.name);
                var texture=new Texture2D(payload.width,payload.height,format,payload.mipCount,!payload.sRGB)
                {name=payload.name,filterMode=(FilterMode)source.filterMode,anisoLevel=source.anisoLevel,
                    mipMapBias=source.mipMapBias,wrapModeU=(TextureWrapMode)source.wrapModeU,
                    wrapModeV=(TextureWrapMode)source.wrapModeV,wrapModeW=(TextureWrapMode)source.wrapModeW};
                texture.LoadRawTextureData(bytes);texture.Apply(false,false);
                string asset=Generated+"/"+payload.name+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                if(existing==null)AssetDatabase.CreateAsset(texture,asset);
                else
                {
                    EditorUtility.CopySerialized(texture,existing);EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(texture);texture=existing;
                }
                bool equal=texture.GetRawTextureData<byte>().ToArray().SequenceEqual(bytes);
                bool srgb=GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
                if(!equal||texture.format!=format||texture.mipmapCount!=payload.mipCount||srgb!=payload.sRGB)
                    throw new InvalidDataException("Unity altered original texture payload/format: "+payload.name);
                report.textures.Add(new Verification{name=payload.name,asset=asset,format=texture.format.ToString(),
                    graphicsFormat=texture.graphicsFormat.ToString(),sha256=Hash(texture.GetRawTextureData<byte>().ToArray()),
                    mipCount=texture.mipmapCount,bytes=bytes.Length,verifiedMipHashes=mipHashes,sRGB=srgb,rawBytesEqual=equal});
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"original-texture-payload-import.json"),JsonUtility.ToJson(report,true));
            Debug.Log("ZMD_NATIVE_TEXTURES count="+report.textures.Count+" authoredMips="+report.textures.Sum(t=>t.verifiedMipHashes));
        }
        static string Hash(byte[] data,int offset=0,int count=-1)
        {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data,offset,count<0?data.Length:count)).Replace("-","");
        }
    }
}
