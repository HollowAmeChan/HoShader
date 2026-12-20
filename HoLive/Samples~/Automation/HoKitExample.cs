using UnityEngine;
using HoLive.Control;
using HoLive.Fixtures;

namespace HoLive.Samples
{
    /// <summary>The Equipment Stage prefab. One clock drives the addressed kits and four optional back lights.</summary>
    [RequireComponent(typeof(HoLiveRig))]
    public sealed class HoKitExample : MonoBehaviour
    {
        public TextAsset lighting;
        public HoFixture[] accents;
        public bool autoPlay = true;
        public HoLiveRig Rig { get; private set; }

        void Start()
        {
            if (!Rig) Sample(0);
        }

        void Update()
        {
            if (autoPlay && Rig) Sample(Rig.Seconds + Time.deltaTime);
        }

        public void Sample(double seconds)
        {
            if (!Rig)
            {
                if (!lighting) throw new System.InvalidOperationException("Assign KitLighting.json.");
                var rig = GetComponent<HoLiveRig>();
                rig.LoadByAddress(lighting.text, transform);
                rig.autoPlay = false;
                Rig = rig;
            }
            Rig.Sample(seconds);
            if (accents == null) return;
            var sheet = Rig.Sheet;
            var t = new HoLiveTime(Rig.Seconds, sheet.bpm, sheet.beatZero, sheet.fps);
            foreach (var lamp in accents)
            {
                if (!lamp || Rig.Controls(lamp)) continue;
                int rate = lamp.model == HoFixtureModel.Matrix25 ? 2 : 3;
                int direction = lamp.transform.localPosition.x < 0 ? -1 : 1;
                var state = lamp.initial;
                var pattern = state.cells.Shift(lamp.CellCount, direction * (int)(t.Beat * rate));
                lamp.PaintLens(state.color, state.lensPower, t, pattern);
            }
        }
    }
}
