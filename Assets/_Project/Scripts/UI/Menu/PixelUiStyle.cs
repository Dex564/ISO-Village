using UnityEngine;
using UnityEngine.UI;

public static class PixelUiStyle
{
    private const float PixelsPerUnit = 100f / 3f;

    private static Sprite panelSprite;
    private static Sprite insetSprite;
    private static Sprite buttonSprite;

    public static Sprite PanelSprite => panelSprite != null ? panelSprite : (panelSprite = CreatePanelSprite());
    public static Sprite InsetSprite => insetSprite != null ? insetSprite : (insetSprite = CreateInsetSprite());
    public static Sprite ButtonSprite => buttonSprite != null ? buttonSprite : (buttonSprite = CreateButtonSprite());

    private static readonly System.Collections.Generic.Dictionary<ResourceType, Sprite> resourceIcons = new();

    public static void ApplyPanel(Image image)
    {
        if (image == null) return;
        image.sprite = PanelSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = Color.white;
    }

    public static void ApplyInset(Image image)
    {
        if (image == null) return;
        image.sprite = InsetSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = Color.white;
    }

    public static void ApplyButton(Image image, Button button, Color tint)
    {
        if (image != null)
        {
            image.sprite = ButtonSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = tint;
        }

        if (button != null)
        {
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
        }
    }

