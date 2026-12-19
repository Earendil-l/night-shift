using UnityEngine;
using UnityEngine.UI;
namespace Nobet.UnityAdapter.Map
{
    // Extends the map's water grid without resizing the map or its coordinates.
    public sealed class SeaGridContinuation : MonoBehaviour
    {
        public RectTransform Map;
        public int MapTextureWidth;
        public int MapTextureHeight;
        private RawImage image;
        private Texture2D tile;
        private readonly Vector3[] mapCorners = new Vector3[4];
        private readonly Vector3[] seaCorners = new Vector3[4];
        private void Start()
        {
            int step = Mathf.Max(32, MapTextureWidth / 32);
            tile = new Texture2D(step, step, TextureFormat.RGBA32, false);
            tile.wrapMode = TextureWrapMode.Repeat;
            tile.filterMode = FilterMode.Bilinear;
            var water = new Color32(22, 26, 28, 255);
            Color grid = Color.Lerp(water, Color.white, .035f);
            var pixels = new Color[step * step];
            for (int y = 0; y < step; y++)
                for (int x = 0; x < step; x++)
                    pixels[y * step + x] = x == 0 || y == 0 ? grid : (Color)water;
            tile.SetPixels(pixels); tile.Apply();
            image = gameObject.AddComponent<RawImage>();
            image.texture = tile; image.raycastTarget = false;
        }
        private void LateUpdate()
        {
            if (image == null || Map == null) return;
            Map.GetWorldCorners(mapCorners);
            ((RectTransform)transform).GetWorldCorners(seaCorners);
            float width = mapCorners[3].x - mapCorners[0].x;
            float height = mapCorners[1].y - mapCorners[0].y;
            if (width <= 0 || height <= 0) return;
            float sx = MapTextureWidth / width / tile.width;
            float sy = MapTextureHeight / height / tile.height;
            image.uvRect = new Rect((seaCorners[0].x - mapCorners[0].x) * sx,
                (seaCorners[0].y - mapCorners[0].y) * sy,
                (seaCorners[3].x - seaCorners[0].x) * sx,
                (seaCorners[1].y - seaCorners[0].y) * sy);
        }
        private void OnDestroy() { if (tile != null) Destroy(tile); }
    }
}
