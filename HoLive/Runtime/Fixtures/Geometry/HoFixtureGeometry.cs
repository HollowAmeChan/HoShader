using System;
using UnityEngine;

namespace HoLive.Fixtures
{
    public enum HoFixtureModel
    {
        Spot = 0,
        Wash = 1,
        Blinder = 2,
        Strip = 3,
        Beam = 4,
        Par = 5,
        Par7 = 6,
        Duo = 7,
        Mini9 = 8,
        Matrix25 = 9,
        TwinBar = 10,
        Strobe = 11,
        Foot5 = 12,
        PixelTube = 13,
        Bank8 = 14,
        Marquee8 = 15,
        Halo12 = 16,
        FresnelDoor = 17,
        Dome = 18,
        Lantern = 19,
        Petal7 = 20
    }

    /// <summary>Body materials in submesh order. The independent lens uses one emissive material.</summary>
    public enum HoFixtureFinish
    {
        Chassis = 0,
        Black = 1,
        Alloy = 2,
        Accent = 3,
        Glass = 4,
        Screen = 5
    }

    [Serializable]
    public struct HoFixturePart
    {
        public Mesh Mesh;
        public HoFixtureFinish[] Slots;
    }

    /// <summary>
    /// All dimensions in metres. Base stands on local Y=0. Apply PanPivot to a child of
    /// the base, TiltPivot to a child of pan and Emitter to a child of tilt. Lens shares
    /// tilt's transform. Local +Z is the light axis. Rotate the complete assembly for
    /// ceiling use. Hanging clamps accept a 50 mm pipe parallel to the base X axis.
    /// </summary>
    [Serializable]
    public sealed class HoFixtureSet
    {
        public HoFixturePart Base, Pan, Tilt;
        public Mesh Lens;
        public Vector3 PanPivot, TiltPivot, Emitter;
    }

    /// <summary>Build once per configuration and share the four meshes across instances.</summary>
    public static partial class HoFixtureGeometry
    {
        public const float ClampCentreY = -.085f;

        static (float pan, float axle, float nose, float fork, float depth) Dimensions(HoFixtureModel model)
        {
            float panHeight = .026f, axleHeight, nose, fork = 0, depth = 0;
            switch (model)
            {
                case HoFixtureModel.Spot: panHeight = .122f; axleHeight = .470f; nose = .235f; break;
                case HoFixtureModel.Wash: panHeight = .122f; axleHeight = .430f; nose = .164f; break;
                case HoFixtureModel.Blinder: axleHeight = .307f; nose = .140f; fork = .217f; depth = .237f; break;
                case HoFixtureModel.Strip: axleHeight = .174f; nose = .087f; fork = .516f; depth = .163f; break;
                case HoFixtureModel.Beam: panHeight = .122f; axleHeight = .565f; nose = .327f; break;
                case HoFixtureModel.Par: axleHeight = .250f; nose = .191f; fork = .124f; depth = .222f; break;
                case HoFixtureModel.Par7: axleHeight = .201f; nose = .085f; fork = .132f; depth = .162f; break;
                case HoFixtureModel.Duo: axleHeight = .232f; nose = .128f; fork = .234f; depth = .182f; break;
                case HoFixtureModel.Mini9: axleHeight = .172f; nose = .069f; fork = .124f; depth = .144f; break;
                case HoFixtureModel.Matrix25: axleHeight = .376f; nose = .106f; fork = .316f; depth = .265f; break;
                case HoFixtureModel.TwinBar: axleHeight = .179f; nose = .076f; fork = .457f; depth = .173f; break;
                case HoFixtureModel.Strobe: axleHeight = .177f; nose = .083f; fork = .321f; depth = .163f; break;
                case HoFixtureModel.Foot5: axleHeight = .124f; nose = .061f; fork = .173f; depth = .134f; break;
                case HoFixtureModel.PixelTube: axleHeight = .619f; nose = .051f; fork = .103f; depth = .213f; break;
                case HoFixtureModel.Bank8: axleHeight = .471f; nose = .137f; fork = .222f; depth = .310f; break;
                case HoFixtureModel.Marquee8: axleHeight = .151f; nose = .099f; fork = .505f; depth = .185f; break;
                case HoFixtureModel.Halo12: axleHeight = .388f; nose = .068f; fork = .330f; depth = .280f; break;
                case HoFixtureModel.FresnelDoor: axleHeight = .418f; nose = .301f; fork = .166f; depth = .291f; break;
                case HoFixtureModel.Dome: axleHeight = .198f; nose = .130f; fork = .158f; depth = .234f; break;
                case HoFixtureModel.Lantern: axleHeight = .344f; nose = .153f; fork = .180f; depth = .245f; break;
                case HoFixtureModel.Petal7: axleHeight = .574f; nose = .112f; fork = .291f; depth = .280f; break;
                default: throw new ArgumentOutOfRangeException(nameof(model));
            }
            return (panHeight, axleHeight, nose, fork, depth);
        }

