using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
public sealed class PuzzleController : MonoBehaviour
{
    [Header("Workbench")]
    [FormerlySerializedAs("objectRoot")]
    [SerializeField] private Transform piecesRoot;
    [SerializeField] private GameObject solvedPrefab;
    [SerializeField] private Transform fixedBase;
    [SerializeField] private Transform tableSurface;

    [Header("Snap")]
    [SerializeField, Min(0f)] private float snapDistance = 0.25f;
    [SerializeField, Range(0f, 180f)] private float snapAngle = 25f;
    [SerializeField, Min(0f)] private float snapDuration = 0.4f;
    [SerializeField] private AudioClip snapSound;

    [Header("Kintsugi")]
    [SerializeField] private PieceInteractor interactor;
    [SerializeField] private Material goldMaterial;
    private GoldRepair gold;

    public event Action OnRepairStarted;
    public event Action<Piece, int, int> OnPieceSnapped;
    public event Action OnPuzzleCompleted;

    public Transform TableSurface => tableSurface;
    internal float SnapDistance => snapDistance;
    public bool IsPlayable { get; private set; }
    public bool IsRepairing { get; private set; }
    public bool IsViewingMemory { get; internal set; }
    public int SnappedCount { get; private set; }
    public int TotalPieces { get; private set; }

    private void Start()
    {
        if (piecesRoot == null || !piecesRoot.gameObject.scene.IsValid()
            || !piecesRoot.gameObject.activeInHierarchy || tableSurface == null)
        {
            Debug.LogError("Assign the active scene Pieces Root and Table Surface.", this);
            return;
        }

        if (solvedPrefab == null || solvedPrefab.scene.IsValid())
        {
            Debug.LogError("Assign the assembled prefab asset from the Project window to Solved Prefab.", this);
            return;
        }

        if (fixedBase != null && (fixedBase.parent != piecesRoot || !fixedBase.gameObject.activeInHierarchy))
        {
            Debug.LogError("Fixed Base must be an active direct child of Pieces Root.", this);
            return;
        }

        if (!TryReadSolvedPieces(out Dictionary<string, Transform> targets))
            return;

        HashSet<string> matchedNames = new(StringComparer.Ordinal);
        Piece basePiece = null;
        int movableCount = 0;
        foreach (Transform child in piecesRoot)
        {
            if (!child.gameObject.activeInHierarchy)
                continue;

            bool isFixed = child == fixedBase;
            bool hasPiece = child.TryGetComponent(out Piece piece);
            if (!Piece.HasGeometry(child))
            {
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

            if (!targets.TryGetValue(child.name, out Transform target))
            {
                Debug.LogError($"'{child.name}' has no matching piece in Solved Prefab.", child);
                return;
            }

            if (!matchedNames.Add(child.name))
            {
                Debug.LogError($"Give the scene pieces unique names. '{child.name}' appears more than once.", child);
                return;
            }

            if ((child.localScale - target.localScale).sqrMagnitude > 0.000001f)
            {
                Debug.LogError($"'{child.name}' must use the same local scale as the matching prefab piece.", child);
                return;
            }

            if (isFixed && ((child.localPosition - target.localPosition).sqrMagnitude > 0.000001f
                || Quaternion.Angle(child.localRotation, target.localRotation) > 0.1f))
            {
                Debug.LogError($"Place Fixed Base '{child.name}' in its solved prefab pose in the scene.", child);
                return;
            }

            if (!hasPiece)
                piece = child.gameObject.AddComponent<Piece>();
            if (!piece.Initialize(this, target, isFixed))
            {
                Debug.LogError($"'{child.name}' needs a solid collider on a raycastable layer.", child);
                return;
            }

            if (isFixed)
                basePiece = piece;
            else
                movableCount++;
        }

        foreach (string targetName in targets.Keys)
        {
            if (matchedNames.Contains(targetName))
                continue;

            Debug.LogError($"Solved Prefab piece '{targetName}' is missing from the active scene pieces.", this);
            return;
        }

        if (movableCount == 0)
        {
            Debug.LogError("Pieces Root needs at least one movable piece as an active direct child.", this);
            return;
        }

        if (basePiece != null)
            basePiece.FixInPlace();

        if (goldMaterial != null && interactor != null)
        {
            gold = new GoldRepair(piecesRoot, interactor, goldMaterial);
            if (gold.SolvedBounds.size.y > 0f)
                interactor.PrepareVessel(piecesRoot, gold.SolvedBounds);
        }

        TotalPieces = movableCount;
        IsPlayable = true;
    }

    private bool TryReadSolvedPieces(out Dictionary<string, Transform> targets)
    {
        targets = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (Transform child in solvedPrefab.transform)
        {
            if (!child.gameObject.activeSelf || (!child.TryGetComponent<Piece>(out _) && !Piece.HasGeometry(child)))
                continue;

            if (targets.TryAdd(child.name, child))
                continue;

            Debug.LogError($"Give Solved Prefab pieces unique names. '{child.name}' appears more than once.", this);
            return false;
        }

        return true;
    }

    public bool OwnsPiece(Piece piece) => piece != null && piece.Owner == this;

    public bool IsNearTarget(Piece piece) => TryGetSnapRotation(piece, out _);

    public bool TrySnap(Piece piece)
    {
        if (!TryGetSnapRotation(piece, out Quaternion targetRotation))
            return false;

        IsRepairing = true;
        piece.BeginSnap();
        if (snapSound != null)
            AudioSource.PlayClipAtPoint(snapSound, piece.TargetWorldPosition, 0.7f);
        OnRepairStarted?.Invoke();
        StartCoroutine(AnimateSnap(piece, targetRotation));
        return true;
    }

    private bool TryGetSnapRotation(Piece piece, out Quaternion targetRotation)
    {
        targetRotation = Quaternion.identity;
        if (!IsPlayable || IsRepairing || IsViewingMemory || !OwnsPiece(piece) || !piece.CanGrab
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
            {
                IsRepairing = false;
                yield break;
            }

            float progress = Mathf.SmoothStep(0f, 1f, elapsed / snapDuration);
            pieceTransform.SetLocalPositionAndRotation(
                Vector3.Lerp(startPosition, piece.TargetLocalPosition, progress),
                Quaternion.Slerp(startRotation, targetRotation, progress));
            yield return null;
        }

        if (piece == null)
        {
            IsRepairing = false;
            yield break;
        }

        piece.FinishSnap();
        if (gold != null)
            yield return gold.Repair(piece);

        IsRepairing = false;
        SnappedCount++;
        bool completed = SnappedCount == TotalPieces;
        if (completed)
            IsPlayable = false;

        Debug.Log($"Snapped {piece.name} ({SnappedCount}/{TotalPieces}).", this);
        OnPieceSnapped?.Invoke(piece, SnappedCount, TotalPieces);

        if (completed)
        {
            while (IsViewingMemory)
                yield return null;
            OnPuzzleCompleted?.Invoke();
        }
    }

    private void OnDestroy()
    {
        gold?.Dispose();
    }
}
