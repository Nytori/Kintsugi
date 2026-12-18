using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PuzzleController))]
public sealed class FragmentReveal : MonoBehaviour
{
    [SerializeField] private Transform[] walls;
    [SerializeField, Min(0f)] private float fallDelay = 1.5f;
    [SerializeField, Min(0.01f)] private float fallDuration = 1.6f;

    private int revealedCount;

    public void RevealMemory()
    {
        if (walls == null || revealedCount >= walls.Length)
            return;

        Transform wall = walls[revealedCount];
        revealedCount++;
        if (wall != null)
            StartCoroutine(Fall(wall));
    }

    private IEnumerator Fall(Transform wall)
    {
        yield return new WaitForSeconds(fallDelay);

        Quaternion upright = wall.rotation;
        Vector3 origin = wall.position;
        GetHinge(wall, out Vector3 hingePoint, out Vector3 hingeAxis);

        for (float elapsed = 0f; elapsed < fallDuration; elapsed += Time.deltaTime)
        {
            float angle = 90f * Mathf.SmoothStep(0f, 1f, elapsed / fallDuration);
            ApplyFall(wall, upright, origin, hingePoint, hingeAxis, angle);
            yield return null;
        }

        ApplyFall(wall, upright, origin, hingePoint, hingeAxis, 90f);
    }

    private void GetHinge(Transform wall, out Vector3 hingePoint, out Vector3 hingeAxis)
    {
        var renderers = wall.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(wall.position, Vector3.zero);
        bool found = false;
        foreach (Renderer renderer in renderers)
        {
            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        hingePoint = found
            ? new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)
            : wall.position;

        Vector3 outward = hingePoint - transform.position;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.001f)
            outward = Vector3.forward;

        hingeAxis = Vector3.Cross(Vector3.up, outward.normalized);
        if (hingeAxis.sqrMagnitude < 0.001f)
            hingeAxis = Vector3.right;
        hingeAxis.Normalize();
    }

    private static void ApplyFall(Transform wall, Quaternion upright, Vector3 origin, Vector3 hingePoint, Vector3 hingeAxis, float angle)
    {
        Quaternion spin = Quaternion.AngleAxis(angle, hingeAxis);
        wall.rotation = spin * upright;
        wall.position = hingePoint + spin * (origin - hingePoint);
    }
}
