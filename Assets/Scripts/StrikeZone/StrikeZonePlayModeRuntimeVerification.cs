#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class StrikeZonePlayModeRuntimeVerification : MonoBehaviour
{
    const string k_RequestKey = "StrikeZone.PlayModeVerificationRequested";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CreateRunner()
    {
        if (!EditorPrefs.GetBool(k_RequestKey))
            return;

        GameObject runner = new GameObject("StrikeZone_PlayMode_Verification");
        DontDestroyOnLoad(runner);
        runner.AddComponent<StrikeZonePlayModeRuntimeVerification>();
    }

    IEnumerator Start()
    {
        yield return null;

        BowlingGameFlow gameFlow = Object.FindAnyObjectByType<BowlingGameFlow>();
        BowlingBallManager ballManager = Object.FindAnyObjectByType<BowlingBallManager>();
        PinResetManager pinManager = Object.FindAnyObjectByType<PinResetManager>();
        BowlingUI gameUI = Object.FindAnyObjectByType<BowlingUI>();
        BowlingPin[] pins = Object.FindObjectsByType<BowlingPin>(FindObjectsInactive.Include);
        BowlingBall[] sceneBalls = Object.FindObjectsByType<BowlingBall>(FindObjectsInactive.Include);

        if (gameFlow == null || ballManager == null || pinManager == null || gameUI == null ||
            ballManager.Balls == null || ballManager.Balls.Length != 3 ||
            pinManager.PinCount != 8 || pins.Length != 8 || sceneBalls.Length != 3)
        {
            Finish(false, "Play Mode must contain one game flow, three balls, and eight pins.");
            yield break;
        }

        BowlingBall[] balls = ballManager.Balls;
        foreach (BowlingPin pin in pins)
        {
            CapsuleCollider collider = pin.GetComponent<CapsuleCollider>();
            Rigidbody body = pin.GetComponent<Rigidbody>();
            if (collider == null || !collider.enabled || body == null || body.isKinematic)
            {
                Finish(false, pin.name + " does not have an active collider and dynamic Rigidbody.");
                yield break;
            }
        }

        Vector3[] startingBallPositions = new Vector3[balls.Length];
        Vector3[] startingPinPositions = new Vector3[pins.Length];
        Quaternion[] startingPinRotations = new Quaternion[pins.Length];
        for (int index = 0; index < balls.Length; index++)
        {
            BowlingBall ball = balls[index];
            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (ball.GetComponent<SphereCollider>() == null || body == null)
            {
                Finish(false, ball.name + " does not have a SphereCollider and Rigidbody.");
                yield break;
            }

            startingBallPositions[index] = ball.transform.position;
            if (ball.State != BowlingBall.BallState.Ready || !body.isKinematic ||
                body.linearVelocity.sqrMagnitude > 0.000001f ||
                body.angularVelocity.sqrMagnitude > 0.000001f)
            {
                Finish(false, ball.name + " did not start stationary in the ready state.");
                yield break;
            }
        }

        for (int index = 0; index < pins.Length; index++)
        {
            BowlingPin pin = pins[index];
            Renderer[] renderers = pin.GetComponentsInChildren<Renderer>(true);
            bool hasVisiblePart = false;
            foreach (Renderer pinRenderer in renderers)
                hasVisiblePart |= pinRenderer.enabled && pinRenderer.gameObject.activeInHierarchy;
            if (!hasVisiblePart)
            {
                Finish(false, pin.name + " has no enabled visible mesh.");
                yield break;
            }

            startingPinPositions[index] = pin.transform.position;
            startingPinRotations[index] = pin.transform.rotation;
        }

        float idleDeadline = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < idleDeadline)
            yield return null;

        if (ballManager.BallsRemaining != 3 || ballManager.BallsUsed != 0 ||
            ballManager.InFlightBall != null)
        {
            Finish(false, "The ball inventory changed during the 10-second idle period.");
            yield break;
        }

        for (int index = 0; index < pins.Length; index++)
        {
            BowlingPin pin = pins[index];
            if (!pin.gameObject.activeInHierarchy || pin.HasFallen ||
                Vector3.Distance(pin.transform.position, startingPinPositions[index]) > 0.03f ||
                Quaternion.Angle(pin.transform.rotation, startingPinRotations[index]) > 5f)
            {
                Finish(false, pin.name + " did not remain visible and upright in its starting position.");
                yield break;
            }
        }

        if (ballManager.TryThrow(Vector3.forward, 58f))
        {
            Finish(false, "A ball launched without first being picked up.");
            yield break;
        }

        for (int index = 0; index < balls.Length; index++)
        {
            BowlingBall ball = balls[index];
            Rigidbody body = ball.Body;
            if (ball.State != BowlingBall.BallState.Ready || !body.isKinematic ||
                body.linearVelocity.sqrMagnitude > 0.000001f ||
                body.angularVelocity.sqrMagnitude > 0.000001f ||
                Vector3.Distance(ball.transform.position, startingBallPositions[index]) > 0.001f)
            {
                Finish(false, ball.name + " moved or gained velocity during the 10-second idle period.");
                yield break;
            }
        }

        DesktopBowlingController player = Object.FindAnyObjectByType<DesktopBowlingController>();
        Transform holdingPoint = player != null ? player.BallHoldingPoint : null;
        if (holdingPoint == null)
        {
            Finish(false, "The desktop player holding point was not initialized.");
            yield break;
        }

        Transform lane = player.transform.parent;
        Quaternion originalPlayerRotation = player.transform.rotation;
        player.transform.rotation = lane.rotation * Quaternion.Euler(0f, -8f, 0f);
        Vector3 leftAim = player.GetAimDirection();
        player.transform.rotation = lane.rotation;
        Vector3 centerAim = player.GetAimDirection();
        player.transform.rotation = lane.rotation * Quaternion.Euler(0f, 8f, 0f);
        Vector3 rightAim = player.GetAimDirection();
        float leftness = Vector3.Dot(leftAim, lane.right);
        float centeredness = Vector3.Dot(centerAim, lane.right);
        float rightness = Vector3.Dot(rightAim, lane.right);
        if (Vector3.Dot(centerAim, lane.forward) <= 0f ||
            !(leftness < centeredness && centeredness < rightness))
        {
            Finish(false, "Player heading must steer throws left, center, and right along the lane.");
            yield break;
        }
        player.transform.rotation = originalPlayerRotation;

        Vector3 originalPlayerPosition = player.transform.position;
        Vector3 playerLocalPosition = lane.InverseTransformPoint(originalPlayerPosition);
        player.transform.position = lane.TransformPoint(new Vector3(0f, playerLocalPosition.y, 1f));
        player.ConstrainToApproach();
        if (!player.IsWithinBowlingApproach)
        {
            Finish(false, "The player could move beyond the foul line and into the pin area.");
            yield break;
        }
        player.transform.position = originalPlayerPosition;

        if (gameFlow.State == BowlingGameFlow.GameState.Title)
            gameFlow.StartGame();
        if (gameFlow.State != BowlingGameFlow.GameState.Playing)
        {
            Finish(false, "The game did not enter its playing state.");
            yield break;
        }
        if (gameUI.OverheadScoreboardText == null ||
            !gameUI.OverheadScoreboardText.text.Contains("BALLS 3/3") ||
            !gameUI.OverheadScoreboardText.text.Contains("PINS 8/8"))
        {
            Finish(false, "The LED scoreboard did not show the starting ball and pin counts.");
            yield break;
        }

        for (int ballNumber = 1; ballNumber <= 3 && gameFlow.State == BowlingGameFlow.GameState.Playing; ballNumber++)
        {
            BowlingBall availableBall = ballManager.AvailableBall;
            if (availableBall == null || !ballManager.TryPickup(holdingPoint))
            {
                Finish(false, "Ball " + ballNumber + " was not available to pick up.");
                yield break;
            }

            if (ballNumber == 1)
            {
                yield return null;
                if (!player.IsHandVisible || !player.IsAimGuideVisible ||
                    lane.GetComponentInChildren<LineRenderer>(true) != null)
                {
                    Finish(false, "The held ball must show the hand model and dotted lane guide, not a trajectory laser.");
                    yield break;
                }

                Quaternion rotationBeforeLook = player.transform.rotation;
                Vector3 headingBeforeLook = player.GetAimDirection();
                Vector3 cameraForwardBeforeLook = player.View.forward;
                Vector3 ballPositionBeforeLook = availableBall.transform.position;
                Vector3 guidePositionBeforeLook = player.FirstAimGuideMarkerPosition;
                player.UpdateLook(new Vector2(30f, 0f));
                if (Quaternion.Angle(rotationBeforeLook, player.transform.rotation) < 1f ||
                    Vector3.Angle(headingBeforeLook, player.GetAimDirection()) < 1f ||
                    Vector3.Angle(cameraForwardBeforeLook, player.View.forward) < 1f ||
                    Vector3.Distance(ballPositionBeforeLook, availableBall.transform.position) < 0.01f ||
                    Vector3.Distance(guidePositionBeforeLook, player.FirstAimGuideMarkerPosition) < 0.01f ||
                    availableBall.transform.parent != holdingPoint)
                {
                    Finish(false, "Mouse look must turn the player, camera, held ball, and dotted aim guide together.");
                    yield break;
                }
                player.transform.rotation = rotationBeforeLook;
            }

            if (!AimAtFrontmostStandingPin(player, pins, lane, holdingPoint.position))
            {
                Finish(false, "The strike test could not aim at the remaining rack.");
                yield break;
            }

            Vector3 throwDirection = player.GetAimDirection();
            if (!ballManager.TryThrow(throwDirection, 58f) ||
                ballManager.BallsRemaining != 3 - ballNumber ||
                !gameUI.OverheadScoreboardText.text.Contains("BALLS " + (3 - ballNumber) + "/3"))
            {
                Finish(false, "Ball " + ballNumber + " did not advance the inventory to " + (3 - ballNumber) +
                              " remaining on the player inventory and LED board.");
                yield break;
            }

            for (int unusedIndex = ballNumber; unusedIndex < balls.Length; unusedIndex++)
            {
                BowlingBall unusedBall = balls[unusedIndex];
                Rigidbody unusedBody = unusedBall.Body;
                if (unusedBall.State != BowlingBall.BallState.Ready || !unusedBody.isKinematic ||
                    unusedBody.linearVelocity.sqrMagnitude > 0.000001f ||
                    unusedBody.angularVelocity.sqrMagnitude > 0.000001f ||
                    Vector3.Distance(unusedBall.transform.position, startingBallPositions[unusedIndex]) > 0.001f)
                {
                    Finish(false, unusedBall.name + " moved before being picked up.");
                    yield break;
                }
            }

            float settleDeadline = Time.realtimeSinceStartup + 20f;
            while (ballManager.InFlightBall != null && Time.realtimeSinceStartup < settleDeadline)
                yield return null;

            if (ballManager.InFlightBall != null)
            {
                BowlingBall inFlight = ballManager.InFlightBall;
                Finish(false, "Ball " + ballNumber + " did not resolve within 20 seconds. State: " +
                              inFlight.State + ", position: " + inFlight.transform.position + ".");
                yield break;
            }

            if (pinManager.StandingPinCount == 8 && ballNumber == 1)
                Debug.LogWarning("The first throw did not knock down a pin; the next throws will still be tested.");
        }

        if (gameFlow.State != BowlingGameFlow.GameState.Complete ||
            pinManager.StandingPinCount != 0 || ballManager.BallsUsed > 3)
        {
            StringBuilder remainingPinDetails = new StringBuilder();
            foreach (BowlingPin pin in pins)
                if (pin.gameObject.activeSelf && !pin.HasFallen)
                    remainingPinDetails.Append(pin.name).Append(" at ")
                        .Append(lane.InverseTransformPoint(pin.transform.position)).Append("; ");
            Finish(false, "The strike test must clear all eight pins and end the game; " +
                          pinManager.StandingPinCount + " pins remained after " + ballManager.BallsUsed + " throws. " +
                          remainingPinDetails);
            yield break;
        }
        if (!gameUI.OverheadScoreboardText.text.Contains("PINS 0/8"))
        {
            Finish(false, "The LED scoreboard did not update after clearing the rack.");
            yield break;
        }

        gameFlow.RestartGame();
        gameFlow.StartGame();
        if (gameFlow.State != BowlingGameFlow.GameState.Playing)
        {
            Finish(false, "The game could not restart for the three-miss test.");
            yield break;
        }

        for (int ballNumber = 1; ballNumber <= 3; ballNumber++)
        {
            BowlingBall availableBall = ballManager.AvailableBall;
            if (availableBall == null || !ballManager.TryPickup(holdingPoint))
            {
                Finish(false, "The loss-condition test could not pick up ball " + ballNumber + ".");
                yield break;
            }

            if (!ballManager.TryThrow(-lane.forward, 58f) ||
                ballManager.BallsRemaining != 3 - ballNumber ||
                !gameUI.OverheadScoreboardText.text.Contains("BALLS " + (3 - ballNumber) + "/3"))
            {
                Finish(false, "The loss-condition test did not update after throwing ball " + ballNumber + ".");
                yield break;
            }

            float settleDeadline = Time.realtimeSinceStartup + 20f;
            while (ballManager.InFlightBall != null && Time.realtimeSinceStartup < settleDeadline)
                yield return null;

            if (ballManager.InFlightBall != null)
            {
                Finish(false, "The miss throw did not settle before the loss-condition timeout.");
                yield break;
            }
        }

        if (gameFlow.State != BowlingGameFlow.GameState.Complete ||
            ballManager.BallsUsed != 3 || ballManager.BallsRemaining != 0 ||
            pinManager.StandingPinCount != 8 || gameFlow.TotalPinfall != 0 ||
            !gameUI.OverheadScoreboardText.text.Contains("PINS 8/8"))
        {
            Finish(false, "Three missed throws must end the game with the uncleared pins still standing.");
            yield break;
        }

        foreach (BowlingBall returnedBall in ballManager.Balls)
            if (!returnedBall.gameObject.activeSelf || returnedBall.State != BowlingBall.BallState.Ready ||
                !returnedBall.Body.isKinematic)
            {
                Finish(false, "Used balls must return safely to the ball rack after each throw.");
                yield break;
            }

        Finish(true, "mouse-look turned the player, camera, held ball, and dotted lane guide together; the guide " +
                     "matched the throw heading without a trajectory laser; the LED board updated; and both " +
                     "rack-cleared and three-miss games ended correctly.");
    }

    void Finish(bool passed, string message)
    {
        int exitCode = passed ? 0 : 1;
        if (passed)
            Debug.Log("STRIKE_ZONE_PLAYMODE_VERIFICATION_PASSED: " + message);
        else
            Debug.LogError("STRIKE_ZONE_PLAYMODE_VERIFICATION_FAILED: " + message);

        EditorPrefs.DeleteKey(k_RequestKey);
        Destroy(gameObject);
        EditorApplication.isPlaying = false;
        if (Application.isBatchMode)
            EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
    }

    static bool AimAtFrontmostStandingPin(DesktopBowlingController player, BowlingPin[] pins, Transform lane,
        Vector3 launchPosition)
    {
        BowlingPin frontmostPin = null;
        float frontmostZ = float.MaxValue;
        foreach (BowlingPin pin in pins)
        {
            if (pin == null || !pin.gameObject.activeSelf || pin.HasFallen)
                continue;

            float pinZ = lane.InverseTransformPoint(pin.transform.position).z;
            if (pinZ >= frontmostZ)
                continue;

            frontmostPin = pin;
            frontmostZ = pinZ;
        }

        if (frontmostPin == null)
            return false;

        Vector3 targetDirection = Vector3.ProjectOnPlane(
            frontmostPin.transform.position - launchPosition, lane.up);
        if (targetDirection.sqrMagnitude <= 0.0001f)
            return false;

        player.transform.rotation = Quaternion.LookRotation(targetDirection, lane.up);
        return true;
    }
}
#endif
