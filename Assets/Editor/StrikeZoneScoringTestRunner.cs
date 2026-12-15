using System;
using UnityEditor;
using UnityEngine;

public static class StrikeZoneScoringTestRunner
{
    [MenuItem("Tools/Strike Zone/Run Scoring Tests")]
    public static void RunScoringTests()
    {
        TestPerfectGame();
        TestStrikeProvisionalScore();
        TestAllSpares();
        TestOpenFrames();
        TestTenthFrameStrikeBonus();
        TestTenthFrameSpareBonus();
        TestPinLimitValidation();
        Debug.Log("Strike Zone scoring checks passed: perfect game, all spares, open frames, tenth-frame strike/spare bonuses, pin limits.");
    }

    static void TestPerfectGame()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        for (int i = 0; i < 12; i++)
            Record(manager, 10);
        AssertScore("Perfect game", manager, 300);
    }

    static void TestStrikeProvisionalScore()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        Record(manager, 10);
        if (manager.TotalScore != 0 || manager.ProvisionalTotalScore != 10)
            throw new InvalidOperationException("A strike must show 10 provisional pins while bonus rolls are pending.");

        Record(manager, 3);
        if (manager.ProvisionalTotalScore != 13)
            throw new InvalidOperationException("A strike's provisional score must include the next roll.");

        Record(manager, 4);
        if (manager.TotalScore != 24 || manager.ProvisionalTotalScore != 24)
            throw new InvalidOperationException("A strike's official score must include its next two rolls and the next frame.");
    }

    static void TestAllSpares()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        for (int frame = 0; frame < 9; frame++)
        {
            Record(manager, 5);
            Record(manager, 5);
        }
        Record(manager, 5);
        Record(manager, 5);
        Record(manager, 5);
        AssertScore("All spares", manager, 150);
    }

    static void TestOpenFrames()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        for (int frame = 0; frame < 10; frame++)
        {
            Record(manager, 3);
            Record(manager, 4);
        }
        AssertScore("Open frames", manager, 70);
    }

    static void TestTenthFrameStrikeBonus()
    {
        BowlingScoreManager manager = NewWithNineOpenFrames();
        Record(manager, 10);
        Record(manager, 10);
        Record(manager, 10);
        AssertScore("Tenth-frame strike bonus", manager, 30);
    }

    static void TestTenthFrameSpareBonus()
    {
        BowlingScoreManager manager = NewWithNineOpenFrames();
        Record(manager, 7);
        Record(manager, 3);
        Record(manager, 10);
        AssertScore("Tenth-frame spare bonus", manager, 20);
    }

    static void TestPinLimitValidation()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        Record(manager, 7);
        if (manager.TryRecordRoll(4, out _, out _))
            throw new InvalidOperationException("The second roll accepted more pins than remained.");
        Record(manager, 3);
    }

    static BowlingScoreManager NewWithNineOpenFrames()
    {
        BowlingScoreManager manager = new BowlingScoreManager();
        for (int frame = 0; frame < 9; frame++)
        {
            Record(manager, 0);
            Record(manager, 0);
        }
        return manager;
    }

    static void Record(BowlingScoreManager manager, int pins)
    {
        if (!manager.TryRecordRoll(pins, out _, out string error))
            throw new InvalidOperationException("Could not record " + pins + " pins: " + error);
    }

    static void AssertScore(string scenario, BowlingScoreManager manager, int expected)
    {
        if (!manager.IsComplete || manager.TotalScore != expected)
            throw new InvalidOperationException(scenario + " expected " + expected + ", got " + manager.TotalScore + ".");
    }
}
