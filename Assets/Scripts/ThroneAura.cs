using UnityEngine;

// Pixel flames drawn behind the fighter, with a transparent core and a hot inner rim.
internal static class ThroneAura
{
    internal enum Style { Jade, Azure, Violet, Rose, Crimson, Gold }
    private static readonly Color32[] edges = {
        new Color32(0, 175, 107, 255), new Color32(22, 92, 245, 255),
        new Color32(118, 40, 219, 255), new Color32(218, 18, 139, 255),
        new Color32(215, 15, 36, 255), new Color32(247, 109, 3, 255)
    };
    private static readonly Color32[] highlights = {
        new Color32(90, 255, 194, 255), new Color32(80, 241, 255, 255),
        new Color32(206, 139, 255, 255), new Color32(255, 139, 230, 255),
        new Color32(255, 139, 104, 255), new Color32(255, 237, 67, 255)
    };
    private const int W = 104, H = 120, Frames = 8;
    private static readonly Sprite[,] cache = new Sprite[edges.Length, Frames];

    internal static Color Tint(Style style) => highlights[(int)style];

    internal static void Show(SpriteRenderer renderer, Style style, bool visible, bool charging)
    {
        if (renderer.gameObject.activeSelf != visible) renderer.gameObject.SetActive(visible);
        if (!visible) return;
        int frame = Mathf.FloorToInt(Time.time * (charging ? 20 : 13)) % Frames;
        ref Sprite sprite = ref cache[(int)style, frame];
        if (sprite == null) sprite = Draw((int)style, frame);
        renderer.sprite = sprite;
        renderer.transform.localScale = Vector3.one * (charging ? 1.13f : 1f);
    }

    private static Sprite Draw(int style, int frame)
    {
        float phase = frame * (2 * Mathf.PI / Frames);
        Color32 edge = edges[style], bright = highlights[style];
        Color32 core = Color.Lerp(bright, Color.white, .65f);
        var pixels = new Color32[W * H];
        void Span(int y, float a, float b, Color32 color)
        {
            if (y < 0 || y >= H) return;
            int left = Mathf.Max(0, W / 2 + Mathf.RoundToInt(Mathf.Min(a, b)));
            int right = Mathf.Min(W - 1, W / 2 + Mathf.RoundToInt(Mathf.Max(a, b)));
            for (int x = left; x <= right; x++) pixels[y * W + x] = color;
        }

        // Offset the tongues independently on each side so their tips curl as they rise.
        for (int layer = 0; layer < 3; layer++)
        {
            Color32 color = layer == 0 ? edge : layer == 1 ? bright : core;
            color.a = (byte)(layer == 0 ? 246 : layer == 1 ? 214 : 126);
            for (int side = -1; side <= 1; side += 2)
            {
                float angle = phase + side * 1.1f;
                for (int y = 0; y < 82; y++)
                {
                    float t = y / 82f;
                    float radius = (34 - layer * 4 + 1.6f * Mathf.Sin(angle - t * 7))
                        * Mathf.Sqrt(1 - Mathf.Pow((t - .42f) / .59f, 2));
                    Span(y + 7, 0, side * radius, color);
                }
                for (int i = 0; i < 7; i++)
                {
                    float wave = angle + i * 2.3f;
                    float baseX = 26 * Mathf.Sin(.48f + i * .41f);
                    float tipX = 46 - i * i * 1.18f + 3 * Mathf.Sin(wave);
                    int start = 8 + 10 * i;
                    int length = Mathf.RoundToInt(26 + i * 3 + 4 * Mathf.Cos(wave) - layer * 6);
                    for (int j = 0; j < length; j++)
                    {
                        float t = (float)j / length;
                        float x = Mathf.Lerp(baseX, tipX, t) - layer * 3
                            + Mathf.Sin(t * 5 + wave) * t * 3;
                        float width = (12 - layer) * (1 - t * t);
                        Span(start + j, side * (x - width), side * (x + width), color);
                    }
                }
            }
        }
        // Clear the center, leaving a softly colored halo around the sprite.
        for (int y = 0; y < 73; y++)
        {
            float t = (y - 34) / 39f;
            float r = 24 * Mathf.Sqrt(1 - t * t);
            Color32 mist = core;
            mist.a = 54;
            Span(y + 7, -r, r, mist);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 5; i++)
            {
                float wave = phase + i * 2.6f + side;
                int bottom = 11 + i * 15;
                int length = 15 + Mathf.RoundToInt(5 * Mathf.Sin(wave));
                for (int j = 0; j < length; j++)
                {
                    float t = (float)j / length;
                    float x = 17 + 10 * Mathf.Sin((bottom + j) * .044f) +
                        5 * t + 2 * Mathf.Sin(wave + t * 4);
                    float width = 2.6f * Mathf.Sin(t * Mathf.PI);
                    Color32 flare = core;
                    flare.a = (byte)(205 - 105 * t);
                    Span(bottom + j, side * (x - width), side * (x + width), flare);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                int y = 20 + (frame * 10 + i * 27 + side * 8 + 80) % 80;
                int x = side * (47 - i * 4);
                Span(y, x - 1, x + 1, bright);
                Span(y + 1, x, x, core);
                Span(y + 2, x, x, bright);
            }
        }
        for (int y = -5; y <= 5; y++)
        {
            float x = 33 * Mathf.Sqrt(1 - y * y / 25f);
            Span(y + 6, -x, x, bright);
            if (Mathf.Abs(y) <= 3)
            {
                float inner = 28 * Mathf.Sqrt(1 - y * y / 9f);
                Span(y + 6, -inner, inner, new Color32(core.r, core.g, core.b, 72));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(.5f, 6f / H), 96f, 0, SpriteMeshType.FullRect);
    }
}
