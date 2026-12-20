using System;
using UnityEngine;
using HoLive.Fixtures;
using static HoLive.Fixtures.HoFixtureFinish;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;

namespace HoLive.Structures
{
    /// <summary>Local mounting points for a separate ring and top light, both outside the housing.</summary>
    public readonly struct HoCabinetFace
    {
        public readonly V Center, Right, Up, Forward;
        public readonly float Width;
        public V RingCenter => Center + Forward * (.056f * Width);
        public float RingRadius => Width * .419f;
        public V RailCenter => Center + (.554f * Up + .034f * Forward) * Width;
        public V RailStart => RailCenter - Right * (.486f * Width);
        public V RailEnd => RailCenter + Right * (.486f * Width);

        internal HoCabinetFace(FixtureFrame face, float width)
        {
            Center = face.P;
            Right = face.X;
            Up = face.Y;
            Forward = face.Z;
            Width = width;
        }

        public V Rim(float degrees, float offset = 0)
        {
            float t = degrees * Deg2Rad;
            return RingCenter + (Cos(t) * Right + Sin(t) * Up) * (RingRadius + offset);
        }
    }

    public sealed partial class HoStructureBuilder
    {
        /// <summary>
        /// Add a front-loaded stage bass cabinet. The origin is the centre of the front baffle.
        /// +Z faces the audience. Enclosure width, height and depth are in the ratio 1 : 1.2 : .76.
        /// </summary>
        public HoCabinetFace BassCabinet(V center, Quaternion rotation, float width = 1.12f)
        {
            Position(center, nameof(center));
            if (!Finite(width) || width < .24f) throw new ArgumentOutOfRangeException(nameof(width));
            float norm = Quaternion.Dot(rotation, rotation);
            if (!Finite(norm) || norm < .0001f) throw new ArgumentException("Expected a valid rotation.", nameof(rotation));
            rotation = rotation.normalized;
            var face = new FixtureFrame(center, rotation * V.right, rotation * V.up);
            var mounts = new HoCabinetFace(face, width);
            float w = width;
            int steps = Compact ? 32 : 64;

            mesh.Plate(Chassis, face.Shift(z: -.38f*w), w, 1.2f*w, .76f*w, .061f*w, .018f*w, 4);
            mesh.Plate(Black, face.Shift(z: -.004f*w), .956f*w, 1.075f*w, .025f*w, .048f*w, .007f*w);
            // Driver surround, stepped cone and dust cap sit in front of the baffle.
            mesh.Turn(Chassis, face, steps, (.006f*w,.461f*w),(.034f*w,.453f*w),(.047f*w,.44f*w),
                (.048f*w,.405f*w),(.036f*w,.393f*w),(.037f*w,.379f*w));
            mesh.Turn(Black, face, steps, (.035f*w,.398f*w),(.049f*w,.37f*w),(.05f*w,.352f*w),
                (.037f*w,.332f*w),(.012f*w,.145f*w),(.014f*w,.125f*w));
            mesh.Turn(Chassis, face, steps, (.012f*w,.137f*w),(.026f*w,.12f*w),(.042f*w,.057f*w),(.044f*w,0));
            var top = face.Shift(0, .554f*w, .009f*w);
            mesh.Plate(Black, top, .986f*w, .062f*w, .038f*w, .009f*w, .004f*w);
            foreach (int sign in Signs)
            {
                var vent = face.Shift(sign*.221f*w, -.503f*w, .014f*w);
                mesh.Plate(Chassis, vent, .404f*w, .073f*w, .021f*w, .018f*w);
                mesh.Panel(Black, vent.Shift(z:.011f*w), .376f*w, .049f*w);
                var side = new FixtureFrame(face.At(sign*.499f*w,.048f*w,-.392f*w), -sign*face.Z, face.Y);
                mesh.Plate(Black,side,.305f*w,.17f*w,.011f*w,.032f*w);
                mesh.Bar(Chassis,side.At(-.139f*w,0,.011f*w),side.At(.139f*w,0,.011f*w),.026f*w,.032f*w);
            }
            if (!Compact) BassDetail(face,w);
            components++;
            return mounts;
        }

        void BassDetail(FixtureFrame face, float w)
        {
            mesh.ArcTube(Alloy, face.Shift(z:.047f*w), .448f*w, .003f*w, 0, 360, 64, 6);
            for (int i = 0; i < 16; ++i)
            {
                var pin = face.Roll(i * 22.5f).Shift(x:.432f*w);
                mesh.Drum(Black, pin, .009f*w, .046f*w, .05f*w, 8);
                mesh.Drum(Alloy, pin, .0055f*w, .05f*w, .0515f*w, 6);
            }
            // Protective ribs arch clear of the driver. The two ends terminate beneath the bezel.
            for (int j = -3; j <= 3; ++j)
            {
                float y = j * .098f, x = Sqrt(.398f*.398f-y*y);
                mesh.Cable(Black, face.At(-x*w,y*w,.033f*w), face.At(-x*.74f*w,y*w,.083f*w),
                    face.At(x*.74f*w,y*w,.083f*w), face.At(x*w,y*w,.033f*w), .0044f*w, 8, 6);
            }
            var rear = new FixtureFrame(face.At(0, -.21f*w, -.76f*w), -face.X, face.Y);
            mesh.Plate(Black, rear, .364f*w, .206f*w, .014f*w, .021f*w);
            foreach (int sign in Signs)
            {
                var socket = rear.Shift(x:sign*.091f*w);
                mesh.Drum(Alloy, socket, .047f*w, .005f*w, .018f*w, 16);
                mesh.Drum(Black, socket, .038f*w, .018f*w, .021f*w, 16);
                mesh.Drum(Accent, socket, .014f*w, .021f*w, .024f*w, 12);
                for (int i = -2; i <= 2; ++i)
                    mesh.Plate(Black, rear.Shift(.27f*sign*w,(.409f+.032f*i)*w), .24f*w,.014f*w,.018f*w,.005f*w);
            }
        }
    }
}
