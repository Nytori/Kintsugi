using System;
using UnityEngine;

[Serializable]
public sealed class RepairDefinition
{
    public string title;
    public RepairLine[] lines = Array.Empty<RepairLine>();

    [Tooltip("Quando a reparação acaba, o objeto parte.")]
    public bool breaksAtEnd;
}
