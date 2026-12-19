using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SequenceDirector : MonoBehaviour
{
    [SerializeField] private PuzzleController puzzle;
    [SerializeField] private RepairSequence sequence;
    [SerializeField] private FragmentReveal memories;
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private Text dialogueText;
    [SerializeField, Min(0f)] private float lineDuration = 5f;

    private RepairSequencePlayer player;
    private Coroutine hideDialogue;

    public event System.Action<RepairDefinition> OnObjectBreaks;
    public event System.Action OnSequenceFinished;

    private void Awake()
    {
        if (puzzle == null)
            puzzle = GetComponent<PuzzleController>();
        if (memories == null)
            memories = GetComponent<FragmentReveal>();

        if (sequence == null || sequence.repairs == null || sequence.repairs.Length == 0)
        {
            Debug.LogError("Assign a Repair Sequence.", this);
            return;
        }

        player = new RepairSequencePlayer(sequence.repairs);
    }

    private void OnEnable()
    {
        if (player == null || puzzle == null)
            return;

        puzzle.OnRepairStarted += HideDialogue;
        puzzle.OnPieceSnapped += HandleSnap;
        puzzle.OnPuzzleCompleted += HandleCompleted;
    }

    private void OnDisable()
    {
        if (puzzle != null)
        {
            puzzle.OnRepairStarted -= HideDialogue;
            puzzle.OnPieceSnapped -= HandleSnap;
            puzzle.OnPuzzleCompleted -= HandleCompleted;
        }

        HideDialogue();
    }

    private void HandleSnap(Piece _, int snappedCount, int totalPieces)
    {
        if (memories != null)
            memories.RevealMemory();

        Present(player.CueForPiece(snappedCount));
    }

    private void HandleCompleted()
    {
        RepairDefinition finished = player.Current;
        RepairCompletion completion = player.CompleteCurrent();
        if (!completion.WasActive)
            return;

        Present(completion.Closing);
        if (completion.BreaksObject)
        {
            Debug.Log($"Repair '{completion.Title}' is accepted. The object breaks.", this);
            OnObjectBreaks?.Invoke(finished);
        }

        if (completion.SequenceFinished)
        {
            Debug.Log("Repair sequence finished.", this);
            OnSequenceFinished?.Invoke();
        }
        else
        {
            Debug.Log($"Repair '{completion.Title}' finished. Next: {completion.NextTitle}.", this);
        }
    }

    private void Present(RepairCue cue)
    {
        if (!cue.HasLines || dialoguePanel == null)
            return;

        if (dialogueText != null)
            dialogueText.text = cue.Text;

        if (hideDialogue != null)
            StopCoroutine(hideDialogue);

        dialoguePanel.SetActive(true);
        hideDialogue = StartCoroutine(HideAfterDelay());
    }

    private IEnumerator HideAfterDelay()
    {
        yield return new WaitForSeconds(lineDuration);
        hideDialogue = null;
        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }

    private void HideDialogue()
    {
        if (hideDialogue != null)
        {
            StopCoroutine(hideDialogue);
            hideDialogue = null;
        }

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }
}
