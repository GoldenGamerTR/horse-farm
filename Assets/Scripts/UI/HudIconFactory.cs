using UnityEngine;

namespace HorseFarm.UI
{
    public static class HudIconFactory
    {
        public static Texture2D Coin;
        public static Texture2D Star;
        public static Texture2D Horse;
        public static Texture2D Sun;
        public static Texture2D Moon;
        public static Texture2D Region;
        public static Texture2D Bag;
        public static Texture2D Quest;
        public static Texture2D Barn;
        public static Texture2D Feed;
        public static Texture2D Apple;
        public static Texture2D Water;
        public static Texture2D Heart;
        public static Texture2D Medicine;
        public static Texture2D Warning;
        public static Texture2D Rope;

        private static bool _initialized;

        public static void EnsureCreated()
        {
            if (_initialized) return;
            _initialized = true;

            Coin = CreateCoinIcon();
            Star = CreateStarIcon();
            Horse = CreateHorseIcon();
            Sun = CreateSunIcon();
            Moon = CreateMoonIcon();
            Region = CreateRegionIcon();
            Bag = CreateBagIcon();
            Quest = CreateQuestIcon();
            Barn = CreateBarnIcon();
            Feed = CreateFeedIcon();
            Apple = CreateAppleIcon();
            Water = CreateWaterIcon();
            Heart = CreateHeartIcon();
            Medicine = CreateMedicineIcon();
            Warning = CreateWarningIcon();
            Rope = CreateRopeIcon();
        }

        private static Texture2D NewIcon(int size = 32)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color clear = new Color(0, 0, 0, 0);
            Color[] pix = new Color[size * size];
            for (int i = 0; i < pix.Length; i++) pix[i] = clear;
            tex.SetPixels(pix);
            return tex;
        }

