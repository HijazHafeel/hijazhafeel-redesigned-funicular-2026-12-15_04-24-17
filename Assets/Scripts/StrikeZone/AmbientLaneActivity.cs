using System.Collections;
using UnityEngine;

public sealed class AmbientLaneActivity : MonoBehaviour
{
    [SerializeField] Transform bowler;
    [SerializeField] Transform bowlingArm;
    [SerializeField] Transform bowlingBall;
    [SerializeField] Transform returnBall;
    [SerializeField] Transform[] pins;

    Vector3[] pinPositions;
    Quaternion[] pinRotations;
    Quaternion armRestRotation;
    Quaternion bowlerRestRotation;
    Vector3 ballRestPosition;
    Quaternion ballRestRotation;
    float nextBallTime;

    public bool IsConfigured => bowler != null && bowlingArm != null &&
                                bowlingBall != null && returnBall != null && pins != null && pins.Length == 10;

    public void Configure(Transform laneBowler, Transform arm, Transform ball, Transform returnBallVisual,
        Transform[] lanePins)
    {
        bowler = laneBowler;
        bowlingArm = arm;
        bowlingBall = ball;
        returnBall = returnBallVisual;
        pins = lanePins;
    }

    void Start()
    {
        if (!IsConfigured)
        {
            Debug.LogError(name + " needs a bowler, bowling ball, return ball, and ten pins.", this);
            enabled = false;
            return;
        }

        pinPositions = new Vector3[pins.Length];
        pinRotations = new Quaternion[pins.Length];
        for (int index = 0; index < pins.Length; index++)
        {
            pinPositions[index] = pins[index].localPosition;
            pinRotations[index] = pins[index].localRotation;
        }
        armRestRotation = bowlingArm.localRotation;
        bowlerRestRotation = bowler.localRotation;
        ballRestPosition = bowlingBall.localPosition;
        ballRestRotation = bowlingBall.localRotation;
        returnBall.gameObject.SetActive(true);
        nextBallTime = Random.Range(1f, 4f);
        StartCoroutine(PlayLane());
    }

    IEnumerator PlayLane()
    {
        while (true)
        {
            yield return new WaitForSeconds(nextBallTime);
            yield return AnimateArm(armRestRotation, armRestRotation * Quaternion.Euler(-35f, 0f, 0f), 0.3f);
            yield return AnimateArm(bowlingArm.localRotation,
                armRestRotation * Quaternion.Euler(48f, 0f, 0f), 0.34f);
            returnBall.gameObject.SetActive(false);
            bowlingBall.SetParent(transform, true);
            bowlingBall.localPosition = new Vector3(0f, 0.12f, -0.5f);
            bowlingBall.localRotation = Quaternion.identity;
            yield return RollBall();
            BowlingAudioManager.Instance?.PlayPinImpact(5f);
            yield return TumblePins();
            yield return new WaitForSeconds(1.6f);
            yield return ResetPins();
            bowlingBall.SetParent(bowler, false);
            bowlingBall.localPosition = ballRestPosition;
            bowlingBall.localRotation = ballRestRotation;
            returnBall.gameObject.SetActive(true);
            yield return AnimateArm(bowlingArm.localRotation, armRestRotation, 0.3f);
            yield return AnimateBowler(bowler.localRotation, bowlerRestRotation, 0.25f);
            nextBallTime = Random.Range(4f, 8f);
        }
    }

    IEnumerator AnimateArm(Quaternion from, Quaternion to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            bowlingArm.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        bowlingArm.localRotation = to;
    }

    IEnumerator AnimateBowler(Quaternion from, Quaternion to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            bowler.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        bowler.localRotation = to;
    }

    IEnumerator RollBall()
    {
        BowlingAudioManager.Instance?.PlayRelease();
        const float duration = 2.1f;
        float elapsed = 0f;
        Vector3 start = bowlingBall.localPosition;
        Vector3 end = new Vector3(0f, 0.12f, 17.8f);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            float z = Mathf.Lerp(start.z, end.z, t);
            bowlingBall.localPosition = new Vector3(Mathf.Sin(t * Mathf.PI * 4f) * 0.012f, 0.12f, z);
            bowlingBall.localRotation = Quaternion.Euler(
                (z - start.z) / 0.105f * Mathf.Rad2Deg, 0f, 0f);
            yield return null;
        }
        bowlingBall.localPosition = end;
    }

    IEnumerator TumblePins()
    {
        Quaternion[] fallenRotations = new Quaternion[pins.Length];
        Vector3[] fallenPositions = new Vector3[pins.Length];
        for (int index = 0; index < pins.Length; index++)
        {
            fallenRotations[index] = Quaternion.Euler(
                Random.Range(63f, 103f),
                Random.Range(0f, 360f),
                Random.Range(-28f, 28f));
            fallenPositions[index] = pinPositions[index] +
                new Vector3(Random.Range(-0.15f, 0.15f), 0f, Random.Range(-0.18f, 0.18f));
        }

        const float duration = 0.7f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            for (int index = 0; index < pins.Length; index++)
            {
                float delayedProgress = Mathf.Clamp01((elapsed - index * 0.035f) / 0.24f);
                float eased = Mathf.SmoothStep(0f, 1f, delayedProgress);
                pins[index].localRotation = Quaternion.Slerp(pinRotations[index], fallenRotations[index], eased);
                pins[index].localPosition = Vector3.Lerp(pinPositions[index], fallenPositions[index], eased);
            }
            yield return null;
        }
    }

    IEnumerator ResetPins()
    {
        const float duration = 0.48f;
        Vector3[] fallenPositions = new Vector3[pins.Length];
        Quaternion[] fallenRotations = new Quaternion[pins.Length];
        for (int index = 0; index < pins.Length; index++)
        {
            fallenPositions[index] = pins[index].localPosition;
            fallenRotations[index] = pins[index].localRotation;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float eased = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            for (int index = 0; index < pins.Length; index++)
            {
                pins[index].localPosition = Vector3.Lerp(fallenPositions[index], pinPositions[index], eased);
                pins[index].localRotation = Quaternion.Slerp(fallenRotations[index], pinRotations[index], eased);
            }
            yield return null;
        }

        for (int index = 0; index < pins.Length; index++)
        {
            pins[index].localPosition = pinPositions[index];
            pins[index].localRotation = pinRotations[index];
        }
    }
}
