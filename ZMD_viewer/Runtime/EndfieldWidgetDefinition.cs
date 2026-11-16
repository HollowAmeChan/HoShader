using System;
using UnityEngine;

namespace HoShader.ZMD.Viewer
{
    /// <summary>Data-only definition for an audited attached/widget asset.
    /// It is deliberately separate from an actor definition and is not scene
    /// playable until a target attachment and render contract are supplied.</summary>
    [CreateAssetMenu(menuName = "HoShader/Endfield/Widget definition")]
    public sealed class EndfieldWidgetDefinition : ScriptableObject
    {
        public string characterId, displayName, rootName;
        public GameObject model;
        public Texture2D[] textures = Array.Empty<Texture2D>();
        public EndfieldMotionEntry[] motions = Array.Empty<EndfieldMotionEntry>();
        [TextArea] public string sourceEvidence;
        [TextArea] public string boundary;
        public bool widgetOnly = true;
    }
}
