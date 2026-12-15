using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StrikeZoneBowlingPhysicsTestRunner
{
    sealed class BodySnapshot
    {
        readonly Rigidbody body;
        readonly Transform parent;
        readonly Vector3 localPosition;
        readonly Quaternion localRotation;
        readonly Vector3 linearVelocity;
        readonly Vector3 angularVelocity;
        readonly bool active;
        readonly bool isKinematic;
        readonly bool useGravity;

        public BodySnapshot(Rigidbody rigidbody)
        {
            body = rigidbody;
            parent = rigidbody.transform.parent;
            localPosition = rigidbody.transform.localPosition;
            localRotation = rigidbody.transform.localRotation;
            linearVelocity = rigidbody.linearVelocity;
            angularVelocity = rigidbody.angularVelocity;
            active = rigidbody.gameObject.activeSelf;
            isKinematic = rigidbody.isKinematic;
            useGravity = rigidbody.useGravity;
        }

        public void Restore()
        {
            body.isKinematic = true;
            if (body.gameObject.activeSelf != active)
                body.gameObject.SetActive(active);
            body.transform.SetParent(parent, false);
            body.transform.localPosition = localPosition;
            body.transform.localRotation = localRotation;
            body.useGravity = useGravity;
            body.isKinematic = isKinematic;
            if (!isKinematic)
            {
                body.linearVelocity = linearVelocity;
                body.angularVelocity = angularVelocity;
            }
        }
    }

    [MenuItem("Tools/Strike Zone/Run Physics Collision Test")]
    public static void RunPhysicsCollisionTest()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Run the bowling physics test outside Play Mode.");

        Scene scene = SceneManager.GetActiveScene();
        BowlingBallManager ballManager = FindInScene<BowlingBallManager>(scene);
        BowlingPin[] pins = FindAllInScene<BowlingPin>(scene);
        if (ballManager == null || ballManager.Balls == null || ballManager.Balls.Length != 3 ||
            pins.Length != 8)
            throw new InvalidOperationException("Open the generated SampleScene with three balls and eight pins first.");

        BowlingBall ball = ballManager.Balls[0];

        Rigidbody ballBody = ball.GetComponent<Rigidbody>();
        SphereCollider ballCollider = ball.GetComponent<SphereCollider>();
        if (ballBody == null || ballCollider == null)
            throw new InvalidOperationException("The generated bowling ball is missing its physics components.");

        List<BodySnapshot> snapshots = new List<BodySnapshot>(pins.Length + 1);
        foreach (BowlingPin pin in pins)
        {
            Rigidbody pinBody = pin.GetComponent<Rigidbody>();
            if (pinBody == null)
                throw new InvalidOperationException(pin.name + " has no Rigidbody.");
            snapshots.Add(new BodySnapshot(pinBody));
        }
        snapshots.Add(new BodySnapshot(ballBody));

        bool ballColliderEnabled = ballCollider.enabled;
        SimulationMode originalSimulationMode = Physics.simulationMode;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            foreach (BowlingPin pin in pins)
            {
                pin.gameObject.SetActive(true);
                Rigidbody pinBody = pin.GetComponent<Rigidbody>();
                pinBody.isKinematic = false;
                pinBody.useGravity = true;
                pinBody.linearVelocity = Vector3.zero;
                pinBody.angularVelocity = Vector3.zero;
            }

            ball.gameObject.SetActive(true);
            ballCollider.enabled = true;
            ballBody.isKinematic = false;
            ballBody.useGravity = true;
            ballBody.linearVelocity = Vector3.zero;
            ballBody.angularVelocity = Vector3.zero;
            ball.transform.position = new Vector3(0.1f, 0.14f, 4f);
            ballBody.AddForce(Vector3.forward * 58f, ForceMode.Impulse);
            Physics.SyncTransforms();

            const float step = 0.01f;
            for (int i = 0; i < 500; i++)
                Physics.Simulate(step);

            int fallen = 0;
            foreach (BowlingPin pin in pins)
                if (pin.gameObject.activeSelf && pin.HasFallen)
                    fallen++;
            if (fallen == 0)
                throw new InvalidOperationException("The test throw did not knock down any pins.");

            Debug.Log("Strike Zone physics check passed: " + fallen +
                      " of eight pins fell from a Rigidbody throw.");
        }
        finally
        {
            foreach (BodySnapshot snapshot in snapshots)
                snapshot.Restore();
            ballCollider.enabled = ballColliderEnabled;
            Physics.simulationMode = originalSimulationMode;
            Physics.SyncTransforms();
        }
    }

    static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (T component in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include))
            if (component.gameObject.scene == scene)
                return component;
        return null;
    }

    static T[] FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> result = new List<T>();
        foreach (T component in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include))
            if (component.gameObject.scene == scene)
                result.Add(component);
        return result.ToArray();
    }
}
