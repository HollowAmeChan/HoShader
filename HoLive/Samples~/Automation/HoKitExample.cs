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
        // Cue colours are local to this example. Unplayed stock fixtures remain white.
        [ColorUsage(false, true)] public Color accentA = new Color(.81f, .66f, 1);
        [ColorUsage(false, true)] public Color accentB = new Color(1, .78f, .86f);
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
                if (state.cells.mix <= 0 && state.color == Color.white)
                {
                    bool matrix = lamp.model == HoFixtureModel.Matrix25;
                    state.color = matrix ? accentA : accentB;
                    state.lensPower = matrix ? 1.15f : 1.72f;
                    state.cells = new HoLensCells(-1, matrix ? 0x1151151 : 0x303, matrix ? accentB : accentA);
                }
                var pattern = state.cells.Shift(lamp.CellCount, direction * (int)(t.Beat * rate));
                lamp.PaintLens(state.color, state.lensPower, t, pattern);
            }
        }
    }
}
