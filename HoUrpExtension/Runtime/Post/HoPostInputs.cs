using System;

namespace HoUrpExtension.PostProcessing
{
    // Resource needs are declared once. The feature requests the union for the camera
    // and the pass binds only the subset needed for each draw.
    [Flags]
    internal enum HoPostInputs
    {
        None = 0,
        Scene = 1,
        Coverage = 2,
        Geometry = 4,
        Outline = 8,
        Sky = 16,
        Subject = 32,
        CameraDepth = 64,
        CameraNormals = 128,
        OutlineDepth = 256,
        Preview = 512,
        Motion = 1024,
        FaceProtection = 2048
    }
}
