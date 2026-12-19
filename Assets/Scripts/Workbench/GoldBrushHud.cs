using UnityEngine;
using UnityEngine.UI;

internal sealed class GoldBrushHud
{
    private static readonly Color32 Ivory = new(253, 245, 220, 245);
    private static readonly Color32 Gold = new(246, 192, 84, 255);
    private readonly GameObject root;
    private readonly RawImage ring;

    public GoldBrushHud(Transform parent)
    {
        root = new GameObject("GoldBrushHud", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(parent, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        var brush = new GameObject("Brush", typeof(RectTransform), typeof(CanvasRenderer));
        brush.transform.SetParent(root.transform, false);
        ring = brush.AddComponent<RawImage>();
        ring.raycastTarget = false;
        ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.zero;
        ring.texture = CreateRing();
        Hide();
    }

    public void Show(Vector2 pointer, float radius, bool onSeam, bool painting)
    {
        if (!root.activeSelf)
            root.SetActive(true);

        ring.rectTransform.anchoredPosition = pointer;
        ring.rectTransform.sizeDelta = Vector2.one * (radius * 64f / 28f);
        ring.color = !onSeam ? Ivory : painting ? new Color32(255, 227, 130, 255) : Gold;
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
    }

    public void Dispose()
    {
        if (ring != null)
            Object.Destroy(ring.texture);
        if (root != null)
            Object.Destroy(root);
    }

    private static Texture2D CreateRing()
    {
        // The dark rim keeps the brush visible over both porcelain and gold.
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, true) { name = "Brush ring" };
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float distance = Mathf.Abs(new Vector2(x - 31.5f, y - 31.5f).magnitude - 28f);
            float tone = Mathf.Clamp01(2f - distance);
            texture.SetPixel(x, y, new Color(tone, tone, tone, Mathf.Clamp01(3.2f - distance)));
        }
        texture.Apply(true, true);
        return texture;
    }
}
