using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class WorkbenchCamera : MonoBehaviour
{
    [SerializeField] private Transform orbitPivot;
    [SerializeField, Min(0f)] private float orbitSpeed = 0.22f;

    public Camera ViewCamera { get; private set; }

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
}