        /// <summary>Distance from the fixture centre to either clamp, for HoTrussPath.ClampRoot.</summary>
        public static float ClampHalfSpan(HoFixtureModel model) => model switch
        {
            HoFixtureModel.Spot or HoFixtureModel.Wash or HoFixtureModel.Beam => .121f,
            HoFixtureModel.Blinder => .137f,
            HoFixtureModel.Strip => .308f,
            _ => Dimensions(model).fork * .62f
        };

        /// <summary>
        /// Creates CPU-readable meshes without assigning scene objects or materials.
        /// The caller owns the resulting meshes and should persist or destroy them.
        /// Compact mode keeps identical pivots for screen-size LOD swaps.
        /// </summary>
        public static HoFixtureSet Build(HoFixtureModel model, bool hanging = false, bool compact = false)
        {
            var (panHeight, axleHeight, nose, fork, depth) = Dimensions(model);
            var stand = new FixtureMesh(compact);
            var pan = new FixtureMesh(compact);
            var head = new FixtureMesh(compact);
            var lens = new FixtureMesh(compact);
            float lift = axleHeight - panHeight;
            if (model == HoFixtureModel.Spot || model == HoFixtureModel.Wash || model == HoFixtureModel.Beam)
            {
                MotorBase(stand, hanging, ClampHalfSpan(model));
                MotorYoke(pan, lift, model != HoFixtureModel.Spot);
                if (model == HoFixtureModel.Beam) BeamHead(head, lens);
                else MovingHead(head, lens, model == HoFixtureModel.Wash);
            }
            else if (model is HoFixtureModel.Lantern or HoFixtureModel.Petal7)
                StemStand(stand, pan, head, lens, lift, ClampHalfSpan(model), hanging, model);
            else if (model == HoFixtureModel.PixelTube)
                TubeStand(stand, pan, head, lens, lift, ClampHalfSpan(model), hanging);
            else
            {
                FloorStand(stand, pan, lift, fork, depth, ClampHalfSpan(model), hanging);
                switch (model)
                {
                    case HoFixtureModel.Blinder: QuadBlinder(head, lens); break;
                    case HoFixtureModel.Strip: Batten(head, lens); break;
                    case HoFixtureModel.Par: ParCan(head, lens, false); break;
                    case HoFixtureModel.Par7: ParCan(head, lens, true); break;
                    case HoFixtureModel.Duo: DualHead(head, lens); break;
                    case HoFixtureModel.Mini9: Matrix(head, lens, 3); break;
                    case HoFixtureModel.Matrix25: Matrix(head, lens, 5); break;
                    case HoFixtureModel.TwinBar: SplitBar(head, lens); break;
                    case HoFixtureModel.Strobe: FlashPanel(head, lens); break;
                    case HoFixtureModel.Foot5: Footlights(head, lens); break;
                    case HoFixtureModel.Bank8: Bank8(head, lens); break;
                    case HoFixtureModel.Marquee8: Marquee8(head, lens); break;
                    case HoFixtureModel.Halo12: Halo12(head, lens); break;
                    case HoFixtureModel.FresnelDoor: FresnelDoor(head, lens); break;
                    case HoFixtureModel.Dome: Dome(head, lens); break;
                }
            }

            var label = "HoLive " + model + (compact ? " Compact " : " ");
            return new HoFixtureSet
            {
                Base = stand.Finish(label + (hanging ? "Clamp" : "Base")),
                Pan = pan.Finish(label + "Pan"),
                Tilt = head.Finish(label + "Tilt"),
                Lens = lens.Finish(label + "Lens").Mesh,
                PanPivot = Vector3.up * panHeight,
                TiltPivot = Vector3.up * lift,
                Emitter = Vector3.forward * nose
            };
        }
    }
}
