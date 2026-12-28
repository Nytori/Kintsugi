using UnityEngine;

[DisallowMultipleComponent]
public sealed class WallVision : MonoBehaviour
{
    [SerializeField] private MeshRenderer ink;
    [SerializeField] private Transform content;
    [SerializeField] private Material skybox;
    [SerializeField, Min(0f), Tooltip("Seconds to watch this memory. Zero uses the duration on Puzzle.")]
    private float duration;

    private Camera view;
    private MemoryWindow window;
    private PlayerController player;
    private Pose original;
    private float originalFov;
    private Vector3 pivot;
    private MaterialPropertyBlock properties;

    private bool HasContent => content != null && content.childCount > 0;

    internal float WatchTime(float defaultDuration)
    {
        if (!HasContent)
            return Mathf.Min(defaultDuration, 1.25f);

        return duration > 0f ? duration : defaultDuration;
    }

    internal void ResetOpening(WallVision[] walls)
    {
        gameObject.SetActive(false);
        if (content != null)
            content.gameObject.SetActive(false);
        if (ink != null)
            FitInkToRoom(walls);
    }

    private void FitInkToRoom(WallVision[] walls)
    {
        // Intersect this wall's horizontal axis with the neighbouring wall planes.
        // Leave the transform unchanged: MemoryWindow uses it for the 3D projection.
        Transform frame = ink.transform;
        Vector3 across = frame.TransformVector(Vector3.right);
        float left = float.NegativeInfinity, right = float.PositiveInfinity;
        foreach (WallVision wall in walls)
        {
            if (wall == null || wall == this || wall.ink == null)
                continue;

            Transform neighbour = wall.ink.transform;
            Vector3 normal = neighbour.forward;
            float slope = Vector3.Dot(across, normal);
            if (Mathf.Abs(slope) < 0.001f)
                continue;

            float x = Vector3.Dot(neighbour.position - frame.position, normal) / slope;
            if (x < 0)
                left = Mathf.Max(left, x);
            else if (x > 0)
                right = Mathf.Min(right, x);
        }

        // Slight overlap at the corners, below the floor and past the roof ridge.
        const float overlap = 0.004f;
        left = float.IsNegativeInfinity(left) ? -0.5f : left - overlap;
        right = float.IsPositiveInfinity(right) ? 0.5f : right + overlap;
        const float bottom = -0.6f, top = 1.25f;
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(left, bottom, 0), new Vector3(right, top, 0));
        ink.localBounds = bounds;
        properties ??= new MaterialPropertyBlock();
        ink.GetPropertyBlock(properties);
        properties.SetVector("_InkBounds", new Vector4(left, bottom, right, top));
        ink.SetPropertyBlock(properties);
    }

    internal void ShowContent()
    {
        if (HasContent && ink != null && view != null)
        {
            if ((view.cullingMask & (1 << content.gameObject.layer)) == 0)
                window = new MemoryWindow(view, ink, content, skybox);
            else
                Debug.LogWarning("Content needs a separate layer excluded from the main camera.", this);
        }

        if (content != null)
            content.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        window?.Follow();
    }

    private void OnDestroy()
    {
        window?.Release();
    }

    internal void Begin(Camera camera, Vector3 table)
    {
        view = camera;
        original = new Pose(view.transform.position, view.transform.rotation);
        originalFov = view.fieldOfView;
        pivot = table + Vector3.up * 0.18f;

        if (view.TryGetComponent(out WorkbenchCamera workbench))
        {
            player = workbench.Player;
            if (player != null)
                player.SetBodyVisible(false);
        }
    }

    internal void Aim(float amount)
    {
        if (view == null)
            return;

        float t = Mathf.SmoothStep(0f, 1f, amount);
        Vector3 center = ink != null ? ink.transform.position : transform.position + Vector3.up * 1.5f;
        Vector3 eye = center - transform.forward * 6.1f + Vector3.up * 0.29f;
        Quaternion facing = Quaternion.LookRotation(center - eye, Vector3.up);

        // Orbit the table without rolling the horizon or passing through the vase.
        Vector3 forward = Quaternion.Slerp(original.rotation, facing, t) * Vector3.forward;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 start = Quaternion.Inverse(original.rotation) * (original.position - pivot);
        Vector3 end = Quaternion.Inverse(facing) * (eye - pivot);
        view.transform.SetPositionAndRotation(pivot + rotation * Vector3.Lerp(start, end, t), rotation);
        view.fieldOfView = Mathf.Lerp(originalFov, 54f, t);
    }

    internal void Reveal(float progress)
    {
        if (ink != null)
        {
            properties ??= new MaterialPropertyBlock();
            ink.GetPropertyBlock(properties);
            properties.SetFloat("_Reveal", progress);
            ink.SetPropertyBlock(properties);
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);
    }

    internal void ReturnToTable()
    {
        if (view != null)
        {
            view.transform.SetPositionAndRotation(original.position, original.rotation);
            view.fieldOfView = originalFov;
            view = null;
        }

        if (player != null && !player.IsWalking)
            player.SetBodyVisible(true);
    }
}
