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
    /// <summary>Independent, visible IMGUI transport references; external screen pixels are the acceptance evidence.</summary>
    public sealed class EndfieldNativeDisplayScreenChecks : EditorWindow
    {
        const int Width = 640, Height = 480, Columns = 4, Rows = 4, CellWidth = 160, CellHeight = 120;
        const string OutputArgument = "-endfieldNativeDisplayScreenOutput";
        const string Boundary = "Known encoded markers exercise default GUI.DrawTexture and the existing session.DrawEncodedTexture GUI pass. "
            + "This report records reference data and actual GUI geometry, not observed screen pixels or accepted screen presentation. "
            + "It does not establish original352/Bloom, an active LUT winner, original-game parity or physical monitor colorimetry.";

        [Serializable] public sealed class Region
        {
            public string name;
            public int[] encodedRgba8, sourceRectTopDown;
            public float[] encodedRgbaFloat, leftGuiRect, rightGuiRect, leftScreenCenterPoints, rightScreenCenterPoints;
        }
        [Serializable] public sealed class FileState
        {
            public string path, before, after;
            public bool unchanged;
        }
        [Serializable] public sealed class ScreenReport
        {
            public string schema = "endfield-native-display-screen-checker-v1", utc, phase, output, error, boundary = Boundary;
            public string unityVersion, gpu, graphicsApi, activeColorSpace, profileAsset, profileFixtureSha256, candidate;
            public string leftFormat, rightFormat, referenceRgba8Sha256, referenceRgbaFloatSha256, sessionDiagnostic;
            public bool initialized, defaultTextureSrgb, encodedTextureSrgb, sessionSourceStateRestored;
            public bool sourceFilesUnchanged, disposed, guiSrgbWriteAtLastRepaint, editorProSkin;
            public bool externalScreenPixelsRecorded, screenPresentationAccepted;
            public int width = Width, height = Height, cellWidth = CellWidth, cellHeight = CellHeight;
            public int repaintGeneration, sourceFrame;
            public double repaintEditorTime, sourceTime;
            public float pixelsPerPoint;
            public float[] windowPositionPoints, leftGuiRect, rightGuiRect, leftScreenRectPoints, rightScreenRectPoints, guiColor;
            public float[] guiMatrix;
            public string coordinateContract = "Texture pixels and sourceRectTopDown use top-left image coordinates. GUI rects are window-content points. "
                + "Screen rects are GUIUtility.GUIToScreenPoint results in Unity screen points; do not blindly multiply desktop coordinates by DPI, especially across monitors. "
                + "Image origins are snapped with round(point*pixelsPerPoint)/pixelsPerPoint; width/height divided by pixelsPerPoint gives one image texel per device pixel. "
                + "Sample region centers, not labels, outlines or swatch boundaries; wait for a subsequent visible repaint before taking an external screenshot.";
            public string textureContract = "Both references originate from one Color32 raw image. Left: sRGB RGBA32 bytes; right: non-sRGB RGBAFloat, each byte divided by255. "
                + "No gamma/linear transfer is applied to either reference. Both use Point, Clamp, no mipmaps and alpha255. "
                + "Default GUI.DrawTexture uses alphaBlend=false; the session uses its unchanged encoded GUI material.";
            public List<Region> regions = new List<Region>();
            public List<FileState> sourceFiles = new List<FileState>();
        }

        static readonly string[] ColorNames =
        {
            "black0", "near-black5", "transfer-near10", "encoded46", "gray64", "gray96", "gray128", "gray160",
            "gray191", "gray224", "white255", "red", "green", "blue", "skin204-153-128", "asymmetric32-160-224"
        };
        static readonly Color32[] Colors =
        {
            new Color32(0,0,0,255), new Color32(5,5,5,255), new Color32(10,10,10,255), new Color32(46,46,46,255),
            new Color32(64,64,64,255), new Color32(96,96,96,255), new Color32(128,128,128,255), new Color32(160,160,160,255),
            new Color32(191,191,191,255), new Color32(224,224,224,255), new Color32(255,255,255,255), new Color32(255,0,0,255),
            new Color32(0,255,0,255), new Color32(0,0,255,255), new Color32(204,153,128,255), new Color32(32,160,224,255)
        };
        Texture2D srgbReference, encodedFloatReference;
        EndfieldNativeDisplaySession session;
        EndfieldNativeDisplayProfile profile;
        readonly List<Region> regions = new List<Region>();
        readonly Dictionary<string, string> sourceFiles = new Dictionary<string, string>();
        ScreenReport geometry;
        string output, error, lastReport, raw8Hash, rawFloatHash, diagnostic;
        bool initializeRequested, initialized, saveRequested, disposed, lastSourceStateRestored;
        int reportIndex, sourceFrame;
        double sourceTime;

        [MenuItem("HoShader/Endfield/Check native display screen transport")]
        public static void Open()
        {
            var window = GetWindow<EndfieldNativeDisplayScreenChecks>();
            window.titleContent = new GUIContent("Endfield GUI references");
            window.minSize = new Vector2(720, 470);
            // A remembered floating position may lie outside the active display.
            window.position = new Rect(80, 80, 760, 500);
            window.Show();
            window.Focus();
        }

        // Interactive -executeMethod entry. It deliberately leaves the editor open for an external screen capture.
        public static void Run() => Open();

        void OnEnable()
        {
            minSize = new Vector2(720, 470);
            initializeRequested = true;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += DisposeGraphics;
            EditorApplication.quitting += DisposeGraphics;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }
        void OnDisable()
        {
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= DisposeGraphics;
            EditorApplication.quitting -= DisposeGraphics;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            DisposeGraphics();
            if (output != null && geometry != null) WriteReport("closed");
        }
        void PlayModeChanged(PlayModeStateChange state)
        {
            DisposeGraphics();
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode)
                initializeRequested = true;
        }

        void Tick()
        {
            if (!initializeRequested || EditorApplication.isCompiling || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying) return;
            initializeRequested = false;
            try
            {
                DisposeGraphics();
                disposed = false;
                if (output == null) output = OutputDirectory();
                profile = AssetDatabase.LoadAssetAtPath<EndfieldNativeDisplayProfile>(EndfieldNativeDisplayImport.ProfileAsset);
                if (profile == null || !profile.Validate(out _))
                    throw new InvalidOperationException("Load the existing saved original display profile first; this checker creates no profile or scene assets.");
                var camera = Camera.main;
                if (camera == null) throw new InvalidOperationException("Open the saved preview scene with its existing Camera.main first.");
                RememberFile(camera.gameObject.scene.path);
                RememberFile(EndfieldNativeDisplayImport.ProfileAsset);
                foreach (var candidate in profile.candidates) RememberFile(AssetDatabase.GetAssetPath(candidate.lut));
                CreateReferences();
                session = new EndfieldNativeDisplaySession();
                session.Render(camera, profile, 0, 640, 480);
                lastSourceStateRestored = session.SourceStateRestored;
                diagnostic = session.LastDiagnostic;
                sourceFrame = session.SourceFrame; sourceTime = session.SourceTime;
                if (session.RenderCount != 1 || session.GuiPresentationMaterial == null || !lastSourceStateRestored)
                    throw new InvalidOperationException("The existing session did not initialize its GUI material and restore the source camera.");
                initialized = true; error = null; saveRequested = true;
            }
            catch (Exception exception)
            {
                error = exception.ToString();
                DisposeGraphics();
                Debug.LogException(exception);
                if (output != null) { geometry ??= new ScreenReport(); WriteReport("initialization-failed"); }
            }
            Repaint();
        }

        string OutputDirectory()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, OutputArgument);
            string path = at >= 0 && at + 1 < args.Length ? Path.GetFullPath(args[at + 1])
                : Path.GetFullPath(Path.Combine("TestResults", "NativeDisplayScreen-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string relative = Path.GetRelativePath(project, path).Replace('\\', '/');
            if (!relative.StartsWith("TestResults/", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Screen reports must stay in the isolated project's ignored TestResults directory: " + path);
            if (Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
                throw new IOException("Preserve existing screen evidence; choose a new output directory: " + path);
            Directory.CreateDirectory(path);
            return path;
        }
        void RememberFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new IOException("Expected a saved source file: " + path);
            if (!sourceFiles.ContainsKey(path)) sourceFiles.Add(path, EndfieldNativeDisplayImport.Hash(path));
        }
        void CreateReferences()
        {
            regions.Clear();
            Color32[] pixels = new Color32[Width * Height];
            for (int row = 0; row < Rows; row++) for (int col = 0; col < Columns; col++)
            {
                int index = row * Columns + col;
                Fill(pixels, ColorNames[index], col * CellWidth, row * CellHeight, CellWidth, CellHeight, Colors[index]);
            }
            Fill(pixels, "TOP-LEFT magenta marker", 8, 8, 24, 24, new Color32(255, 0, 255, 255));
            Fill(pixels, "TOP-RIGHT cyan marker", Width - 32, 8, 24, 24, new Color32(0, 255, 255, 255));
            Fill(pixels, "BOTTOM-LEFT yellow marker", 8, Height - 32, 24, 24, new Color32(255, 255, 0, 255));
            Fill(pixels, "BOTTOM-RIGHT blue32-64-224 marker", Width - 32, Height - 32, 24, 24, new Color32(32, 64, 224, 255));
            byte[] raw8 = new byte[pixels.Length * 4];
            float[] rawFloat = new float[raw8.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 color = pixels[i]; int p = i * 4;
                raw8[p] = color.r; raw8[p + 1] = color.g; raw8[p + 2] = color.b; raw8[p + 3] = color.a;
                for (int channel = 0; channel < 4; channel++) rawFloat[p + channel] = raw8[p + channel] / 255f;
            }
            srgbReference = new Texture2D(Width, Height, TextureFormat.RGBA32, false, false)
                { name = "Known encoded Color32 - default sRGB GUI", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            encodedFloatReference = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true)
                { name = "Known encoded Color32 - session float GUI", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            srgbReference.SetPixelData(raw8, 0); srgbReference.Apply(false, false);
            encodedFloatReference.SetPixelData(rawFloat, 0); encodedFloatReference.Apply(false, false);
            byte[] floatBytes = new byte[rawFloat.Length * sizeof(float)]; Buffer.BlockCopy(rawFloat, 0, floatBytes, 0, floatBytes.Length);
            if (!srgbReference.GetRawTextureData<byte>().ToArray().SequenceEqual(raw8)
                || !encodedFloatReference.GetRawTextureData<byte>().ToArray().SequenceEqual(floatBytes)
                || !GraphicsFormatUtility.IsSRGBFormat(srgbReference.graphicsFormat)
                || GraphicsFormatUtility.IsSRGBFormat(encodedFloatReference.graphicsFormat))
                throw new InvalidDataException("Reference texture storage differs from the declared raw Color32/float data or transfer formats.");
            raw8Hash = Hash(raw8); rawFloatHash = Hash(floatBytes);
        }
        void Fill(Color32[] pixels, string name, int x, int topY, int width, int height, Color32 color)
        {
            for (int y = topY; y < topY + height; y++) for (int px = x; px < x + width; px++)
                pixels[(Height - 1 - y) * Width + px] = color;
            regions.Add(new Region { name = name, sourceRectTopDown = new[] { x, topY, width, height },
                encodedRgba8 = new[] { (int)color.r, color.g, color.b, color.a },
                encodedRgbaFloat = new[] { color.r / 255f, color.g / 255f, color.b / 255f, color.a / 255f } });
        }

        void OnGUI()
        {
            GUI.Label(new Rect(16, 10, position.width - 32, 22), "Known encoded references: compare both panels to their recorded RGBA8 values", EditorStyles.boldLabel);
            GUI.Label(new Rect(16, 35, position.width - 32, 35), "Fixed 640 x 480 device pixels per panel; Point sampling, four unique corner markers. No reference transfer conversion. Screen acceptance requires an external screenshot.", EditorStyles.wordWrappedMiniLabel);
            if (GUI.Button(new Rect(16, 78, 135, 23), "Initialize / render once")) initializeRequested = true;
            using (new EditorGUI.DisabledScope(!initialized))
                if (GUI.Button(new Rect(159, 78, 135, 23), "Save geometry report")) saveRequested = true;
            if (GUI.Button(new Rect(302, 78, 155, 23), "Open live native304 view")) EndfieldNativeDisplayWindow.Open();
            float dpi = EditorGUIUtility.pixelsPerPoint;
            minSize = new Vector2(Mathf.Max(720, 2 * Width / dpi + 64), Mathf.Max(470, 145 + Height / dpi + 110));
            float panelWidth = Width / dpi, panelHeight = Height / dpi;
            Rect left = new Rect(Snap(16, dpi), Snap(145, dpi), panelWidth, panelHeight);
            Rect right = new Rect(Snap(left.xMax + 32, dpi), left.y, panelWidth, panelHeight);
            GUI.Label(new Rect(left.x, 110, panelWidth, 34), "LEFT: default GUI.DrawTexture\nsRGB RGBA32 reference", EditorStyles.wordWrappedMiniLabel);
            GUI.Label(new Rect(right.x, 110, panelWidth, 34), "RIGHT: session.DrawEncodedTexture\nnon-sRGB encoded RGBAFloat reference", EditorStyles.wordWrappedMiniLabel);
            if (initialized && Event.current.type == EventType.Repaint)
            {
                Color oldColor = GUI.color;
                try
                {
                    GUI.color = Color.white;
                    GUI.DrawTexture(left, srgbReference, ScaleMode.StretchToFill, false);
                    session.DrawEncodedTexture(right, encodedFloatReference);
                    CaptureGeometry(left, right, dpi);
                }
                finally { GUI.color = oldColor; }
                if (saveRequested) { saveRequested = false; WriteReport("visible-repaint-reference"); }
            }
            float footer = left.yMax + 10;
            string status = error ?? (initialized ? "Reference ready; report is not a screen-pixel PASS. DPI " + dpi.ToString("F2") : "Waiting for the saved camera/profile initialization.");
            GUI.Label(new Rect(16, footer, position.width - 32, 42), status, EditorStyles.wordWrappedMiniLabel);
            GUI.Label(new Rect(16, footer + 44, position.width - 32, 40), lastReport ?? "A local geometry/color report will be saved after the first initialized Repaint.", EditorStyles.wordWrappedMiniLabel);
        }

        void CaptureGeometry(Rect left, Rect right, float dpi)
        {
            int generation = (geometry?.repaintGeneration ?? 0) + 1;
            geometry = new ScreenReport { repaintGeneration = generation, repaintEditorTime = EditorApplication.timeSinceStartup,
                pixelsPerPoint = dpi, windowPositionPoints = RectValues(position), leftGuiRect = RectValues(left), rightGuiRect = RectValues(right),
                leftScreenRectPoints = ScreenRect(left), rightScreenRectPoints = ScreenRect(right), guiSrgbWriteAtLastRepaint = GL.sRGBWrite,
                leftFormat = srgbReference.graphicsFormat.ToString(), rightFormat = encodedFloatReference.graphicsFormat.ToString(),
                defaultTextureSrgb = GraphicsFormatUtility.IsSRGBFormat(srgbReference.graphicsFormat),
                encodedTextureSrgb = GraphicsFormatUtility.IsSRGBFormat(encodedFloatReference.graphicsFormat),
                guiColor = new[] { GUI.color.r, GUI.color.g, GUI.color.b, GUI.color.a }, guiMatrix = MatrixValues(GUI.matrix) };
            foreach (var region in regions)
            {
                var pixels = region.sourceRectTopDown;
                Rect l = new Rect(left.x + pixels[0] / dpi, left.y + pixels[1] / dpi, pixels[2] / dpi, pixels[3] / dpi);
                Rect r = new Rect(right.x + pixels[0] / dpi, right.y + pixels[1] / dpi, pixels[2] / dpi, pixels[3] / dpi);
                Vector2 lc = GUIUtility.GUIToScreenPoint(l.center), rc = GUIUtility.GUIToScreenPoint(r.center);
                geometry.regions.Add(new Region { name = region.name, sourceRectTopDown = pixels, encodedRgba8 = region.encodedRgba8,
                    encodedRgbaFloat = region.encodedRgbaFloat, leftGuiRect = RectValues(l), rightGuiRect = RectValues(r),
                    leftScreenCenterPoints = new[] { lc.x, lc.y }, rightScreenCenterPoints = new[] { rc.x, rc.y } });
            }
        }
        void WriteReport(string phase)
        {
            if (geometry == null || output == null) return;
            try
            {
                geometry.phase = phase; geometry.utc = DateTime.UtcNow.ToString("O"); geometry.output = output; geometry.error = error;
                geometry.initialized = initialized; geometry.disposed = disposed;
                geometry.unityVersion = Application.unityVersion; geometry.gpu = SystemInfo.graphicsDeviceName;
                geometry.graphicsApi = SystemInfo.graphicsDeviceType.ToString(); geometry.activeColorSpace = QualitySettings.activeColorSpace.ToString();
                geometry.profileAsset = EndfieldNativeDisplayImport.ProfileAsset; geometry.profileFixtureSha256 = profile?.fixtureSha256;
                geometry.candidate = profile?.candidates?[0]?.label; geometry.editorProSkin = EditorGUIUtility.isProSkin;
                geometry.referenceRgba8Sha256 = raw8Hash; geometry.referenceRgbaFloatSha256 = rawFloatHash;
                geometry.sessionSourceStateRestored = lastSourceStateRestored; geometry.sessionDiagnostic = diagnostic;
                geometry.sourceFrame = sourceFrame; geometry.sourceTime = sourceTime;
                geometry.sourceFiles = sourceFiles.Select(item => new FileState { path = item.Key, before = item.Value,
                    after = File.Exists(item.Key) ? EndfieldNativeDisplayImport.Hash(item.Key) : "missing" }).ToList();
                foreach (var file in geometry.sourceFiles) file.unchanged = file.before == file.after;
                geometry.sourceFilesUnchanged = geometry.sourceFiles.Count >= 4 && geometry.sourceFiles.All(item => item.unchanged);
                lastReport = Path.Combine(output, "native-display-screen-" + (++reportIndex).ToString("D3") + ".json");
                File.WriteAllText(lastReport, JsonUtility.ToJson(geometry, true));
                Debug.Log("ENDFIELD_NATIVE_DISPLAY_SCREEN_REFERENCE " + lastReport);
            }
            catch (Exception exception) { error = exception.ToString(); Debug.LogException(exception); }
        }
        static float[] RectValues(Rect rect) => new[] { rect.x, rect.y, rect.width, rect.height };
        static float Snap(float point, float dpi) => Mathf.Round(point * dpi) / dpi;
        static float[] ScreenRect(Rect rect)
        {
            Vector2 topLeft = GUIUtility.GUIToScreenPoint(rect.min), bottomRight = GUIUtility.GUIToScreenPoint(rect.max);
            return new[] { topLeft.x, topLeft.y, bottomRight.x - topLeft.x, bottomRight.y - topLeft.y };
        }
        static float[] MatrixValues(Matrix4x4 matrix)
        {
            var values = new float[16]; for (int i = 0; i < 16; i++) values[i] = matrix[i]; return values;
        }
        static string Hash(byte[] bytes)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
        }
        void DisposeGraphics()
        {
            session?.Dispose(); session = null;
            if (srgbReference != null) Object.DestroyImmediate(srgbReference);
            if (encodedFloatReference != null) Object.DestroyImmediate(encodedFloatReference);
            srgbReference = encodedFloatReference = null; initialized = false; disposed = true;
        }
    }
}
