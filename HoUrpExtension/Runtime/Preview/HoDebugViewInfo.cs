namespace HoUrpExtension.Debugging
{
    public readonly struct HoDebugViewInfo
    {
        public readonly string ShortName;
        public readonly int ModeValue;

        public HoDebugViewInfo(string shortName, int modeValue)
        {
            ShortName = shortName;
            ModeValue = modeValue;
        }
    }
}
