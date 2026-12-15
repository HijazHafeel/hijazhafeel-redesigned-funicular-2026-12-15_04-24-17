using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class BowlingBallManager : MonoBehaviour
{
    const int k_BallsPerRound = 3;

    [SerializeField] BowlingBall[] balls = new BowlingBall[k_BallsPerRound];

    int ballsUsed;
    BowlingBall inFlightBall;

    public event Action InventoryChanged;

    public BowlingBall[] Balls => balls;
    public BowlingBall AvailableBall =>
        inFlightBall == null && ballsUsed < balls.Length ? balls[ballsUsed] : null;
    public BowlingBall InFlightBall => inFlightBall;
    public int BallsRemaining => Mathf.Max(0, balls.Length - ballsUsed);
    public int BallsUsed => ballsUsed;
    public bool IsRoundComplete => ballsUsed == balls.Length && inFlightBall == null;

    public void SetBalls(BowlingBall[] ballInstances)
    {
        if (ballInstances == null || ballInstances.Length != k_BallsPerRound)
            throw new ArgumentException("A bowling round requires exactly three balls.", nameof(ballInstances));

        HashSet<BowlingBall> uniqueBalls = new HashSet<BowlingBall>();
        foreach (BowlingBall ball in ballInstances)
        {
            if (ball == null || !uniqueBalls.Add(ball))
                throw new ArgumentException("The ball inventory must contain three distinct, non-null balls.",
                    nameof(ballInstances));
        }

        balls = (BowlingBall[])ballInstances.Clone();
        ballsUsed = 0;
        inFlightBall = null;
    }

    public bool TryPickup(Transform holdingPoint)
    {
        BowlingBall ball = AvailableBall;
        return ball != null && ball.TryPickup(holdingPoint);
    }

    public bool DropHeldBall()
    {
        BowlingBall ball = AvailableBall;
        if (ball == null || !ball.IsHeld)
            return false;

        ball.Drop();
        return true;
    }

    public bool TryThrow(Vector3 direction, float impulse)
    {
        BowlingBall ball = AvailableBall;
        if (ball == null || !ball.IsHeld || !ball.Throw(direction, impulse))
            return false;

        inFlightBall = ball;
        ballsUsed++;
        InventoryChanged?.Invoke();
        return true;
    }

    public void FinishThrow(BowlingBall settledBall)
    {
        if (settledBall == null || settledBall != inFlightBall)
            throw new InvalidOperationException("Only the current in-flight ball can finish a throw.");

        settledBall.ResetBall();
        inFlightBall = null;
        InventoryChanged?.Invoke();
    }

    public void ResetForNewRound()
    {
        if (balls == null || balls.Length != k_BallsPerRound)
            throw new InvalidOperationException("A bowling round requires exactly three assigned balls.");

        foreach (BowlingBall ball in balls)
        {
            if (ball == null)
                throw new InvalidOperationException("The bowling ball inventory contains a missing ball.");

            ball.gameObject.SetActive(true);
            ball.ResetBall();
        }

        ballsUsed = 0;
        inFlightBall = null;
        InventoryChanged?.Invoke();
    }
}
