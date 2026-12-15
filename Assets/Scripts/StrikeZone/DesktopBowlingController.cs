using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class DesktopBowlingController : MonoBehaviour
{
    [SerializeField] InputActionAsset actionsAsset;
    [SerializeField] Transform view;
    [SerializeField] Transform ballHoldingPoint;
    [SerializeField] BowlingBallManager ballManager;
    [SerializeField] BowlingGameFlow gameFlow;
    [SerializeField] float moveSpeed = 4.2f;
    [SerializeField] float mouseSensitivity = 0.075f;
    [SerializeField] float pitchLimit = 78f;
    [SerializeField] float interactionRange = 2.4f;
    [SerializeField] float approachMinX = -0.45f;
    [SerializeField] float approachMaxX = 0.45f;
    [SerializeField] float approachMinZ = -10.5f;
    [SerializeField] float approachMaxZ = -0.65f;
    [SerializeField] float maximumAimOffset = 0.45f;
    [SerializeField] float powerSensitivity = 0.12f;
    [SerializeField] float initialThrowPower = 30f;
    [SerializeField] float minimumThrowPower = 9f;
    [SerializeField] float maximumThrowPower = 58f;
    [SerializeField, Min(4)] int aimGuideMarkerCount = 14;

    CharacterController characterController;
    InputActionMap playerMap;
    InputAction moveAction;
    InputAction lookAction;
    InputAction interactAction;
    InputAction attackAction;
    float pitch;
    float verticalVelocity;
    float aimOffset;
    float throwPower;
    bool controlsEnabled;
    BowlingUI gameUI;
    GameObject handVisual;
    Material handSkinMaterial;
    Material handSleeveMaterial;
    Material aimGuideMaterial;
    Transform[] aimGuideMarkers;

    public float AimOffset => aimOffset;
    public float ThrowPower => throwPower;
    public float MinimumThrowPower => minimumThrowPower;
    public float MaximumThrowPower => maximumThrowPower;
    public float MaximumAimOffset => maximumAimOffset;
    public float InteractionRange => interactionRange;
    public bool ControlsEnabled => controlsEnabled;
    internal Transform BallHoldingPoint => ballHoldingPoint;
    internal Transform View => view;
    internal bool IsAimGuideVisible => aimGuideMarkers != null && aimGuideMarkers.Length > 0 &&
                                       aimGuideMarkers[0].gameObject.activeSelf;
    internal Vector3 FirstAimGuideMarkerPosition =>
        IsAimGuideVisible ? aimGuideMarkers[0].position : Vector3.zero;

    void Awake()
    {
        characterController = GetComponent<CharacterController>();
        throwPower = initialThrowPower;
    }

    void OnEnable()
    {
        if (actionsAsset == null)
            return;

        BindActions();
    }

    void BindActions()
    {
        playerMap = actionsAsset.FindActionMap("Player", false);
        if (playerMap == null)
        {
            Debug.LogError("The assigned input asset does not contain a Player action map.", this);
            return;
        }

        moveAction = playerMap.FindAction("Move", false);
        lookAction = playerMap.FindAction("Look", false);
        interactAction = playerMap.FindAction("Interact", false);
        attackAction = playerMap.FindAction("Attack", false);
        if (moveAction == null || lookAction == null || interactAction == null || attackAction == null)
        {
            Debug.LogError("Player input must define Move, Look, Interact, and Attack actions.", this);
            return;
        }

        playerMap.Enable();
    }

    void OnDisable()
    {
        if (playerMap != null)
            playerMap.Disable();
    }

    void Update()
    {
        if (gameFlow == null)
            return;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
                gameFlow.TogglePause();
            if (Keyboard.current.rKey.wasPressedThisFrame && gameFlow.CanControl)
                gameFlow.RestartGame();
        }

        if (!controlsEnabled || !gameFlow.CanControl || playerMap == null || !playerMap.enabled)
            return;

        Vector2 look = lookAction.ReadValue<Vector2>();
        UpdateLook(look);
        UpdateMovement(moveAction.ReadValue<Vector2>());
        UpdateBallActions(look);
    }

    void OnDestroy()
    {
        if (handSkinMaterial != null)
            Destroy(handSkinMaterial);
        if (handSleeveMaterial != null)
            Destroy(handSleeveMaterial);
        if (aimGuideMaterial != null)
            Destroy(aimGuideMaterial);
    }

    public void Configure(InputActionAsset input, Transform cameraTransform, BowlingBallManager bowlingBallManager,
        BowlingGameFlow flow, BowlingUI ui)
    {
        actionsAsset = input;
        view = cameraTransform;
        ballManager = bowlingBallManager;
        gameFlow = flow;
        gameUI = ui;
        if (isActiveAndEnabled)
            BindActions();
        CreateHoldingPoint();
        CreateHandVisual();
        CreateAimGuide();
    }

    public void SetControlsEnabled(bool enabled)
    {
        controlsEnabled = enabled;
        if (enabled)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void ResetAim()
    {
        throwPower = initialThrowPower;
        UpdateAimOffsetFromHeading();
    }

    void CreateHoldingPoint()
    {
        Transform handAnchor = view != null ? view : transform;
        if (ballHoldingPoint == null)
        {
            GameObject holdingPoint = new GameObject("Ball_Holding_Point");
            ballHoldingPoint = holdingPoint.transform;
        }

        if (ballHoldingPoint.parent != handAnchor)
            ballHoldingPoint.SetParent(handAnchor, false);
        ballHoldingPoint.localPosition = view != null
            ? new Vector3(0.32f, -0.29f, 0.82f)
            : new Vector3(0.32f, 1.25f, 0.82f);
        ballHoldingPoint.localRotation = Quaternion.identity;
    }

    internal void UpdateLook(Vector2 delta)
    {
        transform.Rotate(Vector3.up, delta.x * mouseSensitivity, Space.World);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -pitchLimit, pitchLimit);
        if (view != null)
            view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        UpdateAimOffsetFromHeading();
        BowlingBall ball = ballManager != null ? ballManager.AvailableBall : null;
        if (ball != null && ball.IsHeld)
            UpdateAimGuide(ball);
    }

    void UpdateMovement(Vector2 input)
    {
        Vector3 horizontal = transform.right * input.x + transform.forward * input.y;
        if (horizontal.sqrMagnitude > 1f)
            horizontal.Normalize();

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += Physics.gravity.y * Time.deltaTime;
        Vector3 movement = horizontal * moveSpeed + Vector3.up * verticalVelocity;
        characterController.Move(movement * Time.deltaTime);
        ConstrainToApproach();
    }

    void UpdateBallActions(Vector2 look)
    {
        BowlingBall ball = ballManager != null ? ballManager.AvailableBall : null;
        bool ballInPickupRange = ball != null &&
                                 Vector3.Distance(transform.position, ball.transform.position) <= interactionRange;
        if (interactAction.WasPressedThisFrame())
        {
            if (ball != null && ball.IsHeld)
            {
                ballManager.DropHeldBall();
            }
            else if (ballInPickupRange)
            {
                if (ballManager.TryPickup(ballHoldingPoint))
                    ResetAim();
            }
        }

        if (ball == null || !ball.IsHeld)
        {
            SetHandVisible(false);
            SetAimGuideVisible(false);
            gameUI?.SetAimAndPower(aimOffset, throwPower, minimumThrowPower, maximumThrowPower,
                maximumAimOffset, false, ballInPickupRange, ballManager != null && ballManager.InFlightBall != null);
            return;
        }

        SetHandVisible(true);
        SetAimGuideVisible(true);
        UpdateAimGuide(ball);
        UpdateAimOffsetFromHeading();
        throwPower = Mathf.Clamp(throwPower + Mathf.Max(0f, look.y) * powerSensitivity,
            minimumThrowPower, maximumThrowPower);
        gameUI?.SetAimAndPower(aimOffset, throwPower, minimumThrowPower, maximumThrowPower,
            maximumAimOffset, true, true, false);

        if (attackAction.WasPressedThisFrame())
        {
            Vector3 direction = GetAimDirection();
            if (ballManager.TryThrow(direction, throwPower))
            {
                SetHandVisible(false);
                ResetAim();
            }
        }
    }

    void CreateHandVisual()
    {
        if (handVisual != null || ballHoldingPoint == null)
            return;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogWarning("No compatible shader was found for the bowling hand model.", this);
            return;
        }

        handSkinMaterial = new Material(shader)
        {
            name = "Bowling Hand Skin (Runtime)",
            color = new Color(0.72f, 0.48f, 0.34f)
        };
        handSleeveMaterial = new Material(shader)
        {
            name = "Bowling Hand Sleeve (Runtime)",
            color = new Color(0.045f, 0.17f, 0.22f)
        };

        handVisual = new GameObject("Bowling_Hand_Viewmodel");
        handVisual.transform.SetParent(ballHoldingPoint, false);
        CreateHandPart(PrimitiveType.Capsule, "Forearm", new Vector3(-0.2f, -0.13f, -0.2f),
            new Vector3(0.11f, 0.23f, 0.11f), Quaternion.Euler(68f, 0f, -17f), handSleeveMaterial);
        CreateHandPart(PrimitiveType.Sphere, "Palm", new Vector3(-0.11f, -0.015f, -0.025f),
            new Vector3(0.15f, 0.105f, 0.105f), Quaternion.identity, handSkinMaterial);
        for (int finger = 0; finger < 4; finger++)
        {
            float x = -0.17f + finger * 0.038f;
            CreateHandPart(PrimitiveType.Capsule, "Finger_" + (finger + 1),
                new Vector3(x, 0.055f, 0.025f), new Vector3(0.027f, 0.047f, 0.027f),
                Quaternion.Euler(14f, 0f, -8f + finger * 4f), handSkinMaterial);
        }
        CreateHandPart(PrimitiveType.Capsule, "Thumb", new Vector3(0.005f, -0.005f, 0.015f),
            new Vector3(0.032f, 0.06f, 0.032f), Quaternion.Euler(8f, 0f, -48f), handSkinMaterial);
        handVisual.SetActive(false);
    }

    void CreateHandPart(PrimitiveType primitiveType, string name, Vector3 position, Vector3 scale,
        Quaternion rotation, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(primitiveType);
        part.name = name;
        part.transform.SetParent(handVisual.transform, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.transform.localRotation = rotation;
        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
            Destroy(partCollider);
        MeshRenderer partRenderer = part.GetComponent<MeshRenderer>();
        partRenderer.sharedMaterial = material;
        partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        partRenderer.receiveShadows = false;
    }

    void SetHandVisible(bool visible)
    {
        if (handVisual != null && handVisual.activeSelf != visible)
            handVisual.SetActive(visible);
    }

    void CreateAimGuide()
    {
        if (aimGuideMarkers != null || transform.parent == null)
            return;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader == null)
            return;

        aimGuideMaterial = new Material(shader)
        {
            name = "Bowling Aim Guide (Runtime)",
            color = new Color(0.18f, 0.94f, 0.78f, 0.78f)
        };
        GameObject guideRoot = new GameObject("Throw_Aim_Guideline");
        guideRoot.transform.SetParent(transform.parent, false);
        aimGuideMarkers = new Transform[Mathf.Max(4, aimGuideMarkerCount)];
        for (int index = 0; index < aimGuideMarkers.Length; index++)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Aim_Guide_Marker_" + (index + 1).ToString("00");
            marker.transform.SetParent(guideRoot.transform, false);
            marker.transform.localScale = new Vector3(0.055f, 0.008f, 0.22f);
            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null)
                Destroy(markerCollider);
            MeshRenderer renderer = marker.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = aimGuideMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            aimGuideMarkers[index] = marker.transform;
        }
        SetAimGuideVisible(false);
    }

    void UpdateAimGuide(BowlingBall ball)
    {
        if (ball == null || aimGuideMarkers == null || transform.parent == null)
            return;

        Transform lane = transform.parent;
        Vector3 heading = Vector3.ProjectOnPlane(transform.forward, lane.up).normalized;
        float forward = Vector3.Dot(heading, lane.forward);
        if (forward <= 0.05f)
        {
            SetAimGuideVisible(false);
            return;
        }

        Vector3 launchPoint = lane.InverseTransformPoint(ball.transform.position);
        float distanceToPinDeck = (16.75f - launchPoint.z) / forward;
        if (distanceToPinDeck <= 0f)
        {
            SetAimGuideVisible(false);
            return;
        }

        distanceToPinDeck = Mathf.Min(distanceToPinDeck, 30f);
        Vector3 localDirection = lane.InverseTransformDirection(heading).normalized;
        for (int index = 0; index < aimGuideMarkers.Length; index++)
        {
            float distance = distanceToPinDeck * (index + 1f) / (aimGuideMarkers.Length + 1f);
            Vector3 markerPosition = launchPoint + localDirection * distance;
            markerPosition.y = 0.048f;
            Transform marker = aimGuideMarkers[index];
            marker.position = lane.TransformPoint(markerPosition);
            marker.rotation = Quaternion.LookRotation(heading, lane.up);
        }
    }

    void SetAimGuideVisible(bool visible)
    {
        if (aimGuideMarkers == null)
            return;

        foreach (Transform marker in aimGuideMarkers)
            if (marker != null && marker.gameObject.activeSelf != visible)
                marker.gameObject.SetActive(visible);
    }

    internal Vector3 GetAimDirection()
    {
        Vector3 horizontalDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        return horizontalDirection.sqrMagnitude > 0.0001f ? horizontalDirection.normalized : transform.forward;
    }

    void UpdateAimOffsetFromHeading()
    {
        Transform lane = transform.parent;
        if (lane == null)
        {
            aimOffset = 0f;
            return;
        }

        Vector3 heading = Vector3.ProjectOnPlane(transform.forward, lane.up).normalized;
        float forward = Vector3.Dot(heading, lane.forward);
        float lateral = Vector3.Dot(heading, lane.right);
        aimOffset = forward > 0.01f
            ? Mathf.Clamp(lateral / forward * 17.1f, -10f, 10f)
            : Mathf.Sign(lateral) * 10f;
    }

    internal void ConstrainToApproach()
    {
        if (characterController == null || transform.parent == null)
            return;

        Transform lane = transform.parent;
        Vector3 localPosition = lane.InverseTransformPoint(transform.position);
        Vector3 clampedPosition = new Vector3(
            Mathf.Clamp(localPosition.x, approachMinX, approachMaxX),
            localPosition.y,
            Mathf.Clamp(localPosition.z, approachMinZ, approachMaxZ));
        if (clampedPosition.x == localPosition.x && clampedPosition.z == localPosition.z)
            return;

        Vector3 correction = lane.TransformPoint(clampedPosition) - transform.position;
        characterController.Move(correction);
    }

    internal bool IsWithinBowlingApproach
    {
        get
        {
            if (transform.parent == null)
                return false;

            Vector3 position = transform.parent.InverseTransformPoint(transform.position);
            return position.x >= approachMinX - 0.01f && position.x <= approachMaxX + 0.01f &&
                   position.z >= approachMinZ - 0.01f && position.z <= approachMaxZ + 0.01f;
        }
    }

    internal bool IsHandVisible => handVisual != null && handVisual.activeSelf;
}
