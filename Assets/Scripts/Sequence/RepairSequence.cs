using UnityEngine;

[CreateAssetMenu(fileName = "RepairSequence", menuName = "Kintsugi/Repair Sequence")]
public sealed class RepairSequence : ScriptableObject
{
    public RepairDefinition[] repairs = System.Array.Empty<RepairDefinition>();
}
