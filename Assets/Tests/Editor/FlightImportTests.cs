using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Gex.Tests
{
    // Tests the serialized assets on disk, including the bare frame that isn't in the launch scene.
    public class FlightImportTests
    {
        const string Root = "Assets/GEX/Sokol/";

        [Test]
        public void FlightStartsFirstAndSpaceShaderImports()
        {
            var launch = EditorBuildSettings.scenes.First(s => s.enabled);
            Assert.AreEqual(Root + "SokolFlight.unity", launch.path);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(launch.path));
            var space = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Resources/DeepSpace.shader");
            Assert.IsNotNull(space);
            Assert.IsFalse(ShaderUtil.ShaderHasError(space), space.name);
        }

        [TestCase("Sokol", true)]
        [TestCase("Sokol-Bare", false)]
        public void FrameHasGeometryPilotAndMatchingModules(string prefab, bool equipped)
        {
            var frame = AssetDatabase.LoadAssetAtPath<GameObject>(Root + prefab + ".prefab");
            Assert.IsNotNull(frame);
            foreach (var t in frame.GetComponentsInChildren<Transform>(true))
                Assert.Zero(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), t.name);

            var meshes = frame.GetComponentsInChildren<MeshFilter>(true);
            Assert.GreaterOrEqual(meshes.Length, 4);
            foreach (var mesh in meshes)
            {
                Assert.IsTrue(mesh.sharedMesh && mesh.sharedMesh.vertexCount > 0, mesh.name);
                var renderer = mesh.GetComponent<Renderer>();
                Assert.IsTrue(renderer, mesh.name);
                Assert.IsNotEmpty(renderer.sharedMaterials, mesh.name);
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.IsTrue(material && material.shader, mesh.name);
                    Assert.AreNotEqual("Hidden/InternalErrorShader", material.shader.name, material.name);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader), material.name);
                }
            }

            // Runtime components live in Assembly-CSharp. Inspect their serialized references as Unity imports them.
            using var rig = new SerializedObject(frame.GetComponent("SokolRig"));
            var eye = frame.transform.Find("PilotEye");
            Assert.IsTrue(eye);
            Assert.AreEqual(eye, rig.FindProperty("pilotEye").objectReferenceValue);
            Assert.IsTrue(rig.FindProperty("glazing").objectReferenceValue);
            var mounts = rig.FindProperty("mounts");
            var sockets = new HashSet<string>();
            Assert.AreEqual(5, mounts.arraySize);
            for (int i = 0; i < mounts.arraySize; i++)
            {
                var socket = mounts.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                Assert.IsTrue(socket, $"{prefab} socket {i}");
                Assert.IsTrue(sockets.Add(socket.name), socket.name);
                using var mount = new SerializedObject(socket);
                string standard = mount.FindProperty("standard").stringValue;
                Assert.IsNotEmpty(standard, socket.name);
                var installed = mount.FindProperty("installed").objectReferenceValue as Component;
                Assert.AreEqual(equipped, installed != null, socket.name);
                if (!equipped) continue;
                Assert.AreEqual(socket.transform, installed.transform.parent, socket.name);
                using var module = new SerializedObject(installed);
                Assert.AreEqual(standard, module.FindProperty("standard").stringValue, socket.name);
            }
            CollectionAssert.AreEquivalent(new[] { "HP_ENG_S_L", "HP_ENG_S_R", "HP_GUN_S_L",
                "HP_GUN_S_R", "HP_SHD_S_01" }, sockets);
        }
    }
}
