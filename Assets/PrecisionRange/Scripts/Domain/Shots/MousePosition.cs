using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>
    /// Mouse position at the moment of firing. Viewport coordinates (0..1, origin bottom-left) are stored
    /// alongside pixels so a recorded shot stays meaningful when replayed at a different resolution.
    /// </summary>
    public readonly struct MousePosition
    {
        public MousePosition(Vector2D pixels, Vector2D viewport)
        {
            Pixels = pixels;
            Viewport = viewport;
        }

        public Vector2D Pixels { get; }

        public Vector2D Viewport { get; }
    }
}
