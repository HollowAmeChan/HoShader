using UnityEngine;
using HoLive.Fixtures;
using HoLive.Audience;
using HoLive.Control;

namespace HoLive.Samples
{
    /// <summary>Drop this on an empty object, bind Fixtures.asset and Performance.json, then enter Play.</summary>
    public sealed class HoLiveExample : MonoBehaviour
    {
        public HoFixtureLibrary library;
        public TextAsset performance;
        public Transform artist;
        public bool autoPlay = true;
        public HoLiveRig Rig { get; private set; }

        void Start()
        {
            if (!performance || !library)
            {
                Debug.LogError("Assign the HoLive fixture library and Performance.json.", this);
                return;
            }

            var heads = new HoFixture[6];
            for (int i = 0; i < heads.Length; ++i)
            {
                var spot = library.Create(transform, $"front-{i+1:00}", HoFixtureModel.Spot,
                    new Vector3((i - 2.5f)*1.32f, 4.2f, -1.5f), true);
                heads[i] = spot;
            }
            var block = HoAudienceLayout.Default;
            block.rows = 9;
            block.columns = 24;
            block.step = .16f;
            var section = HoAudienceSection.Create(transform, "floor-A", new Vector3(0,-1.45f,-4),
                Quaternion.identity, block, library.audience);

            Rig = gameObject.AddComponent<HoLiveRig>();
            Rig.library = library;
            Rig.groups = new[] {
                new HoGroup { id="front", follow=artist ? artist : transform, fixtures=heads },
                new HoGroup { id="floor", audience=new[] { section } }
            };
            Rig.Load(performance.text);
            Rig.SetFrame(0);
            Rig.autoPlay = autoPlay;
        }
    }
}
