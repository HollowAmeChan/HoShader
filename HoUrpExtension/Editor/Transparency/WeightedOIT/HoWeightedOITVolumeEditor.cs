using HoUrpExtension.OIT;
using UnityEditor;
using UnityEditor.Rendering;

namespace HoUrpExtension.Editor.OIT
{
    [CustomEditor(typeof(HoWeightedOITVolume))]
    internal sealed class HoWeightedOITVolumeEditor : HoVolumeComponentEditor
    {
        private SerializedDataParameter enable;

        public override void OnEnable()
        {
            var fetch = new PropertyFetcher<HoWeightedOITVolume>(serializedObject);
            enable = Unpack(fetch.Find(x => x.enable));
        }

        public override void OnInspectorGUI()
        {
            PropertyField(enable);
        }
    }
}
