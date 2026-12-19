using System.Collections.Generic;
using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.GeometryData;
using HoUrpExtension.CharacterShadow;
using HoUrpExtension.GTAO;
using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.ImageProcess;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.ScreenProcess;
using HoUrpExtension.Shadows;
using HoUrpExtension.SubsurfaceScattering;
using HoUrpExtension.SurfaceBuffer;

namespace HoUrpExtension.Debugging
{
    public static class HoDebugViewRegistry
    {
        public static HoDebugViewInfo[] SystemViews => HoAdaptiveProbeVolumeDebugViewInfo.Views;

        public static IReadOnlyList<HoDebugViewInfo> AllViews
        {
            get
            {
                List<HoDebugViewInfo> views = new List<HoDebugViewInfo>();
                AddRange(views, HoAdaptiveProbeVolumeDebugViewInfo.Views);
                AddRange(views, HoObjectBufferDebugViewInfo.Views);
                AddRange(views, HoGeometryBufferDebugViewInfo.Views);
                AddRange(views, HoSubsurfaceScatteringDebugViewInfo.Views);
                AddRange(views, HoSurfaceBufferDebugViewInfo.Views);
                AddRange(views, HoGTAODebugViewInfo.Views);
                AddRange(views, HoGeometryDataDebugViewInfo.Views);
                AddRange(views, HoCharacterShadowDebugViewInfo.Views);
                AddRange(views, HoShadowsDebugViewInfo.Views);
                AddRange(views, HoCharacterSpecializationDebugViewInfo.Views);
                AddRange(views, ScreenProcessDebugViewInfo.Views);
                AddRange(views, ImageProcessDebugViewInfo.Views);
                AddRange(views, HoUrpExtension.Atmosphere.HoAtmosphereDebugViewInfo.Views);
                AddRange(views, HoUrpExtension.VolumeLight.HoVolumeLightDebugViewInfo.Views);
                AddRange(views, HoUrpExtension.RTDI.HoRTDIDebugViewInfo.Views);
                AddRange(views, HoUrpExtension.RTGI.HoRTGIDebugViewInfo.Views);
                AddRange(views, HoUrpExtension.RTShadow.HoRTShadowDebugViewInfo.Views);
                return views;
            }
        }

        public static IReadOnlyList<HoDebugViewInfo> ShaderCollectionViews
        {
            get
            {
                List<HoDebugViewInfo> views = new List<HoDebugViewInfo>();
                foreach (HoDebugViewInfo view in AllViews)
                {
                    if (view.RequiresShaderCollection && view.HasShader)
                    {
                        views.Add(view);
                    }
                }

                views.Add(new HoDebugViewInfo("DebugGrid", "debug-grid.overlay", "Labels", 0,
                    "Hidden/HoUrpExtension/Debug/GridOverlay",
                    "Packages/com.hoshader.urp-extension/Runtime/Preview/Shaders/HoDebugGridOverlay.shader", true, "Grid labels unavailable."));
                return views;
            }
        }

        private static void AddRange(List<HoDebugViewInfo> destination, HoDebugViewInfo[] source)
        {
            for (int i = 0; i < source.Length; i++)
            {
                destination.Add(source[i]);
            }
        }
    }
}
