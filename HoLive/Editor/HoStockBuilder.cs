using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using HoLive.Fixtures;
using HoShader.EffectURP;
using HoShader.EnvironmentURP.Editor;
using Object = UnityEngine.Object;

namespace HoLive.Editor
{
    /// <summary>Source checkout build step. Consumers only need the resulting assets and prefabs.</summary>
    public static class HoStockBuilder
    {
        public const string Root = "Packages/com.hollow.holive/Runtime/Stock";
        public const string LibraryPath = Root + "/Fixtures.asset";
        public static HoFixtureLibrary Load()
        {
            var value = AssetDatabase.LoadAssetAtPath<HoFixtureLibrary>(LibraryPath);
            if (!value) throw new InvalidOperationException("Missing HoLive stock. Restore the package or run HoStockBuilder.Bake in its local checkout.");
            return value;
        }

        internal static T Save<T>(T value, string path) where T : Object
        {
            path = Root + "/" + path;
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            value.name = Path.GetFileNameWithoutExtension(path);
            if (!old)
            {
                AssetDatabase.CreateAsset(value, path);
                if (!EditorUtility.IsPersistent(value)) throw new IOException(path);
                return value;
            }
            EditorUtility.CopySerialized(value, old);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(value);
            return old;
        }

        static Material Body(string name, string html, float metallic, float smoothness, float glow = 0)
        {
            var m = new Material(Shader.Find("Ho/Environment/URP/Lit"));
            HoStageSurfacePresets.Apply(m, HoStageSurface.Fixture);
            ColorUtility.TryParseHtmlString("#" + html, out var c);
            m.SetColor("_BaseColor", c.linear);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_ReceiveShadows", 0);
            m.SetFloat("_UseShadow", 0);
            if (glow > 0)
            {
                m.SetFloat("_UseEmission", 1);
                m.SetColor("_EmissionColor", c.linear * glow);
            }
            return Save(m, "Finishes/" + name + ".mat");
        }

        static Texture2D Mask(int kind, string label)
        {
            const int size = 192;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                float u = ((x + .5f) / size - .5f) * 2, v = ((y + .5f) / size - .5f) * 2;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float signed;
                switch (kind)
                {
                    case 0: signed = Mathf.Cos(v * Mathf.PI * 5) / 15f; break;
                    case 1: signed = Mathf.Max(.093f - r, Mathf.Cos(9 * a) * r * .09f); break;
                    case 2:
                        float theta = Mathf.Round(a * 4 / Mathf.PI) * Mathf.PI * .25f;
                        signed = Mathf.Max(.153f - r, .12f - new Vector2(u - .56f * Mathf.Cos(theta), v - .56f * Mathf.Sin(theta)).magnitude);
                        break;
                    default: signed = .076f - Mathf.Abs(r - .55f); break;
                }
                float pass = Mathf.Clamp01(.5f + Mathf.Min(signed, .96f - r) * 42);
                byte value = (byte)Mathf.RoundToInt(255 * pass);
                pixels[y * size + x] = new Color32(value, value, value, value);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return Save(tex, "Gobos/" + label + ".asset");
        }

