namespace HoUrpExtension.PostProcessing
{
    /// <summary>Halftone pattern family. Mirrored by <c>Halftone.shader</c>; keep the numbering.</summary>
    public enum ColorLayerHalftoneMode
    {
        /// <summary>Ordered dithering with a Bayer matrix (2x2 / 3x3 / 4x4 / 8x8).</summary>
        Bayer = 0,
        /// <summary>Round AM screen dot; area proportional to tone until the dots touch.</summary>
        Round = 1,
        /// <summary>Square dot; cell coverage is exactly the tone.</summary>
        Square = 2,
        /// <summary>Diamond/elliptical dot; chains at 50% like a real print screen.</summary>
        Diamond = 3,
        /// <summary>Line screen (engraving style); coverage is exactly the tone.</summary>
        Line = 4
    }

    /// <summary>Which quantity of the incoming pixel indexes the screen.</summary>
    /// <remarks>Same encoding as the GradientMap effect's input source, so the two agree.</remarks>
    public enum ColorLayerHalftoneInput
    {
        Luminance = 0,
        Red = 1,
        Green = 2,
        Blue = 3,
        Maximum = 4,
        Average = 5,
        Saturation = 6
    }

    /// <summary>How the ink/paper pair is combined with the incoming image.</summary>
    public enum ColorLayerHalftoneComposite
    {
        /// <summary>Print the ink colour over the image; untouched where there is no ink.</summary>
        OverInk = 0,
        /// <summary>Two-colour print: the image is replaced by ink/paper (pop art, B/W comic).</summary>
        TwoTone = 1,
        /// <summary>Overprint: the image keeps its shading and is tinted by the ink/paper ramp.</summary>
        Multiply = 2,
        /// <summary>Screen: the dots keep the image colour, the gaps take the paper tint.</summary>
        Mask = 3
    }
}
