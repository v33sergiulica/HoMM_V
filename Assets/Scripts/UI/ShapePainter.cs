using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// Draws anti-aliased, softly lit shapes into a square texture. Shapes are signed distance functions over
    /// coordinates from -1 to 1 with y pointing up: negative inside, positive outside. They run on several threads at once.
    /// </summary>
    internal sealed class ShapePainter
    {
        public delegate float Shape(Vector2 point);
        public delegate Color Paint(Vector2 point);

        private static readonly Vector2 LightDirection = new Vector2(-0.55f, 0.835f); // From the top left

        private readonly int _size;
        private readonly float _pixelSize;
        private readonly Color[] _pixels;

        public ShapePainter(int size)
        {
            _size = size;
            _pixelSize = 2f / size;
            _pixels = new Color[size * size];
        }

        public Color[] Pixels => _pixels;

        /// <summary>
        /// Paints a shape over what is there.
        /// </summary>
        /// <param name="bevel">Width of the rounded edge that catches the light; 0 for a flat shape.</param>
        /// <param name="softness">Width of a blurred edge, for shadows and glows.</param>
        public void Fill(Shape shape, Color color, float bevel = 0f, float softness = 0f) => Fill(shape, _ => color, bevel, softness);

        public void Fill(Shape shape, Paint paint, float bevel = 0f, float softness = 0f)
        {
            float edge = Mathf.Max(_pixelSize, softness);
            System.Threading.Tasks.Parallel.For(0, _size, y => FillRow(y, shape, paint, bevel, edge));
        }

        private void FillRow(int y, Shape shape, Paint paint, float bevel, float edge)
        {
            for (int x = 0; x < _size; x++)
            {
                Vector2 point = new Vector2((x + 0.5f) * _pixelSize - 1f, (y + 0.5f) * _pixelSize - 1f);
                float distance = shape(point);
                if (distance >= edge * 0.5f) continue;

                Color color = paint(point);
                if (bevel > 0f && distance > -bevel)
                {
                    float slope = Mathf.Clamp01(1f + distance / bevel);
                    color = Shade(color, 0.6f * slope * Vector2.Dot(GetOutwardDirection(shape, point, distance), LightDirection));
                }
                color.a *= Mathf.Clamp01(0.5f - distance / edge);
                Blend(y * _size + x, color);
            }
        }

        private Vector2 GetOutwardDirection(Shape shape, Vector2 point, float distance)
        {
            float dx = shape(new Vector2(point.x + _pixelSize, point.y)) - distance;
            float dy = shape(new Vector2(point.x, point.y + _pixelSize)) - distance;
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            return length > 1e-6f ? new Vector2(dx / length, dy / length) : Vector2.zero;
        }

        private void Blend(int index, Color top)
        {
            Color bottom = _pixels[index];
            float alpha = top.a + bottom.a * (1f - top.a);
            if (alpha <= 0f) return;
            float share = top.a / alpha;
            _pixels[index] = new Color(
                Mathf.Lerp(bottom.r, top.r, share),
                Mathf.Lerp(bottom.g, top.g, share),
                Mathf.Lerp(bottom.b, top.b, share),
                alpha);
        }

        /// <summary>
        /// Lightens (positive amount) or darkens a colour.
        /// </summary>
        public static Color Shade(Color color, float amount)
        {
            float target = amount > 0f ? 1f : 0f;
            float share = Mathf.Clamp01(Mathf.Abs(amount));
            return new Color(Mathf.Lerp(color.r, target, share), Mathf.Lerp(color.g, target, share), Mathf.Lerp(color.b, target, share), color.a);
        }

        /// <summary>
        /// Drains most of the colour and light, for buttons that cannot be used.
        /// </summary>
        public ShapePainter Dim()
        {
            for (int i = 0; i < _pixels.Length; i++)
            {
                Color color = _pixels[i];
                float grey = (color.r * 0.3f + color.g * 0.59f + color.b * 0.11f) * 0.46f;
                _pixels[i] = new Color(grey, grey, grey * 1.03f, color.a);
            }
            return this;
        }

        /// <summary>
        /// Mouse pointers need an uncompressed picture that stays readable.
        /// </summary>
        public Texture2D ToCursor()
        {
            var texture = new Texture2D(_size, _size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(_pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <param name="border">Width in pixels (left, bottom, right, top) of the edge that keeps its size when the sprite is sliced or tiled.</param>
        public Sprite ToSprite(float pixelsPerUnit = 1f, Vector4 border = default)
        {
            // Mip maps keep the edges clean when the interface is scaled down
            var texture = new Texture2D(_size, _size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            texture.SetPixels(_pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0f, 0f, _size, _size), new Vector2(0.5f, 0.5f), 100f * pixelsPerUnit, 0,
                SpriteMeshType.FullRect, border);
        }

        // --- Shapes ---

        public static float Circle(Vector2 point, float x, float y, float radius)
        {
            float dx = point.x - x;
            float dy = point.y - y;
            return Mathf.Sqrt(dx * dx + dy * dy) - radius;
        }

        public static float Box(Vector2 point, float x, float y, float halfWidth, float halfHeight, float rounding = 0f)
        {
            float dx = Mathf.Abs(point.x - x) - halfWidth + rounding;
            float dy = Mathf.Abs(point.y - y) - halfHeight + rounding;
            float outsideX = Mathf.Max(dx, 0f);
            float outsideY = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) + Mathf.Min(Mathf.Max(dx, dy), 0f) - rounding;
        }

        public static float Polygon(Vector2 point, Vector2[] corners)
        {
            float nearest = float.MaxValue;
            bool isInside = false;
            for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            {
                Vector2 side = corners[j] - corners[i];
                Vector2 toPoint = point - corners[i];
                float along = Mathf.Clamp01(Vector2.Dot(toPoint, side) / Vector2.Dot(side, side));
                Vector2 offset = toPoint - side * along;
                nearest = Mathf.Min(nearest, Vector2.Dot(offset, offset));
                if (corners[i].y > point.y != corners[j].y > point.y &&
                    point.x < side.x * (point.y - corners[i].y) / side.y + corners[i].x) isInside = !isInside;
            }
            return isInside ? -Mathf.Sqrt(nearest) : Mathf.Sqrt(nearest);
        }

        /// <summary>
        /// Moves a point into the frame of a shape that is turned counterclockwise.
        /// </summary>
        public static Vector2 Turn(Vector2 point, float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            return new Vector2(point.x * cos + point.y * sin, point.y * cos - point.x * sin);
        }

        /// <summary>
        /// Smooth random pattern between 0 and 1, the same every time.
        /// </summary>
        public static float Noise(float x, float y)
        {
            int cellX = Mathf.FloorToInt(x);
            int cellY = Mathf.FloorToInt(y);
            float u = x - cellX;
            float v = y - cellY;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(cellX, cellY), Hash(cellX + 1, cellY), u),
                Mathf.Lerp(Hash(cellX, cellY + 1), Hash(cellX + 1, cellY + 1), u), v);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint hash = (uint)(x * 374761393 + y * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                return ((hash ^ (hash >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }
}
