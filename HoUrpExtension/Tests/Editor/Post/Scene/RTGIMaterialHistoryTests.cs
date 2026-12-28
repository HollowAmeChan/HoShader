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

        [Test]
        public void OpaqueFallbackDoesNotCopyForeignPropertiesOrBecomeAColoredSurface()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.IsNotNull(shader);
            var first = new Material(shader);
            var second = new Material(shader);
            try
            {
                first.SetTexture("_BaseMap", Texture2D.blackTexture);
                second.SetTexture("_BaseMap", Texture2D.grayTexture);
                using var profile = new HoRTGISecondaryMaterials(Shader.Find("Hidden/HoUrpExtension/RTGI/SecondaryMaterial"));
                profile.BeginFrame();
                Material hit = profile.Resolve(first);
                Assert.AreSame(hit, profile.Resolve(first));
                Assert.AreSame(hit, profile.Resolve(second));
                Assert.AreNotSame(first, hit);
                Assert.AreEqual(0f, hit.GetFloat("_HoRTGISecondarySupported"));
                Assert.AreEqual(0f, hit.GetFloat("_HoRTGICutout"));
                Assert.AreEqual(2, profile.Rejections.Count, "Keep a diagnostic for each source material.");
                profile.EndFrame();

                profile.BeginFrame();
                Assert.AreSame(hit, profile.Resolve(second));
                profile.EndFrame();
                Assert.IsTrue(hit, "Retiring one source must not destroy a shared occluder.");
                Assert.AreSame(Texture2D.blackTexture, first.GetTexture("_BaseMap"));
                Assert.AreSame(Texture2D.grayTexture, second.GetTexture("_BaseMap"));
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test, Category("MaterialPackageIntegration")]
        public void SwitchingShaderRetiresOnlyTheFormerShadedAdapter()
        {
            var shader = Shader.Find("Ho/Cloth/URP/Cloth");
            Assert.IsNotNull(shader);
            var source = new Material(shader);
            try
            {
                using var profile = new HoRTGISecondaryMaterials(Shader.Find("Hidden/HoUrpExtension/RTGI/SecondaryMaterial"));
                profile.BeginFrame();
                Material shaded = profile.Resolve(source);
                Assert.AreEqual(1f, shaded.GetFloat("_HoRTGISecondarySupported"));
                profile.EndFrame();

                source.shader = Shader.Find("Universal Render Pipeline/Unlit");
                profile.BeginFrame();
                Material blocker = profile.Resolve(source);
                Assert.AreNotSame(shaded, blocker);
                Assert.IsTrue(shaded, "Retire adapters only after updating the acceleration structure.");
                profile.EndFrame();
                Assert.IsFalse(shaded);
                Assert.IsTrue(blocker);

                source.shader = shader;
                profile.BeginFrame();
                Material restored = profile.Resolve(source);
                Assert.AreNotSame(blocker, restored);
                Assert.AreEqual(1f, restored.GetFloat("_HoRTGISecondarySupported"));
                Assert.AreEqual(0f, blocker.GetFloat("_HoRTGISecondarySupported"));
                profile.EndFrame();
            }
            finally { Object.DestroyImmediate(source); }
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
