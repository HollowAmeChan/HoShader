using System;
using UnityEngine;
using UnityEngine.Rendering;
using HoUrpExtension.VolumeLight;

namespace HoLive.Fixtures
{
    public enum HoFixtureOutput { Lens, Surface, Volume }

    /// <summary>Serialized meshes shared by every fixture. These are generation inputs, not live dependencies of an instance.</summary>
    public sealed class HoFixtureLibrary : ScriptableObject
    {
        public const int ModelCount = (int)HoFixtureModel.Petal7 + 1;
        public const int Variants = ModelCount * 4;
        public HoFixtureSet[] sets = new HoFixtureSet[Variants];
        public Material[] finishes;
        public Material emission;
        public Material audience;
        public Texture2D[] gobos;

        // Keep the first 16 serialized slots stable. Each additional model appends four variants.
        public static int Index(HoFixtureModel model, bool hanging, bool compact)
        {
            int id = (int)model;
            if ((uint)id >= ModelCount) throw new ArgumentOutOfRangeException(nameof(model));
            return id < 4
                ? id + (hanging ? 4 : 0) + (compact ? 8 : 0)
                : id * 4 + (hanging ? 1 : 0) + (compact ? 2 : 0);
        }

        public HoFixture Create(Transform parent, string address, HoFixtureModel model, Vector3 position,
            bool hanging = false, HoFixtureOutput output = HoFixtureOutput.Volume, bool compact = false,
            int layer = 0, float yaw = 0f, float scale = 1f)
            => Build(parent, address, model, position, hanging, output, compact, layer, yaw, scale, true);

        /// <summary>Rebuild an older procedural show with the original point-cone defaults.</summary>
        public HoFixture CreateLegacy(Transform parent, string address, HoFixtureModel model, Vector3 position,
            bool hanging = false, HoFixtureOutput output = HoFixtureOutput.Volume, bool compact = false,
            int layer = 0, float yaw = 0f, float scale = 1f)
            => Build(parent, address, model, position, hanging, output, compact, layer, yaw, scale, false);

