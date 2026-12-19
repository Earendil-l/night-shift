using System.Collections.Generic;
using UnityEngine;

namespace Nobet.UnityAdapter.Map
{
    /// <summary>
    /// Rasterises <see cref="IstanbulMap"/> into a texture once at startup:
    /// land, water, coastline glow, grid and roads.
    /// </summary>
    public static class MapTextureBuilder
    {
        private static readonly Color32 Land = new Color32(49, 51, 50, 255);
        private static readonly Color32 WaterDeep = new Color32(22, 26, 28, 255);
        private static readonly Color32 WaterShallow = new Color32(32, 38, 39, 255);
        private static readonly Color32 Coast = new Color32(112, 124, 122, 255);
        private static readonly Color32 RoadMajor = new Color32(83, 86, 81, 255);
        private static readonly Color32 RoadMinor = new Color32(62, 66, 63, 255);
        private static readonly Color32 Runway = new Color32(80, 83, 77, 255);

        public static Texture2D Build(int width)
        {
            int height = Mathf.RoundToInt(width / IstanbulMap.Aspect);
            var water = new bool[width * height];

            foreach (var poly in IstanbulMap.Water) FillPolygon(water, width, height, ToPixels(poly, width, height));

            var px = new Color32[width * height];
            for (int i = 0; i < px.Length; i++) px[i] = water[i] ? WaterDeep : Land;

            // Shallow water near the shore + thin bright coastline on land.
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (water[i])
                    {
                        if (NearLand(water, width, height, x, y, 4)) px[i] = WaterShallow;
                    }
                    else if (NearWater(water, width, height, x, y, 1))
                    {
                        px[i] = Coast;
                    }
                }
            }

            // Subtle grid.
            int step = Mathf.Max(32, width / 32);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (x % step == 0 || y % step == 0)
                        px[y * width + x] = Lerp(px[y * width + x], new Color32(255, 255, 255, 255), 0.035f);

            float scale = width / 2048f;
            foreach (var r in IstanbulMap.Runways) DrawPolyline(px, width, height, ToPixels(r, width, height), 2.5f * scale, Runway, 0.9f);
            foreach (var r in IstanbulMap.MinorRoads) DrawPolyline(px, width, height, ToPixels(r, width, height), 1.6f * scale, RoadMinor, 0.9f);
            foreach (var r in IstanbulMap.MajorRoads) DrawPolyline(px, width, height, ToPixels(r, width, height), 2.6f * scale, RoadMajor, 1f);

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "IstanbulMap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Vector2[] ToPixels(Vector2[] lonLat, int w, int h)
        {
            var result = new Vector2[lonLat.Length];
            for (int i = 0; i < lonLat.Length; i++)
            {
                var uv = IstanbulMap.ToUv(lonLat[i].y, lonLat[i].x);
                result[i] = new Vector2(uv.x * w, uv.y * h);
            }
            return result;
        }

        /// <summary>Even-odd scanline fill.</summary>
        private static void FillPolygon(bool[] mask, int w, int h, Vector2[] poly)
        {
            var xs = new List<float>(16);
            for (int y = 0; y < h; y++)
            {
                float sy = y + 0.5f;
                xs.Clear();
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                {
                    Vector2 a = poly[i], b = poly[j];
                    if ((a.y > sy) != (b.y > sy))
                        xs.Add(a.x + (sy - a.y) * (b.x - a.x) / (b.y - a.y));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int x0 = Mathf.Max(0, Mathf.CeilToInt(xs[k] - 0.5f));
                    int x1 = Mathf.Min(w - 1, Mathf.FloorToInt(xs[k + 1] - 0.5f));
                    for (int x = x0; x <= x1; x++) mask[y * w + x] = true;
                }
            }
        }

        private static bool NearLand(bool[] water, int w, int h, int x, int y, int r)
        {
            for (int dy = -r; dy <= r; dy += 2)
                for (int dx = -r; dx <= r; dx += 2)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    if (!water[ny * w + nx]) return true;
                }
            return false;
        }

        private static bool NearWater(bool[] water, int w, int h, int x, int y, int r)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    if (water[ny * w + nx]) return true;
                }
            return false;
        }

        private static void DrawPolyline(Color32[] px, int w, int h, Vector2[] pts, float radius, Color32 color, float alpha)
        {
            int r = Mathf.CeilToInt(radius);
            for (int s = 0; s + 1 < pts.Length; s++)
            {
                Vector2 a = pts[s], b = pts[s + 1];
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - r - 1);
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x)) + r + 1);
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - r - 1);
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y)) + r + 1);
                Vector2 ab = b - a;
                float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        float d = Vector2.Distance(p, a + ab * t);
                        float cover = Mathf.Clamp01(radius - d + 0.5f) * alpha; // 1px anti-aliasing
                        if (cover <= 0f) continue;
                        int i = y * w + x;
                        px[i] = Lerp(px[i], color, cover);
                    }
                }
            }
        }

        private static Color32 Lerp(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);
    }
}
