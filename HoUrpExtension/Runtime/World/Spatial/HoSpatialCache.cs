using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace HoUrpExtension.Spatial
{
    // The scene stores compressed bytes. Decompression never touches a Unity object.
    // A disposed cache cannot publish a result from an earlier scene or bake.
    internal sealed class HoSpatialCache : IDisposable
    {
        private HoSpatialBake owner;
        private CancellationTokenSource cancellation;
        private Task<byte[][]> pending;
        private readonly RTHandle[] textures = new RTHandle[HoSpatialBake.LightLimit];
        private readonly Hash128[] checksums = new Hash128[HoSpatialBake.LightLimit];
        private readonly GraphicsBuffer[] pages = new GraphicsBuffer[HoSpatialBake.LightLimit];
        private int count, lastUse;
        internal bool Loading => pending != null;
        internal bool Idle => Time.frameCount - lastUse > 8;
        internal GraphicsBuffer Pages(int index) => pages[index];

        internal RTHandle Acquire(HoSpatialBake asset, int index)
        {
            lastUse = Time.frameCount;
            if (owner != asset || count != asset.fields.Length || checksums[index] != asset.fields[index].checksum)
            {
                Dispose();
                owner = asset;
                var fields = asset.fields;
                count = fields.Length;
                for (int i = 0; i < count; i++) checksums[i] = fields[i].checksum;
                cancellation = new CancellationTokenSource();
                var token = cancellation.Token;
                pending = Task.Run(() => Decode(fields, token), token);
                #if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.EditorApplication.update += Refresh;
                #endif
                return null;
            }
            if (pending != null)
            {
                if (!pending.IsCompleted) return null;
                var task = pending;
                pending = null;
                cancellation.Dispose();
                cancellation = null;
                if (task.IsFaulted)
                {
                    Debug.LogWarning("固定布景遮挡解压失败，已改用实时阴影。" + task.Exception?.GetBaseException().Message, asset);
                    return null;
                }
                if (task.IsCanceled) return null;
                var samples = task.Result;
                for (int i = 0; i < count; i++)
                {
                    var field = asset.fields[i];
                    if (!field.Verify(samples[i])) continue;
                    var size = field.layout.TextureSize(field.grid.count);
                    if (Math.Max(size.x, Math.Max(size.y, size.z)) > SystemInfo.maxTexture3DSize) continue;
                    try
                    {
                        int offset = field.layout.TableBytes(field.grid.count);
                        if (offset > 0)
                        {
                            var table = new uint[offset / sizeof(uint)];
                            Buffer.BlockCopy(samples[i], 0, table, 0, offset);
                            pages[i] = new GraphicsBuffer(GraphicsBuffer.Target.Structured, table.Length, sizeof(uint));
                            pages[i].SetData(table);
                        }
                        textures[i] = Upload(size, samples[i], offset);
                    }
                    catch (Exception ex)
                    {
                        pages[i]?.Dispose();
                        pages[i] = null;
                        Debug.LogWarning("无法上传固定布景遮挡，已改用实时阴影。" + ex.Message, asset);
                    }
                }
            }
            return textures[index];
        }

        private static byte[][] Decode(HoSpatialBake.Field[] fields, CancellationToken token)
        {
            var samples = new byte[fields.Length][];
            for (int i = 0; i < fields.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                samples[i] = fields[i].Unpack();
            }
            return samples;
        }

        private static RTHandle Upload(Vector3Int size, byte[] samples, int offset)
        {
            var texture = new Texture3D(size.x, size.y, size.z, GraphicsFormat.R8_UNorm, TextureCreationFlags.None)
            {
                name = "Ho Static Visibility", hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            try
            {
                texture.SetPixelData(samples, 0, offset);
                texture.Apply(false, true);
                return RTHandles.Alloc(texture);
            }
            catch
            {
                CoreUtils.Destroy(texture);
                throw;
            }
        }

        #if UNITY_EDITOR
        private void Refresh()
        {
            if (pending != null && !pending.IsCompleted) return;
            UnityEditor.EditorApplication.update -= Refresh;
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            UnityEditor.SceneView.RepaintAll();
        }
        #endif

        public void Dispose()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= Refresh;
            #endif
            cancellation?.Cancel();
            cancellation?.Dispose();
            pending = null;
            cancellation = null;
            owner = null;
            count = 0;
            for (int i = 0; i < textures.Length; i++)
            {
                pages[i]?.Dispose();
                pages[i] = null;
                var handle = textures[i];
                if (handle == null) continue;
                var texture = handle.externalTexture;
                handle.Release();
                CoreUtils.Destroy(texture);
                textures[i] = null;
            }
        }
    }
}
