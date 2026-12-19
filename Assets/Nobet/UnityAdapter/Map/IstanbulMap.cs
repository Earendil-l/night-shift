using UnityEngine;

namespace Nobet.UnityAdapter.Map
{
    /// <summary>
    /// Hand-traced, simplified geography of central Istanbul (approximate WGS84 coordinates).
    /// Not survey-accurate: it is a stylised tactical map, good enough to place incidents.
    /// Points are (longitude, latitude).
    /// </summary>
    public static class IstanbulMap
    {
        // View bounds = the whole playable area: from Beylikdüzü / Esenyurt / Arnavutköy in the west
        // to Üsküdar / Kadıköy in the east. Sized for the top two-thirds of a 16:9 screen
        // (the bottom third belongs to the hero cards), i.e. an aspect ratio of about 2.67.
        public const float LonMin = 28.565f;
        public const float LonMax = 29.105f;
        public const float LatMin = 40.955f;
        public const float LatMax = 41.108f;

        public static float Aspect =>
            (LonMax - LonMin) * Mathf.Cos(Mathf.Deg2Rad * (LatMin + LatMax) * 0.5f) / (LatMax - LatMin);

        /// <summary>Normalised map position (0..1, origin bottom-left).</summary>
        public static Vector2 ToUv(double lat, double lon) =>
            new Vector2((float)((lon - LonMin) / (LonMax - LonMin)), (float)((lat - LatMin) / (LatMax - LatMin)));

        /// <summary>
        /// Marmara Sea + Golden Horn + Bosphorus as one polygon: European coast west → east,
        /// into the Golden Horn and back, up the European Bosphorus shore, across the top edge,
        /// down the Asian shore and along the Kadıköy coast, then around the bottom of the view.
        /// </summary>
        public static readonly Vector2[] Sea =
        {
            new Vector2(28.500f, 41.000f), new Vector2(28.560f, 40.996f), new Vector2(28.600f, 40.992f),
            new Vector2(28.640f, 40.988f), new Vector2(28.680f, 40.982f), new Vector2(28.705f, 40.976f),
            new Vector2(28.730f, 40.975f), new Vector2(28.760f, 40.978f), new Vector2(28.790f, 40.968f),
            new Vector2(28.812f, 40.959f), new Vector2(28.826f, 40.955f), new Vector2(28.840f, 40.961f),
            new Vector2(28.856f, 40.968f), new Vector2(28.875f, 40.973f), new Vector2(28.893f, 40.980f),
            new Vector2(28.906f, 40.985f), new Vector2(28.918f, 40.991f), new Vector2(28.927f, 40.994f),
            new Vector2(28.940f, 40.998f), new Vector2(28.950f, 40.997f), new Vector2(28.960f, 40.999f),
            new Vector2(28.968f, 41.003f), new Vector2(28.977f, 41.004f), new Vector2(28.983f, 41.007f),
            new Vector2(28.988f, 41.013f), new Vector2(28.986f, 41.017f), new Vector2(28.979f, 41.0185f),
            // Golden Horn, south shore (heading north-west)
            new Vector2(28.971f, 41.0185f), new Vector2(28.962f, 41.0235f), new Vector2(28.955f, 41.0270f),
            new Vector2(28.949f, 41.0310f), new Vector2(28.946f, 41.0350f), new Vector2(28.941f, 41.0410f),
            new Vector2(28.934f, 41.0470f), new Vector2(28.932f, 41.0530f), new Vector2(28.936f, 41.0560f),
            // Golden Horn, north shore (heading back south-east)
            new Vector2(28.941f, 41.0515f), new Vector2(28.948f, 41.0440f), new Vector2(28.955f, 41.0385f),
            new Vector2(28.962f, 41.0335f), new Vector2(28.968f, 41.0275f), new Vector2(28.976f, 41.0240f),
            // Bosphorus, European shore (heading north)
            new Vector2(28.982f, 41.0265f), new Vector2(28.988f, 41.0310f), new Vector2(28.993f, 41.0350f),
            new Vector2(29.000f, 41.0385f), new Vector2(29.007f, 41.0415f), new Vector2(29.017f, 41.0445f),
            new Vector2(29.026f, 41.0470f), new Vector2(29.031f, 41.0530f), new Vector2(29.034f, 41.0590f),
            new Vector2(29.042f, 41.0670f), new Vector2(29.043f, 41.0770f), new Vector2(29.055f, 41.0845f),
            new Vector2(29.054f, 41.0950f), new Vector2(29.056f, 41.1060f), new Vector2(29.055f, 41.1150f),
            new Vector2(29.060f, 41.1300f),
            // across the top of the view
            new Vector2(29.085f, 41.1300f),
            // Bosphorus, Asian shore (heading south)
            new Vector2(29.078f, 41.1150f), new Vector2(29.067f, 41.1000f), new Vector2(29.066f, 41.0830f),
            new Vector2(29.062f, 41.0750f), new Vector2(29.060f, 41.0680f), new Vector2(29.053f, 41.0530f),
            new Vector2(29.045f, 41.0460f), new Vector2(29.033f, 41.0360f), new Vector2(29.025f, 41.0310f),
            new Vector2(29.014f, 41.0270f), new Vector2(29.009f, 41.0235f), new Vector2(29.007f, 41.0190f),
            new Vector2(29.009f, 41.0090f), new Vector2(29.012f, 41.0010f), new Vector2(29.020f, 40.9980f),
            new Vector2(29.022f, 40.9920f), new Vector2(29.024f, 40.9880f), new Vector2(29.025f, 40.9790f),
            new Vector2(29.027f, 40.9755f), new Vector2(29.035f, 40.9790f), new Vector2(29.041f, 40.9725f),
            new Vector2(29.036f, 40.9630f), new Vector2(29.048f, 40.9625f), new Vector2(29.062f, 40.9630f),
            new Vector2(29.080f, 40.9580f), new Vector2(29.095f, 40.9520f), new Vector2(29.110f, 40.9440f),
            new Vector2(29.200f, 40.9300f),
            // around the bottom of the view
            new Vector2(29.200f, 40.880f), new Vector2(28.500f, 40.880f)
        };

