using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class WorkbenchCamera : MonoBehaviour
{
    [SerializeField] private Transform orbitPivot;
    [SerializeField, Min(0f)] private float orbitSpeed = 0.22f;
    [SerializeField, Min(0f)] private float freeLookSpeed = 0.18f;
    [SerializeField] private PlayerController player;

    private Transform savedParent;
    private Vector3 savedLocalPosition;
    private Quaternion savedLocalRotation;
    private bool focusedOrthographic;
    private float savedFieldOfView;
    private bool poseSaved;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisibility;
    private float yaw;
    private float pitch;

    public Camera ViewCamera { get; private set; }
    public bool IsFreeLooking { get; private set; }
    public PlayerController Player => player;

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
            savedParent = transform.parent;
            savedLocalPosition = transform.localPosition;
            savedLocalRotation = transform.localRotation;
            focusedOrthographic = ViewCamera.orthographic;
            savedFieldOfView = ViewCamera.fieldOfView;
            poseSaved = true;
            previousCursorLock = Cursor.lockState;
            previousCursorVisibility = Cursor.visible;

            ViewCamera.orthographic = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (player != null)
                player.Begin(ViewCamera);
            else
            {
                yaw = transform.eulerAngles.y;
                pitch = 0f;
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
        }
        else
        {
            if (player != null)
                player.End();

            if (poseSaved)
            {
                transform.SetParent(savedParent, false);
                transform.localPosition = savedLocalPosition;
                transform.localRotation = savedLocalRotation;
                ViewCamera.fieldOfView = savedFieldOfView;
                poseSaved = false;
            }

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
