using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests
{
    public sealed class HoSubsurfaceScatteringTests
    {
        [Test]
        public void DiffusionRequiresMatchingOwnerAndProfile()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires a graphics device.");

            const int width = 32, height = 4;
            var owned = new List<Object>();
            T Keep<T>(T item) where T : Object { owned.Add(item); return item; }
            Texture2D Split(Color left, Color right)
            {
                var texture = Keep(new Texture2D(width, height, TextureFormat.RGBAFloat, false, true));
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        texture.SetPixel(x, y, x < width / 2 ? left : right);
                texture.Apply(false);
                return texture;
            }

            bool oldCompilation = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var shader = Resources.Load<Shader>("HoUrpExtension/HoSubsurfaceScattering");
                Assert.IsNotNull(shader);
                var material = Keep(new Material(shader));
                int diffusion = material.FindPass("Diffusion");
                Assert.GreaterOrEqual(diffusion, 0);
                var output = Keep(new RenderTexture(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
                Assert.IsTrue(output.Create());

                // The last red pixel sees blue taps across a straight boundary.
                // Sampling at integer offsets isolates the profile and owner tests.
                var owner = new Color(0, 1, 1, 0);
                var valid = Split(Color.white, Color.white);
                material.SetTexture("_BlitTexture", Split(Color.red, Color.blue));
                material.SetTexture("_HoObjectBufferId0Texture", valid);
                material.SetTexture("_HoObjectBufferCoverageTexture", valid);
                material.SetTexture("_HoGeometryBufferNormalDepthTexture", valid);
                material.SetTexture("_HoSurfaceBufferMaterialTexture", valid);
                material.SetVector("_BlitScaleBias", new Vector4(1, 1, 0, 0));
                material.SetVector("_BlitTexture_TexelSize", new Vector4(1f / width, 1f / height, width, height));
                material.SetFloat("_HoSurfaceBufferActive", 1);
                material.SetVector("_HoExtSSSDirection", new Vector4(1, 0, 0, 0));
                material.SetVector("_HoExtSSSParams", new Vector4(1, 8, 12, 1));
                material.SetVector("_HoExtSSSGateParams", Vector4.one);
                material.SetVectorArray("_HoExtSSSProfileIds", new Vector4[8]);

                Vector4 Edge(Color rightProfile, Color rightOwner)
                {
                    material.SetTexture("_HoSurfaceBufferClassificationTexture", Split(Color.red, rightProfile));
                    material.SetTexture("_HoSurfaceBufferOwnerTexture", Split(owner, rightOwner));
                    using var cmd = new CommandBuffer();
                    cmd.SetRenderTarget(output);
                    cmd.SetViewport(new Rect(0, 0, width, height));
                    cmd.DrawProcedural(Matrix4x4.identity, material, diffusion, MeshTopology.Triangles, 3);
                    Graphics.ExecuteCommandBuffer(cmd);
                    var read = AsyncGPUReadback.Request(output);
                    read.WaitForCompletion();
                    Assert.IsFalse(read.hasError);
                    return read.GetData<Vector4>()[width + width / 2 - 1];
                }

                Assert.Greater(Edge(Color.red, owner).z, 0.001f);
                Assert.Less(Edge(Color.black, owner).z, 0.00001f);
                Assert.Less(Edge(Color.red, Color.clear).z, 0.00001f);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldCompilation;
                for (int i = owned.Count - 1; i >= 0; --i)
                    Object.DestroyImmediate(owned[i]);
            }
        }
    }
}