        /// <summary>Eastern tip of Büyükçekmece Lake (only its edge is in view).</summary>
        public static readonly Vector2[] BuyukcekmeceLake =
        {
            new Vector2(28.500f, 41.010f), new Vector2(28.572f, 41.015f), new Vector2(28.583f, 41.040f),
            new Vector2(28.578f, 41.070f), new Vector2(28.560f, 41.090f), new Vector2(28.500f, 41.095f)
        };

        public static readonly Vector2[] KucukcekmeceLake =
        {
            new Vector2(28.745f, 40.985f), new Vector2(28.762f, 40.983f), new Vector2(28.775f, 40.995f),
            new Vector2(28.780f, 41.012f), new Vector2(28.773f, 41.030f), new Vector2(28.765f, 41.045f),
            new Vector2(28.752f, 41.040f), new Vector2(28.747f, 41.020f), new Vector2(28.741f, 41.000f)
        };

        public static readonly Vector2[] AlibeykoyReservoir =
        {
            new Vector2(28.918f, 41.088f), new Vector2(28.932f, 41.089f), new Vector2(28.943f, 41.096f),
            new Vector2(28.949f, 41.104f), new Vector2(28.941f, 41.107f), new Vector2(28.928f, 41.100f),
            new Vector2(28.917f, 41.094f)
        };

        public static readonly Vector2[][] Water = { Sea, KucukcekmeceLake, AlibeykoyReservoir, BuyukcekmeceLake };

        /// <summary>Main roads (bridges are simply where a road crosses water).</summary>
        public static readonly Vector2[][] MajorRoads =
        {
            // D-100 (E-5), incl. 15 Temmuz Şehitler Köprüsü
            new[]
            {
                new Vector2(28.500f, 41.006f), new Vector2(28.600f, 41.000f), new Vector2(28.700f, 40.995f), new Vector2(28.760f, 40.990f),
                new Vector2(28.800f, 40.990f), new Vector2(28.840f, 40.995f), new Vector2(28.870f, 41.005f),
                new Vector2(28.895f, 41.010f), new Vector2(28.920f, 41.018f), new Vector2(28.935f, 41.032f),
                new Vector2(28.945f, 41.045f), new Vector2(28.960f, 41.052f), new Vector2(28.980f, 41.060f),
                new Vector2(28.995f, 41.066f), new Vector2(29.010f, 41.069f), new Vector2(29.022f, 41.058f),
                new Vector2(29.030f, 41.049f), new Vector2(29.046f, 41.044f), new Vector2(29.056f, 41.030f),
                new Vector2(29.070f, 41.015f), new Vector2(29.090f, 40.995f), new Vector2(29.200f, 40.970f)
            },
            // TEM (O-2), incl. Fatih Sultan Mehmet Köprüsü
            new[]
            {
                new Vector2(28.500f, 41.080f), new Vector2(28.600f, 41.075f), new Vector2(28.700f, 41.070f), new Vector2(28.760f, 41.065f),
                new Vector2(28.820f, 41.060f), new Vector2(28.860f, 41.060f), new Vector2(28.900f, 41.070f),
                new Vector2(28.940f, 41.080f), new Vector2(28.980f, 41.085f), new Vector2(29.010f, 41.086f),
                new Vector2(29.040f, 41.090f), new Vector2(29.058f, 41.091f), new Vector2(29.080f, 41.090f),
                new Vector2(29.100f, 41.078f), new Vector2(29.200f, 41.040f)
            },
        };

