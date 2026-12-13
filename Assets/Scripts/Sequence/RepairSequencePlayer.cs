using System;
using System.Collections.Generic;

public readonly struct RepairCue
{
    public static RepairCue Empty { get; } = new(Array.Empty<RepairLine>());

    private readonly RepairLine[] lines;

    public RepairCue(RepairLine[] lines)
    {
        this.lines = lines ?? Array.Empty<RepairLine>();
    }

    public bool HasLines => Text.Length > 0;

    public bool RevealsMemory
    {
        get
        {
            if (lines == null)
                return false;

            foreach (RepairLine line in lines)
            {
                if (line.revealsMemory)
                    return true;
            }

            return false;
        }
    }

    public string Text
    {
        get
        {
            if (lines == null || lines.Length == 0)
                return string.Empty;

            var written = new List<string>(lines.Length);
            foreach (RepairLine line in lines)
            {
                string text = line.text?.Trim() ?? string.Empty;
                if (text.Length == 0)
                    continue;

                string speaker = line.speaker?.Trim() ?? string.Empty;
                written.Add(speaker.Length == 0 ? text : speaker + ": " + text);
            }

            return string.Join("\n", written);
        }
    }
}

public readonly struct RepairCompletion
{
    public RepairCompletion(bool wasActive, string title, RepairCue closing, bool breaksObject,
        bool sequenceFinished, string nextTitle)
    {
        WasActive = wasActive;
        Title = title ?? string.Empty;
        Closing = closing;
        BreaksObject = breaksObject;
        SequenceFinished = sequenceFinished;
        NextTitle = nextTitle ?? string.Empty;
    }

    public bool WasActive { get; }
    public string Title { get; }
    public RepairCue Closing { get; }
    public bool BreaksObject { get; }
    public bool SequenceFinished { get; }
    public string NextTitle { get; }
}

public sealed class RepairSequencePlayer
{
    private readonly RepairDefinition[] repairs;
    private int index;

    public RepairSequencePlayer(RepairDefinition[] repairs)
    {
        this.repairs = repairs ?? Array.Empty<RepairDefinition>();
    }

    public int Count => repairs.Length;
    public int Index => index;
    public bool HasCurrent => index >= 0 && index < repairs.Length;
    public RepairDefinition Current => HasCurrent ? repairs[index] : null;

    public RepairCue CueForPiece(int pieceNumber)
    {
        if (!HasCurrent || Current.lines == null)
            return RepairCue.Empty;

        var matched = new List<RepairLine>();
        foreach (RepairLine line in Current.lines)
        {
            if (line.pieceIndex == pieceNumber)
                matched.Add(line);
        }

        return new RepairCue(matched.ToArray());
    }

    public RepairCompletion CompleteCurrent()
    {
        if (!HasCurrent)
            return new RepairCompletion(false, string.Empty, RepairCue.Empty, false, true, string.Empty);

        RepairDefinition repair = Current;
        RepairCue closing = CueForPiece(0);
        bool breaksObject = repair.breaksAtEnd;
        index++;
        bool finished = !HasCurrent;
        string nextTitle = finished ? string.Empty : Current.title;
        return new RepairCompletion(true, repair.title, closing, breaksObject, finished, nextTitle);
    }
}
