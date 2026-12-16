using System;
using NUnit.Framework;
using PrecisionRange.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class RingMeshBuilderTests
    {
        [Test]
        public void Ring_HasTwoVerticesAndFourTrianglesPerSegment()
        {
            Mesh mesh = RingMeshBuilder.CreateRing(0.1f, 0.2f, 32, "Test");

            Assert.That(mesh.vertexCount, Is.EqualTo(64));
            Assert.That(mesh.triangles.Length, Is.EqualTo(32 * 4 * 3), "Two triangles per segment on each face.");
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Ring_VerticesLieOnInnerAndOuterRadius()
        {
            Mesh mesh = RingMeshBuilder.CreateRing(0.1f, 0.2f, 16, "Test");
            Vector3[] vertices = mesh.vertices;

            for (int i = 0; i < vertices.Length; i++)
            {
                float expected = i % 2 == 0 ? 0.1f : 0.2f;
                Assert.That(vertices[i].magnitude, Is.EqualTo(expected).Within(1e-5f));
                Assert.That(vertices[i].z, Is.EqualTo(0f));
            }

            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Ring_BoundsMatchOuterRadius()
        {
            Mesh mesh = RingMeshBuilder.CreateRing(0f, 0.5f, 64, "Test");

            Assert.That(mesh.bounds.extents.x, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(mesh.bounds.extents.y, Is.EqualTo(0.5f).Within(1e-3f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void Ring_RejectsInvalidRadiiAndSegments()
        {
            Assert.Throws<ArgumentException>(() => RingMeshBuilder.CreateRing(0.2f, 0.1f, 16, "Test"));
            Assert.Throws<ArgumentException>(() => RingMeshBuilder.CreateRing(-0.1f, 0.1f, 16, "Test"));
            Assert.Throws<ArgumentOutOfRangeException>(() => RingMeshBuilder.CreateRing(0f, 0.1f, 2, "Test"));
        }
    }
}
