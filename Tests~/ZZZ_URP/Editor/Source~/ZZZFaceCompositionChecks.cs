#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Scalar = HoShader.ZZZPreview.ZZZFaceLightingChecks;

namespace HoShader.ZZZPreview
{
    // This tests production HLSL against the previously qualified independent
    // scalar kernels, with new independent glue and fixed source-derived checks.
    public static class ZZZFaceCompositionChecks
    {
        const string ComputePath="Assets/ZZZPreview/Validation/ZZZFaceCompositionChecks.compute";
        const string IncludeAsset="Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZFaceComposition.hlsl";
        const string IncludeRoot="D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string NativeRoot="D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string Stem="miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass02_FaceToonDeferred_";
        const string ReportPath="D:/ZZZ_unpack/work/material-validation/face-composition-gpu-report.json";
        const int Count=8192, Seed=0xFAC631;
        const float Tolerance=.0003f;
        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 diagnostic,diffuse,normal,position,noseView,routing,smoothness;
            public Vector4 shallow0,shallow1,shallow2,shadow0,shadow1,shadow2,outline0,outline1,outline2;
            public Vector4 head0,head1,head2,material,noseParams,map,final,overrideColor;
            public Vector4 camera,actorPositionRadius,actorColor28,actorControls,avatar,gradientShape,gradientColor;
            public Vector4 post0,post1,post2,post3,post4,post5,skin0,skin1,skin2,skin3,skin4,skin5;
            public Vector4 ambientBlack,ambientSkin,ambientOther,tonemap,shadow,additional,test;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct GpuOutput
        {
            public Vector4 target0,target1,target3,albedo,noseFactor,lighting,direction,shadows,weights0,weights1,metadata;
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; }
        #pragma warning restore 0649
        [Serializable] sealed class Source { public string program,dxbcSha256,parameterMapSha256; }
        [Serializable] sealed class Error { public string name; public int scalarCount,exactMismatches,nonFinite,maxErrorSample; public float maxAbsoluteError; public bool passed; }
        [Serializable] sealed class Coverage
        {
            public int allAvailable,missingInputs,eachMissingBit,invalidDomains,skin,other,region0,region1,region2;
            public int skinRegionBoundary,skinAlphaBoundary,regionBoundary,shadowBoundary,blackCanvasBoundary,stencilBoundary;
            public int separateNoseViews,alphaZero,zeroChannels,blackAlbedo,palettePairingConstants,overrideConstants,contrastConstants;
            public int adjacentRampFinite;
        }
        [Serializable] sealed class Report
        {
            public string status="running",createdAtUtc,failure,graphicsApi,productionIncludeSha256,faceDependencySha256,scalarReferenceSha256;
            public string scope="Installed Face VS60/PS1500 complete explicit-input Target0 RGB and constant alpha1, auxiliary Target1 and encoded geometric-normal Target3. Production aggregate HLSL is included directly. Independent C# glue composes separately qualified instruction scalar kernels; fixed palette/override/contrast sentinels do not share that composition formula. Target2 motion/flags and all external/native producers remain unqualified; no Renderer Feature is installed.";
            public string availability="Required511: base1,surface2,actor4,head8,shadow16,palette32,ambient64,additional128,globals256; invalidDomain512. Missing producer rejection precedes domain evaluation; missing/invalid returns tinted diagnostic RGB/alpha1, Target1 zero, Target3(.5,.5,.5,1), all derived outputs zero. This is a reconstruction diagnostic, not a native fallback.";
            public string alphaContract="MainTex alpha affects nose factor; vertex alpha and region share one strict skin predicate; material Color.a affects light interpolation; Target0 alpha is always1, with no fog/weather or premultiplication.";
            public int sampleCount,seed; public float maximumAllowedAbsoluteError=Tolerance;
            public Coverage coverage=new Coverage(); public List<Source> sources=new List<Source>(); public List<Error> errors=new List<Error>();
        }
        [MenuItem("HoShader/ZZZ/Validate Complete Face Composition on GPU")]
        public static void Run()
        {
            var report=new Report{createdAtUtc=DateTime.UtcNow.ToString("O"),graphicsApi=SystemInfo.graphicsDeviceType.ToString(),seed=Seed,
                productionIncludeSha256=Hash(IncludeRoot+"ZZZFaceComposition.hlsl"),faceDependencySha256=Hash(IncludeRoot+"ZZZFaceLighting.hlsl"),
                scalarReferenceSha256=Hash("D:/Unity_Fork/HoShader/Tests~/ZZZ_URP/Editor/Source~/ZZZFaceLightingChecks.cs")};
            try
            {
                Require(SystemInfo.supportsComputeShaders,"Compute shaders unavailable.");
                Verify(report,Stem+"vertex_DX11VertexSM50_00060",60,"b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc");
                Verify(report,Stem+"fragment_DX11PixelSM50_01500",1500,"19fb654a71207f0e464e3e24d9b10a3695962feb06f1d88b1918c9c0a0f1cbc5");
                string project=Directory.GetParent(Application.dataPath).FullName;
                Require(File.ReadAllText(Path.Combine(project,ComputePath)).Contains("#include \""+IncludeAsset+"\""),"Compute must include production Face aggregate.");
                AssetDatabase.ImportAsset(ComputePath,ImportAssetOptions.ForceSynchronousImport);
                var compute=AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);Require(compute,"Face composition compute missing.");
                Require(Marshal.SizeOf<Input>()==800&&Marshal.SizeOf<GpuOutput>()==176,"Face composition structured-buffer stride differs.");
                var samples=Samples(report.coverage);report.sampleCount=samples.Length;var gpu=new GpuOutput[samples.Length];
                using(var input=new ComputeBuffer(samples.Length,800))using(var output=new ComputeBuffer(samples.Length,176))
                {
                    int kernel=compute.FindKernel("ValidateFaceComposition");input.SetData(samples);compute.SetInt("_FaceCompositionCount",samples.Length);
                    compute.SetBuffer(kernel,"_FaceCompositionInputs",input);compute.SetBuffer(kernel,"_FaceCompositionOutputs",output);
                    compute.Dispatch(kernel,(samples.Length+63)/64,1,1);output.GetData(gpu);
                }
                var errors=new[]{New("Face Target0 and constant alpha"),New("Face auxiliary Target1"),New("Face encoded normal Target3"),
                    New("Face albedo response"),New("Face nose factor"),New("Face complete lighting including extra nose"),New("Face prepared nonunit light direction"),
                    New("Face resolved shadow scalars"),New("Face seven composed weights"),New("Face missing/domain and shared skin/region"),
                    New("Face independent palette constants"),New("Face independent override/contrast constants"),New("Face exact black/zero albedo")};
                for(int i=0;i<samples.Length;i++)Compare(samples[i],gpu[i],i,errors);
                foreach(var error in errors){error.passed=error.nonFinite==0&&error.exactMismatches==0&&error.maxAbsoluteError<=Tolerance;report.errors.Add(error);}
                Require(errors.All(e=>e.passed),"Face aggregate differs from the independent instruction reference.");
                report.status="passed-face-composition-gpu-numeric-validation";
            }
            catch(Exception error){report.status="failed";report.failure=error.ToString();throw;}
            finally{Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));File.WriteAllText(ReportPath,JsonUtility.ToJson(report,true));}
            Debug.Log("ZZZ_FACE_COMPOSITION_GPU "+report.status+" samples="+report.sampleCount);
        }
        static Input[] Samples(Coverage c)
        {
            var random=new System.Random(Seed);var samples=new List<Input>(Count);
            for(int bit=0;bit<9;bit++){var a=RandomInput(random);a.shadow.w=511^(1<<bit);samples.Add(a);c.eachMissingBit++;}
            var none=RandomInput(random);none.shadow.w=0;samples.Add(none);
            var precedence=RandomInput(random);precedence.shadow.w=0;precedence.normal=Vector4.zero;precedence.diffuse.x=-1;samples.Add(precedence);
            var highBits=RandomInput(random);highBits.shadow.w=511|4096;samples.Add(highBits);
            for(int domain=0;domain<10;domain++)
            {
                var a=RandomInput(random);
                if(domain==0)a.normal=Vector4.zero;
                if(domain==1)a.camera=a.position;
                if(domain==2)a.actorPositionRadius.w=0;
                if(domain==3)a.actorPositionRadius=new Vector4(a.position.x,a.position.y,a.position.z,1);
                if(domain==4)a.tonemap.y=a.tonemap.x;
                if(domain==5)a.head1=a.head2=Vector4.zero;
                if(domain==6)a.diffuse.x=-.2f;
                if(domain==7)a.smoothness=new Vector4(.666666687f,.666666687f,.666666687f,0);
                if(domain==8){a.diffuse=new Vector4(.5f,.5f,.5f,0);a.noseView=new Vector4(0,1,0,0);a.noseParams=new Vector4(.5f,.5f,0,0);a.outline2=new Vector4(-1,.5f,.5f,0);}
                if(domain==9){a=ConstantInput(random);a.routing=new Vector4(.9f,.75f,.575f,0);a.smoothness=new Vector4(.05f,.05f,.05f,0);a.map=new Vector4(.5f,.5f,1,0);a.post0=a.post1=a.post2=a.post3=a.post4=a.post5=Vector4.zero;a.ambientBlack=a.additional=Vector4.zero;a.tonemap=new Vector4(-1,-2,0,1);}
                samples.Add(a);c.invalidDomains++;
            }
            foreach(float region in new[]{Previous(.850000024f),.850000024f,Adjacent(.850000024f)})
            foreach(float alpha in new[]{Previous(.5f),.5f,Adjacent(.5f)})
            {var a=RandomInput(random);a.routing.x=region;a.routing.y=alpha;samples.Add(a);c.skinRegionBoundary++;c.skinAlphaBoundary++;}
            foreach(float region in new[]{Previous(.600000024f),.600000024f,Adjacent(.600000024f),Previous(.800000012f),.800000012f,Adjacent(.800000012f)})
            {var a=RandomInput(random);a.routing.x=region;samples.Add(a);c.regionBoundary++;}
            foreach(float flag in new[]{Previous(.5f),.5f,Adjacent(.5f)})
            {var a=RandomInput(random);a.tonemap.w=flag;a.shadow.z=flag;a.ambientBlack.w=flag;a.material.w=flag;samples.Add(a);c.shadowBoundary++;c.blackCanvasBoundary++;c.stencilBoundary++;}
            var alphaZero=RandomInput(random);alphaZero.diffuse.w=0;samples.Add(alphaZero);c.alphaZero++;
            foreach(float materialAlpha in new[]{0f,.5f,1f}){var a=RandomInput(random);a.material.x=materialAlpha;samples.Add(a);}
            var zeroNoseView=ConstantInput(random);zeroNoseView.noseView=Vector4.zero;samples.Add(zeroNoseView);
            foreach(float adjacent in new[]{Previous(.666666687f),Adjacent(.666666687f)})
            {
                var a=ConstantInput(random);a.smoothness=new Vector4(adjacent,adjacent,adjacent,0);a.map=new Vector4(.5f,.5f,0,0);a.routing=new Vector4(.7f,.75f,.2f,0);
                Require(Evaluate(a).metadata.x==0,"Adjacent ramp fixture must remain in the finite supported domain.");samples.Add(a);c.adjacentRampFinite++;
            }
            for(int kind=0;kind<3;kind++)
            {
                var a=ConstantInput(random);a.diffuse.x=0;if(kind>0)a.diffuse.y=0;if(kind==2)a.diffuse.z=0;
                samples.Add(a);c.zeroChannels+=kind+1;if(kind==2)c.blackAlbedo++;
            }
            for(int pairing=1;pairing<=2;pairing++)
            {
                var a=ConstantInput(random);a.test.x=pairing;
                a.routing=new Vector4(.9f,.75f,pairing==1?.575f:.5f,0);a.map=new Vector4(.5f,.5f,1,0);a.smoothness=new Vector4(.05f,.05f,.05f,0);
                a.post0=a.post1=a.post2=a.post3=Vector4.zero;a.post4=new Vector4(1,0,0,0);a.post5=new Vector4(0,0,1,0);
                samples.Add(a);c.palettePairingConstants++;
            }
            var overridden=ConstantInput(random);overridden.test.x=3;overridden.final.z=1;overridden.overrideColor=new Vector4(.23f,1.7f,.91f,1);samples.Add(overridden);c.overrideConstants++;
            var contrast=ConstantInput(random);contrast.test.x=4;contrast.diffuse=Vector4.zero;contrast.final.y=.5f;samples.Add(contrast);c.contrastConstants++;
            while(samples.Count<Count){var a=RandomInput(random);if(samples.Count%9==0)a.shadow.w=random.Next(512);samples.Add(a);}
            foreach(var a in samples)
            {
                if((int)a.shadow.w==511)c.allAvailable++;else c.missingInputs++;
                if(a.routing.x>.850000024f&&a.routing.y<.5f)c.skin++;else c.other++;
                if(a.routing.x<.600000024f)c.region2++;else if(a.routing.x<.800000012f)c.region1++;else c.region0++;
                if(XYZ(a.noseView)!=XYZ(a.camera-a.position))c.separateNoseViews++;
            }
            Require(samples.Count==Count&&c.eachMissingBit==9&&c.allAvailable>4096&&c.skin>0&&c.other>0&&c.region0>0&&c.region1>0&&c.region2>0&&c.separateNoseViews>4096&&c.adjacentRampFinite==2,"Face aggregate coverage incomplete.");
            return samples.ToArray();
        }
        static Input RandomInput(System.Random r)
        {
            return new Input{
                diagnostic=V(r,-.2f,1.3f),diffuse=V(r,.15f,1.1f),normal=Unit(r)*Next(r,.6f,1.3f),position=V(r,-.5f,.5f),
                noseView=Unit(r)*Next(r,.7f,2),routing=new Vector4(Next(r,.3f,.95f),Next(r,0,1),Next(r,-1,1),Next(r,0,1)),smoothness=V(r,.02f,.2f),
                shallow0=V(r,.2f,1),shallow1=V(r,.2f,1),shallow2=V(r,.2f,1),shadow0=V(r,.2f,1),shadow1=V(r,.2f,1),shadow2=V(r,.2f,1),
                outline0=V(r,.3f,1.2f),outline1=V(r,.3f,1.2f),outline2=V(r,.3f,1.2f),head0=new Vector4(1,0,0,0),head1=new Vector4(0,1,0,0),head2=new Vector4(0,0,1,0),
                material=new Vector4(Next(r,0,1),Next(r,0,1),Next(r,0,1),r.Next(2)),noseParams=new Vector4(Next(r,.85f,.98f),Next(r,.5f,.7f),0,0),
                map=V(r,0,1),final=new Vector4(Next(r,.3f,1.2f),Next(r,.4f,1.2f),Next(r,0,1),0),overrideColor=V(r,0,1),
                camera=new Vector4(.1f,.4f,-3,0),actorPositionRadius=new Vector4(Next(r,.5f,2),Next(r,-1,1),Next(r,.5f,2),Next(r,1,4)),
                actorColor28=new Vector4(Next(r,.3f,1.8f),Next(r,.3f,1.8f),Next(r,.3f,1.8f),Next(r,0,1)),actorControls=V(r,0,1),avatar=V(r,.2f,1),
                gradientShape=new Vector4(.1f,.7f,.2f,r.Next(2)==0?0:.08f),gradientColor=V(r,.2f,1),
                post0=V(r,.1f,1),post1=V(r,.1f,1),post2=V(r,.1f,1),post3=V(r,.1f,1),post4=V(r,.1f,1),post5=V(r,.1f,1),
                skin0=V(r,.2f,1.2f),skin1=V(r,.2f,1.2f),skin2=V(r,.2f,1.2f),skin3=V(r,.2f,1.2f),skin4=V(r,.2f,1.2f),skin5=V(r,.2f,1.2f),
                ambientBlack=new Vector4(Next(r,0,.3f),Next(r,0,.3f),Next(r,0,.3f),r.Next(2)),ambientSkin=V(r,.01f,.4f),ambientOther=V(r,.01f,.4f),
                tonemap=new Vector4(.3f,2,Next(r,0,1),r.Next(2)),shadow=new Vector4(Next(r,0,1),Next(r,-.7f,0),r.Next(2),511),additional=V(r,0,.3f)};
        }
        static Input ConstantInput(System.Random r)
        {
            var a=RandomInput(r);a.position=Vector4.zero;a.camera=new Vector4(0,0,-3,0);a.noseView=new Vector4(0,0,-2,0);a.normal=new Vector4(0,0,1,0);
            a.actorPositionRadius=new Vector4(0,0,1,2);a.actorColor28=new Vector4(.8f,.8f,.8f,1);a.actorControls=new Vector4(1,1,1,0);a.avatar=new Vector4(.8f,.8f,.8f,1);
            a.material=new Vector4(1,0,1,0);a.gradientShape=Vector4.zero;a.map.w=0;a.final=new Vector4(1,1,0,0);a.tonemap=new Vector4(.3f,2,0,1);a.shadow=new Vector4(1,0,0,511);
            a.head0=new Vector4(1,0,0,0);a.head1=new Vector4(0,1,0,0);a.head2=new Vector4(0,0,1,0);return a;
        }
        static void Compare(Input a,GpuOutput b,int i,Error[] e)
        {
            var expected=Evaluate(a);
            for(int c=0;c<4;c++){Add(e[0],b.target0[c],expected.target0[c],i,c==3);Add(e[1],b.target1[c],expected.target1[c],i,c==3);Add(e[2],b.target3[c],expected.target3[c],i,c==3);}
            Add3(e[3],b.albedo,expected.albedo,i);Add3(e[4],b.noseFactor,expected.noseFactor,i);Add3(e[5],b.lighting,expected.lighting,i);Add3(e[6],b.direction,expected.direction,i);
            Add(e[7],b.shadows.x,expected.shadows.x,i,a.tonemap.w<=.5f);Add(e[7],b.shadows.y,expected.shadows.y,i,a.tonemap.w<=.5f);
            for(int c=0;c<4;c++)Add(e[8],b.weights0[c],expected.weights0[c],i);for(int c=0;c<3;c++)Add(e[8],b.weights1[c],expected.weights1[c],i);
            for(int c=0;c<4;c++)Add(e[9],b.metadata[c],expected.metadata[c],i,true);
            if(a.test.x==1)Add3(e[10],b.lighting,new Vector4(0,0,.4f,0),i);
            if(a.test.x==2)Add3(e[10],b.lighting,new Vector4(.8f,0,0,0),i);
            if(a.test.x==3)for(int c=0;c<3;c++)Add(e[11],b.target0[c],a.overrideColor[c],i);
            if(a.test.x==4){for(int c=0;c<3;c++){Add(e[11],b.target0[c],.25f,i);Add(e[11],b.target1[c],.0707106781f,i);}Add(e[11],b.target0.w,1,i,true);}
            if(expected.metadata.x==0)for(int c=0;c<3;c++)if(a.diffuse[c]==0)Add(e[12],b.albedo[c],0,i,true);
        }
        internal static GpuOutput Evaluate(Input x)
        {
            var result=new GpuOutput{target0=new Vector4(x.diagnostic.x,x.diagnostic.y,x.diagnostic.z,1),target3=new Vector4(.5f,.5f,.5f,1)};
            int missing=511&~(int)x.shadow.w;result.metadata.x=missing;if(missing!=0)return result;
            Vector3 normal=XYZ(x.normal),view=XYZ(x.camera-x.position),noseView=XYZ(x.noseView);
            float n2=Dot(normal,normal),v2=Dot(view,view),nv2=Dot(noseView,noseView);
            if(!(n2>0)||!(v2>0)||!(Mathf.Abs(x.tonemap.y-x.tonemap.x)>0)||x.diffuse.x<0||x.diffuse.y<0||x.diffuse.z<0)return Invalid(result);
            normal/=Mathf.Sqrt(n2);view/=Mathf.Sqrt(v2);noseView/=Mathf.Sqrt(Mathf.Max(1.17549435e-38f,nv2));
            uint region=x.routing.x<.600000024f?2u:x.routing.x<.800000012f?1u:0u;
            bool skin=x.routing.x>.850000024f&&x.routing.y<.5f;
            float smooth=x.smoothness[(int)region];
            float rampSmooth=Mathf.Max(.00001f,smooth);if(rampSmooth==.666666687f||2f-3f*rampSmooth==0)return Invalid(result);
            var a=new Scalar.Input{diffuse=x.diffuse,outline0=x.outline0,outline1=x.outline1,outline2=x.outline2,
                anglePair=new Vector4(0,0,x.routing.x,x.routing.z),head0=x.head0,head1=x.head1,head2=x.head2,view=To4(noseView),
                material=new Vector4(smooth,x.noseParams.x,x.noseParams.y,x.material.x),map=x.map,normal=To4(normal),interpolatedNormal=x.normal};
            Vector3 factor;Vector3 nose=Scalar.Nose(a,out factor);
            if(nose.x<0||nose.y<0||nose.z<0)return Invalid(result);
            var prep=a;prep.entity=x.actorPositionRadius;prep.middle=x.position;prep.view=To4(view);prep.lightColor=x.actorColor28;
            prep.palette0=x.avatar;prep.head0=x.gradientShape;prep.control.z=x.gradientShape.w;prep.palette5=x.gradientColor;
            Vector4 direction;Vector4 light=Scalar.Prepare(prep,out direction);if(light.w==0)return Invalid(result);
            var shadows=Vector2.one;
            if(x.tonemap.w>.5f)
            {
                var sh=new Scalar.Input{shadow=new Vector4(x.actorControls.w,x.avatar.w,x.shadow.z,x.shadow.x),actor=new Vector4(x.actorControls.x,x.actorControls.y,x.material.z,0),
                    shadowOther=new Vector4(x.shadow.y+1,0,0,0),lightColor=new Vector4(0,0,0,x.tonemap.z)};
                shadows=Scalar.Shadow(sh);
            }
            a.light=direction;a.actor=new Vector4(x.actorColor28.w,x.actorControls.y,x.actorControls.z,x.routing.w);
            a.shadow=new Vector4(x.actorControls.w,x.avatar.w,x.material.w,shadows.x);a.shadowOther.x=shadows.y;
            float[] weights=Scalar.Weights(a);
            var pal=a;pal.outline0=region==0?x.shallow0:region==1?x.shallow1:x.shallow2;pal.outline1=region==0?x.shadow0:region==1?x.shadow1:x.shadow2;
            pal.palette0=skin?x.skin0:x.post0;pal.palette1=skin?x.skin1:x.post1;pal.palette2=skin?x.skin2:x.post2;
            pal.palette3=skin?x.skin3:x.post3;pal.palette4=skin?x.skin4:x.post4;pal.palette5=skin?x.skin5:x.post5;
            pal.lightColor=new Vector4(light.x,light.y,light.z,x.tonemap.z);pal.shadowOther=new Vector4(shadows.y,direction.w,Mathf.Sqrt(v2),x.material.y);
            Vector3 lighting=Scalar.Palette(pal,weights);
            var extra=a;extra.outline0=x.shallow0;bool extraValid;lighting=Scalar.Extra(extra,lighting,out extraValid);if(!extraValid)return Invalid(result);
            Vector3 albedo=skin?nose:Response(a,nose,factor);
            var final=a;final.control=new Vector4(x.final.z,0,0,0);final.ambient=x.ambientBlack;final.additional=x.additional;
            final.indirect=x.ambientBlack.w>.5f?new Vector4(.0500000007f,.0500000007f,.0500000007f,0):skin?x.ambientSkin:x.ambientOther;
            final.finalParameters=new Vector4(x.tonemap.x,x.tonemap.y,x.final.x,x.final.y);final.overrideColor=x.overrideColor;
            float lum=Dot(XYZ(x.ambientBlack)+lighting+XYZ(x.additional),new Vector3(.212672904f,.715152204f,.0721750036f));
            float reciprocal=1f/(x.tonemap.y-x.tonemap.x),inner=lum*reciprocal+(-x.tonemap.x*reciprocal+1f);
            if((lum>=x.tonemap.x&&!(Mathf.Abs(inner)>0))||!(Mathf.Abs(lum+.0001f)>0))return Invalid(result);
            Vector4 composed=Scalar.Compose(final,lighting,albedo);
            if(!Finite(composed)||!Finite(To4(lighting))||!Finite(To4(albedo)))return Invalid(result);
            result.target0=new Vector4(composed.x,composed.y,composed.z,1);result.target1=new Vector4(composed.w,composed.w,composed.w,0);result.target3=To4(normal*.5f+Vector3.one*.5f);result.target3.w=1;
            result.albedo=To4(albedo);result.noseFactor=To4(factor);result.lighting=To4(lighting);result.direction=new Vector4(direction.x,direction.y,direction.z,0);result.shadows=new Vector4(shadows.x,shadows.y,0,0);
            result.weights0=new Vector4(weights[0],weights[1],weights[2],weights[3]);result.weights1=new Vector4(weights[4],weights[5],weights[6],0);
            result.metadata=new Vector4(0,skin?1:0,region,0);return result;
        }
        static Vector3 Response(Scalar.Input a,Vector3 albedo,Vector3 factor)
        {
            float exponent=Dot(albedo,new Vector3(.289999992f,.600000024f,.109999999f))*.287499994f+1.4375f;
            float ndotl=Dot(XYZ(a.normal),XYZ(a.light)),original=Dot(XYZ(a.light),XYZ(a.interpolatedNormal));
            float blend=Mathf.Clamp01(-3*(original-ndotl)+1),twice=blend+blend;blend=Mathf.Min(1,twice*Mathf.Sqrt(blend));
            float half=ndotl*.5f+.5f,clamped=Mathf.Clamp01(ndotl);blend=(half*blend-clamped)*.5f+clamped;
            float maximum=Mathf.Max(albedo.x,Mathf.Max(albedo.y,albedo.z));Vector3 bounded=maximum>1?albedo/maximum:albedo;
            exponent=blend*(1-exponent)+exponent;var powered=Vector3.zero;
            for(int c=0;c<3;c++){if(bounded[c]==0)Require(exponent>0,"Face zero channel left positive-power domain.");powered[c]=(float)Math.Pow(bounded[c],exponent);}
            Vector3 average=(-Mul(XYZ(a.diffuse),factor)+powered)*.5f+albedo;
            return Mathf.Clamp01(original)*(powered-average)+average;
        }
        static GpuOutput Invalid(GpuOutput result){result.metadata.x=512;return result;}
        static bool Finite(Vector4 value){for(int c=0;c<4;c++)if(float.IsNaN(value[c])||float.IsInfinity(value[c]))return false;return true;}
        static void Verify(Report report,string stem,int blob,string expected)
        {
            string path=NativeRoot+stem+".parameters.json";var map=JsonUtility.FromJson<NativeMap>(File.ReadAllText(path));
            Require(map.BlobIndex==blob&&map.dxbcSha256==expected&&Hash(NativeRoot+stem+".dxbc")==expected,"Pinned Face program differs.");
            report.sources.Add(new Source{program=stem,dxbcSha256=expected,parameterMapSha256=Hash(path)});
        }
        static Error New(string name)=>new Error{name=name};
        static void Add3(Error e,Vector4 actual,Vector4 expected,int i){for(int c=0;c<3;c++)Add(e,actual[c],expected[c],i);}
        static void Add(Error e,float actual,float expected,int i,bool exact=false){e.scalarCount++;if(float.IsNaN(actual)||float.IsInfinity(actual)||float.IsNaN(expected)||float.IsInfinity(expected)){e.nonFinite++;return;}if(exact&&actual!=expected)e.exactMismatches++;float error=Mathf.Abs(actual-expected);if(error>e.maxAbsoluteError){e.maxAbsoluteError=error;e.maxErrorSample=i;}}
        static Vector3 XYZ(Vector4 v)=>new Vector3(v.x,v.y,v.z);
        static Vector4 To4(Vector3 v)=>new Vector4(v.x,v.y,v.z,0);
        static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        static Vector3 Mul(Vector3 a,Vector3 b)=>new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);
        static float Next(System.Random r,float low,float high)=>low+(float)r.NextDouble()*(high-low);
        static Vector4 V(System.Random r,float low,float high)=>new Vector4(Next(r,low,high),Next(r,low,high),Next(r,low,high),Next(r,low,high));
        static Vector4 Unit(System.Random r){var v=XYZ(V(r,-1,1));if(v.sqrMagnitude<.01f)v.z+=1;v.Normalize();return To4(v);}
        static float Previous(float v)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(v)-1);
        static float Adjacent(float v)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(v)+1);
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static string Hash(string path){using(var stream=File.OpenRead(path))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
    }
}
#endif
