using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public sealed class BowlingPin : MonoBehaviour
{
    [SerializeField] float fallenDotThreshold = 0.62f;
    [SerializeField] float settledLinearSpeed = 0.12f;
    [SerializeField] float settledAngularSpeed = 0.18f;
    [SerializeField] float impactSoundCooldown = 0.16f;

    Rigidbody body;
    Vector3 standingPosition;
    Quaternion standingRotation;
    float nextImpactSoundTime;
    bool fallen;

    public bool HasFallen => fallen || IsOutOfBounds ||
        Vector3.Dot(transform.up, Vector3.up) < fallenDotThreshold;
    public bool IsSettled => body == null || body.IsSleeping() || IsOutOfBounds ||
        (body.linearVelocity.sqrMagnitude <= settledLinearSpeed * settledLinearSpeed &&
         body.angularVelocity.sqrMagnitude <= settledAngularSpeed * settledAngularSpeed);

    bool IsOutOfBounds => transform.position.y < -0.5f ||
                          Mathf.Abs(transform.position.x) > 1.5f ||
                          transform.position.z > 24f;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        standingPosition = transform.position;
        standingRotation = transform.rotation;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.relativeVelocity.sqrMagnitude < 0.35f)
            return;

        if (Time.time >= nextImpactSoundTime)
        {
            BowlingAudioManager.Instance?.PlayPinImpact(collision.relativeVelocity.magnitude);
            nextImpactSoundTime = Time.time + impactSoundCooldown;
        }
    }

    public void SetStandingPose(Vector3 position, Quaternion rotation)
    {
        standingPosition = position;
        standingRotation = rotation;
    }

    public void ResetPin()
    {
        if (body == null)
            body = GetComponent<Rigidbody>();

        fallen = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.Sleep();
        body.isKinematic = true;
        transform.SetPositionAndRotation(standingPosition, standingRotation);
        gameObject.SetActive(true);
        body.isKinematic = false;
        body.WakeUp();
    }

    public void HideAfterRoll()
    {
        fallen = HasFallen;
        if (!fallen)
            return;

        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        gameObject.SetActive(false);
    }
}
