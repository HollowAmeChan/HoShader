using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    // Copy transforms and avatar only. No scripts, cloth, controllers, events or constraints from a live actor.
    internal sealed class HoMotionRig : IDisposable
    {
        readonly Scene scene;
        readonly Dictionary<Transform, Transform> copy = new Dictionary<Transform, Transform>();
        public readonly Transform Source, Root;
        public readonly Animator Animator;
        public readonly Transform[] Joints;
        public readonly int[] Parents;
        public readonly Dictionary<HumanBodyBones, Transform> Body = new Dictionary<HumanBodyBones, Transform>();
        public bool Human => Body.Count != 0;

        public HoMotionRig(GameObject model, AnimationClip clip)
        {
            if (!model || !clip) throw new ArgumentException("请先指定动画和角色。");
            var actor = model.GetComponentInChildren<Animator>(true);
            bool human = clip.humanMotion;
            if (human && (!actor || !actor.avatar || !actor.avatar.isValid || !actor.avatar.isHuman))
                throw new ArgumentException("预览 Humanoid 需要带有效 Avatar 的角色或 FBX。");
            Source = human ? actor.transform : model.transform;
            scene = EditorSceneManager.NewPreviewScene();
            try
            {
                Root = Copy(Source, null);
                Root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (human)
                {
                    Animator = Root.gameObject.AddComponent<Animator>();
                    Animator.avatar = actor.avatar;
                    Animator.applyRootMotion = true;
                    Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    Animator.fireEvents = false;
                    Animator.Rebind();
                    for (int j = 0; j < (int)HumanBodyBones.LastBone; j++)
                    {
                        var id = (HumanBodyBones)j;
                        var tr = Animator.GetBoneTransform(id);
                        if (tr) Body.Add(id, tr);
                    }
                    Joints = Body.Values.Distinct().ToArray();
                    if (!Body.ContainsKey(HumanBodyBones.Hips)) throw new ArgumentException("Avatar 无法映射到预览骨架。");
                }
                else
                {
                    var set = new HashSet<Transform>();
                    foreach (var b in AnimationUtility.GetCurveBindings(clip))
                    {
                        if (b.type != typeof(Transform) || b.path.Length == 0) continue;
                        var match = Root.Find(b.path);
                        if (!match) continue;
                        for (var t = match; t && t != Root; t = t.parent) set.Add(t);
                    }
                    Joints = Root.GetComponentsInChildren<Transform>(true).Where(set.Contains).ToArray();
                    if (Joints.Length < 2) throw new ArgumentException("角色层级没有匹配动画路径，请选择原始 Generic 模型。");
                }
                Parents = Joints.Select(t =>
                {
                    for (var p = t.parent; p; p = p.parent)
                    {
                        int index = Array.IndexOf(Joints, p);
                        if (index >= 0) return index;
                    }
                    return -1;
                }).ToArray();
            }
            catch { Dispose(); throw; }
        }

        Transform Copy(Transform from, Transform parent)
        {
            var obj = EditorUtility.CreateGameObjectWithHideFlags(from.name, HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(obj, scene);
            var t = obj.transform;
            t.SetParent(parent, false);
            t.SetLocalPositionAndRotation(from.localPosition, from.localRotation);
            t.localScale = from.localScale;
            copy.Add(from, t);
            for (int i = 0; i < from.childCount; i++) Copy(from.GetChild(i), t);
            return t;
        }

        public Transform Mirror(Transform tr) => tr && copy.TryGetValue(tr, out var t) ? t : null;

        public void Sample(AnimationClip clip, float time)
        {
            clip.SampleAnimation(Root.gameObject, Mathf.Clamp(time, 0, clip.length));
        }

        public void Dispose()
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