        HoFixture Build(Transform parent, string address, HoFixtureModel model, Vector3 position, bool hanging,
            HoFixtureOutput output, bool compact, int layer, float yaw, float scale, bool lensDefaults)
        {
            if (layer < 0 || layer > 31) throw new ArgumentOutOfRangeException(nameof(layer));
            if (!(scale > 0) || !float.IsFinite(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
            if ((uint)output > (uint)HoFixtureOutput.Volume) throw new ArgumentOutOfRangeException(nameof(output));
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("A fixture needs an address.", nameof(address));
            int index = Index(model, hanging, compact);
            var set = sets != null && index < sets.Length ? sets[index] : null;
            if (set == null || !set.Lens || !emission) throw new InvalidOperationException("Bake the fixture library before instancing.");
            Transform Child(Transform owner, string label, Vector3 offset)
            {
                var go = new GameObject(label) { layer = layer };
                go.transform.SetParent(owner, false);
                go.transform.localPosition = offset;
                return go.transform;
            }
            MeshRenderer Part(Transform owner, Mesh mesh, Material[] materials)
            {
                owner.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = owner.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return renderer;
            }
            void Body(Transform owner, HoFixturePart p)
            {
                var surfaces = new Material[p.Slots.Length];
                for (int i = 0; i < surfaces.Length; i++) surfaces[i] = finishes[(int)p.Slots[i]];
                Part(owner, p.Mesh, surfaces);
            }
            Transform root = Child(parent, address, position);
            root.localScale = Vector3.one * scale;
            root.localRotation = Quaternion.Euler(0, yaw, hanging ? 180 : 0);
            var rig = root.gameObject.AddComponent<HoFixture>();
            rig.address = address;
            rig.model = model;
            rig.pan = Child(root, "Pan", set.PanPivot);
            rig.tilt = Child(rig.pan, "Tilt", set.TiltPivot);
            Body(root, set.Base);
            Body(rig.pan, set.Pan);
            Body(rig.tilt, set.Tilt);
            rig.lens = Part(Child(rig.tilt, "Optics", Vector3.zero), set.Lens, new[] { emission });
            rig.emitter = Child(rig.tilt, "Emitter", set.Emitter);
            var s = HoFixtureState.Default;
            // Keep a neutral, legible reflector when a standalone lamp is dropped
            // onto a stage. Explicit cue power and authored colours take priority.
            s.lensPower = 1.12f;
            switch (model)
            {
                case HoFixtureModel.Wash: s.angle = 30; s.core = .45f; s.beamPower = 120; break;
                case HoFixtureModel.Blinder: s.angle = 42; s.core = .76f; s.lightPower = 22; s.beamPower = 50; break;
                case HoFixtureModel.Strip: s.angle = 65; s.core = .33f; s.lightPower = 9; s.beamPower = 0; break;
                case HoFixtureModel.Beam: s.angle = 5; s.core = .73f; s.airAngle = 3.8f; break;
                case HoFixtureModel.Par: s.angle = 17; s.core = .64f; s.lightPower = 14; s.beamPower = 86; break;
                case HoFixtureModel.Par7: s.angle = 28; s.core = .55f; s.lightPower = 11; s.beamPower = 42; break;
                case HoFixtureModel.Duo: s.angle = 44; s.core = .72f; s.lightPower = 12; s.beamPower = 35; break;
                case HoFixtureModel.Mini9: s.angle = 46; s.core = .56f; s.lightPower = 7; s.beamPower = 0; break;
                case HoFixtureModel.Matrix25: s.angle = 52; s.core = .55f; s.lightPower = 22; s.beamPower = 30; break;
                case HoFixtureModel.TwinBar: s.angle = 63; s.core = .4f; s.lightPower = 13; s.beamPower = 0; break;
                case HoFixtureModel.Strobe: s.angle = 78; s.core = .38f; s.lightPower = 20; s.beamPower = 0; break;
                case HoFixtureModel.Foot5: s.angle = 55; s.core = .4f; s.lightPower = 3; s.beamPower = 0; break;
                case HoFixtureModel.PixelTube: s.angle = 120; s.core = .21f; s.lightPower = 2; s.beamPower = 0; break;
                case HoFixtureModel.Bank8: s.angle = 44; s.core = .65f; s.lightPower = 23; s.beamPower = 28; break;
                case HoFixtureModel.Marquee8: s.angle = 85; s.core = .4f; s.lightPower = 4; s.beamPower = 0; break;
                case HoFixtureModel.Halo12: s.angle = 50; s.core = .55f; s.lightPower = 6; s.beamPower = 0; break;
                case HoFixtureModel.FresnelDoor: s.angle = 33; s.core = .58f; s.lightPower = 21; s.beamPower = 56; break;
                case HoFixtureModel.Dome: s.angle = 112; s.core = .31f; s.lightPower = 3; s.beamPower = 0; break;
                case HoFixtureModel.Lantern: s.angle = 118; s.core = .26f; s.lightPower = 4; s.beamPower = 0; break;
                case HoFixtureModel.Petal7: s.angle = 65; s.core = .39f; s.lightPower = 4; s.beamPower = 0; break;
            }
            if (output != HoFixtureOutput.Lens)
            {
                rig.lamp = rig.emitter.gameObject.AddComponent<Light>();
                rig.lamp.type = LightType.Spot;
                rig.lamp.range = model == HoFixtureModel.Beam ? 50 : model == HoFixtureModel.Spot ? 32 : 15;
                rig.lamp.shadows = LightShadows.None;
                rig.lamp.renderMode = LightRenderMode.ForcePixel;
                if (output == HoFixtureOutput.Volume)
                {
                    rig.volume = rig.emitter.gameObject.AddComponent<HoVolumeLightSource>();
                    rig.volume.quality = HoVolumeLightQuality.SD;
                    rig.volume.stepCount = 48;
                    rig.volume.sourceRadius = .56f;
                }
            }
            rig.initial = s;
            if (lensDefaults && rig.volume) SetLensDefaults(rig);
            rig.Apply(rig.initial, new HoLiveTime(0));
            return rig;
        }

        /// <summary>Opt in explicitly when converting an existing lamp. Never called while sampling cues.</summary>
        public static bool SetLensDefaults(HoFixture rig)
        {
            if (!rig || !rig.volume || !rig.lens || !HoFixtureAperture.Supported) return false;
            // Measure the nominal face once for the zoom reference. Mount scale and
            // animated transforms subsequently change the exit radius, never the cue.
            Vector3 face = rig.lens.localBounds.extents;
            float radius = Mathf.Min(face.x, face.y);
            float angle = rig.model == HoFixtureModel.Beam ? 3.8f : rig.initial.angle;
            float slope = Mathf.Tan(angle * Mathf.Deg2Rad * .5f) - radius / 8f;
            rig.initial.airAngle = Mathf.Clamp(2 * Mathf.Rad2Deg * Mathf.Atan(slope), .1f, 170);
            // Measured with a uniform medium (density .032, anisotropy .13).
            // Non-projecting practicals stay dark in air until explicitly cued.
            (rig.initial.beamPower, rig.volume.sourceRadius) = rig.model switch
            {
                HoFixtureModel.Beam        => (128f, 2.08f),
                HoFixtureModel.Spot        => (128f, 2.28f),
                HoFixtureModel.Wash        => (46f,  2.12f),
                HoFixtureModel.Blinder     => (30f,  1.54f),
                HoFixtureModel.Par         => (68f,  1.06f),
                HoFixtureModel.Par7        => (36f,   .86f),
                HoFixtureModel.Duo         => (29f,   .90f),
                HoFixtureModel.Matrix25    => (18f,  1.16f),
                HoFixtureModel.Bank8       => (20f,  1.09f),
                HoFixtureModel.FresnelDoor => (38f,  1.15f),
                _ => (0f, .56f)
            };
            if (!rig.TryGetComponent<HoFixtureAperture>(out var optics))
                optics = rig.gameObject.AddComponent<HoFixtureAperture>();
            optics.enabled = true;
            optics.Refresh();
            return true;
        }
    }
}