    private static Sprite CreatePanelSprite()
    {
        const int size = 16;
        var tex = NewPixelTexture(size);

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outer = new Color(0.06f, 0.05f, 0.08f, 1f);
        Color bevelLight = new Color(0.56f, 0.49f, 0.37f, 1f);
        Color bevelDark = new Color(0.28f, 0.24f, 0.19f, 1f);
        Color innerLine = new Color(0.09f, 0.08f, 0.12f, 1f);
        Color fill = new Color(0.13f, 0.12f, 0.16f, 0.95f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isCorner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                if (isCorner)
                {
                    tex.SetPixel(x, y, clear);
                }
                else if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                {
                    tex.SetPixel(x, y, outer);
                }
                else if (x == 1 || y == 1 || x == size - 2 || y == size - 2)
                {
                    bool topOrLeft = y == size - 2 || x == 1;
                    tex.SetPixel(x, y, topOrLeft ? bevelLight : bevelDark);
                }
                else if (x == 2 || y == 2 || x == size - 3 || y == size - 3)
                {
                    tex.SetPixel(x, y, innerLine);
                }
                else
                {
                    tex.SetPixel(x, y, fill);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit,
            0,
            SpriteMeshType.FullRect,
            new Vector4(4f, 4f, 4f, 4f)
        );
    }

    private static Sprite CreateInsetSprite()
    {
        const int size = 16;
        var tex = NewPixelTexture(size);

        Color borderDark = new Color(0.05f, 0.04f, 0.07f, 1f);
        Color borderLight = new Color(0.24f, 0.21f, 0.26f, 1f);
        Color fill = new Color(0.08f, 0.07f, 0.11f, 0.85f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                {
                    bool topOrLeft = y == size - 1 || x == 0;
                    tex.SetPixel(x, y, topOrLeft ? borderDark : borderLight);
                }
                else if (x == 1 || y == 1 || x == size - 2 || y == size - 2)
                {
                    tex.SetPixel(x, y, borderDark);
                }
                else
                {
                    tex.SetPixel(x, y, fill);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit,
            0,
            SpriteMeshType.FullRect,
            new Vector4(3f, 3f, 3f, 3f)
        );
    }

    private static Sprite CreateButtonSprite()
    {
        const int size = 16;
        var tex = NewPixelTexture(size);

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outer = new Color(0.14f, 0.14f, 0.14f, 1f);
        Color bevelLight = new Color(1.00f, 1.00f, 1.00f, 1f);
        Color bevelDark = new Color(0.50f, 0.50f, 0.50f, 1f);
        Color fill = new Color(0.80f, 0.80f, 0.80f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isCorner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                if (isCorner)
                {
                    tex.SetPixel(x, y, clear);
                }
                else if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                {
                    tex.SetPixel(x, y, outer);
                }
                else if (x == 1 || y == 1 || x == size - 2 || y == size - 2)
                {
                    bool topOrLeft = y == size - 2 || x == 1;
                    tex.SetPixel(x, y, topOrLeft ? bevelLight : bevelDark);
                }
                else
                {
                    tex.SetPixel(x, y, fill);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit,
            0,
            SpriteMeshType.FullRect,
            new Vector4(3f, 3f, 3f, 3f)
        );
    }

    private static Texture2D NewPixelTexture(int size)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    public static Sprite GetResourceIcon(ResourceType type)
    {
        if (resourceIcons.TryGetValue(type, out Sprite cached) && cached != null)
            return cached;

        Sprite created = CreateResourceIcon(type);
        resourceIcons[type] = created;
        return created;
    }

    private static Sprite CreateResourceIcon(ResourceType type)
    {
        const int size = 16;
        var tex = NewPixelTexture(size);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.07f, 0.06f, 0.09f, 1f);

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, clear);

        void Px(int x, int y, Color c)
        {
            if (x >= 0 && x < size && y >= 0 && y < size)
                tex.SetPixel(x, y, c);
        }

        void RectFill(int x0, int y0, int w, int h, Color c)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    Px(x, y, c);
        }

        switch (type)
        {
            case ResourceType.Coins:
                // Монета с ободком и бликом
                RectFill(4, 3, 8, 10, outline);
                RectFill(5, 4, 6, 8, new Color(0.96f, 0.74f, 0.18f, 1f));
                RectFill(6, 5, 4, 6, new Color(1f, 0.88f, 0.36f, 1f));
                RectFill(7, 6, 2, 4, new Color(1f, 0.97f, 0.75f, 1f));
                break;

            case ResourceType.Wood:
                // Бревно с торцом и кольцами
                RectFill(2, 5, 12, 6, outline);
                RectFill(3, 6, 9, 4, new Color(0.56f, 0.33f, 0.16f, 1f));
                RectFill(3, 9, 9, 1, new Color(0.72f, 0.46f, 0.24f, 1f));
                RectFill(11, 6, 2, 4, new Color(0.88f, 0.70f, 0.48f, 1f));
                Px(12, 7, new Color(0.56f, 0.33f, 0.16f, 1f));
                break;

            case ResourceType.Stone:
                // Гранёный камень
                RectFill(3, 3, 10, 9, outline);
                RectFill(4, 4, 8, 7, new Color(0.52f, 0.56f, 0.62f, 1f));
                RectFill(4, 8, 5, 3, new Color(0.76f, 0.81f, 0.87f, 1f));
                RectFill(9, 4, 3, 4, new Color(0.36f, 0.40f, 0.46f, 1f));
                break;

            case ResourceType.Food:
                // Яблоко с листиком
                RectFill(4, 2, 8, 10, outline);
                RectFill(5, 3, 6, 8, new Color(0.84f, 0.23f, 0.21f, 1f));
                RectFill(6, 8, 2, 2, new Color(1f, 0.68f, 0.62f, 1f));
                RectFill(8, 12, 3, 2, outline);
                RectFill(9, 12, 2, 2, new Color(0.28f, 0.76f, 0.34f, 1f));
                Px(7, 11, new Color(0.45f, 0.26f, 0.12f, 1f));
                break;

            case ResourceType.Wheat:
                // Колос пшеницы
                RectFill(7, 2, 2, 12, new Color(0.72f, 0.52f, 0.16f, 1f));
                RectFill(4, 5, 3, 2, new Color(0.98f, 0.82f, 0.28f, 1f));
                RectFill(9, 6, 3, 2, new Color(0.98f, 0.82f, 0.28f, 1f));
                RectFill(4, 9, 3, 2, new Color(0.98f, 0.82f, 0.28f, 1f));
                RectFill(9, 10, 3, 2, new Color(0.98f, 0.82f, 0.28f, 1f));
                Px(7, 14, new Color(1f, 0.92f, 0.55f, 1f));
                break;
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }
}