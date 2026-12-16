using System;
using UnityEngine;

namespace PrecisionRange.Common
{
    /// <summary>Builds flat ring (annulus) meshes in the local XY plane, used for target zones, ring lines and impact markers.</summary>
    public static class RingMeshBuilder
    {
        /// <summary>
        /// Creates a ring between <paramref name="innerRadius"/> and <paramref name="outerRadius"/>.
        /// An inner radius of 0 produces a solid disc. Triangles are emitted for both faces so the ring is
        /// visible from either side regardless of how its parent is rotated.
        /// </summary>
        public static Mesh CreateRing(float innerRadius, float outerRadius, int segments, string name)
        {
            if (innerRadius < 0f || outerRadius <= innerRadius)
            {
                throw new ArgumentException("Ring radii must satisfy 0 <= inner < outer.");
            }

            if (segments < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(segments), "A ring needs at least three segments.");
            }

            var vertices = new Vector3[segments * 2];
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                vertices[i * 2] = direction * innerRadius;
                vertices[(i * 2) + 1] = direction * outerRadius;
            }

            var triangles = new int[segments * 12];
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int inner = i * 2;
                int outer = inner + 1;
                int nextInner = next * 2;
                int nextOuter = nextInner + 1;
                int t = i * 12;

                // Front face.
                triangles[t] = inner;
                triangles[t + 1] = nextOuter;
                triangles[t + 2] = outer;
                triangles[t + 3] = inner;
                triangles[t + 4] = nextInner;
                triangles[t + 5] = nextOuter;

                // Back face (reversed winding).
                triangles[t + 6] = inner;
                triangles[t + 7] = outer;
                triangles[t + 8] = nextOuter;
                triangles[t + 9] = inner;
                triangles[t + 10] = nextOuter;
                triangles[t + 11] = nextInner;
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
