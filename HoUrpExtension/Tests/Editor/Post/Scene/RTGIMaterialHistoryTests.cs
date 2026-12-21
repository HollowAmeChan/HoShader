using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using HoUrpExtension.RTGI;

namespace HoUrpExtension.Tests
{
    public sealed class RTGIMaterialHistoryTests
    {
        [TestCase("Unsupported", 0)]
        [TestCase("Environment", 2)]
        [TestCase("Cloth", 3)]
        [TestCase("Hair", 4)]
        [TestCase("Skin", 5)]
        [TestCase("Eye", 6)]
        public void MaterialIdsMatchHitShaderContract(string family, int expected)
        {
            var type = typeof(HoRTGIRendererFeature).Assembly.GetType("HoUrpExtension.RT.HoRTMaterialFamily", true);
            Assert.That((int)System.Enum.Parse(type, family), Is.EqualTo(expected));
            Assert.That(System.Enum.GetNames(type).Length, Is.EqualTo(6));
        }

        [Category("MaterialPackageIntegration")]
        [TestCase("Cloth"), TestCase("Hair")]
        public void DedicatedStaticMaterialTracksColorAndTextureTransformChanges(string family)
        {
            var shader = Shader.Find("Ho/" + family + "/URP/" + family);
            Assert.That(shader, Is.Not.Null, "Install the dedicated material package in the material integration host.");
            var material = new Material(shader);
            try
            {
                string ns = "HoShader." + family + "URP.Editor";
                var gui = System.Type.GetType(ns + "." + family + "MaterialUtility, " + ns, true);
                var sync = gui.GetMethod(family == "Hair" ? "SyncSurfaceMode" : "SyncMaterial", BindingFlags.Public | BindingFlags.Static);
                Assert.That(sync, Is.Not.Null);
                sync.Invoke(null, new object[] { material });
                using var profile = new HoRTGISecondaryMaterials(Shader.Find("Hidden/HoUrpExtension/RTGI/SecondaryMaterial"));
                int Signature()
                {
                    profile.BeginFrame();
                    profile.Resolve(material);
                    profile.EndFrame();
                    return profile.Signature;
                }
                int before = Signature();
                Assert.That(HoRTGISecondaryMaterials.IsSupported(material), Is.True);
                material.SetColor("_BaseColor", Color.green);
                int colored = Signature();
                Assert.That(colored, Is.Not.EqualTo(before), "Authored color edits invalidate cached material state.");
                material.SetTextureScale("_BaseMap", new Vector2(2, 3));
                Assert.That(Signature(), Is.Not.EqualTo(colored),
                    "Texture transforms participate even when the input uses its neutral texture.");
                Assert.That(HoRTGISecondaryMaterials.IsSupported(material), Is.True);
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
