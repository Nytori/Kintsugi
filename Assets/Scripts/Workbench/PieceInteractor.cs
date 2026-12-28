using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(WorkbenchCamera))]
public sealed class PieceInteractor : MonoBehaviour
{
    [SerializeField] private PuzzleController puzzle;
    [SerializeField] private WorkbenchCamera workbenchCamera;
    [SerializeField] private BoxCollider tableTop;
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private bool allowFreeLook;
    [SerializeField] private Renderer workbenchMat;

    [Header("Movement")]
    [SerializeField] private bool alignOnApproach;
    [SerializeField, Min(0f)] private float moveSpeed;
    [SerializeField, Min(0.01f)] private float moveAcceleration;
    [SerializeField, Min(0.01f)] private float moveDamping;
    [SerializeField, Min(0f)] private float maxLiftHeight;

    [Header("Rotation")]
    [SerializeField, Min(0f)] private float maxAngularSpeed;
    [SerializeField, Min(0.01f)] private float rotationAcceleration;
    [SerializeField, Min(0.01f)] private float rotationDamping;
    [SerializeField, Min(0f)] private float mouseRotationSensitivity;
    [SerializeField, Range(0.05f, 1f)] private float fineControlMultiplier;

    private WorkbenchInput input;
    private Piece hoveredPiece;
    private Piece selectedPiece;
    private Vector3 linearVelocity;
    private Vector3 angularVelocity;
    private Vector2 previousPointerPosition;
    private bool wasRightHeld;
    private bool wasMiddleHeld;
    private VesselPhoto photo;
    private Piece[] fragments;
    private readonly Vector4[] contacts = new Vector4[8];
    private MaterialPropertyBlock matProperties;
    private bool pressedPiece;
    private bool dragging;
    private Pose dragStart;
    private Vector2 pressPoint;
    private Vector3 localGrip;
    private float gripDepth;

    internal Camera ViewCamera => workbenchCamera.ViewCamera;
    internal WorkbenchInput Controls => input;

    internal void PrepareVessel(Transform root, Bounds solvedBounds)
    {
        fragments = root.GetComponentsInChildren<Piece>();
        photo = new VesselPhoto(root.parent, fragments, solvedBounds, ViewCamera);
        matProperties = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        bool show = puzzle != null && puzzle.IsPlayable && !puzzle.IsRepairing && !puzzle.IsViewingMemory
            && !workbenchCamera.IsFreeLooking;
        photo?.UpdateView(show, dragging ? Vector2.zero : input.PointerPosition);
        if (workbenchMat != null && fragments != null)
            UpdateMat();
    }

    private void UpdateMat()
    {
        int count = 0;
        Vector3 center = workbenchMat.transform.position;
        foreach (Piece piece in fragments)
        {
            if (piece == null || !piece.isActiveAndEnabled || (puzzle.IsRepairing && piece.CanGrab))
                continue;

            Bounds bounds = piece.GetWorldBounds();
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            float height = Mathf.Max(0f, bounds.min.y - center.y);
            if (height > 0.15f || radius <= 0f)
                continue;

            Vector3 offset = bounds.center - center;
            contacts[count++] = new Vector4(offset.x, offset.z, radius + height * 0.35f,
                1f - Mathf.SmoothStep(0f, 1f, height / 0.15f));
            if (count == contacts.Length)
                break;
        }

        matProperties.SetVectorArray("_Contacts", contacts);
        matProperties.SetInteger("_Count", count);
        matProperties.SetFloat("_Aligned", dragging && puzzle.IsNearTarget(selectedPiece) ? 1f : 0f);
        workbenchMat.SetPropertyBlock(matProperties);
    }

    private void Awake()
    {
        if (workbenchCamera == null)
            workbenchCamera = GetComponent<WorkbenchCamera>();
    }

