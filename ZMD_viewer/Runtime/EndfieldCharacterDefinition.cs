using System;
using UnityEngine;

namespace HoShader.ZMD.Viewer
{
    [Serializable]
    public sealed class EndfieldMotionEntry
    {
        public string id, displayName, category, source, provenance, bindingStatus;
        public AnimationClip clip;
        public bool loop;
        public bool IsPlayable => clip != null && !string.IsNullOrEmpty(bindingStatus)
            && bindingStatus.StartsWith("verified", StringComparison.Ordinal);
    }

    [CreateAssetMenu(menuName = "HoShader/Endfield/Character definition")]
    public sealed class EndfieldCharacterDefinition : ScriptableObject
    {
        public string characterId, displayName;
        [TextArea] public string sourceEvidence;
        public float height = 1.7f;
        public EndfieldMotionEntry[] motions = Array.Empty<EndfieldMotionEntry>();
    }
}
