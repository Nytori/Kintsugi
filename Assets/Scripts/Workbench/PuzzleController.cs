using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[DisallowMultipleComponent]
public sealed class PuzzleController : MonoBehaviour
{
    [Header("Workbench")]
    [SerializeField] private Transform objectRoot;
    [SerializeField] private Transform fixedBase;
    [SerializeField] private Transform tableSurface;
    [SerializeField] private Vector2 scatterArea = new Vector2(7f, 5f);
    [SerializeField, Min(0f)] private float scatterPadding = 0.12f;

    [Header("Snap")]
    [SerializeField, Min(0f)] private float snapDistance = 0.25f;
    [SerializeField, Range(0f, 180f)] private float snapAngle = 25f;
    [SerializeField, Min(0f)] private float snapDuration = 0.4f;
    [SerializeField] private Material previewMaterial;

    [Header("Completion")]
    [SerializeField] private GameObject completionMessage;
    [SerializeField, Min(0f)] private float disappearanceDuration = 3f;

    private readonly List<Piece> pieces = new();

    public event Action<Piece, int, int> OnPieceSnapped;
    public event Action OnPuzzleCompleted;

    public Transform TableSurface => tableSurface;
    public bool IsPlayable { get; private set; }
    public int SnappedCount { get; private set; }
    public int TotalPieces => pieces.Count;

    private void Start()
    {
        if (completionMessage != null)
            completionMessage.SetActive(false);

        if (objectRoot == null || tableSurface == null)
        {
            Debug.LogError("Assign an assembled object and a table surface to the puzzle.", this);
            return;
        }

        if (fixedBase != null && (fixedBase.parent != objectRoot || !fixedBase.gameObject.activeInHierarchy))
        {
            Debug.LogError("The fixed base must be an active direct child of the assembled object.", this);
            return;
        }

        // Capture every authored target before any piece is moved.
        Piece basePiece = null;
        foreach (Transform child in objectRoot)
        {
            if (!child.gameObject.activeInHierarchy)
                continue;

            bool isFixed = child == fixedBase;
            bool hasPiece = child.TryGetComponent(out Piece piece);
            if (!Piece.HasGeometry(child))
            {
                // Empty FBX helper nodes are not fragments. Explicit pieces must have geometry.
                if (!isFixed && !hasPiece)
                    continue;

                Debug.LogError($"'{child.name}' needs an enabled mesh or solid collider.", child);
                return;
            }

            if (hasPiece && !piece.enabled)
            {
                Debug.LogError($"Enable the Piece component on '{child.name}'.", child);
                return;
            }

            if (!hasPiece)
                piece = child.gameObject.AddComponent<Piece>();
            if (!piece.Initialize(this, previewMaterial, isFixed))
            {
                Debug.LogError($"'{child.name}' needs a solid collider on a raycastable layer.", child);
                return;
            }

            if (isFixed)
            {
                basePiece = piece;
            }
            else
            {
                pieces.Add(piece);
            }
        }

        if (pieces.Count == 0)
        {
            Debug.LogError("The assembled object needs at least one movable piece as an active direct child.", this);
            return;
        }

        IsPlayable = TryScatterPieces(basePiece);
        if (IsPlayable && basePiece != null)
            basePiece.FixInPlace();
        else if (!IsPlayable)
            Debug.LogError("The pieces could not fit around the assembly area. Increase Scatter Area or reduce Scatter Padding.", this);
    }

    public bool OwnsPiece(Piece piece) => piece != null && piece.Owner == this;

    public bool IsNearTarget(Piece piece) => TryGetSnapRotation(piece, out _);

    public bool TrySnap(Piece piece)
    {
        if (!TryGetSnapRotation(piece, out Quaternion targetRotation))
            return false;

        piece.BeginSnap();
        StartCoroutine(AnimateSnap(piece, targetRotation));
        return true;
    }

    private bool TryGetSnapRotation(Piece piece, out Quaternion targetRotation)
    {
        targetRotation = Quaternion.identity;
        if (!IsPlayable || !OwnsPiece(piece) || !piece.CanGrab
            || (piece.transform.position - piece.TargetWorldPosition).sqrMagnitude > snapDistance * snapDistance)
            return false;

        targetRotation = piece.GetClosestTargetLocalRotation();
        return Quaternion.Angle(piece.transform.localRotation, targetRotation) <= snapAngle;
    }

    private IEnumerator AnimateSnap(Piece piece, Quaternion targetRotation)
    {
        Transform pieceTransform = piece.transform;
        Vector3 startPosition = pieceTransform.localPosition;
        Quaternion startRotation = pieceTransform.localRotation;

        for (float elapsed = 0f; elapsed < snapDuration; elapsed += Time.deltaTime)
        {
            if (piece == null)
                yield break;

            float progress = Mathf.SmoothStep(0f, 1f, elapsed / snapDuration);
            pieceTransform.SetLocalPositionAndRotation(
                Vector3.Lerp(startPosition, piece.TargetLocalPosition, progress),
                Quaternion.Slerp(startRotation, targetRotation, progress));
            yield return null;
        }

        if (piece == null)
            yield break;

        piece.FinishSnap();
        SnappedCount++;
        bool completed = SnappedCount == TotalPieces;
        if (completed)
            IsPlayable = false;

        Debug.Log($"Snapped {piece.name} ({SnappedCount}/{TotalPieces}).", this);
        BeginGoldSeam(piece);
        OnPieceSnapped?.Invoke(piece, SnappedCount, TotalPieces);

        if (completed)
        {
            if (completionMessage != null)
                completionMessage.SetActive(true);
            StartCoroutine(AnimateDisappearance());
            OnPuzzleCompleted?.Invoke();
        }
    }

