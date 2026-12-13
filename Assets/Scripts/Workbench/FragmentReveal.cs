using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PuzzleController))]
public sealed class FragmentReveal : MonoBehaviour
{
    [SerializeField] private Transform[] walls;
    [SerializeField] private GameObject dialogue;
    [SerializeField, Min(0f)] private float fallDelay = 1.5f;
    [SerializeField, Min(0.01f)] private float fallDuration = 1.6f;
    [SerializeField, Min(0f)] private float dialogueDuration = 5f;

    private PuzzleController puzzle;
    private Coroutine hideDialogue;

    private void Awake()
    {
        puzzle = GetComponent<PuzzleController>();
    }

    private void OnEnable()
    {
        puzzle.OnPieceSnapped += Reveal;
    }

    private void OnDisable()
    {
        puzzle.OnPieceSnapped -= Reveal;
        if (hideDialogue != null)
        {
            StopCoroutine(hideDialogue);
            hideDialogue = null;
            dialogue.SetActive(false);
        }
    }

    private void Reveal(Piece _, int snappedCount, int totalPieces)
    {
        int wallIndex = snappedCount - 1;
        if (wallIndex < walls.Length && walls[wallIndex] != null)
            StartCoroutine(Fall(walls[wallIndex]));

        if (dialogue == null)
            return;

        if (hideDialogue != null)
            StopCoroutine(hideDialogue);
        dialogue.SetActive(true);
        hideDialogue = StartCoroutine(HideDialogue());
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

    private IEnumerator HideDialogue()
    {
        yield return new WaitForSeconds(dialogueDuration);
        dialogue.SetActive(false);
        hideDialogue = null;
    }
}
