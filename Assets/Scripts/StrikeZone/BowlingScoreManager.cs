using System;
using System.Collections.Generic;

public sealed class BowlingRollResult
{
    public int FrameNumber { get; internal set; }
    public int RollNumber { get; internal set; }
    public int PinsKnockedDown { get; internal set; }
    public bool ResetRack { get; internal set; }
    public bool GameComplete { get; internal set; }
}

public sealed class BowlingScoreManager
{
    const int k_FrameCount = 10;
    readonly BowlingFrame[] frames = new BowlingFrame[k_FrameCount];
    readonly List<int> rollHistory = new List<int>(21);
    int currentFrameIndex;
    bool gameComplete;

    public event Action ScoreChanged;
    public event Action<BowlingRollResult> RollRecorded;

    public int CurrentFrame => Math.Min(currentFrameIndex + 1, k_FrameCount);
    public int CurrentRoll => frames[currentFrameIndex].Rolls.Count + 1;
    public bool IsComplete => gameComplete;
    public int TotalScore
    {
        get
        {
            int total = 0;
            for (int i = 0; i < k_FrameCount; i++)
            {
                if (!TryGetFrameScore(i, out int frameScore))
                    break;
                total += frameScore;
            }
            return total;
        }
    }
    public int ProvisionalTotalScore
    {
        get
        {
            int total = TotalScore;
            int frameStartRoll = 0;
            for (int frameIndex = 0; frameIndex < k_FrameCount; frameIndex++)
            {
                BowlingFrame frame = frames[frameIndex];
                for (int i = 0; i < frame.Rolls.Count; i++)
                    frameStartRoll++;

                if (TryGetFrameScore(frameIndex, out _))
                    continue;

                if (frame.Rolls.Count == 0)
                    return total;

                if (frameIndex == k_FrameCount - 1)
                {
                    for (int i = 0; i < frame.Rolls.Count; i++)
                        total += frame.Rolls[i];
                    return total;
                }

                int firstRollIndex = frameStartRoll - frame.Rolls.Count;
                if (frame.Rolls[0] == 10)
                {
                    int provisionalFrameScore = 10;
                    for (int bonus = 0; bonus < 2; bonus++)
                    {
                        int bonusRollIndex = firstRollIndex + 1 + bonus;
                        if (bonusRollIndex >= rollHistory.Count)
                            break;
                        provisionalFrameScore += rollHistory[bonusRollIndex];
                    }
                    return total + provisionalFrameScore;
                }

                if (frame.Rolls.Count == 1)
                    return total + frame.Rolls[0];

                if (frame.Rolls[0] + frame.Rolls[1] == 10)
                {
                    int nextRollIndex = firstRollIndex + 2;
                    int spareBonus = nextRollIndex < rollHistory.Count ? rollHistory[nextRollIndex] : 0;
                    return total + 10 + spareBonus;
                }

                return total + frame.Rolls[0] + frame.Rolls[1];
            }

            return total;
        }
    }

    public BowlingScoreManager()
    {
        Reset();
    }

    public IReadOnlyList<BowlingFrame> Frames => frames;
    public IReadOnlyList<int> Rolls => rollHistory;

    public bool TryRecordRoll(int pins, out BowlingRollResult result, out string error)
    {
        result = null;
        error = null;

        if (gameComplete)
        {
            error = "The game is complete.";
            return false;
        }
        if (pins < 0 || pins > 10)
        {
            error = "Pins knocked down must be between 0 and 10.";
            return false;
        }

        BowlingFrame frame = frames[currentFrameIndex];
        int rollIndex = frame.Rolls.Count;
        int remaining = GetPinsAvailable(frame, rollIndex);
        if (pins > remaining)
        {
            error = "The roll cannot exceed the number of standing pins.";
            return false;
        }

        int frameNumber = currentFrameIndex + 1;
        frame.AddRoll(pins);
        rollHistory.Add(pins);
        bool resetRack = ShouldResetRack(frame, rollIndex, frameNumber);

        if (frameNumber < k_FrameCount)
        {
            if (rollIndex == 0 && pins == 10 || rollIndex == 1)
                currentFrameIndex++;
        }
        else if (frame.Rolls.Count == 3 || IsTenthFrameOpen(frame))
        {
            gameComplete = true;
        }

        result = new BowlingRollResult
        {
            FrameNumber = frameNumber,
            RollNumber = rollIndex + 1,
            PinsKnockedDown = pins,
            ResetRack = resetRack,
            GameComplete = gameComplete
        };
        ScoreChanged?.Invoke();
        RollRecorded?.Invoke(result);
        return true;
    }

