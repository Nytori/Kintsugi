using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Piece : MonoBehaviour
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorProperty = Shader.PropertyToID("_Color");
    private static readonly int Highlight = Shader.PropertyToID("_Highlight");
    private static readonly Quaternion[] BoxHalfTurns =
    {
        Quaternion.AngleAxis(180f, Vector3.right),
        Quaternion.AngleAxis(180f, Vector3.up),
        Quaternion.AngleAxis(180f, Vector3.forward)
    };

    [SerializeField] private bool allowBoxSymmetry;

    private readonly List<HoverOverride> hoverOverrides = new();
    private Renderer[] pieceRenderers;
    private Collider[] pieceColliders;
    private bool readyToSnap;
    private bool returning;

    internal PuzzleController Owner { get; private set; }
    public Vector3 TargetLocalPosition { get; private set; }
    public Quaternion TargetLocalRotation { get; private set; }
    public Vector3 TargetWorldPosition => transform.parent.TransformPoint(TargetLocalPosition);
    public Quaternion TargetWorldRotation => transform.parent.rotation * TargetLocalRotation;
    public bool IsSnapping { get; private set; }
    public bool IsSnapped { get; private set; }
    public bool CanGrab => isActiveAndEnabled && !returning && !IsSnapping && !IsSnapped;

    internal static bool HasGeometry(Transform root)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.enabled && IsActiveWithinRoot(renderer.transform, root) && TryGetMeshBounds(renderer, out _))
                return true;
        }

        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
        {
            if (IsSolidCollider(collider) && IsActiveWithinRoot(collider.transform, root))
                return true;
        }

        return false;
    }

    private static bool IsActiveWithinRoot(Transform node, Transform root)
    {
        for (Transform current = node; current != null; current = current.parent)
        {
            if (!current.gameObject.activeSelf)
                return false;
            if (current == root)
                return true;
        }

        return false;
    }

    internal bool Initialize(PuzzleController owner, Transform solvedPiece, bool isFixed)
    {
        Owner = owner;
        TargetLocalPosition = solvedPiece.localPosition;
        TargetLocalRotation = solvedPiece.localRotation;
        pieceRenderers = GetComponentsInChildren<Renderer>();
        pieceColliders = GetComponentsInChildren<Collider>();
        if (isFixed)
            return true;

        // Imported models can supply their own colliders or use the mesh bounds for picking.
        foreach (Collider pieceCollider in pieceColliders)
        {
            if (IsPickingCollider(pieceCollider))
                return true;
        }

        bool createdCollider = false;
        foreach (Renderer renderer in pieceRenderers)
        {
            if (!renderer.enabled || !IsPickingLayer(renderer.gameObject.layer)
                || !TryGetMeshBounds(renderer, out Bounds bounds))
                continue;

            BoxCollider box = renderer.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = Vector3.Max(bounds.size, Vector3.one * 0.001f);
            createdCollider = true;
        }

        if (createdCollider)
            pieceColliders = GetComponentsInChildren<Collider>();
        return createdCollider;
    }

    public Bounds GetWorldBounds()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool foundBounds = false;

        foreach (Renderer renderer in pieceRenderers)
        {
            if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                IncludeBounds(renderer.bounds, ref bounds, ref foundBounds);
        }

        if (!foundBounds)
        {
            foreach (Collider pieceCollider in pieceColliders)
            {
                if (pieceCollider.enabled && !pieceCollider.isTrigger && pieceCollider.gameObject.activeInHierarchy)
                    IncludeBounds(pieceCollider.bounds, ref bounds, ref foundBounds);
            }
        }

        return bounds;
    }

    public void SetHovered(bool hovered, bool aligned = false)
    {
        if (!hovered || readyToSnap != aligned)
        {
            foreach (HoverOverride entry in hoverOverrides)
            {
                if (entry.Renderer != null)
                    entry.Renderer.SetPropertyBlock(entry.Original, entry.MaterialIndex);
            }

            hoverOverrides.Clear();
            readyToSnap = aligned;
        }

        if (!hovered || !CanGrab || hoverOverrides.Count > 0)
            return;

        MaterialPropertyBlock highlight = new();
        foreach (Renderer renderer in pieceRenderers)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null)
                    continue;

                int colorProperty = material.HasProperty(BaseColor) ? BaseColor : ColorProperty;
                if (!material.HasProperty(colorProperty))
                    continue;

                MaterialPropertyBlock original = new();
                renderer.GetPropertyBlock(original, index);
                if (original.isEmpty)
                    renderer.GetPropertyBlock(highlight);
                else
                    renderer.GetPropertyBlock(highlight, index);

                if (material.HasProperty(Highlight))
                    highlight.SetFloat(Highlight, aligned ? 2f : 1f);
                else
                {
                    Color color = highlight.HasColor(colorProperty)
                        ? highlight.GetColor(colorProperty)
                        : material.GetColor(colorProperty);
                    float gray = color.grayscale < 0.7f ? 1f : 0.45f;
                    Color tint = aligned ? new Color(1f, 0.72f, 0.26f, color.a) : new Color(gray, gray, gray, color.a);
                    highlight.SetColor(colorProperty, Color.Lerp(color, tint, 0.25f));
                }

                renderer.SetPropertyBlock(highlight, index);
                hoverOverrides.Add(new HoverOverride(renderer, index, original.isEmpty ? null : original));
            }
        }
    }

    internal Quaternion GetClosestTargetLocalRotation()
    {
        Quaternion closest = TargetLocalRotation;
        if (!allowBoxSymmetry)
            return closest;

        Quaternion current = transform.localRotation;
        float closestAngle = Quaternion.Angle(current, closest);
        foreach (Quaternion halfTurn in BoxHalfTurns)
        {
            Quaternion alternative = TargetLocalRotation * halfTurn;
            float angle = Quaternion.Angle(current, alternative);
            if (angle < closestAngle)
            {
                closest = alternative;
                closestAngle = angle;
            }
        }

        return closest;
    }

    internal IEnumerator ReturnTo(Pose start)
    {
        returning = true;
        var current = new Pose(transform.position, transform.rotation);
        const float duration = 0.22f;
        for (float time = 0; time < duration; time += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, time / duration);
            transform.SetPositionAndRotation(Vector3.Lerp(current.position, start.position, t),
                Quaternion.Slerp(current.rotation, start.rotation, t));
            yield return null;
        }
        transform.SetPositionAndRotation(start.position, start.rotation);
        returning = false;
    }

    internal void BeginSnap()
    {
        IsSnapping = true;
        SetHovered(false);
        DisablePickingColliders();
    }

    internal void FinishSnap()
    {
        transform.SetLocalPositionAndRotation(TargetLocalPosition, TargetLocalRotation);
        IsSnapped = true;
        IsSnapping = false;
    }

    internal void FixInPlace()
    {
        IsSnapped = true;
        DisablePickingColliders();
    }

    private void DisablePickingColliders()
    {
        foreach (Collider pieceCollider in pieceColliders)
        {
            if (pieceCollider != null && IsPickingCollider(pieceCollider))
                pieceCollider.enabled = false;
        }
    }

    private static bool IsPickingCollider(Collider collider)
    {
        return IsSolidCollider(collider) && IsPickingLayer(collider.gameObject.layer);
    }

    private static bool IsSolidCollider(Collider collider) => collider.enabled && !collider.isTrigger
        && (collider is not MeshCollider meshCollider || meshCollider.sharedMesh != null);

    private static bool IsPickingLayer(int layer) => (Physics.DefaultRaycastLayers & (1 << layer)) != 0;

    private static bool TryGetMeshBounds(Renderer renderer, out Bounds bounds)
    {
        if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
        {
            bounds = skinned.localBounds;
            return true;
        }

        if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            bounds = filter.sharedMesh.bounds;
            return true;
        }

        bounds = default;
        return false;
    }

    private static void IncludeBounds(Bounds item, ref Bounds combined, ref bool foundBounds)
    {
        if (foundBounds)
            combined.Encapsulate(item);
        else
            combined = item;

        foundBounds = true;
    }

    private void OnDisable()
    {
        returning = false;
        SetHovered(false);
    }

    private readonly struct HoverOverride
    {
        public readonly Renderer Renderer;
        public readonly int MaterialIndex;
        public readonly MaterialPropertyBlock Original;

        public HoverOverride(Renderer renderer, int materialIndex, MaterialPropertyBlock original)
        {
            Renderer = renderer;
            MaterialIndex = materialIndex;
            Original = original;
        }
    }
}
