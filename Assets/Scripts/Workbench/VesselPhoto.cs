using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

internal sealed class VesselPhoto
{
    private const float PortraitYaw = -12f;
    private readonly Camera view;
    private readonly Camera portraitCamera;
    private readonly Transform model;
    private readonly GameObject canvas;
    private readonly RectTransform card;
    private readonly RenderTexture portrait;
    private readonly UniversalRenderPipeline.SingleCameraRequest capture;
    private float lastYaw = float.NaN;
    private float zoom;

    public VesselPhoto(Transform parent, IReadOnlyList<Piece> pieces, Bounds solvedBounds, Camera view)
    {
        this.view = view;
        portrait = new RenderTexture(480, 672, 24, RenderTextureFormat.ARGB32)
        {
            name = "Vessel portrait",
            useMipMap = true,
            autoGenerateMips = true,
            filterMode = FilterMode.Trilinear
        };
        capture = new UniversalRenderPipeline.SingleCameraRequest { destination = portrait };

        model = new GameObject("Vessel portrait model") { hideFlags = HideFlags.HideAndDontSave }.transform;
        model.gameObject.SetActive(false);
        model.position = Vector3.down * 80f;
        foreach (Piece piece in pieces)
            CopyGeometry(piece, solvedBounds.center);

        float radius = solvedBounds.extents.magnitude;
        var lens = new GameObject("Vessel portrait camera") { hideFlags = HideFlags.HideAndDontSave };
        portraitCamera = lens.AddComponent<Camera>();
        portraitCamera.enabled = false;
        portraitCamera.orthographic = true;
        portraitCamera.aspect = (float)portrait.width / portrait.height;
        Vector3 half = solvedBounds.extents;
        float horizontal = new Vector2(half.x, half.z).magnitude;
        portraitCamera.orthographicSize = Mathf.Max(half.y + horizontal * 0.21f,
            horizontal / portraitCamera.aspect) * 1.1f;
        portraitCamera.nearClipPlane = radius * 0.5f;
        portraitCamera.farClipPlane = radius * 3.5f;
        portraitCamera.useOcclusionCulling = false;
        portraitCamera.allowHDR = false;
        portraitCamera.clearFlags = CameraClearFlags.SolidColor;
        portraitCamera.backgroundColor = new Color32(77, 52, 40, 255);
        portraitCamera.GetUniversalAdditionalCameraData().renderShadows = false;
        lens.transform.rotation = Quaternion.Euler(12f, PortraitYaw, 0f);
        lens.transform.position = model.position - lens.transform.forward * (2f * radius);

        canvas = new GameObject("VesselPhoto", typeof(RectTransform), typeof(Canvas));
        canvas.transform.SetParent(parent, false);
        Canvas overlay = canvas.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 5;

        card = new GameObject("Photo", typeof(RectTransform)).GetComponent<RectTransform>();
        card.SetParent(canvas.transform, false);
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one;
        card.sizeDelta = new Vector2(342f, 500f);
        card.localRotation = Quaternion.Euler(0, 0, -3f);

        for (int i = 1; i <= 5; i++)
            Layer("Shadow", card.sizeDelta + Vector2.one * (4f * i), new Vector2(4, -8),
                new Color32(24, 13, 6, 14));
        Layer("Paper", card.sizeDelta, Vector2.zero, new Color32(246, 237, 215, 255));
        Layer("Portrait", new Vector2(300, 420), new Vector2(0, 19), Color.white).texture = portrait;
        Layer("Tape", new Vector2(138, 44), new Vector2(-4, 246), new Color32(219, 194, 143, 180))
            .rectTransform.localRotation = Quaternion.Euler(0, 0, 8f);
        canvas.SetActive(false);
    }

    private void CopyGeometry(Piece piece, Vector3 center)
    {
        if (!piece.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null ||
            !piece.TryGetComponent(out MeshRenderer source))
            return;

        var copy = new GameObject(piece.name, typeof(MeshFilter), typeof(MeshRenderer));
        copy.transform.SetParent(model, false);
        copy.transform.SetLocalPositionAndRotation(piece.TargetWorldPosition - center, piece.TargetWorldRotation);
        copy.transform.localScale = piece.transform.lossyScale;
        copy.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        MeshRenderer renderer = copy.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        Material[] materials = source.sharedMaterials;
        renderer.sharedMaterials = materials;

        var block = new MaterialPropertyBlock();
        source.GetPropertyBlock(block);
        if (!block.isEmpty)
            renderer.SetPropertyBlock(block);
        for (int i = 0; i < materials.Length; i++)
        {
            source.GetPropertyBlock(block, i);
            if (!block.isEmpty)
                renderer.SetPropertyBlock(block, i);
        }
    }

    private RawImage Layer(string name, Vector2 size, Vector2 offset, Color color)
    {
        var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        layer.transform.SetParent(card, false);
        RawImage image = layer.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.color = color;
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = offset;
        return image;
    }

    public bool Contains(Vector2 pointer) => canvas != null && canvas.activeInHierarchy &&
        RectTransformUtility.RectangleContainsScreenPoint(card, pointer);

    public void UpdateView(bool visible, Vector2 pointer)
    {
        if (canvas == null)
            return;
        if (canvas.activeSelf != visible)
            canvas.SetActive(visible);
        if (!visible)
        {
            zoom = 0;
            return;
        }

        Rect safe = Screen.safeArea;
        float margin = Mathf.Min(safe.width, safe.height) * 0.05f;
        card.anchoredPosition = new Vector2(safe.xMax - Screen.width - margin, safe.yMax - Screen.height - margin);
        float height = Mathf.Min(safe.height * 0.30f, safe.width * 0.34f);
        float scale = height / card.sizeDelta.y;
        // Use the resting footprint so sliding towards a shard lets the photo shrink.
        Vector2 local = Quaternion.Inverse(card.rotation) * ((Vector3)pointer - card.position);
        bool hovering = scale > 0 && card.rect.Contains(local / scale);
        zoom = Mathf.MoveTowards(zoom, hovering ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        card.localScale = Vector3.one * (scale * Mathf.SmoothStep(1f, 1.8f, zoom));

        // Rotate the copy instead of the light, so the portrait stays lit on every side.
        float yaw = view.transform.eulerAngles.y;
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null ||
            (portrait.IsCreated() && Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) < 0.1f))
            return;

        model.rotation = Quaternion.Euler(0, PortraitYaw - yaw, 0);
        model.gameObject.SetActive(true);
        try
        {
            RenderPipeline.SubmitRenderRequest(portraitCamera, capture);
            lastYaw = yaw;
        }
        finally
        {
            model.gameObject.SetActive(false);
        }
    }

    public void Dispose()
    {
        if (canvas != null)
            Object.Destroy(canvas);
        if (model != null)
            Object.Destroy(model.gameObject);
        if (portraitCamera != null)
            Object.Destroy(portraitCamera.gameObject);
        portrait.Release();
        Object.Destroy(portrait);
    }
}
