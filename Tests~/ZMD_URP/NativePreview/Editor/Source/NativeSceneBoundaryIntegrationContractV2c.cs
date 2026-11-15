using System;
using System.IO;

namespace HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2c
{
    /// <summary>Stage integration invariant only. It never compares original wall
    /// DXBC numerical results and never grants original wall/whole-scene parity.</summary>
    public static class NativeSceneBoundaryIntegrationContractV2c
    {
        public static readonly string[] Names={"post-floor54","beforeWall","afterWall","after87","final"};
        [Serializable] public sealed class Result
        {
            public string schema="endfield-five-boundary-scene-integration-contract-v2c",qualification="FUNCTIONAL_STAGE_INTEGRATION_ONLY_ORIGINAL_WALL_NUMERIC_PARITY_REMAINS_OPEN";
            public bool passed,post54ToBeforeWallUnchanged,actorWallDepthUnchanged,floorWallChangesOnlyCloser,afterWallTo87Unchanged,after87ToFinalUnchanged,allStencilUnchanged;
            public bool originalWallNumericParityAccepted=false,wholeSceneAccepted=false;
            public int width,height,actorPixels,floorPixels,actorWallDepthDifferences,floorWallDepthDifferences,floorWallNotCloser,backgroundWallDepthDifferences,otherWallDepthDifferences,invalidDepthValues,stencilTransitionDifferences,post54ToBeforeWallDepthDifferences,afterWallTo87DepthDifferences,after87ToFinalDepthDifferences;
            public int floorChangedMinX=-1,floorChangedMinY=-1,floorChangedMaxX=-1,floorChangedMaxY=-1;
        }
        public static Result Evaluate(int width,int height,byte[][] depth32,byte[][] stencil32)
        {
            if(width<=0||height<=0||depth32?.Length!=5||stencil32?.Length!=5)throw new InvalidDataException("Exactly five ordered actual DS boundaries required.");int bytes=checked(width*height*4);for(int k=0;k<5;k++)if(depth32[k]?.Length!=bytes||stencil32[k]?.Length!=bytes)throw new InvalidDataException("Actual boundary extent changed.");
            var r=new Result{width=width,height=height};
            for(int i=0;i<bytes;i+=4)
            {
                for(int k=0;k<5;k++){float d=BitConverter.ToSingle(depth32[k],i);if(!float.IsFinite(d)||d<0||d>1)r.invalidDepthValues++;if(k>0&&U(stencil32[k-1],i)!=U(stencil32[k],i))r.stencilTransitionDifferences++;}
                if(U(depth32[0],i)!=U(depth32[1],i))r.post54ToBeforeWallDepthDifferences++;
                if(U(depth32[2],i)!=U(depth32[3],i))r.afterWallTo87DepthDifferences++;
                if(U(depth32[3],i)!=U(depth32[4],i))r.after87ToFinalDepthDifferences++;
                uint s=U(stencil32[1],i);bool changed=U(depth32[1],i)!=U(depth32[2],i);
                if((s&7)==4){r.actorPixels++;if(changed)r.actorWallDepthDifferences++;}
                else if((s&7)==5)
                {
                    r.floorPixels++;if(changed){r.floorWallDepthDifferences++;float a=BitConverter.ToSingle(depth32[1],i),b=BitConverter.ToSingle(depth32[2],i);if(!float.IsFinite(a)||!float.IsFinite(b)||!(b>a))r.floorWallNotCloser++;int pixel=i/4,x=pixel%width,y=pixel/width;if(r.floorChangedMinX<0){r.floorChangedMinX=r.floorChangedMaxX=x;r.floorChangedMinY=r.floorChangedMaxY=y;}else{r.floorChangedMinX=Math.Min(r.floorChangedMinX,x);r.floorChangedMaxX=Math.Max(r.floorChangedMaxX,x);r.floorChangedMinY=Math.Min(r.floorChangedMinY,y);r.floorChangedMaxY=Math.Max(r.floorChangedMaxY,y);}}
                }
                else if(changed){if(s==0)r.backgroundWallDepthDifferences++;else r.otherWallDepthDifferences++;}
            }
            r.post54ToBeforeWallUnchanged=r.post54ToBeforeWallDepthDifferences==0;r.actorWallDepthUnchanged=r.actorWallDepthDifferences==0;r.floorWallChangesOnlyCloser=r.floorWallNotCloser==0;r.afterWallTo87Unchanged=r.afterWallTo87DepthDifferences==0;r.after87ToFinalUnchanged=r.after87ToFinalDepthDifferences==0;r.allStencilUnchanged=r.stencilTransitionDifferences==0;
            r.passed=r.actorPixels>0&&r.floorPixels>0&&r.invalidDepthValues==0&&r.post54ToBeforeWallUnchanged&&r.actorWallDepthUnchanged&&r.floorWallChangesOnlyCloser&&r.afterWallTo87Unchanged&&r.after87ToFinalUnchanged&&r.allStencilUnchanged;return r;
        }
        static uint U(byte[] a,int at)=>BitConverter.ToUInt32(a,at);
    }
}
