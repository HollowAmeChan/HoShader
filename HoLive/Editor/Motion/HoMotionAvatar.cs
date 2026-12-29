using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    /// <summary>Rig-only snapshot for batch sampling, including the calibrated T-pose.
    /// Restores temporary Transforms and an Avatar, never prefabs, scripts or meshes.</summary>
    public sealed class HoMotionAvatar : IDisposable
    {
        [Serializable] sealed class Bone
        {
            public string name;
            public int parent;
            public Vector3 position, scale;
            public Quaternion rotation;

            public void Check(int index)
            {
                float q = Quaternion.Dot(rotation,rotation);
                if (string.IsNullOrEmpty(name) || name.Length > 1024 || name.Contains('\0') ||
                    !(Mathf.Abs(q - 1) < .002f) || !float.IsFinite(position.sqrMagnitude + scale.sqrMagnitude) ||
                    index >= 0 && (index == 0 ? parent != -1 : parent < 0 || parent >= index))
                    throw new InvalidDataException("Invalid rig transform " + name);
            }
        }

        [Serializable] sealed class Role
        {
            public string bone, role;
            public Vector3 min, max, center;
            public float length;
            public bool defaults;
        }

        [Serializable] sealed class Snapshot
        {
            public int version;
            public Bone[] nodes, pose;
            public Role[] human;
            public float upperArmTwist, lowerArmTwist, upperLegTwist, lowerLegTwist, armStretch, legStretch, feetSpacing;
            public bool translation;
        }

        Avatar avatar;
        public GameObject Model { get; private set; }

        public static void Write(GameObject model, string path)
        {
            var actor = model ? model.GetComponentInChildren<Animator>(true) : null;
            if (!actor || !actor.avatar || !actor.avatar.isValid || !actor.avatar.isHuman)
                throw new ArgumentException("Select a calibrated Humanoid prefab or FBX.");
            if (!path.EndsWith(".horig", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Use a new .horig path.");
            var d = actor.avatar.humanDescription;
            if (d.skeleton == null || d.skeleton.Length == 0 || d.human == null || d.human.Length == 0)
                throw new InvalidDataException("The Avatar has no calibration data.");
            var index = new Dictionary<Transform, int>();
            var data = new Snapshot
            {
                version = 1,
                nodes = actor.GetComponentsInChildren<Transform>(true).Select((t,i) =>
                {
                    index.Add(t,i);
                    return new Bone { name = t.name, parent = i == 0 ? -1 : index[t.parent],
                        position = i == 0 ? Vector3.zero : t.localPosition,
                        rotation = i == 0 ? Quaternion.identity : t.localRotation, scale = t.localScale };
                }).ToArray(),
                pose = d.skeleton.Select(s => new Bone { name = s.name, position = s.position,
                    rotation = s.rotation, scale = s.scale }).ToArray(),
                human = d.human.Select(h => new Role { bone = h.boneName, role = h.humanName,
                    min = h.limit.min, max = h.limit.max, center = h.limit.center,
                    defaults = h.limit.useDefaultValues, length = h.limit.axisLength }).ToArray(),
                upperArmTwist = d.upperArmTwist, lowerArmTwist = d.lowerArmTwist,
                upperLegTwist = d.upperLegTwist, lowerLegTwist = d.lowerLegTwist,
                armStretch = d.armStretch, legStretch = d.legStretch, feetSpacing = d.feetSpacing,
                translation = d.hasTranslationDoF
            };
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(JsonUtility.ToJson(data));
        }

        /// <summary>Unity -batchmode -executeMethod HoLive.Motion.HoMotionAvatar.Capture
        /// -hoAvatar Assets/.../model.prefab -hoRig .../model.horig -quit</summary>
        public static void Capture()
        {
            string Arg(string key)
            {
                string[] args = Environment.GetCommandLineArgs();
                int n = Array.IndexOf(args, key);
                if (n < 0 || n+1>=args.Length) throw new ArgumentException("Missing " + key);
                return args[n+1];
            }
            Write(AssetDatabase.LoadAssetAtPath<GameObject>(Arg("-hoAvatar")), Arg("-hoRig"));
        }

        public HoMotionAvatar(string path)
        {
            if (new FileInfo(path).Length > 64L*1024*1024) throw new InvalidDataException("Rig file too large.");
            var data = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path,Encoding.UTF8));
            if (data == null || data.version != 1 || data.nodes == null || data.nodes.Length < 2 ||
                data.nodes.Length > 65535 || data.pose == null || data.pose.Length == 0 ||
                data.human == null || data.human.Length == 0 ||
                data.human.Any(h => h==null || string.IsNullOrEmpty(h.bone) || string.IsNullOrEmpty(h.role)) ||
                data.human.Select(h => h.role).Distinct().Count() != data.human.Length)
                throw new InvalidDataException("Expected a version 1 HoLive Humanoid rig.");
            try
            {
                var nodes = new Transform[data.nodes.Length];
                for (int i = 0; i < nodes.Length; i++)
                {
                    var n = data.nodes[i];
                    n.Check(i);
                    var obj = new GameObject(n.name) { hideFlags = HideFlags.HideAndDontSave };
                    if (i == 0) Model = obj;
                    else obj.transform.SetParent(nodes[n.parent], false);
                    var t = nodes[i] = obj.transform;
                    t.SetLocalPositionAndRotation(n.position,n.rotation);
                    t.localScale = n.scale;
                }
                var desc = new HumanDescription
                {
                    human = data.human.Select(h => new HumanBone { boneName = h.bone, humanName = h.role,
                        limit = new HumanLimit { min = h.min, max = h.max, center = h.center,
                            axisLength = h.length, useDefaultValues = h.defaults } }).ToArray(),
                    skeleton = data.pose.Select((s,i) =>
                    {
                        s.Check(-1);
                        return new SkeletonBone { name = i == 0 ? Model.name : s.name,
                            position = s.position, rotation = s.rotation, scale = s.scale };
                    }).ToArray(),
                    upperArmTwist = data.upperArmTwist, lowerArmTwist = data.lowerArmTwist,
                    upperLegTwist = data.upperLegTwist, lowerLegTwist = data.lowerLegTwist,
                    armStretch = data.armStretch, legStretch = data.legStretch, feetSpacing = data.feetSpacing,
                    hasTranslationDoF = data.translation
                };
                avatar = AvatarBuilder.BuildHumanAvatar(Model,desc);
                if (!avatar || !avatar.isValid || !avatar.isHuman)
                    throw new InvalidDataException("Could not rebuild the Humanoid Avatar.");
                Model.AddComponent<Animator>().avatar = avatar;
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (Model) Object.DestroyImmediate(Model);
            if (avatar) Object.DestroyImmediate(avatar);
            Model = null;
            avatar = null;
        }
    }
}
