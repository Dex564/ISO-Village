using UnityEngine;
using UnityEngine.UI;

public static class PixelUiStyle
{
    private const float PixelsPerUnit = 100f / 3f; // 1 пиксель спрайта = 3 px на Canvas (1920x1080)

    private static Sprite panelSprite;
    private static Sprite insetSprite;
    private static Sprite buttonSprite;

    public static Sprite PanelSprite => panelSprite != null ? panelSprite : (panelSprite = CreatePanelSprite());
    public static Sprite InsetSprite => insetSprite != null ? insetSprite : (insetSprite = CreateInsetSprite());
    public static Sprite ButtonSprite => buttonSprite != null ? buttonSprite : (buttonSprite = CreateButtonSprite());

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

        // Нейтральные оттенки серого, чтобы Image.color окрашивал кнопку целиком с сохранением пиксельного объёма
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
}