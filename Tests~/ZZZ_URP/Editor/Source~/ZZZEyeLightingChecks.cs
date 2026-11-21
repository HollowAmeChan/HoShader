#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    public static class ZZZEyeLightingChecks
    {
        const string ComputePath = "Assets/ZZZPreview/Validation/ZZZEyeLightingChecks.compute";
        const string IncludeAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZEyeLighting.hlsl";
        const string IncludeRoot = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string NativeRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/";
        const string Stem = "miHoYo_Character_NapAvatarStandardEye__7755011506878469506__sub00_pass00_CharacterOpaqueEye_";
        const string ReportPath = "D:/ZZZ_unpack/work/material-validation/eye-lighting-gpu-report.json";
        const int Count = 8192, Seed = 0xE1E431;
        const float Tolerance = .0003f;
        [StructLayout(LayoutKind.Sequential)] internal struct Input
        {
            public Vector4 entity, middle, objectX, objectY, worldToObjectX, worldToObjectY, worldToObjectZ, anglePair;
            public Vector4 diffuse, outline0, outline1, outline2, view, head0, head1, head2, material, map;
            public Vector4 normal, interpolatedNormal, light, actor, shadow, shadowOther, lightColor;
            public Vector4 palette0, palette1, palette2, palette3, palette4, palette5;
            public Vector4 ambient, additional, indirect, finalParameters, overrideColor, control;
            public Vector4 lookup, fogLight;
            public Vector4 fog171, fog172, fog173, fog174, fog175, fog176, fog177, fog178;
            public Vector4 fog179, fog180, fog181, fog182, fog183, fog184, fog185, fog186;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct GpuOutput
        {
            public Vector4 target0, target1, target2, target3, albedo, lighting, straight, metadata, fogT, fogS;
        }
        #pragma warning disable 0649
        [Serializable] sealed class NativeMap { public int BlobIndex; public string dxbcSha256; public Parameters subProgramParameters; }
        [Serializable] sealed class Parameters { public Binding[] textures; public Buffer[] constantBuffers; }
        [Serializable] sealed class Buffer { public string name; public Binding[] vectors; }
        [Serializable] sealed class Binding { public string name; public int register, byteOffset; }
        #pragma warning restore 0649
        [Serializable] sealed class Source { public string program, dxbcSha256, parameterMapSha256; }
        [Serializable] sealed class Error { public string name; public int scalarCount, exactMismatches, nonFinite, maxErrorSample; public float maxAbsoluteError; public bool passed; }
        [Serializable] sealed class Coverage
        {
            public int aggregateAvailable, aggregateUnavailable, eachMissingBitCases, domainUnavailable;
            public int heightFogOn, heightFogOff, radialFogOn, radialFogOff, overrideFogOn, overrideFogOff, weatherBoundary, alphaZero;
            public int zeroDiffuseChannel, zeroLookupChannel, blackDiffuse, blackLookup, positivePowerZeroCases, exactZeroAlbedoChannels;
            public int frontSssPairingSentinels;
        }
        [Serializable] sealed class Report
        {
            public string status="running", createdAtUtc, failure, graphicsApi, productionIncludeSha256, faceDependencySha256, standardDependencySha256;
            public string scope="Installed Eye VS0/PS480 explicit-input material, fog/weather and final premultiplied Target0. Synthetic source categories are marked available for testing only; no producer, captured build, native scene or Feature is qualified. Independent scalar instruction reference; every missing availability bit stops aggregate evaluation. Undefined source domains are reported as reconstruction invalid-domain, not neutral native fallbacks.";
            public string sourceOffsets="Eye VS t1 EyeColorMap; PS b3 Color672/Shallow704/Shadow720/AlbedoSmoothness1428/Decolorization400/Override1620. Globals camera832/fog2736..2980/weather saturation cb0[56].z/tonemap304; actor stride128 bytes0/16/28/32/52/112.";
            public string diagnosticReturnContract="Required mask1023. Missing producer bits return (diagnostic.rgb*diagnostic.a,diagnostic.a) without clamping; albedo/light/straight remain0. Source-domain rejection returns missing1024 with the same diagnostic RGBA. Late active-fog-domain rejection preserves computed albedo/light but straight remains0. Target1/2 are0 and Target3=(.5,.5,.5,1) on every path. Missing producer rejection precedes domain evaluation; masks are not silently replaced by valid neutral inputs.";
            public string zeroColorDomain="Negative base RGB is invalid. Zero channels and all-black LUT/diffuse are supported with strictly positive source power exponents; Math.Pow independently checks the power reference and exact zero albedo. Isolated black fixtures disable fog, override and contrast offsets and require exact black straight/premultiplied RGB while preserving diffuse*lookup alpha. Zero-base/zero-exponent (0^0) is not qualified or repaired with epsilon.";
            public int sampleCount,seed; public float maximumAllowedAbsoluteError=Tolerance;
            public Coverage coverage=new Coverage(); public List<Source> sources=new List<Source>(); public List<Error> errors=new List<Error>();
        }
        [MenuItem("HoShader/ZZZ/Validate Eye Lighting Aggregate on GPU")]
        public static void Run()
        {
            var report=new Report{createdAtUtc=DateTime.UtcNow.ToString("O"),graphicsApi=SystemInfo.graphicsDeviceType.ToString(),seed=Seed,
                productionIncludeSha256=Hash(IncludeRoot+"ZZZEyeLighting.hlsl"),faceDependencySha256=Hash(IncludeRoot+"ZZZFaceLighting.hlsl"),standardDependencySha256=Hash(IncludeRoot+"ZZZStandardLighting.hlsl")};
            try
            {
                Require(SystemInfo.supportsComputeShaders,"Compute shaders unavailable.");
                var vs=Verify(report,Stem+"vertex_DX11VertexSM50_00000",0,"8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3");
                var ps=Verify(report,Stem+"fragment_DX11PixelSM50_00480",480,"d46cc965e64327043d47073204c13e5ea74f22965c1fad71cb45846148e21634");
                Require(vs.subProgramParameters.textures.Any(t=>t.name=="_EyeColorMap"&&t.register==1),"Eye VS LUT identity differs.");
                Require(ps.subProgramParameters.constantBuffers.SelectMany(c=>c.vectors).Any(v=>v.name=="_AlbedoSmoothness"&&v.byteOffset==1428),"Eye material offsets differ.");
                string project=Directory.GetParent(Application.dataPath).FullName;
                Require(File.ReadAllText(Path.Combine(project,ComputePath)).Contains("#include \""+IncludeAsset+"\""),"Compute must include production Eye HLSL.");
                AssetDatabase.ImportAsset(ComputePath,ImportAssetOptions.ForceSynchronousImport);
                var compute=AssetDatabase.LoadAssetAtPath<ComputeShader>(ComputePath);Require(compute,"Eye compute missing.");
                Require(Marshal.SizeOf<Input>()==880&&Marshal.SizeOf<GpuOutput>()==160,"Eye structured-buffer stride differs.");
                var samples=Samples(report.coverage);report.sampleCount=samples.Length;var gpu=new GpuOutput[samples.Length];
                using(var input=new ComputeBuffer(samples.Length,880))using(var output=new ComputeBuffer(samples.Length,160))
                {
                    int kernel=compute.FindKernel("ValidateEyeLighting");input.SetData(samples);compute.SetInt("_EyeLightingCount",samples.Length);
                    compute.SetBuffer(kernel,"_EyeLightingInputs",input);compute.SetBuffer(kernel,"_EyeLightingOutputs",output);
                    compute.Dispatch(kernel,(samples.Length+63)/64,1,1);output.GetData(gpu);
                }
                var errors=new[]{NewError("Eye aggregate Target0 premultiplied"),NewError("Eye fixed auxiliary targets"),NewError("Eye local albedo"),NewError("Eye composed light"),NewError("Eye final straight color"),NewError("Eye availability and invalid-domain mask"),NewError("Eye fog transmission and validity"),NewError("Eye fog scattering"),NewError("Eye exact zero-channel albedo"),NewError("Eye isolated all-black output"),NewError("Eye independent Front-Sss palette pairing")};
                for(int i=0;i<samples.Length;i++)Compare(samples[i],gpu[i],i,errors);
                foreach(var error in errors){error.passed=error.nonFinite==0&&error.exactMismatches==0&&error.maxAbsoluteError<=Tolerance;report.errors.Add(error);}
                Require(errors.All(e=>e.passed),"Eye aggregate differs from scalar instruction reference.");report.status="passed-eye-lighting-gpu-numeric-validation";
            }
            catch(Exception error){report.status="failed";report.failure=error.ToString();throw;}
            finally{Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));File.WriteAllText(ReportPath,JsonUtility.ToJson(report,true));}
            Debug.Log("ZZZ_EYE_LIGHTING_GPU "+report.status+" samples="+report.sampleCount);
        }
        static Input[] Samples(Coverage c)
        {
            var random=new System.Random(Seed);var samples=new List<Input>(Count);
            for(int bit=0;bit<10;bit++){var a=RandomInput(random);a.control.z=1023^(1<<bit);samples.Add(a);c.eachMissingBitCases++;}
            var none=RandomInput(random);none.control.z=0;samples.Add(none);
            for(int domain=0;domain<6;domain++)
            {
                var a=RandomInput(random);
                if(domain==0)a.entity=new Vector4(a.middle.x,a.middle.y,a.middle.z,1);
                if(domain==1)a.entity.w=0;if(domain==2)a.normal=Vector4.zero;
                if(domain==3)a.finalParameters.y=a.finalParameters.x;if(domain==4)a.diffuse.x=-.25f;
                if(domain==5){a.fog182.x=.03f;a.fog182.z=a.fog181.z;}
                samples.Add(a);c.domainUnavailable++;
            }
            foreach(float saturation in new[]{Previous(.999000013f),.999000013f,Adjacent(.999000013f)})
            foreach(float flag in new[]{Previous(.5f),.5f,Adjacent(.5f)})
            {var a=RandomInput(random);a.control.w=saturation;a.fog183.x=flag;a.shadowOther.z=flag;a.shadow.x=flag;samples.Add(a);c.weatherBoundary++;}
            var zero=RandomInput(random);zero.diffuse.w=0;samples.Add(zero);c.alphaZero++;
            for(int origin=0;origin<2;origin++)
            for(int channel=0;channel<4;channel++)
            {
                var a=ZeroColorInput(random);
                if(origin==0){if(channel<3){a.diffuse[channel]=0;c.zeroDiffuseChannel++;}else{a.diffuse.x=a.diffuse.y=a.diffuse.z=0;c.blackDiffuse++;}}
                else{if(channel<3){a.lookup[channel]=0;c.zeroLookupChannel++;}else{a.lookup.x=a.lookup.y=a.lookup.z=0;c.blackLookup++;}}
                samples.Add(a);c.positivePowerZeroCases++;c.exactZeroAlbedoChannels+=channel<3?1:3;
            }
            for(int pairing=1;pairing<=2;pairing++)
            {
                var a=ZeroColorInput(random);
                a.entity=new Vector4(0,0,1,2);a.objectY=new Vector4(.8f,.8f,.8f,0);a.lightColor=new Vector4(.8f,.8f,.8f,0);
                a.material=new Vector4(.05f,0,1,1);a.actor=new Vector4(1,1,1,0);a.view.w=1;
                a.shadow=new Vector4(0,1,0,1);a.shadowOther=new Vector4(1,0,1,0);a.head0=Vector4.zero;
                a.map=new Vector4(.5f,.5f,1,0);a.anglePair=new Vector4(pairing,0,0,pairing==1?.575f:.5f);
                a.palette0=a.palette1=a.palette2=a.palette3=Vector4.zero;
                a.palette4=new Vector4(1,0,0,0);a.palette5=new Vector4(0,0,1,0);
                samples.Add(a);c.frontSssPairingSentinels++;
            }
            while(samples.Count<Count){var a=RandomInput(random);if(samples.Count%7==0)a.control.z=random.Next(1024);samples.Add(a);}
            foreach(var a in samples)
            {
                if((int)a.control.z==1023)c.aggregateAvailable++;else c.aggregateUnavailable++;
                if(a.fog182.x+a.fog182.y>0)c.heightFogOn++;else c.heightFogOff++;
                if(a.fog175.w>0&&a.fog178.y>0)c.radialFogOn++;else c.radialFogOff++;
                if(a.fog183.x>=.5f)c.overrideFogOn++;else c.overrideFogOff++;
            }
            Require(c.aggregateAvailable>4096&&c.eachMissingBitCases==10&&c.heightFogOn>0&&c.heightFogOff>0&&c.radialFogOn>0&&c.radialFogOff>0&&c.positivePowerZeroCases==8&&c.exactZeroAlbedoChannels==12&&c.frontSssPairingSentinels==2,"Eye coverage incomplete.");return samples.ToArray();
        }
        static Input ZeroColorInput(System.Random random)
        {
            var a=RandomInput(random);
            a.entity=new Vector4(1,0,1,2);a.middle=Vector4.zero;a.objectX=new Vector4(0,0,-3,0);
            a.normal=new Vector4(0,0,1,0);a.material.w=1;
            a.diffuse=new Vector4(.4f,.6f,.8f,.75f);a.lookup=new Vector4(.5f,.75f,1.25f,.6f);
            a.finalParameters=new Vector4(.3f,2,1,1);a.control.x=0;a.control.w=1;
            a.fog171.w=0;a.fog182=Vector4.zero;a.fog175.w=0;a.fog183.x=0;
            return a;
        }
        static Input RandomInput(System.Random r)
        {
            var n=Unit(r);return new Input{
                entity=new Vector4(Next(r,.5f,2),Next(r,-1,1),Next(r,.5f,2),Next(r,1,4)),middle=V(r,-.5f,.5f),objectX=new Vector4(0,Next(r,.4f,1.8f),-3,0),objectY=V(r,.2f,1.2f),
                diffuse=new Vector4(Next(r,.15f,1.2f),Next(r,.15f,1.2f),Next(r,.15f,1.2f),Next(r,0,1)),outline0=V(r,.2f,1),outline1=V(r,.2f,1),outline2=V(r,.2f,.8f),
                head0=new Vector4(0,1,0,r.Next(2)==0?0:.1f),head1=V(r,.1f,1),material=new Vector4(Next(r,.02f,.2f),0,Next(r,0,1),Next(r,0,1)),map=V(r,0,1),
                normal=n*Next(r,.6f,1.2f),actor=V(r,0,1),view=new Vector4(0,0,0,Next(r,0,1)),shadow=V(r,0,1),
                shadowOther=new Vector4(Next(r,0,1),0,r.Next(2),Next(r,0,1)),lightColor=new Vector4(Next(r,.2f,2),Next(r,.2f,2),Next(r,.2f,2),Next(r,0,1)),
                palette0=V(r,.1f,1.1f),palette1=V(r,.1f,1.1f),palette2=V(r,.1f,1.1f),palette3=V(r,.1f,1.1f),palette4=V(r,.1f,1.1f),palette5=V(r,.1f,1.1f),
                ambient=V(r,0,.3f),additional=V(r,0,.3f),indirect=V(r,0,.3f),finalParameters=new Vector4(.3f,2,Next(r,.3f,1.2f),Next(r,.4f,1.2f)),overrideColor=V(r,0,1),
                control=new Vector4(Next(r,0,1),r.Next(2),1023,Next(r,.2f,1.2f)),anglePair=new Vector4(0,0,0,Next(r,-1,1)),lookup=new Vector4(Next(r,.3f,1.8f),Next(r,.3f,1.8f),Next(r,.3f,1.8f),Next(r,0,1)),
                fogLight=new Vector4(.3f,.8f,.2f,Next(r,0,1)),fog171=new Vector4(.3f,.4f,.6f,Next(r,.01f,.2f)),fog172=new Vector4(.25f,.4f,.5f,.8f),fog173=new Vector4(.15f,.45f,.4f,0),fog174=new Vector4(0,0,Next(r,-.6f,.6f),0),
                fog175=new Vector4(.1f,0,.4f,r.Next(2)==0?0:.4f),fog176=new Vector4(20,0,.5f,.5f),fog177=new Vector4(-2,0,.6f,0),fog178=new Vector4(3,3,.3f,0),
                fog179=new Vector4(.4f,.3f,0,.2f),fog180=new Vector4(.5f,.4f,2,5),fog181=new Vector4(.6f,.5f,-1,20),fog182=new Vector4(r.Next(2)==0?0:.03f,0,4,r.Next(2)),
                fog183=new Vector4(r.Next(2),-1,.3f,0),fog184=new Vector4(.8f,4,.4f,0),fog185=new Vector4(.7f,.9f,.5f,0),fog186=new Vector4(.6f,.05f,0,0)};
        }
        static void Compare(Input a,GpuOutput b,int i,Error[] e)
        {
            var expected=Evaluate(a);for(int c=0;c<4;c++)Add(e[0],b.target0[c],expected.target0[c],i);
            for(int c=0;c<4;c++){Add(e[1],b.target1[c],0,i,true);Add(e[1],b.target2[c],0,i,true);Add(e[1],b.target3[c],expected.target3[c],i,true);}
            Add3(e[2],b.albedo,expected.albedo,i);Add3(e[3],b.lighting,expected.lighting,i);Add3(e[4],b.straight,expected.straight,i);Add(e[5],b.metadata.x,expected.metadata.x,i,true);
            for(int c=0;c<4;c++)Add(e[6],b.fogT[c],expected.fogT[c],i,c==3);Add3(e[7],b.fogS,expected.fogS,i);
            // Independent constants, not the scalar Palette implementation:
            // face.front=.5 receives source Sss blue; face.sss=1 receives Front red.
            if(a.anglePair.x==1)Add3(e[10],b.lighting,new Vector4(0,0,.4f,0),i);
            if(a.anglePair.x==2)Add3(e[10],b.lighting,new Vector4(.8f,0,0,0),i);
            if(expected.metadata.x==0)
            {
                bool black=true;
                for(int c=0;c<3;c++)
                {
                    bool zero=a.diffuse[c]*a.lookup[c]==0;black&=zero;
                    if(zero)Add(e[8],b.albedo[c],0,i,true);
                }
                if(black)
                {
                    for(int c=0;c<3;c++){Add(e[9],b.straight[c],0,i,true);Add(e[9],b.target0[c],0,i,true);}
                    Add(e[9],b.target0.w,a.diffuse.w*a.lookup.w,i,true);
                }
            }
        }
        internal static GpuOutput Evaluate(Input a)
        {
            var result=new GpuOutput{target0=new Vector4(a.outline2.x*a.outline2.w,a.outline2.y*a.outline2.w,a.outline2.z*a.outline2.w,a.outline2.w),target3=new Vector4(.5f,.5f,.5f,1)};
            Vector3 transmission,scattering;bool fogValid;Fog(a,out transmission,out scattering,out fogValid);result.fogT=new Vector4(transmission.x,transmission.y,transmission.z,fogValid?1:0);result.fogS=To4(scattering);
            int missing=1023&~(int)a.control.z;result.metadata.x=missing;if(missing!=0)return result;
            var viewDelta=XYZ(a.objectX-a.middle);float viewSquared=Dot(viewDelta,viewDelta),normalSquared=Dot(XYZ(a.normal),XYZ(a.normal));
            if(!(viewSquared>0)||!(normalSquared>0)||!(Mathf.Abs(a.finalParameters.y-a.finalParameters.x)>0)){result.metadata.x=1024;return result;}
            var baseColor=new Vector4(a.diffuse.x*a.lookup.x,a.diffuse.y*a.lookup.y,a.diffuse.z*a.lookup.z,a.diffuse.w*a.lookup.w);
            if(baseColor.x<0||baseColor.y<0||baseColor.z<0){result.metadata.x=1024;return result;}
            var reference=a;reference.view=new Vector4(viewDelta.x,viewDelta.y,viewDelta.z,a.view.w);reference.view/=Mathf.Sqrt(viewSquared);reference.view.w=a.view.w;
            Vector4 direction;var color=Prepare(reference,out direction);if(color.w==0){result.metadata.x=1024;return result;}
            var shadows=a.shadowOther.z>.5f?Shadow(a):Vector2.one;
            reference.normal=To4(XYZ(a.normal)/Mathf.Sqrt(normalSquared));reference.interpolatedNormal=a.normal;reference.light=direction;
            reference.shadow.w=shadows.x;reference.shadowOther.x=shadows.y;
            var weights=Weights(reference);
            reference.lightColor=new Vector4(color.x,color.y,color.z,a.lightColor.w);reference.shadowOther.y=direction.w;reference.shadowOther.z=Mathf.Sqrt(viewSquared);
            var lighting=Palette(reference,weights);result.lighting=To4(lighting);
            reference.control.y=0;var response=Response(reference,XYZ(baseColor),XYZ(a.lookup));result.albedo=To4(response);
            reference.indirect=a.control.y>.5f?new Vector4(.05f,.05f,.05f,0):a.indirect;
            var composed=Compose(reference,lighting,response);
            if(!fogValid){result.metadata.x=1024;return result;}
            var straight=Mul(XYZ(composed),transmission)+scattering;
            if(a.control.w<.999000013f){float luminance=Dot(straight,new Vector3(.212672904f,.715152204f,.0721750036f));straight=a.control.w*(straight-Vector3.one*luminance)+Vector3.one*luminance;}
            result.straight=To4(straight);result.target0=new Vector4(straight.x*baseColor.w,straight.y*baseColor.w,straight.z*baseColor.w,baseColor.w);return result;
        }
        static float[] Weights(Input a)
        {
            float s = Mathf.Clamp01(2.5f * (a.map.y - .5f)); s = s * (.0250000004f - a.material.x) + a.material.x;
            s *= a.map.y <= .949999988f ? 1 : 0; s *= a.map.y >= .400000006f ? 1 : 0; s = Mathf.Max(.00001f, s);
            float threshold = a.map.x, angle = Mathf.Abs(a.anglePair.w);
            threshold = (threshold * 1.20000005f - .600000024f) / (s * 4f + 1f);
            float e0 = .600000024f + threshold, e1 = e0 - s, e2 = -s * 2f + e0;
            float b0 = Mathf.Clamp01((angle - e0) * -1f / s), b1 = Mathf.Clamp01((angle - e1) / s), b2 = Mathf.Clamp01((angle - e1) * -1f / s), b3 = Mathf.Clamp01((angle - e2) / s);
            float[] face = { Mathf.Min(b0, b3), Mathf.Min(Mathf.Clamp01(8f * (angle - (e2 - .125f))), b2), Mathf.Clamp01(-8f * (angle - e2)) };
            float shadow = a.shadow.x * (a.shadow.w - a.shadowOther.x) + a.shadowOther.x;
            float unlit = Mathf.Clamp01(shadow * -2f + 1f) * a.actor.y, faceShadow = unlit * a.actor.z;
            float outside = -b1 * faceShadow + b1, actorMix = -unlit * a.actor.z + a.actor.z;
            if (a.shadow.x > .5f) actorMix = a.shadow.y * (actorMix - 1f) + 1f;
            float[] weighted = face.Select(x => x * actorMix).ToArray(), remaining = new float[3];
            for (int i = 0; i < 3; i++) remaining[i] = -weighted[i] * a.actor.x + face[i];
            float sum = remaining[0] + remaining[1]; sum += remaining[2]; sum = b1 * faceShadow + sum;
            float outsideReceiver = -outside * a.actor.w + outside;
            float ndotl = Dot(XYZ(a.normal), XYZ(a.light)), adjust = Mathf.Min(1, 3f * a.light.y);
            adjust = -adjust * .5f + a.normal.y; adjust = Mathf.Clamp01(1.5f + adjust);
            float q = (1f + ndotl) * adjust - 1f;
            float[] g = Ramp(q, a.material.x);
            float sx = Mathf.Clamp01(shadow * 2f), sy = Mathf.Clamp01(shadow * 2f - 1f), sz = Mathf.Clamp01(-2f * shadow + 1f), sw = Mathf.Clamp01(-2f * shadow + 2f); sx = Mathf.Min(sx, sw);
            if (a.shadow.x > .5f)
            {
                float contribution = a.shadow.y * a.actor.y, first = sx * contribution;
                float second = sy + sz * (1f - contribution) + sx * (1f - contribution);
                float firstRemainder = -first * a.actor.x + first, secondRemainder = -second * a.actor.x + second;
                sx = first * a.actor.x; sy = second * a.actor.x; sz = sz * contribution + firstRemainder + secondRemainder;
            }
            else { sx *= a.actor.y; sz *= a.actor.y; }
            float rem = 1f - g[0]; rem -= g[1]; rem -= g[2]; float shadowWeight = sz * rem + g[2];
            float front = (g[5] + g[6]) * sx + g[4] * (sx + sy), sss = g[5] * sy, white = g[6] * sy;
            float shadowFade = a.actor.w * g[0], shadowBase = -g[0] * a.actor.w + g[0] + g[1], blend = a.map.z;
            return new[] { (1f - blend) * g[3] * (sx + sy), blend * (sum - shadowWeight) + shadowWeight,
                blend * (outsideReceiver - shadowBase) + shadowBase, blend * (outside * a.actor.w - shadowFade) + shadowFade,
                blend * (weighted[0] * a.actor.x - front) + front, blend * (weighted[1] * a.actor.x - sss) + sss, blend * (weighted[2] * a.actor.x - white) + white };
        }
        static float[] Ramp(float q, float input)
        {
            float s = Mathf.Max(.00001f, input), inv = 1f / s;
            float ax = 3f * q; ax += 3f; float ay = q * 3f - 1.5f * s; ay += 1f; float az = q * 3f - 4.5f * s; az -= 1f;
            float d = -s * 3f + 2f; ax /= d; ay /= d; az /= d;
            float bx = (q + .333299994f) * inv + .5f, by = (q - .333299994f) * inv + .5f, bz = (q - .333299994f) * inv - .5f;
            return new[] { Mathf.Clamp01(1f - ax), Mathf.Clamp01(Mathf.Min(1f - bx, ax)), Mathf.Clamp01(Mathf.Min(bx, 1f - ay)),
                Mathf.Clamp01(Mathf.Min(1f - by, ay)), Mathf.Clamp01(Mathf.Min(1f - bz, by)), Mathf.Clamp01(Mathf.Min(bz, 1f - az)), Mathf.Clamp01(az) };
        }
        static Vector3 Fade(Vector3 color, Input a)
        {
            float distance = Mathf.Min(1, .437249988f * a.shadowOther.z);
            float normalized = (distance * a.lightColor.w - distance + 1f) * a.shadowOther.w;
            float original = a.shadowOther.w * (-distance * a.lightColor.w + distance - 1f) + 1f;
            color += Vector3.one * .0000610351562f; float mean = color.x + color.y; mean += color.z; mean *= .333330005f;
            return new Vector3(Mathf.Clamp01(color.x / mean), Mathf.Clamp01(color.y / mean), Mathf.Clamp01(color.z / mean)) * normalized + color * original;
        }
        static Vector3 Palette(Input a, float[] w)
        {
            Vector3 shallow = Fade(XYZ(a.outline0), a), shadow = Fade(XYZ(a.outline1), a), color = XYZ(a.lightColor);
            float maximum = Mathf.Max(color.x, Mathf.Max(color.y, color.z)), reciprocal = maximum == 0 ? 0 : 1f / Mathf.Max(.01f, maximum);
            float falloff = a.actor.y * (1f - a.shadowOther.y) + a.shadowOther.y; var light = color * falloff; var limited = light * (maximum > 1f ? reciprocal : 1f);
            var dark = Mul(shadow, XYZ(a.palette2)) * w[2]; dark += Mul(shadow, XYZ(a.palette3)) * w[3]; dark += Mul(shallow, XYZ(a.palette1)) * w[1]; dark += Mul(shallow, XYZ(a.palette0)) * w[0];
            var bright = XYZ(a.palette4) * w[5]; bright = XYZ(a.palette5) * w[4] + bright; bright += Vector3.one * w[6];
            return a.material.w * (Mul(limited, dark) + Mul(light, bright) - color) + color;
        }
        static Vector3 Response(Input a, Vector3 albedo, Vector3 factor)
        {
            float exponent = Dot(albedo, new Vector3(.289999992f, .600000024f, .109999999f)) * .287499994f + 1.4375f;
            float ndotl = Dot(XYZ(a.normal), XYZ(a.light)), original = Dot(XYZ(a.light), XYZ(a.interpolatedNormal));
            float blend = Mathf.Clamp01(-3f * (original - ndotl) + 1f); float twice = blend + blend; blend = Mathf.Min(1f, twice * Mathf.Sqrt(blend));
            float half = ndotl * .5f + .5f, clamped = Mathf.Clamp01(ndotl); blend = (half * blend - clamped) * .5f + clamped;
            float maximum = Mathf.Max(albedo.x, Mathf.Max(albedo.y, albedo.z)); var bounded = maximum > 1f ? albedo / maximum : albedo;
            exponent = blend * (1f - exponent) + exponent; var powered = Vector3.zero;
            // Independent power oracle avoids reproducing the GPU log2/exp2 chain.
            // Positive exponents give exact zero without ever forming 0 * -infinity.
            for (int i = 0; i < 3; i++)
            {
                if(bounded[i]==0)Require(exponent>0,"Eye zero-channel fixture left its qualified positive-exponent domain.");
                powered[i] = (float)Math.Pow(bounded[i], exponent);
            }
            var average = (-Mul(XYZ(a.diffuse), factor) + powered) * .5f + albedo;
            return a.control.y > .5f ? albedo : Mathf.Clamp01(original) * (powered - average) + average;
        }
        static Vector4 Compose(Input a, Vector3 lighting, Vector3 albedo)
        {
            var diffuse = .959999979f * albedo; float lum = Dot(XYZ(a.ambient) + lighting + XYZ(a.additional), new Vector3(.212672904f, .715152204f, .0721750036f));
            float range = a.finalParameters.y - a.finalParameters.x, reciprocal = 1f / range;
            float mapped = -range * (1f / (lum * reciprocal + (-a.finalParameters.x * reciprocal + 1f))) + a.finalParameters.y;
            if (lum < a.finalParameters.x) mapped = lum; float scale = mapped / (.0001f + lum);
            var result = Mul(diffuse, lighting * scale) + Mul(XYZ(a.additional) * scale, diffuse); result = Mul(XYZ(a.indirect), albedo * scale) + result;
            float gray = Dot(result, new Vector3(.298999995f, .587000012f, .114f)); result = a.finalParameters.z * (result - Vector3.one * gray) + Vector3.one * gray;
            for (int i = 0; i < 3; i++) result[i] = Mathf.Max(0f, a.finalParameters.w * (result[i] - .5f) + .5f);
            float amount = a.control.x * a.overrideColor.w; result = amount * (XYZ(a.overrideColor) - result) + result;
            float auxiliary = a.finalParameters.w * Mathf.Max(0f, a.finalParameters.w * -.5f + .5f); auxiliary = Mathf.Max(0, auxiliary * (1f - amount));
            return new Vector4(result.x, result.y, result.z, Mathf.Min(1f, .200000003f * Mathf.Sqrt(auxiliary)));
        }
        static Vector4 Prepare(Input a, out Vector4 directionAndFalloff)
        {
            Vector3 delta = XYZ(a.entity - a.middle); float distance = Dot(delta, delta), radius = a.entity.w * a.entity.w;
            directionAndFalloff = Vector4.zero; if (!(distance > 0) || !(radius > 0)) return Vector4.zero;
            float inverse = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, distance));
            float weight = Mathf.Max(0f, 1f - distance / radius);
            var color = weight * (XYZ(a.lightColor) - XYZ(a.objectY)) + XYZ(a.objectY);
            float falloff = weight * (weight - 1f) + 1f;
            var direction = a.material.w * (delta * inverse - XYZ(a.view)) + XYZ(a.view);
            color = a.material.w * (color - Vector3.one * .800000012f) + Vector3.one * .800000012f;
            if (a.head0.w != 0f)
            {
                float coordinate = Mathf.Clamp01(Dot(XYZ(a.head0), XYZ(a.middle)) - a.head0.w);
                var product = Mul(XYZ(a.head1), color); var screen = -Mul(color, XYZ(a.head1)) + XYZ(a.head1) + color;
                var target = a.head1.w * screen + product; color = coordinate * (target - color) + color;
            }
            directionAndFalloff = new Vector4(direction.x, direction.y, direction.z, falloff);
            return new Vector4(color.x, color.y, color.z, 1);
        }
        static Vector2 Shadow(Input a)
        {
            float main = (a.shadow.x * (1f - a.view.w) + a.view.w) * a.shadow.w;
            float weight = Mathf.Clamp01(a.actor.y * 2f - 1f), avatar = a.shadow.y * weight;
            float perObject = Mathf.Min(1f, weight * (a.shadowOther.x - 1f) + 1f); if (!(a.shadow.z > .5f)) perObject = 1;
            float combined = perObject * main, first = combined * a.material.z + (1f - a.material.z);
            float second = combined * (a.material.z * avatar) + (-avatar * a.material.z + 1f), packed = Mathf.Clamp01(2.5f * a.lightColor.w);
            return new Vector2(first, (1f - packed) * second + packed);
        }
        static void Fog(Input a,out Vector3 transmission,out Vector3 scattering,out bool valid)
        {
            transmission=Vector3.one;scattering=Vector3.zero;bool heightLayer=a.fog182.x+a.fog182.y>0,radialLayer=a.fog175.w>0&&a.fog178.y>0;
            valid=!(heightLayer&&(!(Mathf.Abs(a.fog182.z-a.fog181.z)>0)||!(Mathf.Abs(a.fog180.z)>0)||!(Mathf.Abs(a.fog181.w-a.fog180.w)>0)))
                &&!(radialLayer&&!(Mathf.Abs(2f*a.fog178.y*a.fog176.w)>0));if(!valid)return;
            var position=XYZ(a.middle);if(a.fog182.w>.5f)position.y=Mathf.Abs(position.y);
            var direction=position-XYZ(a.objectX);float distance=Mathf.Sqrt(Dot(direction,direction));direction/=Mathf.Max(.01f,distance);
            float phaseCosine=Dot(direction,XYZ(a.fogLight)),fogDistance=Mathf.Min(a.fog176.x,Mathf.Max(0,distance-a.fog175.x));
            float vertical=direction.y*fogDistance;bool skip=a.fog177.x>=a.fog178.x||a.fog171.w<.0001f;
            float heightScale=5f/Mathf.Max(.0001f,a.fog178.x-a.fog177.x),cameraExponent=(a.objectX.y-a.fog177.x)*heightScale;vertical*=heightScale;
            float cameraDensity=Exp2(-1.44269502f*cameraExponent);
            float integrated=Mathf.Abs(vertical)<.01f?cameraDensity:cameraDensity*(1f-Exp2(-1.44269502f*vertical))/vertical;
            float optical=.0500000007f*(a.fog171.w*(-fogDistance*integrated));
            var absorption=new Vector3(a.fog171.x,a.fog172.x,a.fog173.x);
            for(int c=0;c<3;c++)transmission[c]=skip?1f:Mathf.Min(1f,Exp2(1.44269502f*(absorption[c]*optical)));
            float phaseRamp=Mathf.Clamp01(.0078125f*fogDistance),square=a.fog174.z*a.fog174.z;
            float denominator=Mathf.Max(.0000610351562f,(square+1f)-(phaseCosine*a.fog174.z+phaseCosine*a.fog174.z));
            denominator=12.566371f*Exp2(1.5f*Mathf.Log(denominator,2f));float phase=(1f-square)/denominator;
            var phaseColor=.5f*new Vector3(a.fog171.z,a.fog172.z,a.fog173.z)*phase;
            var baseColor=.198943675f*new Vector3(a.fog171.y,a.fog172.y,a.fog173.y);
            scattering=Mul(a.fog172.w*(Vector3.one-transmission),phaseColor*phaseRamp+baseColor);scattering*=a.fogLight.w;scattering*=3.14159274f;
            if(heightLayer)
            {
                float h=(position.y-a.fog181.z)/(a.fog182.z-a.fog181.z),blend=Mathf.Clamp01((position.y-(a.fog179.z-a.fog180.z*.5f))/a.fog180.z);
                float density=.0500000007f*(blend*(a.fog182.x-a.fog182.y)+a.fog182.y),segment=Mathf.Min(a.fog180.w,Mathf.Max(0,distance-a.fog179.w));
                float extinction=Exp2(1.44269502f*((-Exp2(-1.44269502f*h)*density)*segment));extinction=Mathf.Min(1,extinction);
                float tail=Mathf.Clamp01((distance-a.fog180.w)/(a.fog181.w-a.fog180.w));extinction=tail*(1f-extinction)+extinction;
                var first=new Vector3(a.fog179.x,a.fog180.x,a.fog181.x);var second=new Vector3(a.fog179.y,a.fog180.y,a.fog181.y);
                var color=blend*(first-second)+second;scattering=scattering*extinction+color*(1f-extinction);transmission*=extinction;
            }
            if(radialLayer)
            {
                var center=new Vector3(a.fog175.y,a.fog176.y,a.fog177.y);float band=a.fog178.y*(1f-a.fog176.w);
                float reciprocal=1f/(-band*2f+a.fog178.y+a.fog178.y),t=Mathf.Clamp01((Vector3.Distance(position,center)-band)*reciprocal);
                float smooth=t*t;smooth=1f-(t*-2f+3f)*smooth;float radial=a.fog175.w*smooth;
                transmission=radial*(Vector3.one*(1f-a.fog178.z)-transmission)+transmission;
                var color=new Vector3(a.fog175.z,a.fog176.z,a.fog177.z);scattering=radial*(color-scattering)+scattering;
            }
            if(a.fog183.x>=.5f)
            {
                float opacity=1f-Mathf.Clamp01(Dot(transmission,new Vector3(.298999995f,.587000012f,.114f)));opacity=Mathf.Clamp01(a.fog184.x-opacity);bool apply=.0001f<opacity;
                float h=Mathf.Clamp01((position.y-a.fog183.y)/Mathf.Max(.0001f,a.fog184.y-a.fog183.y));
                float heightWeight=Exp2(Mathf.Max(.01f,a.fog186.x)*Mathf.Log(1f-h,2f));heightWeight=Mathf.Min(heightWeight,Mathf.Clamp01(a.fog185.y));
                float distanceWeight=1f-Exp2(1.44269502f*(-Mathf.Max(.0001f,a.fog186.y)*distance));
                float amount=Mathf.Min(Mathf.Min(a.fog185.x,heightWeight*distanceWeight),opacity),remaining=Mathf.Min(1f,1f-amount);
                if(apply){transmission*=remaining;scattering=scattering*remaining+new Vector3(a.fog183.z,a.fog184.z,a.fog185.z)*amount;}
            }
        }
        static NativeMap Verify(Report report,string stem,int blob,string hash)
        {
            string path=NativeRoot+stem+".parameters.json";var map=JsonUtility.FromJson<NativeMap>(File.ReadAllText(path));
            Require(map.BlobIndex==blob&&map.dxbcSha256==hash&&Hash(NativeRoot+stem+".dxbc")==hash,"Pinned Eye program differs: "+stem);
            report.sources.Add(new Source{program=stem,dxbcSha256=hash,parameterMapSha256=Hash(path)});return map;
        }
        static Error NewError(string name)=>new Error{name=name};
        static void Add3(Error e,Vector4 actual,Vector4 expected,int i){for(int c=0;c<3;c++)Add(e,actual[c],expected[c],i);}
        static void Add(Error e,float actual,float expected,int i,bool exact=false)
        {
            e.scalarCount++;if(float.IsNaN(actual)||float.IsInfinity(actual)||float.IsNaN(expected)||float.IsInfinity(expected)){e.nonFinite++;return;}
            if(exact&&actual!=expected)e.exactMismatches++;float error=Mathf.Abs(actual-expected);if(error>e.maxAbsoluteError){e.maxAbsoluteError=error;e.maxErrorSample=i;}
        }
        static Vector3 XYZ(Vector4 a)=>new Vector3(a.x,a.y,a.z);
        static Vector4 To4(Vector3 a)=>new Vector4(a.x,a.y,a.z,0);
        static Vector3 Mul(Vector3 a,Vector3 b)=>new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);
        static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        static float Exp2(float x)=>Mathf.Pow(2f,x);
        static Vector4 V(System.Random r,float low,float high)=>new Vector4(Next(r,low,high),Next(r,low,high),Next(r,low,high),Next(r,low,high));
        static Vector4 Unit(System.Random r){var a=XYZ(V(r,-1,1));if(a.sqrMagnitude<.01f)a.z+=1;a.Normalize();return To4(a);}
        static float Next(System.Random r,float low,float high)=>low+(float)r.NextDouble()*(high-low);
        static float Previous(float x)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(x)-1);
        static float Adjacent(float x)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(x)+1);
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static string Hash(string path){using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
    }
}
#endif