    private void OnEnable()
    {
        try
        {
            if (inputActions == null)
                throw new ArgumentException("Assign Workbench.inputactions in the Inspector.");

            input ??= new WorkbenchInput(inputActions, allowFreeLook);
            input.Enable();
        }
        catch (ArgumentException error)
        {
            Debug.LogError($"Unable to enable Workbench input. {error.Message}", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (puzzle != null && (puzzle.IsRepairing || puzzle.IsViewingMemory))
        {
            ClearInteraction();
            return;
        }

        if (allowFreeLook && workbenchCamera.isActiveAndEnabled && input.FocusTogglePressed)
        {
            ClearInteraction();
            workbenchCamera.SetFreeLook(!workbenchCamera.IsFreeLooking);
            return;
        }

        if (workbenchCamera.IsFreeLooking)
        {
            if (workbenchCamera.Player != null && workbenchCamera.Player.IsWalking)
            {
                Vector3 movement = input.Movement;
                workbenchCamera.Player.Step(new Vector2(movement.x, movement.z), input.LookDelta, input.FineControlHeld);
            }
            else
                workbenchCamera.LookAround(input.LookDelta);

            return;
        }

        if (puzzle == null || !input.HasPointer || Time.timeScale <= 0f)
        {
            ClearInteraction();
            return;
        }

        if (selectedPiece != null && (!puzzle.IsPlayable || !selectedPiece.CanGrab))
            SelectPiece(null);

        Camera camera = workbenchCamera.ViewCamera;
        Vector2 pointer = input.PointerPosition;
        bool rightHeld = input.RightDragHeld;
        bool middleHeld = input.CameraDragHeld;
        bool selectPressed = input.SelectPressed;
        Vector2 pointerDelta = pointer - previousPointerPosition;
        Vector2 rightDrag = rightHeld && wasRightHeld ? pointerDelta : Vector2.zero;
        Vector2 middleDrag = middleHeld && wasMiddleHeld ? pointerDelta : Vector2.zero;
        previousPointerPosition = pointer;
        wasRightHeld = rightHeld;
        wasMiddleHeld = middleHeld;

        if (!pressedPiece && (middleHeld || selectedPiece == null))
            workbenchCamera.Orbit(middleHeld ? middleDrag.x : rightDrag.x);

        if (!puzzle.IsPlayable)
        {
            SetHoveredPiece(null);
            return;
        }

        bool insideView = camera.pixelRect.Contains(pointer) && !(photo?.Contains(pointer) ?? false);
        if (insideView && (selectedPiece == null || selectPressed))
            SetHoveredPiece(FindGrabbablePiece(camera.ScreenPointToRay(pointer)));
        else
            SetHoveredPiece(null);

        if (insideView && selectPressed)
        {
            if (selectedPiece != hoveredPiece)
                rightDrag = Vector2.zero;
            SelectPiece(hoveredPiece);
            if (selectedPiece != null)
            {
                SetHoveredPiece(null);
                pressedPiece = true;
                pressPoint = pointer;
                dragStart = new Pose(selectedPiece.transform.position, selectedPiece.transform.rotation);
                gripDepth = camera.WorldToScreenPoint(dragStart.position).z;
                Vector3 grip = camera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, gripDepth));
                localGrip = Quaternion.Inverse(dragStart.rotation) * (grip - dragStart.position);
                linearVelocity = angularVelocity = Vector3.zero;
            }
        }

        if (selectedPiece == null)
            return;

        if (input.DropPressed)
        {
            SelectPiece(null);
            return;
        }

        if (pressedPiece)
        {
            dragging |= (pointer - pressPoint).sqrMagnitude >= 16f;
            if (dragging)
            {
                DragPiece(camera, pointer);
                if (!input.SelectHeld)
                {
                    if (insideView && puzzle.TrySnap(selectedPiece))
                        dragging = false;
                    SelectPiece(null);
                }
                return;
            }
            pressedPiece = input.SelectHeld;
            if (pressedPiece)
                return;
        }

        if (UpdateSelectedPiece(camera.transform, middleHeld ? Vector2.zero : rightDrag) &&
            puzzle.TrySnap(selectedPiece))
            SelectPiece(null);
    }

