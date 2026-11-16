using System;
using UnityEngine;

namespace HoShader.ZMD.Viewer
{
    /// <summary>
    /// Persistent scene-local registration for an audited effect timeline.
    /// The component is deliberately a contract marker; it never discovers
    /// source prefabs or silently enables an unreviewed effect.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndfieldEffectBinding : MonoBehaviour
    {
        public string characterId;
        public string sourceSequence;
        [TextArea] public string sourceEvidence;
        public EndfieldEffectTimeline timeline;

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrWhiteSpace(characterId)
                    && !string.IsNullOrWhiteSpace(sourceSequence)
                    && !string.IsNullOrWhiteSpace(sourceEvidence)
                    && timeline != null
                    && timeline.animator != null
                    && timeline.effectContainer != null
                    && timeline.cues != null
                    && timeline.cues.Length > 0;
            }
        }
    }
}
