using HoUrpExtension.Debugging;
namespace HoUrpExtension.CharacterShadow
{
    public static class HoCharacterShadowDebugViewInfo
    {

        public static readonly HoDebugViewInfo[] Views = HoDebugGrid.EnumViews<HoCharacterShadowDebugMode>(
            "CharacterShadow", "Hidden/Ho-CharacterShadow/Debug",
            "Packages/com.hoshader.urp-extension/Runtime/Lighting/Shadows/Character/Resources/HoUrpExtension/HoCharacterShadowDebug.shader");
    }
}
