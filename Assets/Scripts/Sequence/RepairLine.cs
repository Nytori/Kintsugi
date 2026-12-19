using System;
using UnityEngine;

[Serializable]
public struct RepairLine
{
    public string speaker;

    [TextArea(2, 4)]
    public string text;

    [Tooltip("Número da peça encaixada, a começar em 1. Zero espera pelo fim da reparação.")]
    public int pieceIndex;

    [Tooltip("Esta fala assinala uma memória da personagem.")]
    public bool revealsMemory;
}
