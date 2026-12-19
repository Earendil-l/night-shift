using UnityEngine;
using UnityEngine.UI;

namespace Nobet.UnityAdapter.UI
{
    /// <summary>Expanding, fading ring used on the active call marker.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        public float Speed = 0.9f;
        public float MaxScale = 3.2f;
        private Image image;
        private Color baseColor;

        private void Awake()
        {
            image = GetComponent<Image>();
            baseColor = image != null ? image.color : Color.white;
        }

        private void Update()
        {
            if (image == null) return;
            float t = (Time.unscaledTime * Speed) % 1f;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, MaxScale, t);
            var c = baseColor;
            c.a = baseColor.a * (1f - t);
            image.color = c;
        }
    }
}
