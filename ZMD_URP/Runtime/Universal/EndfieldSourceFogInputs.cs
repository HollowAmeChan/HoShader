using System;
using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    // Shared source-global transport. Opaque Outline must not require an eye
    // Overlay component to exist merely to obtain its own fog inputs.
    internal static class EndfieldSourceFogInputs
    {
        internal static Vector4[] ReadGlobals(byte[] globals,Matrix4x4 sourceToPreview,string evidence)
        {
            if(globals==null||globals.Length<88*16||string.IsNullOrWhiteSpace(evidence)||!Rigid(sourceToPreview))
                throw new ArgumentException("Require original global fog rows71..87, rigid source frame and provenance.");
            var rows=new Vector4[17];
            for(int row=0;row<17;row++)for(int column=0;column<4;column++)
            {
                float value=BitConverter.ToSingle(globals,(row+71)*16+column*4);
                if(!float.IsFinite(value))throw new ArgumentException("Nonfinite source fog field.");
                rows[row][column]=value;
            }
            return rows;
        }
        internal static bool TryGet(Camera camera,Vector4[] rows,Matrix4x4 sourceToPreview,string evidence,
            Texture3D scattering,out Vector4[] fog,out Matrix4x4 worldToSource,
            out Vector4 sourceCamera,out Vector4 sourceBackward,out string reason)
        {
            fog=rows;worldToSource=sourceToPreview.inverse;sourceCamera=sourceBackward=default;
            if(camera==null||rows==null||rows.Length!=17||string.IsNullOrWhiteSpace(evidence)||!Rigid(sourceToPreview))
            {reason="Explicit source fog rows and source-to-world contract are missing.";return false;}
            foreach(var row in rows)for(int c=0;c<4;c++)if(!float.IsFinite(row[c]))
            {reason="Nonfinite source fog field.";return false;}
            if(rows[12].z>0&&scattering==null)
            {reason="Active source volume fog requires its real integrated-scattering texture.";return false;}
            sourceCamera=worldToSource.MultiplyPoint3x4(camera.transform.position);
            sourceBackward=worldToSource.MultiplyVector(-camera.transform.forward);
            reason=string.Empty;return true;
        }
        static bool Rigid(Matrix4x4 m)
        {
            for(int i=0;i<16;i++)if(!float.IsFinite(m[i]))return false;
            Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude-1)<1e-4f&&Mathf.Abs(y.sqrMagnitude-1)<1e-4f&&Mathf.Abs(z.sqrMagnitude-1)<1e-4f
                &&Mathf.Abs(Vector3.Dot(x,y))<1e-4f&&Mathf.Abs(Vector3.Dot(x,z))<1e-4f&&Mathf.Abs(Vector3.Dot(y,z))<1e-4f
                &&Mathf.Abs(Vector3.Dot(Vector3.Cross(x,y),z)-1)<1e-4f
                &&Mathf.Abs(m.m30)+Mathf.Abs(m.m31)+Mathf.Abs(m.m32)+Mathf.Abs(m.m33-1)<1e-4f;
        }
    }
}
