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

        Quaternion upright = wall.localRotation;
        for (float elapsed = 0f; elapsed < fallDuration; elapsed += Time.deltaTime)
        {
            float angle = 90f * Mathf.SmoothStep(0f, 1f, elapsed / fallDuration);
            wall.localRotation = upright * Quaternion.AngleAxis(angle, Vector3.right);
            yield return null;
        }

        wall.localRotation = upright * Quaternion.AngleAxis(90f, Vector3.right);
    }
}
