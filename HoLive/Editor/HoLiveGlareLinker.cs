using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using UnityEngine;

namespace HoLive.Editor
{
    // The runtime also loads with older renderers. Keep the optional API when managed stripping is enabled.
    internal sealed class HoLiveGlareLinker : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            if (!HoLiveGlare.Supported) return null;
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/HoLive"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, data.target + "-Glare.xml");
            File.WriteAllText(path, "<linker><assembly fullname=\"HoUrpExtension.Runtime\">" +
                "<type fullname=\"HoUrpExtension.VolumeLight.HoLightOptics\" preserve=\"methods\"/>" +
                "</assembly></linker>");
            return path;
        }
    }
}
