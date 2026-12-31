using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PuzzleController))]
public sealed class FragmentReveal : MonoBehaviour
{
    [SerializeField] private Transform[] walls;
    [SerializeField, Min(0f)] private float fallDelay = 1.5f;
    [SerializeField, Min(0.01f)] private float fallDuration = 1.6f;
    [SerializeField] private Camera view;
    [SerializeField, Tooltip("World-space openings in the same order as Walls.")]
    private WallVision[] visionRoots;
    [SerializeField, Min(0.1f), Tooltip("Time for the memory to spread out from the centre after the wall lands.")]
    private float inkDuration = 2.4f;
    [SerializeField, Min(1f)] private float visionDuration = 4.5f;
    [SerializeField] private AudioClip wallSound;

    private int revealedCount;
    private WallVision vision;
    private PuzzleController puzzle;

    private void Awake()
    {
        puzzle = GetComponent<PuzzleController>();
        if (visionRoots != null)
            foreach (WallVision root in visionRoots)
                if (root != null)
                    root.ResetOpening(visionRoots);
    }

    public void RevealMemory()
    {
        if (!isActiveAndEnabled || vision != null || walls == null || revealedCount >= walls.Length)
            return;

        Transform wall = walls[revealedCount];
        revealedCount++;
        if (wall != null)
            StartCoroutine(Fall(wall, revealedCount - 1));
    }

    private IEnumerator Fall(Transform wall, int index)
    {
        Bounds bounds = GetHinge(wall, out Vector3 hingePoint, out Vector3 hingeAxis);
        Quaternion upright = wall.rotation;
        Vector3 origin = wall.position;
        if (visionRoots != null && index < visionRoots.Length)
            vision = visionRoots[index];
        if (vision != null && view != null)
        {
            vision.Begin(view, puzzle.TableSurface.position);
            puzzle.IsViewingMemory = true;
        }

        try
        {
            for (float t = 0; t < fallDelay; t += Time.deltaTime)
            {
                vision?.Aim(t / fallDelay);
                yield return null;
            }
            vision?.Aim(1f);
            if (wallSound != null)
                AudioSource.PlayClipAtPoint(wallSound, bounds.center, 0.6f);

            const float wallDown = 0.43f;
            for (float t = 0; t < fallDuration; t += Time.deltaTime)
            {
                float fraction = t / fallDuration;
                float angle = 180f * Mathf.SmoothStep(0f, 1f, fraction);
                ApplyFall(wall, upright, origin, hingePoint, hingeAxis, angle);
                vision?.Reveal(wallDown * fraction);
                yield return null;
            }

            ApplyFall(wall, upright, origin, hingePoint, hingeAxis, 180f);
            if (vision == null)
                yield break;

            // The wall must clear the stage before its objects and animators start.
            vision.Reveal(wallDown);
            vision.ShowContent();
            float hold = Mathf.Max(vision.WatchTime(visionDuration) - inkDuration, 0.5f);
            for (float t = 0; t < inkDuration; t += Time.deltaTime)
            {
                vision.Reveal(Mathf.Lerp(wallDown, 1f, t / inkDuration));
                yield return null;
            }
            vision.Reveal(1f);
            yield return new WaitForSeconds(hold);
            const float returnTime = 1.15f;
            for (float t = 0; t < returnTime; t += Time.deltaTime)
            {
                vision.Aim(1f - t / returnTime);
                yield return null;
            }
        }
        finally
        {
            EndVision();
        }
    }

    private void EndVision()
    {
        if (vision != null)
            vision.ReturnToTable();
        vision = null;
        if (puzzle != null)
            puzzle.IsViewingMemory = false;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndVision();
    }

    private Bounds GetHinge(Transform wall, out Vector3 hingePoint, out Vector3 hingeAxis)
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
        return bounds;
    }

    private static void ApplyFall(Transform wall, Quaternion upright, Vector3 origin, Vector3 hingePoint, Vector3 hingeAxis, float angle)
    {
        Quaternion spin = Quaternion.AngleAxis(angle, hingeAxis);
        wall.rotation = spin * upright;
        wall.position = hingePoint + spin * (origin - hingePoint);
    }
}
