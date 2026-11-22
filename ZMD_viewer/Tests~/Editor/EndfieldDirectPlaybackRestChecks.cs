using System;
using System.Reflection;
using HoShader.ZMD.Tests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldDirectPlaybackRestChecks
    {
        public static void RunBatch()
        {
            try
            {
                Check();
                Debug.Log("ZMD_DIRECT_PLAYBACK_REST_OK");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        public static void Check()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            Avatar avatar = null;
            AnimationClip first = null;
            AnimationClip second = null;
            try
            {
                var actor = new GameObject("Rest check actor");
                SceneManager.MoveGameObjectToScene(actor, scene);
                var firstBone = new GameObject("FirstBone").transform;
                firstBone.SetParent(actor.transform, false);
                firstBone.localPosition = new Vector3(.25f, 0f, 0f);
                var secondBone = new GameObject("SecondBone").transform;
                secondBone.SetParent(actor.transform, false);
                secondBone.localPosition = new Vector3(.5f, 0f, 0f);

                var animator = actor.AddComponent<Animator>();
                avatar = AvatarBuilder.BuildGenericAvatar(actor, "");
                if (avatar == null || !avatar.isValid || avatar.isHuman)
                    throw new InvalidOperationException("The rest check requires a valid Generic Avatar.");
                animator = actor.GetComponent<Animator>();
                if (animator == null) animator = actor.AddComponent<Animator>();
                animator.avatar = avatar;
                var controls = actor.AddComponent<EndfieldPreviewControls>();
                controls.animator = animator;
                controls.useSourceOverview = false;
                controls.previewCamera = actor.AddComponent<Camera>();
                first = CreateClip(firstBone.name, 1.5f);
                second = CreateClip(secondBone.name, 2.5f);
                controls.clips = new[] { first, second };

                // First selection can synchronously sample before Unity calls Start.
                actor.SetActive(false);
                controls.enabled = false;
                actor.SetActive(true);
                controls.enabled = true;
                controls.PlayClip(0);
                RequirePosition(firstBone, 1.5f);
                var start = typeof(EndfieldPreviewControls).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("Missing preview controls Start method.");
                start.Invoke(controls, null);
                controls.PlayClip(1);
                RequirePosition(secondBone, 2.5f);
                RequirePosition(firstBone, .25f);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(avatar);
            }
        }

        static AnimationClip CreateClip(string path, float x)
        {
            var clip = new AnimationClip();
            var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.x");
            AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f, x));
            return clip;
        }

        static void RequirePosition(Transform bone, float x)
        {
            if (Mathf.Abs(bone.localPosition.x - x) > 1e-5f)
                throw new InvalidOperationException($"{bone.name} local X was {bone.localPosition.x}, expected {x}.");
        }
    }
}