    private void DragPiece(Camera camera, Vector2 pointer)
    {
        // Rotate around the grip, even when the player grabs the tip of a long shard.
        Quaternion orientation = alignOnApproach ? selectedPiece.TargetWorldRotation : dragStart.rotation;
        Vector3 targetGrip = selectedPiece.TargetWorldPosition + orientation * localGrip;
        Vector3 target = camera.WorldToScreenPoint(targetGrip);
        Vector3 projected = camera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, target.z));
        float distance = Vector3.Distance(projected, targetGrip);
        float radius = Mathf.Max(puzzle.SnapDistance, 0.001f);
        float range = Mathf.Max(1f, Vector2.Distance(pressPoint, target));
        float progress = 1f - Vector2.Distance(pointer, target) / range;
        float approach = Mathf.SmoothStep(0f, 1f, progress * 1.35f);
        Quaternion rotation = Quaternion.Slerp(dragStart.rotation, orientation, approach);
        selectedPiece.transform.rotation = rotation;
        float depth = Mathf.Lerp(gripDepth - radius, target.z, approach);
        Vector3 destination = camera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, depth))
                              - rotation * localGrip;
        float pull = 1f - Mathf.SmoothStep(0f, 1f, distance / radius);
        destination = Vector3.Lerp(destination, selectedPiece.TargetWorldPosition, pull * 0.65f);
        MoveWithinTable(destination - selectedPiece.transform.position);
        selectedPiece.SetHovered(true, puzzle.IsNearTarget(selectedPiece));
    }

    private Piece FindGrabbablePiece(Ray ray)
    {
        Physics.SyncTransforms();
        if (!Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            return null;

        Piece piece = hit.collider.GetComponentInParent<Piece>();
        return puzzle.OwnsPiece(piece) && piece.CanGrab ? piece : null;
    }

    private void SetHoveredPiece(Piece piece)
    {
        if (hoveredPiece == piece)
            return;

        if (hoveredPiece != null && hoveredPiece != selectedPiece)
            hoveredPiece.SetHovered(false);

        hoveredPiece = piece;
        if (hoveredPiece != null && hoveredPiece != selectedPiece)
            hoveredPiece.SetHovered(true);
    }

    private void SelectPiece(Piece piece)
    {
        if (selectedPiece == piece)
            return;

        if (dragging && selectedPiece != null && selectedPiece.CanGrab)
            selectedPiece.StartCoroutine(selectedPiece.ReturnTo(dragStart));
        dragging = pressedPiece = false;
        if (selectedPiece != null && selectedPiece != hoveredPiece)
            selectedPiece.SetHovered(false);
        selectedPiece = piece;
        if (selectedPiece != null)
            selectedPiece.SetHovered(true);

        linearVelocity = Vector3.zero;
        angularVelocity = Vector3.zero;
    }

    private bool UpdateSelectedPiece(Transform view, Vector2 rightDrag)
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return false;

        Transform surface = puzzle.TableSurface;
        Vector3 up = surface.up;
        Vector3 right = Vector3.ProjectOnPlane(view.right, up).normalized;
        Vector3 forward = Vector3.Cross(right, up);
        float speedMultiplier = input.FineControlHeld ? fineControlMultiplier : 1f;

        Vector3 movement = input.Movement;
        Vector3 moveInput = right * movement.x + up * movement.y + forward * movement.z;
        float linearLimit = moveSpeed * speedMultiplier;
        linearVelocity = UpdateVelocity(linearVelocity, moveInput * linearLimit, linearLimit, moveAcceleration,
            moveDamping, deltaTime);

        Vector3 rotation = input.Rotation;
        Vector3 turnInput = right * rotation.x + up * rotation.y + forward * rotation.z;
        Vector3 mouseTurn = (up * rightDrag.x + right * rightDrag.y) * (mouseRotationSensitivity / deltaTime);
        float angularLimit = maxAngularSpeed * speedMultiplier;
        Vector3 targetAngularVelocity = turnInput * angularLimit + mouseTurn * speedMultiplier;
        angularVelocity = UpdateVelocity(angularVelocity, targetAngularVelocity, angularLimit, rotationAcceleration,
            rotationDamping, deltaTime);

        Transform pieceTransform = selectedPiece.transform;
        float angularSpeed = angularVelocity.magnitude;
        if (angularSpeed == 0f && linearVelocity == Vector3.zero)
            return false;

        if (angularSpeed > 0f)
        {
            Quaternion step = Quaternion.AngleAxis(angularSpeed * deltaTime, angularVelocity / angularSpeed);
            pieceTransform.rotation = step * pieceTransform.rotation;
        }

        MoveWithinTable(linearVelocity * deltaTime);
        return true;
    }

    private void MoveWithinTable(Vector3 offset)
    {
        Transform surface = puzzle.TableSurface;
        Vector3 up = surface.up;
        Bounds bounds = selectedPiece.GetWorldBounds();
        float bottomHeight = Vector3.Dot(bounds.center - surface.position, up) - ProjectExtents(bounds.extents, up);
        float desiredHeight = bottomHeight + Vector3.Dot(offset, up);
        Vector3 heightCorrection = up * (Mathf.Clamp(desiredHeight, 0f, maxLiftHeight) - desiredHeight);
        Vector3 edgeCorrection = GetEdgeCorrection(bounds, offset, up);
        selectedPiece.transform.position += offset + heightCorrection + edgeCorrection;
        RemoveBlockedVelocity(heightCorrection);
        RemoveBlockedVelocity(edgeCorrection);
    }

    private Vector3 GetEdgeCorrection(Bounds bounds, Vector3 offset, Vector3 up)
    {
        if (tableTop == null)
            return Vector3.zero;

        // Constrain the real geometry, which can be offset from the pivot of an imported mesh.
        Transform table = tableTop.transform;
        Matrix4x4 worldToTable = table.worldToLocalMatrix;
        Vector3 center = worldToTable.MultiplyPoint3x4(bounds.center + offset);
        float insetX = ProjectExtents(bounds.extents, worldToTable.GetRow(0));
        float insetZ = ProjectExtents(bounds.extents, worldToTable.GetRow(2));
        Vector3 halfSize = tableTop.size * 0.5f;
        Vector3 clamped = center;
        clamped.x = ClampToFootprint(center.x, tableTop.center.x, halfSize.x, insetX);
        clamped.z = ClampToFootprint(center.z, tableTop.center.z, halfSize.z, insetZ);
        return Vector3.ProjectOnPlane(table.TransformVector(clamped - center), up);
    }

    private void RemoveBlockedVelocity(Vector3 correction)
    {
        if (Vector3.Dot(linearVelocity, correction) < 0f)
            linearVelocity -= Vector3.Project(linearVelocity, correction);
    }

    private static Vector3 UpdateVelocity(Vector3 current, Vector3 input, float speed, float acceleration,
        float damping, float deltaTime)
    {
        Vector3 target = Vector3.ClampMagnitude(input, speed);
        float rate = target.sqrMagnitude > 0f ? acceleration : damping;
        return Vector3.MoveTowards(current, target, rate * deltaTime);
    }

    private static float ProjectExtents(Vector3 extents, Vector3 axis)
    {
        return extents.x * Mathf.Abs(axis.x) + extents.y * Mathf.Abs(axis.y) + extents.z * Mathf.Abs(axis.z);
    }

    private static float ClampToFootprint(float value, float center, float halfSize, float inset)
    {
        float radius = Mathf.Max(0f, halfSize - inset);
        return Mathf.Clamp(value, center - radius, center + radius);
    }

    private void ClearInteraction()
    {
        SelectPiece(null);
        SetHoveredPiece(null);
        wasRightHeld = false;
        wasMiddleHeld = false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            workbenchCamera.SetFreeLook(false);
            ClearInteraction();
        }
    }

    private void OnDisable()
    {
        photo?.UpdateView(false, Vector2.zero);
        input?.Disable();
        workbenchCamera.SetFreeLook(false);
        ClearInteraction();
    }

    private void OnDestroy()
    {
        photo?.Dispose();
        input?.Dispose();
    }
}