    private void BeginGoldSeam(Piece piece)
    {
        // kintsugi gold-seam shader animation for this piece
    }

    private IEnumerator AnimateDisappearance()
    {
        Vector3 initialScale = objectRoot.localScale;
        for (float elapsed = 0f; elapsed < disappearanceDuration; elapsed += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / disappearanceDuration);
            objectRoot.localScale = Vector3.Lerp(initialScale, initialScale * 0.001f, progress);
            yield return null;
        }

        objectRoot.gameObject.SetActive(false);
    }

    private bool TryScatterPieces(Piece basePiece)
    {
        const int layoutAttempts = 16;
        ScatterPlacement[] placements = new ScatterPlacement[pieces.Count];
        List<Rect> occupied = new List<Rect>(pieces.Count + 1);

        Physics.SyncTransforms();
        Bounds assemblyBounds = pieces[0].GetWorldBounds();
        foreach (Piece piece in pieces)
            assemblyBounds.Encapsulate(piece.GetWorldBounds());
        if (basePiece != null)
            assemblyBounds.Encapsulate(basePiece.GetWorldBounds());
        Rect assemblyFootprint = GetFootprint(assemblyBounds);

        for (int attempt = 0; attempt < layoutAttempts; attempt++)
        {
            foreach (Piece piece in pieces)
                piece.transform.rotation = Random.rotationUniform;

            Physics.SyncTransforms();
            for (int index = 0; index < pieces.Count; index++)
            {
                Piece piece = pieces[index];
                Bounds bounds = piece.GetWorldBounds();
                placements[index] = new ScatterPlacement
                {
                    Piece = piece,
                    Footprint = GetFootprint(bounds),
                    Bottom = bounds.min.y
                };
            }

            // Place the largest footprints first so narrow free spaces remain useful.
            Array.Sort(placements, (left, right) => right.Area.CompareTo(left.Area));
            occupied.Clear();
            occupied.Add(AddPadding(assemblyFootprint));
            if (!PlanScatter(placements, occupied))
                continue;

            foreach (ScatterPlacement placement in placements)
            {
                Vector2 offset = placement.ScatteredCenter - placement.Footprint.center;
                placement.Piece.transform.position += tableSurface.right * offset.x
                    + tableSurface.forward * offset.y + Vector3.up * (tableSurface.position.y - placement.Bottom);
            }

            Physics.SyncTransforms();
            return true;
        }

        foreach (Piece piece in pieces)
            piece.transform.SetLocalPositionAndRotation(piece.TargetLocalPosition, piece.TargetLocalRotation);

        Physics.SyncTransforms();
        return false;
    }

    private bool PlanScatter(ScatterPlacement[] placements, List<Rect> occupied)
    {
        const int positionAttempts = 160;

        for (int index = 0; index < placements.Length; index++)
        {
            Vector2 size = placements[index].Footprint.size;
            Vector2 halfRange = (scatterArea - size - Vector2.one * scatterPadding) * 0.5f;
            if (halfRange.x < 0f || halfRange.y < 0f)
                return false;

            bool foundPosition = false;
            for (int attempt = 0; attempt < positionAttempts; attempt++)
            {
                Vector2 center = new Vector2(Random.Range(-halfRange.x, halfRange.x), Random.Range(-halfRange.y, halfRange.y));
                Rect candidate = AddPadding(new Rect(center - size * 0.5f, size));
                if (OverlapsOccupied(candidate, occupied))
                    continue;

                occupied.Add(candidate);
                placements[index].ScatteredCenter = center;
                foundPosition = true;
                break;
            }

            if (!foundPosition)
                return false;
        }

        return true;
    }

    private Rect GetFootprint(Bounds bounds)
    {
        Vector3 center = tableSurface.InverseTransformDirection(bounds.center - tableSurface.position);
        Vector2 halfSize = new Vector2(ProjectExtents(bounds.extents, tableSurface.right),
            ProjectExtents(bounds.extents, tableSurface.forward));
        return new Rect(new Vector2(center.x, center.z) - halfSize, halfSize * 2f);
    }

    private static float ProjectExtents(Vector3 extents, Vector3 direction)
    {
        return Mathf.Abs(direction.x) * extents.x + Mathf.Abs(direction.y) * extents.y + Mathf.Abs(direction.z) * extents.z;
    }

    private Rect AddPadding(Rect footprint)
    {
        Vector2 padding = Vector2.one * scatterPadding;
        return new Rect(footprint.position - padding * 0.5f, footprint.size + padding);
    }

    private static bool OverlapsOccupied(Rect candidate, List<Rect> occupied)
    {
        foreach (Rect footprint in occupied)
        {
            if (candidate.Overlaps(footprint))
                return true;
        }

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (tableSurface == null)
            return;

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        Gizmos.matrix = Matrix4x4.TRS(tableSurface.position, tableSurface.rotation, Vector3.one);
        Gizmos.color = new Color(1f, 0.75f, 0.35f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(scatterArea.x, 0.005f, scatterArea.y));
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }

    private struct ScatterPlacement
    {
        public Piece Piece;
        public Rect Footprint;
        public float Bottom;
        public Vector2 ScatteredCenter;
        public float Area => Footprint.width * Footprint.height;
    }
}
