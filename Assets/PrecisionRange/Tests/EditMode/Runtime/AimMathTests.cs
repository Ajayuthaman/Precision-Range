using NUnit.Framework;
using PrecisionRange.Shooting;
using UnityEngine;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class AimMathTests
    {
        [Test]
        public void ViewportCentre_PointsStraightAhead()
        {
            Vector3 direction = AimMath.LocalViewportDirection(new Vector2(0.5f, 0.5f), 35f, 16f / 9f);

            Assert.That(direction.x, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(direction.y, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(direction.z, Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void TopEdge_IsHalfTheFieldOfViewUp()
        {
            Vector3 direction = AimMath.LocalViewportDirection(new Vector2(0.5f, 1f), 40f, 1f);

            float angle = Mathf.Atan2(direction.y, direction.z) * Mathf.Rad2Deg;
            Assert.That(angle, Is.EqualTo(20f).Within(1e-3f));
        }

        [Test]
        public void RightEdge_UsesAspectRatio()
        {
            const float fieldOfView = 30f;
            const float aspect = 2f;

            Vector3 direction = AimMath.LocalViewportDirection(new Vector2(1f, 0.5f), fieldOfView, aspect);

            float expected = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
            Assert.That(direction.x / direction.z, Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void DirectionToViewport_InvertsViewportDirection()
        {
            var viewport = new Vector2(0.73f, 0.21f);

            Vector3 direction = AimMath.LocalViewportDirection(viewport, 35f, 16f / 9f);
            Vector2 back = AimMath.LocalDirectionToViewport(direction, 35f, 16f / 9f);

            Assert.That(back.x, Is.EqualTo(viewport.x).Within(1e-5f));
            Assert.That(back.y, Is.EqualTo(viewport.y).Within(1e-5f));
        }

        [Test]
        public void ApplyOffset_TurnsUpAndRight()
        {
            Vector3 turned = AimMath.ApplyOffset(Vector3.forward, new Vector2(1f, 2f));

            float pitchUp = Mathf.Atan2(turned.y, new Vector2(turned.x, turned.z).magnitude) * Mathf.Rad2Deg;
            float yawRight = Mathf.Atan2(turned.x, turned.z) * Mathf.Rad2Deg;
            Assert.That(pitchUp, Is.EqualTo(1f).Within(0.02f));
            Assert.That(yawRight, Is.EqualTo(2f).Within(0.02f));
        }

        [Test]
        public void MatchesUnityCameraProjection()
        {
            var cameraObject = new GameObject("Test Camera");
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = 35f;
                camera.aspect = 16f / 9f;
                var viewport = new Vector2(0.8f, 0.3f);

                Vector3 expected = camera.ViewportPointToRay(viewport).direction;
                Vector3 actual = cameraObject.transform.rotation * AimMath.LocalViewportDirection(viewport, camera.fieldOfView, camera.aspect);

                Assert.That(Vector3.Angle(expected, actual), Is.LessThan(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
