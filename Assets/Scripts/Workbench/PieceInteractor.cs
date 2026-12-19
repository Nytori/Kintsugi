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

    [Header("Movement")]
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

    internal Camera ViewCamera => workbenchCamera.ViewCamera;
    internal WorkbenchInput Controls => input;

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
        if (puzzle != null && puzzle.IsRepairing)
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

        if (puzzle == null || !input.HasPointer)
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

        if (middleHeld || selectedPiece == null)
            workbenchCamera.Orbit(middleHeld ? middleDrag.x : rightDrag.x);

        if (!puzzle.IsPlayable)
        {
            SetHoveredPiece(null);
            return;
        }

        bool insideView = camera.pixelRect.Contains(pointer);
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
                SetHoveredPiece(null);
        }

        if (selectedPiece == null)
            return;

        if (input.DropPressed)
        {
            SelectPiece(null);
            return;
        }

        UpdateSelectedPiece(camera.transform, middleHeld ? Vector2.zero : rightDrag);
        if (puzzle.TrySnap(selectedPiece))
            SelectPiece(null);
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

        // switching or dropping keeps the pose and stops motion before passing control
        if (selectedPiece != null && selectedPiece != hoveredPiece)
            selectedPiece.SetHovered(false);
        selectedPiece = piece;
        if (selectedPiece != null)
            selectedPiece.SetHovered(true);

        linearVelocity = Vector3.zero;
        angularVelocity = Vector3.zero;
    }

    private void UpdateSelectedPiece(Transform view, Vector2 rightDrag)
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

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
            return;

        if (angularSpeed > 0f)
        {
            Quaternion step = Quaternion.AngleAxis(angularSpeed * deltaTime, angularVelocity / angularSpeed);
            pieceTransform.rotation = step * pieceTransform.rotation;
        }

        Bounds bounds = selectedPiece.GetWorldBounds();
        Vector3 offset = linearVelocity * deltaTime;
        float bottomHeight = Vector3.Dot(bounds.center - surface.position, up) - ProjectExtents(bounds.extents, up);
        float desiredHeight = bottomHeight + Vector3.Dot(offset, up);
        Vector3 heightCorrection = up * (Mathf.Clamp(desiredHeight, 0f, maxLiftHeight) - desiredHeight);
        Vector3 edgeCorrection = GetEdgeCorrection(bounds, offset, up);
        pieceTransform.position += offset + heightCorrection + edgeCorrection;
        RemoveBlockedVelocity(heightCorrection);
        RemoveBlockedVelocity(edgeCorrection);
    }

    private Vector3 GetEdgeCorrection(Bounds bounds, Vector3 offset, Vector3 up)
    {
        if (tableTop == null)
            return Vector3.zero;

        // cnstrain the real geometry, which can be offset from the pivot of an imported mesh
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
        input?.Disable();
        workbenchCamera.SetFreeLook(false);
        ClearInteraction();
    }

    private void OnDestroy()
    {
        input?.Dispose();
    }
}
