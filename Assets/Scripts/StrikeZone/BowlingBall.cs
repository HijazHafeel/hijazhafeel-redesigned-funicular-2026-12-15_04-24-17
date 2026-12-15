using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
public sealed class BowlingBall : MonoBehaviour
{
    public enum BallState
    {
        Ready,
        Held,
        Rolling,
        Settled
    }

    [SerializeField] float minimumThrowImpulse = 9f;
    [SerializeField] float maximumThrowImpulse = 58f;
    [SerializeField] float settledSpeed = 0.13f;
    [SerializeField] float settledDuration = 0.8f;

    Rigidbody body;
    SphereCollider ballCollider;
    Transform returnParent;
    Vector3 returnPosition;
    Quaternion returnRotation;
    float settledTimer;
    bool announcedSettled;
    bool reachedPinDeck;

    public event Action<BowlingBall> Settled;
    public event Action<BowlingBall> PinDeckReached;
    public BallState State { get; private set; } = BallState.Ready;
    public bool IsHeld => State == BallState.Held;
    public bool IsRolling => State == BallState.Rolling;
    public bool IsSettled => State == BallState.Settled;
    public bool HasReachedPinDeck => reachedPinDeck;
    public Rigidbody Body => body;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        ballCollider = GetComponent<SphereCollider>();
        returnParent = transform.parent;
        returnPosition = transform.position;
        returnRotation = transform.rotation;
        StopAndMakeReady();
    }

    void FixedUpdate()
    {
        if (State != BallState.Rolling)
            return;

        if (transform.position.y < -1f || Mathf.Abs(transform.position.x) > 2.5f ||
            transform.position.z < -4f || transform.position.z > 24f)
        {
            Settle();
            return;
        }

        BowlingAudioManager.Instance?.SetRolling(body.linearVelocity.sqrMagnitude > 0.04f);
        bool nearlyStopped = body.IsSleeping() ||
                             body.linearVelocity.sqrMagnitude <= settledSpeed * settledSpeed;
        settledTimer = nearlyStopped ? settledTimer + Time.fixedDeltaTime : 0f;
        if (settledTimer < settledDuration || announcedSettled)
            return;

        Settle();
    }

    void Settle()
    {
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.Sleep();
        State = BallState.Settled;
        announcedSettled = true;
        BowlingAudioManager.Instance?.SetRolling(false);
        Settled?.Invoke(this);
    }

    void OnTriggerEnter(Collider other)
    {
        if (State != BallState.Rolling || reachedPinDeck || other.gameObject.name != "Pin_Deck_Trigger")
            return;

        reachedPinDeck = true;
        PinDeckReached?.Invoke(this);
    }

    public void SetReturnPose(Vector3 position, Quaternion rotation)
    {
        returnParent = transform.parent;
        returnPosition = position;
        returnRotation = rotation;
        ResetBall();
    }

    public bool TryPickup(Transform holdingPoint)
    {
        if (State != BallState.Ready && State != BallState.Settled)
            return false;

        body.isKinematic = true;
        transform.SetParent(holdingPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        Physics.SyncTransforms();
        ballCollider.enabled = false;
        State = BallState.Held;
        settledTimer = 0f;
        announcedSettled = false;
        reachedPinDeck = false;
        BowlingAudioManager.Instance?.PlayPickup();
        return true;
    }

    public void Drop()
    {
        if (State != BallState.Held)
            return;

        transform.SetParent(null, true);
        ballCollider.enabled = true;
        Physics.SyncTransforms();
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        State = BallState.Ready;
    }

    public bool Throw(Vector3 direction, float impulse)
    {
        if (State != BallState.Held || body == null || ballCollider == null ||
            direction.sqrMagnitude <= 0.0001f)
            return false;

        transform.SetParent(null, true);
        ballCollider.enabled = true;
        Physics.SyncTransforms();
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();
        direction.Normalize();
        float clampedImpulse = Mathf.Clamp(impulse, minimumThrowImpulse, maximumThrowImpulse);
        body.AddForce(direction * clampedImpulse, ForceMode.Impulse);
        body.AddTorque(Vector3.Cross(Vector3.up, direction) * (clampedImpulse * 0.11f), ForceMode.Impulse);
        State = BallState.Rolling;
        settledTimer = 0f;
        announcedSettled = false;
        reachedPinDeck = false;
        BowlingAudioManager.Instance?.PlayRelease();
        BowlingAudioManager.Instance?.SetRolling(true);
        return true;
    }

    public void ResetBall()
    {
        StopAndMakeReady();
        ballCollider.enabled = true;
        transform.SetParent(returnParent, true);
        transform.SetPositionAndRotation(returnPosition, returnRotation);
        Physics.SyncTransforms();
        State = BallState.Ready;
        settledTimer = 0f;
        announcedSettled = false;
        reachedPinDeck = false;
        BowlingAudioManager.Instance?.SetRolling(false);
    }

    void StopAndMakeReady()
    {
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.Sleep();
        body.isKinematic = true;
        State = BallState.Ready;
    }
}
