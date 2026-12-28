using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] private Transform neck;
    [SerializeField] private Transform eyes;
    [SerializeField] private Renderer[] bodyRenderers;
    [SerializeField] private BoxCollider table;
    [SerializeField] private float groundHeight = -1.5f;

    [Header("Walk")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 3.2f;
    [SerializeField, Min(0.1f)] private float acceleration = 4.5f;
    [SerializeField, Min(0.1f)] private float braking = 7f;
    [SerializeField, Range(0.1f, 1f)] private float fineMultiplier = 0.45f;
    [SerializeField, Min(0f)] private float bodyRadius = 0.55f;
    [SerializeField] private Vector3 roomMin = new Vector3(-2.05f, -1.5f, -4.25f);
    [SerializeField] private Vector3 roomMax = new Vector3(3.2f, -1.5f, 4.45f);

    [Header("Head")]
    [SerializeField, Min(0.01f)] private float lookSpeed = 0.15f;
    [SerializeField] private float minPitch = -24f;
    [SerializeField] private float maxPitch = 68f;
    [SerializeField] private float maxHeadYaw = 70f;
    [SerializeField, Min(1f)] private float bodyFollowSpeed = 75f;
    [SerializeField] private float walkFieldOfView = 62f;

    [Header("Steps")]
    [SerializeField, Min(0.3f)] private float stepLength = 1.35f;
    [SerializeField, Min(0f)] private float stepDrop = 0.11f;
    [SerializeField, Min(0f)] private float stepSway = 0.05f;

    private Camera view;
    private Vector3 neckRestPosition;
    private Vector3 velocity;
    private float headYaw;
    private float pitch;
    private float distance;
    private bool ignoreLook;
    private bool poseRead;

    public bool IsWalking { get; private set; }

    private void Awake()
    {
        if (neck == null || eyes == null)
        {
            Debug.LogError("Assign the player's Neck and Eyes.", this);
            enabled = false;
            return;
        }

        neckRestPosition = neck.localPosition;
        ReadAuthoredLook();
    }

    public void Begin(Camera cameraView)
    {
        if (!enabled || neck == null || eyes == null)
            return;

        view = cameraView;
        if (!poseRead)
            ReadAuthoredLook();

        ignoreLook = true;
        velocity = Vector3.zero;
        view.fieldOfView = walkFieldOfView;
        view.transform.SetParent(eyes, false);
        view.transform.localPosition = Vector3.zero;
        view.transform.localRotation = Quaternion.identity;
        SetBodyVisible(false);
        IsWalking = true;
        ApplyHead(0f);
    }

    public void End()
    {
        IsWalking = false;
        velocity = Vector3.zero;
        ApplyHead(0f);
        SetBodyVisible(true);
    }

    public void Step(Vector2 move, Vector2 lookDelta, bool fine)
    {
        if (!IsWalking)
            return;

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        if (ignoreLook)
        {
            lookDelta = Vector2.zero;
            ignoreLook = false;
        }

        Look(lookDelta, deltaTime);
        Walk(move, fine, deltaTime);
        ApplyHead(new Vector3(velocity.x, 0f, velocity.z).magnitude);
    }

    private void ReadAuthoredLook()
    {
        Vector3 euler = neck.localEulerAngles;
        pitch = Mathf.DeltaAngle(0f, euler.x);
        headYaw = Mathf.DeltaAngle(0f, euler.y);
        poseRead = true;
    }

    private void Look(Vector2 lookDelta, float deltaTime)
    {
        headYaw = Mathf.Clamp(headYaw + lookDelta.x * lookSpeed, -maxHeadYaw, maxHeadYaw);
        pitch = Mathf.Clamp(pitch - lookDelta.y * lookSpeed, minPitch, maxPitch);

        float follow = Mathf.MoveTowards(0f, headYaw, bodyFollowSpeed * deltaTime);
        transform.Rotate(Vector3.up, follow, Space.World);
        headYaw -= follow;
    }

    private void Walk(Vector2 move, bool fine, float deltaTime)
    {
        Vector3 wish = transform.forward * move.y + transform.right * move.x;
        float speed = walkSpeed * (fine ? fineMultiplier : 1f);
        wish = Vector3.ClampMagnitude(wish, 1f) * speed;
        float rate = wish.sqrMagnitude > 0.0001f ? acceleration : braking;
        velocity = Vector3.MoveTowards(velocity, wish, rate * deltaTime);
        transform.position += velocity * deltaTime;
        KeepInsideRoom();
        PushOutsideTable();
    }

    private void ApplyHead(float speed)
    {
        float stride = 0f;
        float sway = 0f;
        if (speed > 0.05f && stepLength > 0f)
        {
            distance += speed * Time.deltaTime;
            float step = distance / stepLength;
            stride = Mathf.Sin(Mathf.Repeat(step, 1f) * Mathf.PI);
            sway = Mathf.Sin(step * Mathf.PI);
        }

        float drop = (1f - stride) * stepDrop * Mathf.Clamp01(speed / Mathf.Max(walkSpeed, 0.01f));
        neck.localPosition = neckRestPosition + new Vector3(sway * stepSway, -drop, 0f);
        neck.localRotation = Quaternion.Euler(pitch, headYaw, 0f);
    }

    private void KeepInsideRoom()
    {
        Vector3 position = transform.position;
        position.y = groundHeight;
        position.x = Mathf.Clamp(position.x, roomMin.x, roomMax.x);
        position.z = Mathf.Clamp(position.z, roomMin.z, roomMax.z);
        transform.position = position;
    }

    private void PushOutsideTable()
    {
        if (!TryGetTable(out Vector3 center, out float halfX, out float halfZ))
            return;

        halfX += bodyRadius;
        halfZ += bodyRadius;
        Vector3 position = transform.position;
        float dx = position.x - center.x;
        float dz = position.z - center.z;
        if (Mathf.Abs(dx) >= halfX || Mathf.Abs(dz) >= halfZ)
            return;

        if (halfX - Mathf.Abs(dx) < halfZ - Mathf.Abs(dz))
            position.x = center.x + Mathf.Sign(dx == 0f ? 1f : dx) * halfX;
        else
            position.z = center.z + Mathf.Sign(dz == 0f ? -1f : dz) * halfZ;

        position.y = groundHeight;
        transform.position = position;
        velocity = Vector3.ProjectOnPlane(velocity, position - center);
    }

    private bool TryGetTable(out Vector3 center, out float halfX, out float halfZ)
    {
        center = default;
        halfX = halfZ = 0f;
        if (table == null)
            return false;

        Transform tableTransform = table.transform;
        Vector3 scale = tableTransform.lossyScale;
        center = tableTransform.TransformPoint(table.center);
        halfX = Mathf.Abs(table.size.x * scale.x) * 0.5f;
        halfZ = Mathf.Abs(table.size.z * scale.z) * 0.5f;
        return true;
    }

    internal void SetBodyVisible(bool visible)
    {
        if (bodyRenderers == null)
            return;

        foreach (Renderer bodyRenderer in bodyRenderers)
        {
            if (bodyRenderer != null)
                bodyRenderer.enabled = visible;
        }
    }

    private void OnDisable()
    {
        if (view != null && eyes != null && view.transform.parent == eyes)
            view.transform.SetParent(null, true);

        SetBodyVisible(true);
    }
}
