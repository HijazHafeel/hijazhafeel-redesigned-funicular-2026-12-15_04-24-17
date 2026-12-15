using System;
using System.Collections.Generic;

[Serializable]
public sealed class BowlingFrame
{
    readonly List<int> rolls = new List<int>(3);

    public IReadOnlyList<int> Rolls => rolls;
    public bool IsStrike => rolls.Count > 0 && rolls[0] == 10;
    public bool IsSpare => rolls.Count > 1 && rolls[0] < 10 && rolls[0] + rolls[1] == 10;

    internal void AddRoll(int pins)
    {
        rolls.Add(pins);
    }

    internal void Clear()
    {
        rolls.Clear();
    }
}
