using UnityEngine;
using UnityEngine.Rendering.Universal;

// The opening is the near plane of an asymmetric frustum. The eye follows the
// player, so foreground and background move by different amounts when walking.
internal sealed class MemoryWindow
{
    private readonly Camera viewer;
    private readonly Camera lens;
    private readonly MeshRenderer opening;
    private readonly RenderTexture image;
    private readonly Plane[] planes = new Plane[6];

    public MemoryWindow(Camera viewer, MeshRenderer opening, Transform content, Material sky)
    {
        this.viewer = viewer;
        this.opening = opening;
        int layer = content.gameObject.layer;
        foreach (Renderer renderer in content.GetComponentsInChildren<Renderer>(true))
            renderer.gameObject.layer = layer;

        const int width = 1280;
        Vector3 size = opening.transform.lossyScale;
        int height = Mathf.RoundToInt(width * size.y / size.x);
        image = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = opening.transform.parent.name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var cameraObject = new GameObject("Memory Camera");
        cameraObject.transform.SetParent(opening.transform.parent, false);
        lens = cameraObject.AddComponent<Camera>();
        lens.enabled = false;
        lens.targetTexture = image;
        lens.depth = viewer.depth - 1f;
        lens.cullingMask = 1 << layer;
        lens.useOcclusionCulling = false;
        lens.allowMSAA = false;
        lens.allowHDR = false;
        lens.backgroundColor = new Color(0.94f, 0.53f, 0.52f);
        lens.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        if (sky != null)
            cameraObject.AddComponent<Skybox>().material = sky;

        var settings = lens.GetUniversalAdditionalCameraData();
        settings.renderShadows = false;
        settings.requiresColorTexture = false;
        settings.requiresDepthTexture = false;

        var block = new MaterialPropertyBlock();
        opening.GetPropertyBlock(block);
        block.SetTexture("_MemoryTex", image);
        block.SetFloat("_HasMemory", 1f);
        opening.SetPropertyBlock(block);
    }

    public void Follow()
    {
        if (viewer == null || !viewer.isActiveAndEnabled || !opening.enabled)
        {
            lens.enabled = false;
            return;
        }

        Transform frame = opening.transform;
        Vector3 eye = viewer.transform.position;
        Vector3 center = Quaternion.Inverse(frame.rotation) * (frame.position - eye);
        GeometryUtility.CalculateFrustumPlanes(viewer, planes);
        lens.enabled = center.z > 0.01f && GeometryUtility.TestPlanesAABB(planes, opening.bounds);
        if (!lens.enabled)
            return;

        Vector3 half = frame.lossyScale * 0.5f;
        lens.transform.SetPositionAndRotation(eye, frame.rotation);
        lens.farClipPlane = center.z + 100f;
        lens.nearClipPlane = center.z;
        lens.projectionMatrix = Matrix4x4.Frustum(center.x - half.x, center.x + half.x,
            center.y - half.y, center.y + half.y, lens.nearClipPlane, lens.farClipPlane);
    }

    public void Release()
    {
        if (lens != null)
        {
            lens.targetTexture = null;
            Object.Destroy(lens.gameObject);
        }
        image.Release();
        Object.Destroy(image);
    }
}
