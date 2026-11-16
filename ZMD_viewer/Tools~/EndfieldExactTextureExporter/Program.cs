using AnimeStudio;
using System.Security.Cryptography;
using System.Text.Json;

// Exact CAB/PathID selection. A same-name texture is never an identity fallback.
if (args.Length != 2) throw new ArgumentException("Usage: EndfieldExactTextureExporter <exact-texture-request.json> <new-output-directory>");
var requestPath = Path.GetFullPath(args[0]); var output = Path.GetFullPath(args[1]);
if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any()) throw new IOException("Preserve nonempty output: " + output);
using var request = JsonDocument.Parse(File.ReadAllText(requestPath));
var source = request.RootElement;
if (source.GetProperty("schema").GetString() != "endfield-exact-texture-request-v1") throw new InvalidDataException("Exact texture request schema mismatch.");
string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
var bundles = source.GetProperty("bundles").EnumerateArray().Select(x => x.Clone()).ToArray();
foreach (var b in bundles)
    if (!string.Equals(Hash(File.ReadAllBytes(b.GetProperty("path").GetString()!)), b.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Source bundle changed.");
var manager = new AssetsManager { Game = GameManager.GetGame(GameType.ArknightsEndfield), Silent = true, SkipProcess = false };
manager.LoadFiles(bundles.Select(b => b.GetProperty("path").GetString()!).ToArray());
Directory.CreateDirectory(Path.Combine(output, "RawTextures"));
var results = new List<object>(); int failures = 0;
foreach (var target in source.GetProperty("textures").EnumerateArray())
{
    string identity = target.GetProperty("identity").GetString()!, cab = target.GetProperty("cab").GetString()!, pathId = target.GetProperty("pathId").GetString()!;
    try
    {
        var candidates = manager.assetsFileList.SelectMany(f => f.Objects).OfType<Texture2D>()
            .Where(t => t.assetsFile.fileName == cab && t.m_PathID.ToString(System.Globalization.CultureInfo.InvariantCulture) == pathId).ToArray();
        if (candidates.Length != 1) throw new InvalidDataException("Require exactly one CAB/PathID texture: " + identity + " candidates=" + candidates.Length);
        var texture = candidates[0]; var af = texture.assetsFile;
        if (texture.m_Name != target.GetProperty("name").GetString()) throw new InvalidDataException("Identity-resolved name differs from source reference.");
        var oi = af.m_Objects.Single(o => o.m_PathID == texture.m_PathID && o.classID == 28);
        var reader = new ObjectReader(af.reader, af, oi, manager.Game); reader.Reset();
        if (reader.version[0] != 2021 || reader.version[1] != 3) throw new NotSupportedException("Only independently verified Endfield Unity 2021.3 layout is supported.");
        var named = new ProbeNamedObject(reader);
        _ = reader.ReadInt32(); _ = reader.ReadBoolean(); _ = reader.ReadBoolean(); reader.AlignStream();
        int width = reader.ReadInt32(), height = reader.ReadInt32(), completeImageSize = reader.ReadInt32(), mipsStripped = reader.ReadInt32(), formatId = reader.ReadInt32(), mipCount = reader.ReadInt32();
        bool readable = reader.ReadBoolean(), preprocessed = reader.ReadBoolean(), ignoreLimit = reader.ReadBoolean(), streaming = reader.ReadBoolean(); reader.AlignStream();
        int priority = reader.ReadInt32(), imageCount = reader.ReadInt32(), dimension = reader.ReadInt32(), filter = reader.ReadInt32(), aniso = reader.ReadInt32();
        float mipBias = reader.ReadSingle(); int wrapU = reader.ReadInt32(), wrapV = reader.ReadInt32(), wrapW = reader.ReadInt32();
        uint group = reader.ReadUInt32(); int lightmap = reader.ReadInt32(), colorSpace = reader.ReadInt32(); var platform = reader.ReadUInt8Array(); reader.AlignStream();
        int inlineBytes = reader.ReadInt32(); string? resourcePath = null; long? resourceOffset = null; uint? resourceBytes = null;
        bool emptyInlineStreamSuffix = false;
        if (inlineBytes == 0) { var stream = new StreamingInfo(reader); resourcePath = stream.path; resourceOffset = stream.offset; resourceBytes = stream.size; }
        else
        {
            if (inlineBytes < 0 || reader.Position + inlineBytes > oi.byteStart + oi.byteSize) throw new InvalidDataException("Inline texture payload exceeds object.");
            reader.Position += inlineBytes;
            // Inline Texture2D still serializes m_StreamData. The original
            // decoder lazily stops at the image start, so replay this trailing
            // structure ourselves and accept only its exact empty encoding.
            long remaining = oi.byteStart + oi.byteSize - reader.Position;
            if (remaining != 16) throw new InvalidDataException("Inline texture requires an exact empty 16-byte StreamingInfo suffix.");
            var stream = new StreamingInfo(reader);
            if (stream.offset != 0 || stream.size != 0 || stream.path != "") throw new InvalidDataException("Inline image has a nonempty/unverified secondary stream.");
            resourcePath = stream.path; resourceOffset = stream.offset; resourceBytes = stream.size; emptyInlineStreamSuffix = true;
        }
        // image_data.GetData() below can seek the shared reader while lazily
        // obtaining an inline payload. Freeze the independently verified header
        // position here rather than reporting that later payload-reader seek.
        long headerConsumed = reader.Position - oi.byteStart;
        if (headerConsumed != oi.byteSize || mipsStripped != 0 || dimension != 2 || imageCount != 1 || platform.Length != 0 || colorSpace is not (0 or 1))
            throw new InvalidDataException($"Unverified texture header: consumed={headerConsumed}/{oi.byteSize}, stripped={mipsStripped}, dimension={dimension}, images={imageCount}, platformBytes={platform.Length}, colorSpace={colorSpace}.");
        string format = ((TextureFormat)formatId).ToString();
        if (named.m_Name != texture.m_Name || width != texture.m_Width || height != texture.m_Height || mipCount != texture.m_MipCount || formatId != (int)texture.m_TextureFormat) throw new InvalidDataException("Independent header replay disagrees with decoded object.");
        byte[] raw = texture.image_data.GetData(); var mips = new List<object>(); int offset = 0;
        for (int level = 0; level < mipCount; level++)
        {
            int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
            int bytes = format switch
            {
                "BC5" or "BC7" or "DXT5" => Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 16,
                "DXT1" or "BC4" => Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 8,
                "RGBA32" or "ARGB32" or "BGRA32" => w * h * 4,
                "RGB24" => w * h * 3, "Alpha8" or "R8" => w * h,
                _ => throw new NotSupportedException("Unverified GPU mip layout: " + format)
            };
            if (offset + bytes > raw.Length) throw new InvalidDataException("Truncated authored mip chain.");
            mips.Add(new { level, width = w, height = h, offset, bytes, sha256 = Hash(raw.AsSpan(offset, bytes).ToArray()) }); offset += bytes;
        }
        if (offset != raw.Length || completeImageSize != raw.Length) throw new InvalidDataException("Authored mip byte count differs from complete image size.");
        string relative = "RawTextures/" + Hash(System.Text.Encoding.UTF8.GetBytes(identity))[..24].ToLowerInvariant() + ".bytes";
        File.WriteAllBytes(Path.Combine(output, relative), raw);
        results.Add(new { identity, name = texture.m_Name, status = "exported", sourceCab = cab, sourcePathId = pathId, sourceBundle = af.originalPath,
            relativePath = relative, bytes = raw.Length, sha256 = Hash(raw), width, height, mipCount, format, formatId, sRGB = colorSpace == 1, mips,
            headerExactObjectConsumption = true, filterMode = filter, anisoLevel = aniso, mipMapBias = mipBias, wrapModeU = wrapU, wrapModeV = wrapV, wrapModeW = wrapW,
            header = new { cab, pathId, width, height, completeImageSize, mipsStripped, formatId, mipCount, readable, preprocessed, ignoreLimit, streaming, priority, imageCount, dimension,
                filter, aniso, mipBias, wrapU, wrapV, wrapW, group, lightmap, colorSpace, platformBytes = platform.Length, inlineBytes, emptyInlineStreamSuffix, resourcePath, resourceOffset, resourceBytes,
                consumed = headerConsumed, objectBytes = oi.byteSize, exactObjectConsumption = true } });
    }
    catch (Exception error) { failures++; results.Add(new { identity, status = "failed", error = error.ToString() }); }
}
File.WriteAllText(Path.Combine(output, "exact-texture-payloads.json"), JsonSerializer.Serialize(new { schema = "endfield-exact-texture-payloads-v1", sourceBuild = source.GetProperty("sourceBuild").GetString(),
    request = requestPath, requestSHA256 = Hash(File.ReadAllBytes(requestPath)), exported = results.Count - failures, failures, textures = results }, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine("Exact identity GPU payloads=" + (results.Count - failures) + " failures=" + failures);
return failures == 0 ? 0 : 1;

sealed class ProbeNamedObject : NamedObject { public ProbeNamedObject(ObjectReader reader) : base(reader) { } }