    public bool TryGetFrameScore(int frameIndex, out int score)
    {
        score = 0;
        if (frameIndex < 0 || frameIndex >= k_FrameCount)
            return false;

        int rollIndex = 0;
        for (int frame = 0; frame <= frameIndex; frame++)
        {
            BowlingFrame current = frames[frame];
            if (current.Rolls.Count == 0)
                return false;

            if (frame == k_FrameCount - 1)
            {
                if (!gameComplete)
                    return false;
                score = 0;
                for (int i = 0; i < current.Rolls.Count; i++)
                    score += current.Rolls[i];
                return true;
            }

            int currentFrameScore;
            if (current.IsStrike)
            {
                if (rollHistory.Count < rollIndex + 3)
                    return false;
                currentFrameScore = 10 + rollHistory[rollIndex + 1] + rollHistory[rollIndex + 2];
                rollIndex++;
            }
            else if (current.IsSpare)
            {
                if (rollHistory.Count < rollIndex + 3)
                    return false;
                currentFrameScore = 10 + rollHistory[rollIndex + 2];
                rollIndex += 2;
            }
            else
            {
                if (current.Rolls.Count < 2)
                    return false;
                currentFrameScore = current.Rolls[0] + current.Rolls[1];
                rollIndex += 2;
            }

            if (frame == frameIndex)
            {
                score = currentFrameScore;
                return true;
            }
        }
        return true;
    }

    public int?[] GetCumulativeScores()
    {
        int?[] cumulative = new int?[k_FrameCount];
        int runningTotal = 0;
        for (int frame = 0; frame < k_FrameCount; frame++)
        {
            if (!TryGetFrameScore(frame, out int frameScore))
                break;
            runningTotal += frameScore;
            cumulative[frame] = runningTotal;
        }
        return cumulative;
    }

    public void Reset()
    {
        for (int i = 0; i < k_FrameCount; i++)
            frames[i] = new BowlingFrame();
        rollHistory.Clear();
        currentFrameIndex = 0;
        gameComplete = false;
        ScoreChanged?.Invoke();
    }

    static int GetPinsAvailable(BowlingFrame frame, int rollIndex)
    {
        if (frame.Rolls.Count == 0)
            return 10;
        if (frame.Rolls.Count == 1)
            return rollIndex == 1 && frame.Rolls[0] == 10 ? 10 : 10 - frame.Rolls[0];

        if (frame.Rolls.Count == 2 && frame.Rolls[0] == 10 && frame.Rolls[1] < 10)
            return 10 - frame.Rolls[1];
        return 10;
    }

    static bool ShouldResetRack(BowlingFrame frame, int rollIndex, int frameNumber)
    {
        if (rollIndex == 0 && frame.Rolls[0] == 10)
            return true;
        if (frameNumber < k_FrameCount)
            return rollIndex == 1;
        if (rollIndex == 1 && (frame.Rolls[0] < 10 || frame.Rolls[1] == 10))
            return frame.Rolls[0] + frame.Rolls[1] == 10 || frame.Rolls[1] == 10;
        return rollIndex == 2;
    }

    static bool IsTenthFrameOpen(BowlingFrame frame)
    {
        return frame.Rolls.Count == 2 && frame.Rolls[0] < 10 &&
               frame.Rolls[0] + frame.Rolls[1] < 10;
    }
}
