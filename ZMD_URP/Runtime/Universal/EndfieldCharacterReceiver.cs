using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Identifies the one live actor whose classified receiver buffers
    /// belong to this camera. No captured pose or alternate material is used.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EndfieldCharacterReceiver : MonoBehaviour
    {
        public Transform subject;
        [Tooltip("Role index within the native role atlas. The current preview contains one actor (index zero).")]
        [Range(0, 7)] public int roleIndex;
        public bool generateReceivers = true;
    }
}
