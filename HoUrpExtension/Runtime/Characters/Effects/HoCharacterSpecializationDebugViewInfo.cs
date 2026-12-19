using HoUrpExtension.Debugging;
namespace HoUrpExtension.CharacterSpecialization
{
    public static class HoCharacterSpecializationDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoCharacterSpecializationDebugMode>(
            "CharacterSpecialization", "Hidden/HoUrpExtension/Characters/Composite",
            "Packages/com.hoshader.urp-extension/Runtime/Characters/Effects/Resources/HoUrpExtension/HoCharacterSpecializationComposite.shader",
            "Eye Color", "Eye Alpha", "Eye Reveal", "Hair Shadow", "FHD Source Mask", "FHD Blur Mask", "FHD Blur Color",
            "FHD Mask", "Outline Source", "Outline Blur", "Outline Mask", "Outline Normal", "EnhOutline Src",
            "EnhOutline Blur", "EnhOutline Fog", "Eye Angle", "Ref Frame", "FHD Face Lit", "FHD Blur Lit", "FHD Tint Lit", "FHD Composite",
            "Hair Direction");
    }
}
