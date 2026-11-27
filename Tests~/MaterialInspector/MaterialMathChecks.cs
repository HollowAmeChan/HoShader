using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class MaterialMathChecks
{
    [StructLayout(LayoutKind.Sequential)] struct Input { public Vector4 normal,view,light,parameters; }
    [Serializable] sealed class Report { public bool passed;public int assertions;public string error,device;public double maximumRelativeError; }
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"))throw new Exception("Private host only");
        string output=Environment.GetEnvironmentVariable("HO_MATERIAL_MATH_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output))throw new Exception("Fresh absolute report path required");
        var report=new Report{device=SystemInfo.graphicsDeviceType.ToString()};
        void Need(bool value,string name){report.assertions++;if(!value)throw new Exception(name);}
        try
        {
            Need(SystemInfo.supportsComputeShaders,"GPU compute required");
            var shader=AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/MaterialMathChecks.compute");Need(shader,"compute installed");
            const int count=192;var input=new Input[count];var random=new System.Random(1729);
            for(int n=0;n<count;n++)input[n]=new Input{normal=new Vector4(0,0,1,0),view=new Vector4((float)(random.NextDouble()*1.8-.9),(float)(random.NextDouble()*1.8-.9),.1f+(float)random.NextDouble(),0),light=new Vector4((float)(random.NextDouble()*1.8-.9),(float)(random.NextDouble()*1.8-.9),.1f+(float)random.NextDouble(),0),parameters=new Vector4(.025f+(float)random.NextDouble()*.95f,.04f,.12f,.85f)};
            using var source=new GraphicsBuffer(GraphicsBuffer.Target.Structured,count,64);
            using var result=new GraphicsBuffer(GraphicsBuffer.Target.Structured,count+10,16);
            source.SetData(input);int kernel=shader.FindKernel("Check");shader.SetInt("_Count",count);shader.SetBuffer(kernel,"_Input",source);shader.SetBuffer(kernel,"_Output",result);shader.Dispatch(kernel,(count+31)/32,1,1);
            var values=new Vector4[count+10];result.GetData(values);
            for(int n=0;n<count;n++)for(int channel=0;channel<3;channel++)
            {
                double expected=Reference(input[n],channel),actual=values[n][channel];
                double relative=Math.Abs(actual-expected)/Math.Max(Math.Abs(expected),.00001);
                report.maximumRelativeError=Math.Max(report.maximumRelativeError,relative);
                Need(!double.IsNaN(actual)&&!double.IsInfinity(actual)&&Math.Abs(actual-expected)<.00002+Math.Abs(expected)*.002,"FP32 GGX vs independent FP64 D*G2*F reference sample "+n+" channel "+channel);
            }
            var expectedAO=new[]{Vector3.one,new Vector3(.2f,.5f,.8f),new Vector3(.6f,.3f,.9f),new Vector3(.2f,.3f,.8f)};
            for(int mode=0;mode<4;mode++)Need(Vector3.Distance(values[count+mode],expectedAO[mode])<.00001f,"AO source ABI "+mode);
            Need(Vector3.Distance(values[count+4],Vector3.one)<.00001f,"disabled extra darkening is one");
            Need(Vector3.Distance(values[count+5],new Vector3(.2f,.4f,.6f))<.00001f,"MatCap mask zero preserves base");
            Need(Vector3.Distance(values[count+6],new Vector3(.2f,.4f,.8f))<.00001f&&values[count+6].w==0,"metal F0 and zero metal diffuse energy");
            Need(Math.Abs(values[count+7].x-.8f)<.00001f&&values[count+7].y<.8f,"normal variance broadens only when enabled");
            var projected=new Vector2(values[count+8].x*640/4,values[count+8].y*360/4);
            Need(Math.Abs(projected.magnitude-3.5f)<.00001f,"pixel outline width independent of screen aspect");
            Need(Math.Abs(values[count+9].z-.002f)<.000001f,"outline stores metres without GUI conversion affecting rendering");
            report.passed=true;
        }
        catch(Exception error){report.error=error.ToString();throw;}
        finally{File.WriteAllText(output,JsonUtility.ToJson(report,true));}
    }
    static double Reference(Input input,int channel)
    {
        static double[] Unit(Vector4 v){double length=Math.Sqrt((double)v.x*v.x+(double)v.y*v.y+(double)v.z*v.z);return new[]{v.x/length,v.y/length,v.z/length};}
        var view=Unit(input.view);var light=Unit(input.light);double nv=view[2],nl=light[2];
        double hx=view[0]+light[0],hy=view[1]+light[1],hz=view[2]+light[2],length=Math.Sqrt(hx*hx+hy*hy+hz*hz);hx/=length;hy/=length;hz/=length;
        double alpha=input.parameters.x,alpha2=alpha*alpha;
        double distribution=alpha2/Math.Pow(1+(alpha2-1)*hz*hz,2);
        double lambdaV=(Math.Sqrt(1+alpha2*(1/(nv*nv)-1))-1)*.5;
        double lambdaL=(Math.Sqrt(1+alpha2*(1/(nl*nl)-1))-1)*.5;
        double g2=1/(1+lambdaV+lambdaL),vh=view[0]*hx+view[1]*hy+view[2]*hz;
        double f0=input.parameters[channel+1],fresnel=f0+(1-f0)*Math.Pow(1-vh,5);
        return distribution*g2*fresnel/(4*nv);
    }
}