        public static readonly Vector2[][] MinorRoads =
        {
            // Galata and Atatürk bridges over the Golden Horn
            new[] { new Vector2(28.973f, 41.0170f), new Vector2(28.975f, 41.0260f) },
            new[] { new Vector2(28.961f, 41.0210f), new Vector2(28.966f, 41.0320f) },
            // Kennedy Caddesi (coast road, European side)
            new[]
            {
                new Vector2(28.812f, 40.963f), new Vector2(28.856f, 40.972f), new Vector2(28.893f, 40.984f),
                new Vector2(28.927f, 40.997f), new Vector2(28.960f, 41.002f), new Vector2(28.983f, 41.010f)
            },
            // Basın Ekspres / Mahmutbey axis
            new[] { new Vector2(28.820f, 40.995f), new Vector2(28.830f, 41.030f), new Vector2(28.840f, 41.060f) },
            // Büyükdere Caddesi
            new[] { new Vector2(28.987f, 41.040f), new Vector2(28.995f, 41.066f), new Vector2(29.012f, 41.085f), new Vector2(29.030f, 41.110f) },
            // Asian side: Üsküdar – Kadıköy
            new[] { new Vector2(29.016f, 41.026f), new Vector2(29.030f, 41.010f), new Vector2(29.032f, 40.990f), new Vector2(29.060f, 40.975f), new Vector2(29.100f, 40.965f) },
        };

        /// <summary>Atatürk Airport runways (decoration).</summary>
        public static readonly Vector2[][] Runways =
        {
            new[] { new Vector2(28.803f, 40.970f), new Vector2(28.826f, 40.993f) },
            new[] { new Vector2(28.812f, 40.967f), new Vector2(28.835f, 40.990f) },
            new[] { new Vector2(28.798f, 40.985f), new Vector2(28.836f, 40.979f) },
        };

        public struct Place
        {
            public string Name;
            public float Lat;
            public float Lon;
            public bool Major;
            public Place(string name, float lat, float lon, bool major = true) { Name = name; Lat = lat; Lon = lon; Major = major; }
        }

        public static readonly Place[] Districts =
        {
            new Place("BAŞAKŞEHİR", 41.083f, 28.802f),
            new Place("BAĞCILAR", 41.040f, 28.845f),
            new Place("ESENLER", 41.055f, 28.880f),
            new Place("BAHÇELİEVLER", 41.003f, 28.852f),
            new Place("BAKIRKÖY", 40.981f, 28.873f),
            new Place("GÜNGÖREN", 41.022f, 28.877f),
            new Place("ZEYTİNBURNU", 40.999f, 28.904f),
            new Place("BAYRAMPAŞA", 41.043f, 28.909f),
            new Place("GAZİOSMANPAŞA", 41.073f, 28.905f),
            new Place("SULTANGAZİ", 41.089f, 28.868f),
            new Place("EYÜPSULTAN", 41.062f, 28.937f),
            new Place("FATİH", 41.013f, 28.948f),
            new Place("BEYOĞLU", 41.037f, 28.972f),
            new Place("KAĞITHANE", 41.082f, 28.973f),
            new Place("ŞİŞLİ", 41.058f, 28.988f),
            new Place("BEŞİKTAŞ", 41.060f, 29.017f),
            new Place("SARIYER", 41.089f, 29.028f),
            new Place("ÜSKÜDAR", 41.032f, 29.047f),
            new Place("KADIKÖY", 40.988f, 29.050f),
            new Place("KÜÇÜKÇEKMECE", 41.012f, 28.795f),
            new Place("AVCILAR", 40.992f, 28.715f),
            new Place("ESENYURT", 41.035f, 28.680f),
            new Place("ARNAVUTKÖY", 41.088f, 28.720f),
            new Place("BEYLİKDÜZÜ", 41.000f, 28.640f),
        };

        public static readonly Place[] Waters =
        {
            new Place("MARMARA DENİZİ", 40.979f, 28.968f),
            new Place("HALİÇ", 41.034f, 28.951f, false),
            new Place("KÜÇÜKÇEKMECE GÖLÜ", 41.016f, 28.760f, false),
            new Place("İSTANBUL BOĞAZI", 41.075f, 29.050f, false),
        };
    }
}
