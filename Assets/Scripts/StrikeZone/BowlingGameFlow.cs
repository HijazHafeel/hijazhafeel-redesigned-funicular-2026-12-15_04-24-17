using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class BowlingGameFlow : MonoBehaviour
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        Complete
    }

    [SerializeField] BowlingBallManager ballManager;
    [SerializeField] PinResetManager pins;
    [SerializeField] DesktopBowlingController player;
    [SerializeField] BowlingUI ui;
    [SerializeField] BowlingAudioManager audioManager;
    [SerializeField] InputActionAsset actionsAsset;
    [SerializeField, Min(0f)] float postRollDisplayDelay = 0.7f;
    [SerializeField, Min(0f)] float maximumPinSettleWait = 10f;

    Coroutine resolveRoutine;
    int roundNumber = 1;
    int roundPinfall;
    int totalPinfall;

    public GameState State { get; private set; } = GameState.Title;
    public bool CanControl => State == GameState.Playing;
    public int RoundNumber => roundNumber;
    public int RoundPinfall => roundPinfall;
    public int TotalPinfall => totalPinfall;
    public int BallsRemaining => ballManager != null ? ballManager.BallsRemaining : 0;

    void Start()
    {
        if (ballManager == null || pins == null || player == null || ui == null)
        {
            Debug.LogError("BowlingGameFlow requires a ball manager, pin manager, player, and UI.", this);
            enabled = false;
            return;
        }

        if (ballManager.Balls == null || ballManager.Balls.Length != 3 || pins.PinCount != 8)
        {
            Debug.LogError("BowlingGameFlow requires exactly three balls and eight pins.", this);
            enabled = false;
            return;
        }

        foreach (BowlingBall ball in ballManager.Balls)
        {
            if (ball == null)
            {
                Debug.LogError("BowlingBallManager has a missing ball reference.", ballManager);
                enabled = false;
                return;
            }

            ball.Settled += OnBallSettled;
        }

        ballManager.InventoryChanged += RefreshUI;
        ui.Initialize(actionsAsset, this);
        player.Configure(actionsAsset, Camera.main != null ? Camera.main.transform : null,
            ballManager, this, ui);
        player.SetControlsEnabled(false);
        pins.ResetAllPins();
        ballManager.ResetForNewRound();
        SetState(GameState.Title);
    }

    void OnDestroy()
    {
        if (ballManager != null)
        {
            ballManager.InventoryChanged -= RefreshUI;
            if (ballManager.Balls != null)
                foreach (BowlingBall ball in ballManager.Balls)
                    if (ball != null)
                        ball.Settled -= OnBallSettled;
        }
        Time.timeScale = 1f;
    }

    public void StartGame()
    {
        if (State != GameState.Title && State != GameState.Paused)
            return;

        if (State == GameState.Title)
            ResetSession();

        Time.timeScale = 1f;
        SetState(GameState.Playing);
        player.SetControlsEnabled(true);
    }

    public void TogglePause()
    {
        if (State == GameState.Playing)
        {
            SetState(GameState.Paused);
            Time.timeScale = 0f;
            player.SetControlsEnabled(false);
        }
        else if (State == GameState.Paused)
        {
            StartGame();
        }
    }

    public void RestartGame()
    {
        StopResolveRoutine();
        Time.timeScale = 1f;
        ResetSession();
        SetState(GameState.Playing);
        player.SetControlsEnabled(true);
    }

    public void ReturnToTitle()
    {
        StopResolveRoutine();
        Time.timeScale = 1f;
        ResetSession();
        player.SetControlsEnabled(false);
        SetState(GameState.Title);
    }

    void ResetSession()
    {
        roundNumber = 1;
        roundPinfall = 0;
        totalPinfall = 0;
        pins.ResetAllPins();
        ballManager.ResetForNewRound();
        player.ResetAim();
        ui.ResetScoreboard();
        RefreshUI();
    }

    void OnBallSettled(BowlingBall settledBall)
    {
        if (State == GameState.Playing && resolveRoutine == null &&
            ballManager.InFlightBall == settledBall)
        {
            player.SetControlsEnabled(false);
            resolveRoutine = StartCoroutine(ResolveRoll(settledBall));
        }
    }

    IEnumerator ResolveRoll(BowlingBall settledBall)
    {
        if (postRollDisplayDelay > 0f)
            yield return new WaitForSeconds(postRollDisplayDelay);
        yield return new WaitUntil(() => State == GameState.Playing);
        float settleWaited = 0f;
        while (!pins.AreAllPinsSettled && settleWaited < maximumPinSettleWait)
        {
            yield return new WaitForFixedUpdate();
            settleWaited += Time.fixedDeltaTime;
        }
        if (State != GameState.Playing || ballManager.InFlightBall != settledBall)
        {
            resolveRoutine = null;
            yield break;
        }
        if (!pins.AreAllPinsSettled)
        {
            StringBuilder details = new StringBuilder();
            foreach (BowlingPin pin in pins.Pins)
            {
                if (pin == null || !pin.gameObject.activeSelf || pin.IsSettled)
                    continue;
                details.Append(pin.name).Append(" at ").Append(pin.transform.position)
                    .Append(" velocity ").Append(pin.GetComponent<Rigidbody>().linearVelocity)
                    .Append(" angular ").Append(pin.GetComponent<Rigidbody>().angularVelocity).Append("; ");
            }
            Debug.LogWarning("Some pins did not settle within " + maximumPinSettleWait +
                             " seconds; scoring only pins that physically fell. " + details, this);
        }

        int fallen = pins.FallenPinCount;
        roundPinfall += fallen;
        totalPinfall += fallen;
        pins.HideFallenPins();
        ui.ShowRollResult(ballManager.BallsUsed, fallen, roundPinfall);
        ballManager.FinishThrow(settledBall);
        player.ResetAim();
        RefreshUI();

        if (pins.StandingPinCount == 0)
        {
            CompleteGame(true);
            resolveRoutine = null;
            yield break;
        }

        if (ballManager.BallsRemaining == 0)
        {
            CompleteGame(false);
            resolveRoutine = null;
            yield break;
        }

        player.SetControlsEnabled(true);
        resolveRoutine = null;
        RefreshUI();
    }

    void CompleteGame(bool clearedRack)
    {
        player.SetControlsEnabled(false);
        ui.ShowGameResult(clearedRack, totalPinfall, ballManager.BallsUsed, pins.StandingPinCount);
        SetState(GameState.Complete);
    }

    void StopResolveRoutine()
    {
        if (resolveRoutine == null)
            return;

        StopCoroutine(resolveRoutine);
        resolveRoutine = null;
    }

    void SetState(GameState state)
    {
        State = state;
        ui.SetState(state);
        RefreshUI();
    }

    void RefreshUI()
    {
        if (ui != null && ballManager != null && pins != null)
            ui.UpdateRoundStatus(roundNumber, ballManager.BallsRemaining, roundPinfall,
                pins.StandingPinCount, totalPinfall);
    }
}