        private static void DrawCircle(Texture2D t, float cx, float cy, float r, Color col)
        {
            int w = t.width; int h = t.height;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    if (d <= r)
                    {
                        float aa = Mathf.Clamp01(r - d + 0.5f);
                        BlendPixel(t, x, y, new Color(col.r, col.g, col.b, col.a * aa));
                    }
                }
            }
        }

        private static void DrawRect(Texture2D t, int x0, int y0, int x1, int y1, Color col)
        {
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(t.height - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(t.width - 1, x1); x++)
                    BlendPixel(t, x, y, col);
        }

        private static void BlendPixel(Texture2D t, int x, int y, Color src)
        {
            if (x < 0 || y < 0 || x >= t.width || y >= t.height) return;
            Color dst = t.GetPixel(x, y);
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) { t.SetPixel(x, y, Color.clear); return; }
            Color res = (src * src.a + dst * dst.a * (1f - src.a)) / outA;
            res.a = outA;
            t.SetPixel(x, y, res);
        }

        private static Texture2D CreateCoinIcon()
        {
            var t = NewIcon();
            DrawCircle(t, 16, 16, 13.5f, new Color(0.82f, 0.56f, 0.08f));
            DrawCircle(t, 16, 16, 11.2f, new Color(1.0f, 0.84f, 0.22f));
            DrawCircle(t, 16, 16, 8.2f, new Color(0.92f, 0.68f, 0.12f));
            DrawRect(t, 14, 10, 17, 21, new Color(1.0f, 0.94f, 0.55f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateStarIcon()
        {
            var t = NewIcon();
            Color gold = new Color(1.0f, 0.86f, 0.28f);
            Color outline = new Color(0.75f, 0.45f, 0.05f);
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = x - 15.5f;
                    float dy = y - 15.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    float sector = Mathf.Abs(Mathf.Repeat(ang + Mathf.PI / 5f, 2f * Mathf.PI / 5f) - Mathf.PI / 5f);
                    float starR = Mathf.Lerp(13.5f, 5.8f, sector / (Mathf.PI / 5f));
                    if (dist <= starR)
                        t.SetPixel(x, y, dist > starR - 1.5f ? outline : gold);
                }
            }
            t.Apply();
            return t;
        }

        private static Texture2D CreateHorseIcon()
        {
            var t = NewIcon();
            Color brown = new Color(0.86f, 0.64f, 0.42f);
            Color mane = new Color(0.35f, 0.20f, 0.10f);
            DrawRect(t, 9, 5, 19, 17, brown);   // Neck
            DrawRect(t, 11, 15, 25, 23, brown); // Head & muzzle
            DrawRect(t, 10, 23, 14, 29, brown); // Ears
            DrawRect(t, 6, 7, 10, 23, mane);    // Mane
            DrawCircle(t, 16, 20, 1.8f, new Color(0.1f, 0.08f, 0.08f)); // Eye
            t.Apply();
            return t;
        }

        private static Texture2D CreateSunIcon()
        {
            var t = NewIcon();
            Color ray = new Color(1.0f, 0.82f, 0.22f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                DrawCircle(t, 16 + Mathf.Cos(a) * 12f, 16 + Mathf.Sin(a) * 12f, 2.3f, ray);
            }
            DrawCircle(t, 16, 16, 8.2f, new Color(1.0f, 0.90f, 0.35f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateMoonIcon()
        {
            var t = NewIcon();
            Color moon = new Color(0.82f, 0.90f, 1.0f);
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d1 = Vector2.Distance(new Vector2(x, y), new Vector2(15, 16));
                    float d2 = Vector2.Distance(new Vector2(x, y), new Vector2(20.5f, 18.5f));
                    if (d1 <= 11.5f && d2 >= 9.5f)
                        t.SetPixel(x, y, moon);
                }
            }
            t.Apply();
            return t;
        }

        private static Texture2D CreateRegionIcon()
        {
            var t = NewIcon();
            Color pin = new Color(0.32f, 0.86f, 0.56f);
            DrawCircle(t, 16, 20, 8.5f, pin);
            for (int y = 4; y <= 16; y++)
            {
                float halfW = ((y - 4f) / 12f) * 7.5f;
                DrawRect(t, Mathf.RoundToInt(16 - halfW), y, Mathf.RoundToInt(16 + halfW), y, pin);
            }
            DrawCircle(t, 16, 20, 3.6f, new Color(0.10f, 0.16f, 0.22f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateBagIcon()
        {
            var t = NewIcon();
            DrawRect(t, 7, 5, 24, 21, new Color(0.76f, 0.52f, 0.28f));
            DrawRect(t, 10, 21, 21, 26, new Color(0.62f, 0.40f, 0.20f));
            DrawRect(t, 13, 13, 18, 17, new Color(1.0f, 0.85f, 0.25f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateQuestIcon()
        {
            var t = NewIcon();
            DrawRect(t, 7, 5, 24, 26, new Color(0.95f, 0.88f, 0.68f));
            DrawRect(t, 10, 19, 21, 21, new Color(0.38f, 0.28f, 0.16f));
            DrawRect(t, 10, 14, 21, 16, new Color(0.38f, 0.28f, 0.16f));
            DrawRect(t, 10, 9, 17, 11, new Color(0.38f, 0.28f, 0.16f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateBarnIcon()
        {
            var t = NewIcon();
            Color roof = new Color(0.86f, 0.28f, 0.24f);
            Color wall = new Color(0.94f, 0.90f, 0.84f);
            DrawRect(t, 7, 4, 24, 17, wall);
            for (int y = 17; y <= 28; y++)
            {
                float halfW = (1f - (y - 17f) / 12f) * 12f;
                DrawRect(t, Mathf.RoundToInt(16 - halfW), y, Mathf.RoundToInt(16 + halfW), y, roof);
            }
            DrawRect(t, 12, 4, 19, 13, new Color(0.45f, 0.25f, 0.12f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateFeedIcon()
        {
            var t = NewIcon();
            Color wheat = new Color(0.96f, 0.78f, 0.26f);
            DrawRect(t, 15, 4, 17, 25, wheat);
            DrawCircle(t, 12, 22, 3.2f, wheat);
            DrawCircle(t, 20, 22, 3.2f, wheat);
            DrawCircle(t, 11, 15, 3.2f, wheat);
            DrawCircle(t, 21, 15, 3.2f, wheat);
            DrawCircle(t, 16, 26, 3.2f, wheat);
            t.Apply();
            return t;
        }

        private static Texture2D CreateAppleIcon()
        {
            var t = NewIcon();
            DrawCircle(t, 13.5f, 13f, 8.2f, new Color(0.92f, 0.20f, 0.20f));
            DrawCircle(t, 18.5f, 13f, 8.2f, new Color(0.92f, 0.20f, 0.20f));
            DrawRect(t, 15, 20, 17, 27, new Color(0.42f, 0.26f, 0.12f));
            DrawCircle(t, 20, 25, 3.2f, new Color(0.28f, 0.82f, 0.34f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateWaterIcon()
        {
            var t = NewIcon();
            Color blue = new Color(0.24f, 0.72f, 1.0f);
            DrawCircle(t, 16, 12, 8.5f, blue);
            for (int y = 14; y <= 27; y++)
            {
                float halfW = (1f - (y - 14f) / 14f) * 8f;
                DrawRect(t, Mathf.RoundToInt(16 - halfW), y, Mathf.RoundToInt(16 + halfW), y, blue);
            }
            DrawCircle(t, 13, 12, 2.2f, new Color(0.75f, 0.94f, 1f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateHeartIcon()
        {
            var t = NewIcon();
            Color pink = new Color(1.0f, 0.32f, 0.48f);
            DrawCircle(t, 11.5f, 20f, 6.2f, pink);
            DrawCircle(t, 20.5f, 20f, 6.2f, pink);
            for (int y = 6; y <= 19; y++)
            {
                float halfW = ((y - 6f) / 13f) * 11f;
                DrawRect(t, Mathf.RoundToInt(16 - halfW), y, Mathf.RoundToInt(16 + halfW), y, pink);
            }
            t.Apply();
            return t;
        }

        private static Texture2D CreateMedicineIcon()
        {
            var t = NewIcon();
            DrawCircle(t, 16, 16, 13f, new Color(0.18f, 0.78f, 0.48f));
            DrawRect(t, 13, 7, 18, 24, Color.white);
            DrawRect(t, 7, 13, 24, 18, Color.white);
            t.Apply();
            return t;
        }

        private static Texture2D CreateWarningIcon()
        {
            var t = NewIcon();
            Color yellow = new Color(1.0f, 0.82f, 0.16f);
            for (int y = 5; y <= 27; y++)
            {
                float halfW = (1f - (y - 5f) / 22f) * 13f;
                DrawRect(t, Mathf.RoundToInt(16 - halfW), y, Mathf.RoundToInt(16 + halfW), y, yellow);
            }
            DrawRect(t, 14, 13, 17, 21, new Color(0.12f, 0.08f, 0.08f));
            DrawRect(t, 14, 8, 17, 10, new Color(0.12f, 0.08f, 0.08f));
            t.Apply();
            return t;
        }

        private static Texture2D CreateRopeIcon()
        {
            var t = NewIcon();
            DrawCircle(t, 16, 16, 11f, new Color(0.85f, 0.65f, 0.35f));
            DrawCircle(t, 16, 16, 6.5f, new Color(0.10f, 0.14f, 0.20f));
            t.Apply();
            return t;
        }
    }
}
