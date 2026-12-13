using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class WorkbenchCamera : MonoBehaviour
{
    [SerializeField] private Transform orbitPivot;
    [SerializeField, Min(0f)] private float orbitSpeed = 0.22f;
    [SerializeField, Min(0f)] private float freeLookSpeed = 0.18f;

    private Quaternion focusedRotation;
    private bool focusedOrthographic;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisibility;
    private float yaw;
    private float pitch;

    public Camera ViewCamera { get; private set; }
    public bool IsFreeLooking { get; private set; }

    private void Awake()
    {
        ViewCamera = GetComponent<Camera>();
    }

    public void Orbit(float horizontalPixels)
    {
        if (orbitPivot == null || Mathf.Approximately(horizontalPixels, 0f))
            return;

        // Rotating the camera and its offset together preserves the authored framing and elevation.
        transform.RotateAround(orbitPivot.position, orbitPivot.up, horizontalPixels * orbitSpeed);
    }

    public void SetFreeLook(bool freeLook)
    {
        if (freeLook == IsFreeLooking)
            return;

        IsFreeLooking = freeLook;
        if (freeLook)
        {
            focusedRotation = transform.rotation;
            focusedOrthographic = ViewCamera.orthographic;
            previousCursorLock = Cursor.lockState;
            previousCursorVisibility = Cursor.visible;

            yaw = transform.eulerAngles.y;
            pitch = 0f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            ViewCamera.orthographic = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            transform.rotation = focusedRotation;
            ViewCamera.orthographic = focusedOrthographic;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisibility;
        }
    }

    public void LookAround(Vector2 mouseDelta)
    {
        yaw = Mathf.Repeat(yaw + mouseDelta.x * freeLookSpeed, 360f);
        pitch = Mathf.Clamp(pitch - mouseDelta.y * freeLookSpeed, -80f, 80f);
        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void OnDisable()
    {
        SetFreeLook(false);
    }
}
