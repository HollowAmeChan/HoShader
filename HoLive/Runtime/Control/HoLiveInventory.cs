using System;
using System.Collections.Generic;
using UnityEngine;
using HoLive.Fixtures;
using HoLive.Audience;

namespace HoLive.Control
{
    /// <summary>Read-only snapshot for authoring tools. Positions and directions are local to the supplied stage.</summary>
    [Serializable]
    public sealed class HoLiveInventory
    {
        [Serializable]
        public struct Fixture
        {
            public string address, model, output;
            public int cells;
            public Vector3 position, up;
            public bool active;
        }

        [Serializable]
        public struct Section
        {
            public string address;
            public int rows, columns, people, sticks;
            public Vector3 position, forward;
            public bool distant, active, generated;
        }

        public int version = 1;
        public Fixture[] fixtures;
        public Section[] audience;

        public static HoLiveInventory Capture(Transform root)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            var lamps = root.GetComponentsInChildren<HoFixture>(true);
            var sections = root.GetComponentsInChildren<HoAudienceSection>(true);
            var data = new HoLiveInventory {
                fixtures = new Fixture[lamps.Length], audience = new Section[sections.Length]
            };
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < lamps.Length; ++i)
            {
                var lamp = lamps[i];
                if (string.IsNullOrWhiteSpace(lamp.address) || !used.Add(lamp.address))
                    throw new InvalidOperationException($"Missing or duplicate fixture address '{lamp.address}'.");
                var output = !lamp.lamp ? HoFixtureOutput.Lens :
                    lamp.volume ? HoFixtureOutput.Volume : HoFixtureOutput.Surface;
                data.fixtures[i] = new Fixture {
                    address = lamp.address, model = lamp.model.ToString(), cells = lamp.CellCount,
                    output = output.ToString(), active = lamp.isActiveAndEnabled,
                    position = root.InverseTransformPoint(lamp.transform.position),
                    up = root.InverseTransformDirection(lamp.transform.up)
                };
            }
            used.Clear();
            for (int i = 0; i < sections.Length; ++i)
            {
                var zone = sections[i];
                if (string.IsNullOrWhiteSpace(zone.address) || !used.Add(zone.address))
                    throw new InvalidOperationException($"Missing or duplicate audience address '{zone.address}'.");
                bool ready = zone.GeneratedMesh;
                data.audience[i] = new Section {
                    address = zone.address, rows = zone.layout.rows, columns = zone.layout.columns,
                    people = ready ? zone.People : 0, sticks = ready ? zone.Sticks : 0,
                    distant = zone.layout.distant, active = zone.isActiveAndEnabled, generated = ready,
                    position = root.InverseTransformPoint(zone.transform.position),
                    forward = root.InverseTransformDirection(zone.transform.forward)
                };
            }
            // A sibling reorder must not change the input used by a generator.
            Array.Sort(data.fixtures, (a,b) => string.CompareOrdinal(a.address,b.address));
            Array.Sort(data.audience, (a,b) => string.CompareOrdinal(a.address,b.address));
            return data;
        }
    }
}
