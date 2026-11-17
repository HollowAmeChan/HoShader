using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Builds the local Humanoid contract used by the extracted MotionT/MotionQ
    /// clips. The model FBX's generated Avatar is Generic and cannot evaluate
    /// those classID 95 curves, so the mapping is kept explicit and auditable.
    /// </summary>
    internal static class EndfieldHumanoidAvatarBuilder
    {
        internal sealed class PoseSnapshot
        {
            readonly Transform[] transforms;
            readonly Vector3[] positions;
            readonly Quaternion[] rotations;
            readonly Vector3[] scales;

            public PoseSnapshot(GameObject root)
            {
                transforms = root.GetComponentsInChildren<Transform>(true);
                positions = transforms.Select(t => t.localPosition).ToArray();
                rotations = transforms.Select(t => t.localRotation).ToArray();
                scales = transforms.Select(t => t.localScale).ToArray();
            }

            public void Restore()
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    transforms[i].localPosition = positions[i];
                    transforms[i].localRotation = rotations[i];
                    transforms[i].localScale = scales[i];
                }
            }
        }

        public static PoseSnapshot CapturePose(GameObject root) => new PoseSnapshot(root);

        static readonly (string bone, string human)[] Bones = {
            // The extracted game Avatar maps the root Bip001 node itself to
            // Hips; Bip001_Pelvis remains the first unassigned child joint.
            ("Bip001", "Hips"), ("Bip001_L_Thigh", "LeftUpperLeg"), ("Bip001_R_Thigh", "RightUpperLeg"),
            ("Bip001_L_Calf", "LeftLowerLeg"), ("Bip001_R_Calf", "RightLowerLeg"), ("Bip001_L_Foot", "LeftFoot"),
            ("Bip001_R_Foot", "RightFoot"), ("Bip001_Spine", "Spine"), ("Bip001_Spine1", "Chest"),
            ("Bip001_Neck", "Neck"), ("Bip001_Head", "Head"), ("Bip001_L_Clavicle", "LeftShoulder"),
            ("Bip001_R_Clavicle", "RightShoulder"), ("Bip001_L_UpperArm", "LeftUpperArm"),
            ("Bip001_R_UpperArm", "RightUpperArm"), ("Bip001_L_Forearm", "LeftLowerArm"),
            ("Bip001_R_Forearm", "RightLowerArm"), ("Bip001_L_Hand", "LeftHand"), ("Bip001_R_Hand", "RightHand"),
            ("Bip001_L_Toe0", "LeftToes"), ("Bip001_R_Toe0", "RightToes"), ("Bip001_Spine2", "UpperChest")
        };

        // The extracted game Avatar contains exactly this 24-node skeleton;
        // retaining the authored subset is important because Unity's
        // Humanoid solver uses the skeleton pose and twist referential when it
        // evaluates MotionT/MotionQ curves.
        static readonly string[] AvatarSkeleton = {
            "Root", "Bip001", "Bip001_Pelvis", "Bip001_Spine", "Bip001_Spine1",
            "Bip001_Spine2", "Bip001_Neck", "Bip001_Head", "Bip001_L_Clavicle",
            "Bip001_L_UpperArm", "Bip001_L_Forearm", "Bip001_L_Hand", "Bip001_R_Clavicle",
            "Bip001_R_UpperArm", "Bip001_R_Forearm", "Bip001_R_Hand", "Bip001_L_Thigh",
            "Bip001_L_Calf", "Bip001_L_Foot", "Bip001_L_Toe0", "Bip001_R_Thigh",
            "Bip001_R_Calf", "Bip001_R_Foot", "Bip001_R_Toe0"
        };

        public static Avatar Build(GameObject root, Avatar template = null)
        {
            if (template != null && template.isValid && template.isHuman)
            {
                // Reuse the source FBX's authored axes, limits, and skeleton
                // contract. Recreating only the named bones loses importer
                // axis corrections and produces a valid but visibly wrong
                // retargeted pose.
                var authored = AvatarBuilder.BuildHumanAvatar(root, template.humanDescription);
                if (authored == null || !authored.isValid || !authored.isHuman)
                    throw new InvalidOperationException("Could not rebuild the source Humanoid Avatar description on the formal actor.");
                return authored;
            }
            var transforms = root.GetComponentsInChildren<Transform>(true);
            var humans = Bones.Select(pair => new HumanBone {
                boneName = FindName(transforms, pair.bone),
                humanName = pair.human,
                limit = new HumanLimit { useDefaultValues = true }
            }).ToArray();
            var missing = humans.Where(h => string.IsNullOrEmpty(h.boneName)).Select(h => h.humanName).ToArray();
            if (missing.Length != 0)
                throw new InvalidOperationException("Formal actor is missing Humanoid bones: " + string.Join(", ", missing));

            var skeleton = AvatarSkeleton.Select(name => transforms.FirstOrDefault(t => t.name == name)).Where(t => t != null).Select(t => new SkeletonBone {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
            }).ToArray();
            var description = new HumanDescription {
                human = humans,
                skeleton = skeleton,
                armStretch = 0f,
                legStretch = 0f,
                upperLegTwist = 1f,
                lowerLegTwist = 0f,
                feetSpacing = 0,
                hasTranslationDoF = false
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException("Could not build a valid Humanoid Avatar for the formal actor.");
            return avatar;
        }

        public static Avatar BuildDetached(GameObject animatorRoot, Avatar template = null)
        {
            // AvatarBuilder may normalize the supplied hierarchy while
            // resolving its human skeleton. Build on a detached clone so the
            // formal actor's native rest transforms are never serialized in a
            // retargeted pose.
            var clone = Object.Instantiate(animatorRoot);
            clone.name = animatorRoot.name + "_AvatarBuildOnly";
            try { return Build(clone, template); }
            finally { Object.DestroyImmediate(clone); }
        }

        static string FindName(Transform[] transforms, string name)
            => transforms.FirstOrDefault(t => t.name == name)?.name ?? "";
    }
}