        internal static void CreateFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string dir = Path.GetDirectoryName(path).Replace('\\','/');
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(dir, Path.GetFileName(path))))
                throw new IOException("Unable to create " + path);
        }

        public static void Bake()
        {
            CreateFolder(Root);
            foreach (var folder in new[]{"Finishes","Gobos","Meshes","Prefabs"}) CreateFolder(Root + "/" + folder);
            var catalog = ScriptableObject.CreateInstance<HoFixtureLibrary>();
            catalog.finishes = new[]
            {
                Body("Graphite", "333843", .52f, .47f),
                Body("Rubber", "14171C", .075f, .33f),
                Body("Alloy", "8E99A9", .78f, .69f),
                Body("Brass", "D0974E", .69f, .69f),
                OpticalGlass(),
                Body("Display", "28ADCE", .05f, .67f, .54f)
            };
            catalog.emission = Optics();
            var audience = Shader.Find("Hidden/HoLive/Audience");
            if (audience) catalog.audience = Save(new Material(audience), "Finishes/Audience.mat");
            catalog.gobos = new[]{Mask(0, "Slats"), Mask(1, "Fan"), Mask(2, "Dots"), Mask(3, "Annulus")};
            BakeFixtures(catalog, 0);
            HoPropBuilder.Bake();
        }

        static Material OpticalGlass() => Body("Optical", "414248", .59f, .9f, .032f);

        static Material Optics()
        {
            var emission = new Material(Shader.Find("Ho/Effect/URP/Stage Marquee"));
            HoStagePresets.ApplyMarquee(emission, Color.white, 1, 120, 0, 0);
            emission.SetFloat("_Cull", 2);
            emission.SetFloat("_Falloff", .9f);
            if (emission.HasProperty("_OpticDetail")) emission.SetFloat("_OpticDetail", .87f);
            emission.SetColor("_EdgeColor", new Color(.029f, .029f, .029f));
            return Save(emission, "Finishes/Optics.mat");
        }

        /// <summary>Append the seven scenic heads and refresh only the optical finishes and three light kits.</summary>
        public static void BakeScenicFixtures()
        {
            var catalog = Object.Instantiate(Load());
            Array.Resize(ref catalog.sets, HoFixtureLibrary.Variants);
            catalog.finishes[(int)HoFixtureFinish.Glass] = OpticalGlass();
            catalog.emission = Optics();
            BakeFixtures(catalog, (int)HoFixtureModel.Bank8);
            HoKitBuilder.ResetStockLightColours();
            AssetDatabase.SaveAssets();
        }

        static void BakeFixtures(HoFixtureLibrary catalog, int first)
        {
            for (int id = first; id < HoFixtureLibrary.ModelCount; id++)
            for (int variant = 0; variant < 4; variant++)
            {
                var model = (HoFixtureModel)id;
                bool hanging = (variant & 1) != 0, compact = (variant & 2) != 0;
                var geometry = HoFixtureGeometry.Build(model, hanging, compact);
                string prefix = "Meshes/" + model + (compact ? " Compact " : " ");
                geometry.Base.Mesh = Save(geometry.Base.Mesh, prefix + (hanging ? "Clamp" : "Base") + ".asset");
                if (hanging)
                {
                    var standing = catalog.sets[HoFixtureLibrary.Index(model, false, compact)];
                    Object.DestroyImmediate(geometry.Pan.Mesh);
                    Object.DestroyImmediate(geometry.Tilt.Mesh);
                    Object.DestroyImmediate(geometry.Lens);
                    geometry.Pan = standing.Pan; geometry.Tilt = standing.Tilt; geometry.Lens = standing.Lens;
                }
                else
                {
                    geometry.Pan.Mesh = Save(geometry.Pan.Mesh, prefix + "Pan.asset");
                    geometry.Tilt.Mesh = Save(geometry.Tilt.Mesh, prefix + "Tilt.asset");
                    geometry.Lens = Save(geometry.Lens, prefix + "Lens.asset");
                }
                catalog.sets[HoFixtureLibrary.Index(model, hanging, compact)] = geometry;
            }
            catalog = Save(catalog, "Fixtures.asset");
            for (int id = first; id < HoFixtureLibrary.ModelCount; id++)
            for (int mount = 0; mount < 2; mount++)
            {
                var model = (HoFixtureModel)id;
                bool hanging = mount == 1;
                string label = model + (hanging ? " Hanging" : " Floor");
                var rig = catalog.Create(null, label, model, Vector3.zero, hanging);
                try
                {
                    if (!PrefabUtility.SaveAsPrefabAsset(rig.gameObject, Root + "/Prefabs/" + label + ".prefab"))
                        throw new IOException(label);
                }
                finally { Object.DestroyImmediate(rig.gameObject); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[HoLive] Fixture library has {catalog.sets.Length} body variants and {HoFixtureLibrary.ModelCount * 2} prefabs.");
        }

        /// <summary>Refresh the additional lights without rewriting the original meshes or materials.</summary>
        public static void BakeAdditionalFixtures()
        {
            var catalog = Object.Instantiate(Load());
            Array.Resize(ref catalog.sets, HoFixtureLibrary.Variants);
            BakeFixtures(catalog, 4);
        }
    }
}
