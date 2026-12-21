using NUnit.Framework;
using UnityEngine;

namespace HoUrpExtension.RT.Tests
{
    public sealed class HoRTSkinnedMeshTests
    {
        private GameObject body;
        private Transform joint;
        private SkinnedMeshRenderer skin;
        private Mesh source;
        private HoRTSkinnedMesh pose;

        [SetUp]
        public void SetUp()
        {
            body = new GameObject("Ho RT mesh test");
            skin = body.AddComponent<SkinnedMeshRenderer>();
            joint = new GameObject("Joint").transform;
            joint.SetParent(body.transform, false);
            var second = new GameObject("Second joint").transform;
            second.SetParent(body.transform, false);
            source = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 },
                bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity }
            };
            var first = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            source.boneWeights = new[] { first, first, first };
            skin.bones = new[] { joint, second };
            skin.rootBone = joint;
            skin.sharedMesh = source;
            skin.updateWhenOffscreen = true;
            pose = new HoRTSkinnedMesh(skin);
        }

        [TearDown]
        public void TearDown()
        {
            pose?.Dispose();
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(source);
        }

        private void CheckChangeAndReuse()
        {
            Assert.IsTrue(pose.Synchronize(out bool changed));
            Assert.IsTrue(changed);
            Assert.IsTrue(pose.Synchronize(out changed));
            Assert.IsFalse(changed);
        }

        [Test]
        public void SameMeshCanChangeShapeOrShadingWithoutMovingBones()
        {
            CheckChangeAndReuse();
            var positions = source.vertices;
            positions[0] = Vector3.forward * .125f;
            source.vertices = positions;
            CheckChangeAndReuse();
            Assert.AreEqual(positions[0], pose.mesh.vertices[0]);
            source.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            CheckChangeAndReuse();
            var tangents = new[] { Vector4.one, Vector4.one, Vector4.one };
            source.tangents = tangents;
            CheckChangeAndReuse();
            tangents[1].w = -1f;
            source.tangents = tangents;
            CheckChangeAndReuse();
        }

        [Test]
        public void RemappedWeightsAndBindPosesInvalidateWithoutChangingArrayLengths()
        {
            CheckChangeAndReuse();
            var bindposes = source.bindposes;
            bindposes[1] = Matrix4x4.Translate(Vector3.forward);
            source.bindposes = bindposes;
            CheckChangeAndReuse();
            var weights = source.boneWeights;
            weights[0].boneIndex0 = 1;
            source.boneWeights = weights;
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.forward, pose.mesh.vertices[0]);
        }

        [Test]
        public void MissingBoneIsAllowedOnlyWhileUnweighted()
        {
            skin.bones = new Transform[] { joint, null };
            CheckChangeAndReuse();
            var weights = source.boneWeights;
            weights[1].boneIndex0 = 1;
            source.boneWeights = weights;
            Assert.IsFalse(pose.Synchronize(out bool changed));
            Assert.IsFalse(changed);
            weights[1].boneIndex0 = 0;
            source.boneWeights = weights;
            CheckChangeAndReuse();
            skin.bones = new Transform[] { null, joint };
            Assert.IsFalse(pose.Synchronize(out changed));
            Assert.IsFalse(changed);
        }

        [Test]
        public void OnlyJointsInfluencingThisMeshInvalidateThePose()
        {
            CheckChangeAndReuse();
            Transform spare = skin.bones[1];
            spare.localPosition = Vector3.right;
            Assert.IsTrue(pose.Synchronize(out bool changed));
            Assert.IsFalse(changed);

            // The spare becomes an ancestor. Its motion now reaches a weighted joint.
            joint.SetParent(spare, true);
            spare.localPosition += Vector3.right;
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.right, pose.mesh.vertices[0]);

            var weights = source.boneWeights;
            weights[0].boneIndex0 = 1;
            source.boneWeights = weights;
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.right * 2f, pose.mesh.vertices[0]);
        }

        [Test]
        public void StableStreamsStillObservePositionAndWeightChangesInTheSameFrame()
        {
            CheckChangeAndReuse();
            Assert.IsTrue(pose.Synchronize(out bool changed));
            Assert.IsFalse(changed);
            skin.bones[1].localPosition = Vector3.up;
            var points = source.vertices;
            points[0] = Vector3.right;
            source.vertices = points;
            var weights = source.boneWeights;
            weights[0].boneIndex0 = 1;
            source.boneWeights = weights;
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.right + Vector3.up, pose.mesh.vertices[0]);
            skin.bones[1].localPosition = Vector3.up * 2;
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.right + Vector3.up * 2, pose.mesh.vertices[0]);
        }

        [Test]
        public void ExtraChannelsDoNotInvalidateOrHideAChangedNormal()
        {
            source.normals = new[] { Vector3.up, Vector3.up, Vector3.up };
            CheckChangeAndReuse();
            source.uv = new[] { Vector2.zero, Vector2.right, Vector2.up };
            Assert.IsTrue(pose.Synchronize(out bool changed));
            Assert.IsFalse(changed);
            source.uv = new[] { Vector2.one, Vector2.right, Vector2.up };
            Assert.IsTrue(pose.Synchronize(out changed));
            Assert.IsFalse(changed);
            source.normals = new[] { Vector3.forward, Vector3.up, Vector3.up };
            CheckChangeAndReuse();
            Assert.AreEqual(Vector3.forward, pose.mesh.normals[0]);
        }

        [Test]
        public void RemappingAfterARejectedUpdateCannotReuseTheWrongPalette()
        {
            CheckChangeAndReuse();
            skin.bones = new[] { joint, null };
            var w = source.boneWeights;
            w[0].boneIndex0 = 1;
            source.boneWeights = w;
            Assert.IsFalse(pose.Synchronize(out bool changed));
            Assert.IsFalse(changed);
            w[0].boneIndex0 = 0;
            source.boneWeights = w;
            CheckChangeAndReuse();
            joint.localPosition = Vector3.left * .25f;
            CheckChangeAndReuse();
            Assert.AreEqual(joint.localPosition, pose.mesh.vertices[0]);
        }

        [Test]
        public void BoneAndBlendShapeMotionStillBakeAfterSourceCacheHit()
        {
            var delta = new[] { Vector3.forward, Vector3.zero, Vector3.zero };
            source.AddBlendShapeFrame("Pose", 100, delta, null, null);
            CheckChangeAndReuse();
            joint.localPosition = new Vector3(0, .5f, 0);
            CheckChangeAndReuse();
            Assert.AreEqual(joint.localPosition, pose.mesh.vertices[0]);
            skin.SetBlendShapeWeight(0, 100f);
            CheckChangeAndReuse();
            Assert.AreEqual(joint.localPosition + Vector3.forward, pose.mesh.vertices[0]);
        }
    }
}
