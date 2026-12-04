using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class CarDriver : MonoBehaviour
{
    [Serializable]
    public class Wheel
    {
        public WheelCollider collider;
        public Transform mesh;
        public bool steering;
        [NonSerialized] public Quaternion rotationOffset;
        [NonSerialized] public Vector3 pivotOffset;
    }

    [SerializeField] private Wheel[] wheels = new Wheel[0];

    [Header("Driving")]
    [SerializeField, Min(0)] private float motorTorque = 800f;
    [SerializeField, Min(0)] private float brakeTorque = 2500f;
    [SerializeField, Min(1)] private float topSpeedKmh = 100f;
    [SerializeField, Min(1)] private float reverseSpeedKmh = 30f;
    [SerializeField, Range(0, 45)] private float steeringAngle = 28f;
    [SerializeField, Min(0)] private float steeringResponse = 180f;
    [Tooltip("Max lateral acceleration at speed (m/s²). Lower = wider fast turns.")]
    [SerializeField, Min(1)] private float maxCorneringAcceleration = 15f;
    [Tooltip("Above top speed, scale grip with speed up to Max Boost Grip.")]
    [SerializeField] private bool holdTurnRadiusAboveTopSpeed = false;
    [SerializeField] private Vector3 centerOfMass = new Vector3(0, 0.35f, -0.35f);
    [Tooltip("Brake torque per wheel when out of fuel.")]
    [SerializeField, Min(0)] private float engineOffDrag = 300f;
    [Tooltip("Deceleration after the race ends (m/s²).")]
    [SerializeField, Min(0.1f)] private float raceEndDeceleration = 8f;
    [SerializeField] private bool showControls = true;

    [Header("Grip and stability")]
    [SerializeField, Range(0.5f, 2f)] private float tireGrip = 1.2f;
    [Tooltip("Downward acceleration at top speed (m/s²).")]
    [SerializeField, Min(0)] private float downforceAcceleration = 5f;
    [SerializeField, Min(0)] private float yawStability = 2.5f;
    [SerializeField, Range(1f, 3f)] private float maxBoostGrip = 1.6f;
    [Tooltip("Frictionless chassis so cars slide off each other and walls.")]
    [SerializeField] private bool slidingChassisContacts = true;

    [Header("Fuel and throttle")]
    [Tooltip("Power and top speed multiplier by fuel level (0 = empty, 1 = full).")]
    [SerializeField] private AnimationCurve powerByFuel = new AnimationCurve(
        new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 1f));
    [SerializeField, Range(0, 1)] private float sputterBelowFuel = 0.1f;
    [SerializeField, Min(0.1f)] private float throttleRise = 3f;
    [SerializeField, Min(0.1f)] private float throttleFall = 6f;

    [Header("Corner assist (player only)")]
    [SerializeField] private bool cornerAssist = true;
    [Tooltip("Lowest target speed used by automatic corner assist (km/h).")]
    [SerializeField, Min(1)] private float cornerAssistMinimumSpeedKmh = 85f;
    [Tooltip("Turn radius used when the track can't be read (m).")]
    [SerializeField, Min(3)] private float cornerAssistRadius = 14f;
    [SerializeField, Min(0)] private float cornerAssistDecel = 6f;
    [SerializeField, Min(0)] private float cornerAssistDelay = 0.12f;
    [SerializeField, Min(0.01f)] private float cornerAssistRamp = 0.3f;
    [Tooltip("Use the actual bend ahead on the track to decide how much to slow down.")]
    [SerializeField] private bool cornerAssistReadsTrack = true;
    [Tooltip("Scales bend radius down so the assist slows a little early.")]
    [SerializeField, Range(0.5f, 1f)] private float cornerAssistBendMargin = 0.8f;
    [Tooltip("How far ahead (seconds of travel) a bend starts slowing the car.")]
    [SerializeField, Min(0.1f)] private float cornerEntryLookAheadSeconds = 0.8f;
    [Tooltip("Braking at the corner entry (m/s²).")]
    [SerializeField, Min(0)] private float cornerEntryDecel = 12f;

    [Header("Boost in bends")]
    [Tooltip("Share of Max Cornering Acceleration a fuel boost may use in a bend. Lower = boost backs off earlier so the car holds its line.")]
    [SerializeField, Range(0.3f, 1f)] private float boostCornerGrip = 0.7f;

    [Header("High-speed handling")]
    [Tooltip("Player steering speed at top speed, relative to low speed.")]
    [SerializeField, Range(0.2f, 1f)] private float highSpeedSteerRate = 0.85f;
    [Tooltip("How much faster steering returns to centre than it turns in.")]
    [SerializeField, Range(1f, 4f)] private float steerReturnRate = 1.5f;
    [SerializeField, Min(0)] private float antiRollForce = 3500f;
    [SerializeField, Range(0.3f, 1f)] private float rearBrakeShare = 0.7f;
    [Tooltip("Torque fades out over this last fraction of top speed.")]
    [SerializeField, Range(0f, 0.3f)] private float topSpeedTaper = 0.08f;
    [Tooltip("Extra steering angle allowed at speed beyond the no-slip limit.")]
    [SerializeField, Range(1f, 1.6f)] private float steerSlipAllowance = 1.2f;
    [Tooltip("Fraction of sideways sliding removed per second while grounded.")]
    [SerializeField, Min(0)] private float sideSlipDamping = 1.5f;

    [Header("Collisions")]
    [SerializeField] private bool bounceOnContact = true;
    [SerializeField, Range(0f, 1f)] private float carBounce = 0.35f;
    [SerializeField, Range(0f, 1f)] private float wallBounce = 0.2f;
    [Tooltip("Minimum speed (m/s) at which the car is pushed away from what it touches.")]
    [SerializeField, Min(0)] private float minSeparationSpeed = 1.2f;
    [SerializeField, Min(0)] private float maxBounceSpeed = 6f;
    [SerializeField, Min(0.02f)] private float bounceCooldown = 0.35f;

    [Header("Impact feedback")]
    [Tooltip("Impact speed (m/s, along the hit) that gives the full yaw kick and speed loss.")]
    [SerializeField, Min(0.5f)] private float hardImpactSpeed = 9f;
    [Tooltip("Spin given by a hard side/corner hit (deg/s). Glancing scrapes give none.")]
    [SerializeField, Min(0)] private float maxImpactYawKick = 55f;
    [Tooltip("Share of speed lost on a hard hit, so a crash is felt.")]
    [SerializeField, Range(0f, 0.3f)] private float impactSpeedLoss = 0.08f;
    [Tooltip("After a hit, yaw stability is off for this long so the kick shows...")]
    [SerializeField, Min(0)] private float impactWobbleSeconds = 0.25f;
    [Tooltip("...then eases back in over this long, so the car settles instead of snapping straight.")]
    [SerializeField, Min(0.01f)] private float impactRecoverSeconds = 0.45f;

    private static readonly List<CarDriver> all = new List<CarDriver>();
    public static IReadOnlyList<CarDriver> All => all;

    private Rigidbody body;
    private AudioSource engineAudio;
    private AudioSource impactAudio;
    private float nextImpactSoundTime;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private float throttleInput;
    private float throttle;
    private float steering;
    private float currentSteering;
    private float steeringInputSmoothed;
    private bool braking;
    private bool resetRequested;
    private float wheelbase = 2.3f;
    private float[] baseSidewaysStiffness;
    private float[] baseForwardStiffness;
    private PhysicsMaterial chassisMaterial;
    private readonly Dictionary<Collider, PhysicsMaterial> chassisMaterials = new Dictionary<Collider, PhysicsMaterial>();
    private readonly Dictionary<Collider, bool> modifiableContacts = new Dictionary<Collider, bool>();
    private readonly List<Vector2Int> axles = new List<Vector2Int>();
    private int barrierBodyId;
    private float steerHeldSeconds;
    private float steerHeldSign;
    private float lastVehicleContact = float.NegativeInfinity;
    private float lastBounceTime = float.NegativeInfinity;
    private float lastImpactTime = float.NegativeInfinity;
    private LoopTrackGenerator assistTrack;
    private bool searchedAssistTrack;
    private int assistTrackIndex = -1;
    private RigidbodyConstraints constraintsBeforeCountdown;

    public Rigidbody Body => body;
    public int GroundedWheelCount { get; private set; }
    public float SpeedKmh => body == null ? 0 : body.linearVelocity.magnitude * 3.6f;
    public bool IsBraking { get; private set; }
    public bool IsStopped { get; private set; }
    public bool IsCountdownHeld { get; private set; }
    public bool CanDrive => !IsStopped && !IsCountdownHeld
        && (RaceManager.Instance == null || RaceManager.Instance.IsRacing);
    // False when the tank is empty: no drive, but steering and brakes still work.
    public bool EngineRunning { get; set; } = true;
    public float FuelFraction { get; set; } = 1f;
    public float Throttle => throttle;
    public float MaxCorneringAcceleration => maxCorneringAcceleration;

    // Fastest safe speed (m/s) for the upcoming bend; infinity on straights and shortcuts.
    public float CornerSafeSpeed()
    {
        if (body == null || !cornerAssist || !IsTurningForAssist()
            || !CanReadAssistTrack() || ShortcutTracker.IsOnBranch(body))
            return float.PositiveInfinity;
        float forwardSpeed = Mathf.Max(0f, Vector3.Dot(body.linearVelocity, transform.forward));
        return Mathf.Sqrt(AssistSpeedLimitSquared(forwardSpeed));
    }
    // Fastest speed (m/s) a BOOST may push the car to for the bend ahead. Unlike
    // CornerSafeSpeed() this reads the track whether or not the player is steering yet
    // (otherwise a boost runs flat out until the turn-in and the car goes wide), has no
    // 85 km/h floor, and uses Boost Corner Grip so it stays inside what the tyres hold.
    // Looks far enough ahead to bleed the boost off before the bend. Infinity on
    // straights, shortcuts, off the road or when the track can't be read.
    public float BoostCornerSafeSpeed()
    {
        if (body == null || !CanReadAssistTrack() || ShortcutTracker.IsOnBranch(body))
            return float.PositiveInfinity;
        float forwardSpeed = Mathf.Max(0f, Vector3.Dot(body.linearVelocity, transform.forward));
        float decel = Mathf.Max(cornerEntryDecel, 0.1f);
        float lookAhead = Mathf.Max(15f, forwardSpeed * cornerEntryLookAheadSeconds,
            forwardSpeed * forwardSpeed / (2f * decel) + 5f);
        return Mathf.Sqrt(BendSpeedLimitSquared(lookAhead, maxCorneringAcceleration * boostCornerGrip, 0f, decel));
    }
    public float TopSpeedMs => topSpeedKmh / 3.6f;
    public float CornerEntryDecel => cornerEntryDecel;

    public event Action Respawned;
    // A real hit (not a scrape): strength 0-1 and the push direction on this car.
    // CarFollowCamera listens to this for the controlled car's camera shake.
    public event Action<float, Vector3> Impacted;
    // When true, input comes from SetInput (AI) instead of keyboard/gamepad.
    public bool ExternalInput { get; set; }

    private bool HasVehicleContact => Time.fixedTime - lastVehicleContact < Time.fixedDeltaTime * 2.5f;

    public void ConfigureWheels(Wheel[] bindings) => wheels = bindings;

    internal void SetRespawnPoint(Vector3 position, Quaternion rotation)
    {
        spawnPosition = position;
        spawnRotation = rotation;
    }

    internal void RequestReset() => resetRequested = true;

    public void SetInput(float throttleAmount, float steeringAmount, bool brake)
    {
        if (!CanDrive)
            return;
        throttleInput = Mathf.Clamp(throttleAmount, -1, 1);
        steering = Mathf.Clamp(steeringAmount, -1, 1);
        braking = brake;
    }

    internal void TakePlayerInputFrom(CarDriver previous)
    {
        // A swap can occur between input updates. Carry the player's held controls
        // and pedal response over instead of inheriting the AI's braking/throttle.
        throttleInput = previous.throttleInput;
        throttle = previous.throttle;
        steering = previous.steering;
        // Also carry the player's current wheel angle, so the new car doesn't start
        // from whatever angle the AI left it at and lag behind the player's input.
        steeringInputSmoothed = previous.steeringInputSmoothed;
        braking = previous.braking;
        IsBraking = previous.IsBraking;
        resetRequested = false;
    }

    public void SetCountdownHold(bool hold)
    {
        if (IsCountdownHeld == hold)
            return;
        if (body == null)
            body = GetComponent<Rigidbody>();

        throttleInput = throttle = steering = currentSteering = steeringInputSmoothed = 0;
        steerHeldSeconds = steerHeldSign = 0f;
        braking = resetRequested = false;
        IsBraking = hold;
        if (hold)
        {
            constraintsBeforeCountdown = body.constraints;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.constraints = RigidbodyConstraints.FreezeAll;
        }
        else
            body.constraints = constraintsBeforeCountdown;

        IsCountdownHeld = hold;
        foreach (Wheel wheel in wheels)
        {
            if (wheel?.collider == null)
                continue;
            wheel.collider.motorTorque = 0;
            wheel.collider.brakeTorque = hold ? brakeTorque : 0;
            wheel.collider.steerAngle = 0;
        }
    }

    // Stops driving immediately; FixedUpdate then slows the car down and parks it.
    public void StopDriving()
    {
        IsStopped = true;
        EngineRunning = false;
        throttleInput = throttle = steering = currentSteering = steeringInputSmoothed = 0;
        braking = resetRequested = false;
        IsBraking = true;

        foreach (Wheel wheel in wheels)
        {
            if (wheel?.collider == null)
                continue;
            wheel.collider.motorTorque = 0;
            wheel.collider.brakeTorque = 0;
            wheel.collider.steerAngle = 0;
        }

        if (body == null)
            body = GetComponent<Rigidbody>();
    }

    private void SlowToStop()
    {
        if (body.isKinematic)
            return;

        body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, Vector3.zero,
            Mathf.Max(0.1f, raceEndDeceleration) * Time.fixedDeltaTime);
        body.angularVelocity = Vector3.MoveTowards(body.angularVelocity, Vector3.zero,
            2f * Time.fixedDeltaTime);

        if (body.linearVelocity.sqrMagnitude > 0.09f || body.angularVelocity.sqrMagnitude > 0.01f)
            return;

        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        foreach (Wheel wheel in wheels)
        {
            if (wheel?.collider != null)
                wheel.collider.brakeTorque = brakeTorque;
        }
    }

    // Copies all handling settings (not wheels) from another car.
    public void CopyHandlingFrom(CarDriver other)
    {
        if (other == null || other == this)
            return;
        motorTorque = other.motorTorque;
        brakeTorque = other.brakeTorque;
        topSpeedKmh = other.topSpeedKmh;
        reverseSpeedKmh = other.reverseSpeedKmh;
        steeringAngle = other.steeringAngle;
        steeringResponse = other.steeringResponse;
        maxCorneringAcceleration = other.maxCorneringAcceleration;
        holdTurnRadiusAboveTopSpeed = other.holdTurnRadiusAboveTopSpeed;
        engineOffDrag = other.engineOffDrag;
        raceEndDeceleration = other.raceEndDeceleration;
        tireGrip = other.tireGrip;
        downforceAcceleration = other.downforceAcceleration;
        yawStability = other.yawStability;
        maxBoostGrip = other.maxBoostGrip;
        powerByFuel = other.powerByFuel;
        sputterBelowFuel = other.sputterBelowFuel;
        throttleRise = other.throttleRise;
        throttleFall = other.throttleFall;
        cornerAssist = other.cornerAssist;
        cornerAssistMinimumSpeedKmh = other.cornerAssistMinimumSpeedKmh;
        cornerAssistRadius = other.cornerAssistRadius;
        cornerAssistDecel = other.cornerAssistDecel;
        cornerAssistDelay = other.cornerAssistDelay;
        cornerAssistRamp = other.cornerAssistRamp;
        cornerAssistReadsTrack = other.cornerAssistReadsTrack;
        cornerAssistBendMargin = other.cornerAssistBendMargin;
        cornerEntryLookAheadSeconds = other.cornerEntryLookAheadSeconds;
        cornerEntryDecel = other.cornerEntryDecel;
        highSpeedSteerRate = other.highSpeedSteerRate;
        steerReturnRate = other.steerReturnRate;
        antiRollForce = other.antiRollForce;
        rearBrakeShare = other.rearBrakeShare;
        topSpeedTaper = other.topSpeedTaper;
        steerSlipAllowance = other.steerSlipAllowance;
        sideSlipDamping = other.sideSlipDamping;
        boostCornerGrip = other.boostCornerGrip;
        bounceOnContact = other.bounceOnContact;
        carBounce = other.carBounce;
        wallBounce = other.wallBounce;
        minSeparationSpeed = other.minSeparationSpeed;
        maxBounceSpeed = other.maxBounceSpeed;
        bounceCooldown = other.bounceCooldown;
        hardImpactSpeed = other.hardImpactSpeed;
        maxImpactYawKick = other.maxImpactYawKick;
        impactSpeedLoss = other.impactSpeedLoss;
        impactWobbleSeconds = other.impactWobbleSeconds;
        impactRecoverSeconds = other.impactRecoverSeconds;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearRegistry() => all.Clear();

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.centerOfMass = centerOfMass;
        body.solverIterations = Mathf.Max(body.solverIterations, 12);
        body.solverVelocityIterations = Mathf.Max(body.solverVelocityIterations, 4);
        body.maxDepenetrationVelocity = 3f;
        spawnPosition = body.position;
        spawnRotation = body.rotation;
        if (wheels.Length != 4)
        {
            Debug.LogError("CarDriver needs four wheel bindings. Select PlayerCar and use Tools > Car > Set Up Driving.", this);
            enabled = false;
            return;
        }
        foreach (Wheel wheel in wheels)
        {
            if (wheel == null || wheel.collider == null || wheel.mesh == null)
            {
                Debug.LogError("CarDriver has a missing wheel collider or mesh.", this);
                enabled = false;
                return;
            }
            // Keep the imported mesh rotation and any off-centre pivot.
            Transform axle = wheel.collider.transform;
            wheel.rotationOffset = Quaternion.Inverse(axle.rotation) * wheel.mesh.rotation;
            Vector3 restCenter = axle.TransformPoint(wheel.collider.center)
                - axle.up * (wheel.collider.suspensionDistance * 0.5f);
            wheel.pivotOffset = Quaternion.Inverse(axle.rotation) * (wheel.mesh.position - restCenter);
        }
        float frontZ = 0, rearZ = 0;
        int frontCount = 0, rearCount = 0;
        foreach (Wheel wheel in wheels)
        {
            float z = transform.InverseTransformPoint(wheel.collider.transform.position).z;
            if (wheel.steering) { frontZ += z; frontCount++; }
            else { rearZ += z; rearCount++; }
        }
        if (frontCount > 0 && rearCount > 0)
            wheelbase = Mathf.Max(0.1f, Mathf.Abs(frontZ / frontCount - rearZ / rearCount));
        BuildAxles();
        baseSidewaysStiffness = Array.ConvertAll(wheels, wheel => wheel.collider.sidewaysFriction.stiffness);
        baseForwardStiffness = Array.ConvertAll(wheels, wheel => wheel.collider.forwardFriction.stiffness);
        int barrierLayer = LayerMask.NameToLayer("TrackBarrier");
        foreach (Wheel wheel in wheels)
        {
            // Suspension rays must not land on wall tops, or the spring launches the car.
            if (barrierLayer >= 0)
                wheel.collider.excludeLayers |= 1 << barrierLayer;
            wheel.collider.ConfigureVehicleSubsteps(5f, 8, 12);
            wheel.collider.forceAppPointDistance = 0.1f;
        }
        ConfigureChassisContacts();
        barrierBodyId = body.GetInstanceID();
        foreach (Collider shape in GetComponentsInChildren<Collider>(true))
        {
            if (shape is WheelCollider || shape.isTrigger || shape.attachedRigidbody != body)
                continue;
            modifiableContacts.Add(shape, shape.hasModifiableContacts);
            shape.hasModifiableContacts = true;
        }
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
            all.Add(this);
    }

    private void Start()
    {
        if (showControls && !ExternalInput && RaceManager.Instance == null)
            DrivingControlsHUD.CreateStandalone(transform);
    }

    // Front and rear axles as (left, right) wheel indices.
    private void BuildAxles()
    {
        axles.Clear();
        var front = new List<int>();
        var rear = new List<int>();
        for (int i = 0; i < wheels.Length; i++)
            (wheels[i].steering ? front : rear).Add(i);
        foreach (var pair in new[] { front, rear })
        {
            if (pair.Count != 2)
                continue;
            float x0 = transform.InverseTransformPoint(wheels[pair[0]].collider.transform.position).x;
            float x1 = transform.InverseTransformPoint(wheels[pair[1]].collider.transform.position).x;
            axles.Add(x0 <= x1 ? new Vector2Int(pair[0], pair[1]) : new Vector2Int(pair[1], pair[0]));
        }
    }

    private void Update()
    {
        if (!CanDrive || ExternalInput)
            return;

        throttleInput = 0;
        steering = 0;
        braking = false;
        if (!Application.isFocused)
            return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            throttleInput = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1 : 0)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1 : 0);
            steering = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1 : 0)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1 : 0);
            braking = keyboard.spaceKey.isPressed;
            resetRequested |= keyboard.rKey.wasPressedThisFrame;
        }
        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            throttleInput += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            steering += pad.leftStick.x.ReadValue();
            braking |= pad.buttonSouth.isPressed;
            resetRequested |= pad.startButton.wasPressedThisFrame;
        }
        throttleInput = Mathf.Clamp(throttleInput, -1, 1);
        steering = Mathf.Clamp(steering, -1, 1);
    }

    private void FixedUpdate()
    {
        if (IsStopped)
        {
            SlowToStop();
            return;
        }
        if (!CanDrive)
            return;
        if (resetRequested)
        {
            Respawn();
            return;
        }

        float throttleRate = Mathf.Abs(throttleInput) > Mathf.Abs(throttle) ? throttleRise : throttleFall;
        throttle = Mathf.MoveTowards(throttle, throttleInput, throttleRate * Time.fixedDeltaTime);
        float power = powerByFuel.Evaluate(FuelFraction);
        if (FuelFraction < sputterBelowFuel && Mathf.PerlinNoise(Time.time * 4f, 0) < 0.35f)
            power = 0;

        float forwardSpeed = Vector3.Dot(body.linearVelocity, transform.forward);
        // Pressing against the direction of travel brakes.
        bool applyBrake = braking || throttleInput * forwardSpeed < -0.5f;
        IsBraking = applyBrake;

        float limit = (throttle >= 0 ? topSpeedKmh * power : reverseSpeedKmh) / 3.6f;
        float taper = topSpeedTaper > 0f
            ? Mathf.Clamp01((limit - Mathf.Abs(forwardSpeed)) / Mathf.Max(limit * topSpeedTaper, 0.01f))
            : (Mathf.Abs(forwardSpeed) >= limit ? 0f : 1f);
        float torque = applyBrake || !EngineRunning ? 0 : throttle * motorTorque * power * taper;
        float idleBrake = !EngineRunning ? engineOffDrag : Mathf.Abs(throttleInput) < 0.01f ? 40f : 0;
        float planarSpeedSquared = Vector3.ProjectOnPlane(body.linearVelocity, transform.up).sqrMagnitude;
        float topSpeed = topSpeedKmh / 3.6f;
        float speedFraction = Mathf.Clamp01(Mathf.Sqrt(planarSpeedSquared) / topSpeed);
        float overspeed = holdTurnRadiusAboveTopSpeed
            ? Mathf.Clamp(planarSpeedSquared / (topSpeed * topSpeed), 1f, maxBoostGrip) : 1f;
        // Bicycle model: lateral accel = v² · tan(angle) / wheelbase.
        float safeAngle = Mathf.Atan(wheelbase * maxCorneringAcceleration * overspeed /
            Mathf.Max(planarSpeedSquared, 0.01f)) * Mathf.Rad2Deg;
        float steeringLimit = Mathf.Min(Mathf.Lerp(steeringAngle, steeringAngle * 0.4f, speedFraction),
            safeAngle * steerSlipAllowance);

        float steeringStep = steeringResponse / Mathf.Max(steeringAngle, 1f) * Time.fixedDeltaTime;
        if (!ExternalInput)
        {
            steeringStep *= Mathf.Lerp(1f, highSpeedSteerRate, speedFraction);
            if (steering * steeringInputSmoothed < 0f)
            {
                float stepToCenter = Mathf.Abs(steeringInputSmoothed) / steerReturnRate;
                steeringInputSmoothed = Mathf.MoveTowards(steeringInputSmoothed, 0f, steeringStep * steerReturnRate);
                steeringStep = Mathf.Max(0f, steeringStep - stepToCenter);
            }
            else if (Mathf.Abs(steering) < Mathf.Abs(steeringInputSmoothed))
                steeringStep *= steerReturnRate;
        }
        steeringInputSmoothed = Mathf.MoveTowards(steeringInputSmoothed, steering, steeringStep);
        currentSteering = steeringInputSmoothed * steeringLimit;

        GroundedWheelCount = 0;
        foreach (Wheel wheel in wheels)
            if (wheel.collider.isGrounded)
                GroundedWheelCount++;
        torque *= 1f - ApplyCornerAssist(forwardSpeed, applyBrake);

        for (int i = 0; i < wheels.Length; i++)
        {
            Wheel wheel = wheels[i];
            wheel.collider.steerAngle = wheel.steering ? currentSteering : 0;
            wheel.collider.motorTorque = torque;
            wheel.collider.brakeTorque = applyBrake ? brakeTorque * (wheel.steering ? 1f : rearBrakeShare) : idleBrake;
            WheelFrictionCurve sideways = wheel.collider.sidewaysFriction;
            sideways.stiffness = baseSidewaysStiffness[i] * tireGrip * overspeed;
            wheel.collider.sidewaysFriction = sideways;
            WheelFrictionCurve forward = wheel.collider.forwardFriction;
            forward.stiffness = baseForwardStiffness[i] * tireGrip;
            wheel.collider.forwardFriction = forward;
        }
        VehicleBarrierContacts.UpdateCar(barrierBodyId, body.worldCenterOfMass.y,
            GroundedWheelCount >= 2 && Vector3.Dot(transform.up, Vector3.up) > 0.7f);
        ApplyGroundedStability(forwardSpeed, planarSpeedSquared, topSpeed);
        ApplyAntiRoll();
    }

    internal void Respawn()
    {
        ShortcutTracker.Exit(body);
        IsBraking = false;
        body.position = spawnPosition + Vector3.up * 0.5f;
        body.rotation = spawnRotation;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        currentSteering = steeringInputSmoothed = 0;
        steerHeldSeconds = steerHeldSign = 0f;
        assistTrackIndex = -1;
        lastImpactTime = float.NegativeInfinity;
        lastVehicleContact = float.NegativeInfinity;
        throttle = 0;
        resetRequested = false;
        foreach (Wheel wheel in wheels)
        {
            wheel.collider.motorTorque = 0;
            wheel.collider.brakeTorque = brakeTorque;
            wheel.collider.steerAngle = 0;
        }
        Respawned?.Invoke();
    }

    private void ApplyAntiRoll()
    {
        if (antiRollForce <= 0f)
            return;
        foreach (Vector2Int axle in axles)
        {
            WheelCollider left = wheels[axle.x].collider;
            WheelCollider right = wheels[axle.y].collider;
            bool leftGrounded = left.GetGroundHit(out WheelHit leftHit);
            bool rightGrounded = right.GetGroundHit(out WheelHit rightHit);
            float leftTravel = leftGrounded ? SuspensionTravel(left, leftHit) : 1f;
            float rightTravel = rightGrounded ? SuspensionTravel(right, rightHit) : 1f;
            float force = (leftTravel - rightTravel) * antiRollForce;
            if (leftGrounded)
                body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (rightGrounded)
                body.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }
    }

    // 0 = fully compressed, 1 = fully extended.
    private static float SuspensionTravel(WheelCollider wheel, WheelHit hit)
    {
        float hitY = wheel.transform.InverseTransformPoint(hit.point).y;
        return Mathf.Clamp01((wheel.center.y - hitY - wheel.radius) / Mathf.Max(wheel.suspensionDistance, 0.01f));
    }

    // Returns the fraction of engine torque to back off while slowing for a bend.
    private float ApplyCornerAssist(float forwardSpeed, bool applyBrake)
    {
        if (!cornerAssist || ExternalInput || !IsTurningForAssist() || applyBrake || throttleInput <= 0f || forwardSpeed <= 0f
            || GroundedWheelCount < 2 || ShortcutTracker.IsOnBranch(body))
        {
            steerHeldSeconds = steerHeldSign = 0f;
            return 0f;
        }

        float sign = Mathf.Abs(steering) > 0.5f ? Mathf.Sign(steering) : 0f;
        steerHeldSeconds = sign != 0f && sign == steerHeldSign ? steerHeldSeconds + Time.fixedDeltaTime : 0f;
        steerHeldSign = sign;
        // With a track, slow for the upcoming bend without waiting for steering input.
        // Without one, slow only while the player holds the steering.
        float strength;
        float limitSquared;
        float decel;
        if (CanReadAssistTrack())
        {
            strength = 1f;
            decel = cornerEntryDecel;
            limitSquared = AssistSpeedLimitSquared(forwardSpeed);
        }
        else
        {
            strength = Mathf.Clamp01((steerHeldSeconds - cornerAssistDelay) / cornerAssistRamp)
                * Mathf.Clamp01(steeringInputSmoothed * sign);
            decel = cornerAssistDecel;
            limitSquared = Mathf.Max(maxCorneringAcceleration * cornerAssistRadius, MinimumCornerSpeedSquared);
        }
        if (strength <= 0f || decel <= 0f)
            return 0f;
        float excessSpeed = forwardSpeed - Mathf.Sqrt(limitSquared);
        // Build up braking over 2 m/s (7.2 km/h) of excess speed.
        float assist = strength * Mathf.Clamp01(excessSpeed / 2f);
        body.AddForce(-transform.forward * (decel * assist), ForceMode.Acceleration);
        return assist;
    }

    private bool CanReadAssistTrack()
    {
        if (!cornerAssistReadsTrack)
            return false;
        if (!searchedAssistTrack)
        {
            searchedAssistTrack = true;
            assistTrack = FindFirstObjectByType<LoopTrackGenerator>();
        }
        return assistTrack != null && assistTrack.centerline.Count >= 4;
    }

    // An upcoming bend must not cut the engine while the player drives straight.
    // Use steering intent and the wheel response so assist also fades out on exit.
    private bool IsTurningForAssist() => ExternalInput
        || Mathf.Abs(steering) > .1f || Mathf.Abs(steeringInputSmoothed) > .1f;

    private float MinimumCornerSpeedSquared =>
        cornerAssistMinimumSpeedKmh * cornerAssistMinimumSpeedKmh / (3.6f * 3.6f);

    // Squared speed the car can carry into the upcoming bend. Call only when CanReadAssistTrack() is true.
    private float AssistSpeedLimitSquared(float forwardSpeed)
    {
        int count = assistTrack.centerline.Count;
        int near = NearestTrackPoint(assistTrack, count);
        Vector3 along = assistTrack.GetForward(near);
        along = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        Vector3 offset = body.position - assistTrack.GetPoint(near);
        float lateral = Vector3.Dot(offset, new Vector3(-along.z, 0f, along.x));
        bool onRoad = Mathf.Abs(offset.y) < 3f
            && Mathf.Abs(lateral) <= assistTrack.roadWidth * 0.5f + assistTrack.curbWidth + 2f;
        bool rightWay = Vector3.Dot(transform.forward, along) > 0.3f;
        if (!onRoad || !rightWay)
            return float.PositiveInfinity;

        // Short look-ahead so the car only slows at the bend itself, not on the straight before it.
        float lookAhead = Mathf.Max(15f, forwardSpeed * cornerEntryLookAheadSeconds);
        float speedLimitSquared = float.PositiveInfinity;
        float travelled = -Vector3.Dot(offset, along);
        float approachDeceleration = cornerEntryDecel;
        int index = near;
        for (int step = 0; step < count && travelled < lookAhead; step++)
        {
            int next = index + 1;
            travelled += Vector3.Distance(assistTrack.GetPoint(index), assistTrack.GetPoint(next));
            Vector3 before = assistTrack.GetForward(next - 1);
            Vector3 after = assistTrack.GetForward(next + 1);
            before.y = 0f;
            after.y = 0f;
            float angle = Vector3.Angle(before, after) * Mathf.Deg2Rad;
            float turn = Mathf.Sign(Vector3.Cross(before, after).y); // +1 = right-hand bend
            if (angle > 0.001f)
            {
                float bend = Vector3.Distance(assistTrack.GetPoint(next - 1), assistTrack.GetPoint(next + 1)) / angle;
                float lineRadius = Mathf.Max((bend + lateral * turn) * cornerAssistBendMargin, 3f);
                // v² = corner speed² + 2 × deceleration × distance remaining.
                float approachSpeedSquared = Mathf.Max(maxCorneringAcceleration * lineRadius, MinimumCornerSpeedSquared)
                    + 2f * approachDeceleration * Mathf.Max(0f, travelled);
                speedLimitSquared = Mathf.Min(speedLimitSquared, approachSpeedSquared);
            }
            index = next;
        }
        return speedLimitSquared;
    }

    // Same bend reading as AssistSpeedLimitSquared, with the look-ahead, lateral grip,
    // minimum corner speed and braking rate passed in (used by boosts).
    private float BendSpeedLimitSquared(float lookAhead, float lateralAccel, float minimumSquared, float approachDeceleration)
    {
        int count = assistTrack.centerline.Count;
        int near = NearestTrackPoint(assistTrack, count);
        Vector3 along = assistTrack.GetForward(near);
        along = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        Vector3 offset = body.position - assistTrack.GetPoint(near);
        float lateral = Vector3.Dot(offset, new Vector3(-along.z, 0f, along.x));
        bool onRoad = Mathf.Abs(offset.y) < 3f
            && Mathf.Abs(lateral) <= assistTrack.roadWidth * 0.5f + assistTrack.curbWidth + 2f;
        bool rightWay = Vector3.Dot(transform.forward, along) > 0.3f;
        if (!onRoad || !rightWay)
            return float.PositiveInfinity;

        float speedLimitSquared = float.PositiveInfinity;
        float travelled = -Vector3.Dot(offset, along);
        int index = near;
        for (int step = 0; step < count && travelled < lookAhead; step++)
        {
            int next = index + 1;
            travelled += Vector3.Distance(assistTrack.GetPoint(index), assistTrack.GetPoint(next));
            Vector3 before = assistTrack.GetForward(next - 1);
            Vector3 after = assistTrack.GetForward(next + 1);
            before.y = 0f;
            after.y = 0f;
            float angle = Vector3.Angle(before, after) * Mathf.Deg2Rad;
            float turn = Mathf.Sign(Vector3.Cross(before, after).y); // +1 = right-hand bend
            if (angle > 0.001f)
            {
                float bend = Vector3.Distance(assistTrack.GetPoint(next - 1), assistTrack.GetPoint(next + 1)) / angle;
                float lineRadius = Mathf.Max((bend + lateral * turn) * cornerAssistBendMargin, 3f);
                // v² = corner speed² + 2 × deceleration × distance remaining.
                float approachSpeedSquared = Mathf.Max(lateralAccel * lineRadius, minimumSquared)
                    + 2f * approachDeceleration * Mathf.Max(0f, travelled);
                speedLimitSquared = Mathf.Min(speedLimitSquared, approachSpeedSquared);
            }
            index = next;
        }
        return speedLimitSquared;
    }

    // Local search around the last point; full search if the car has jumped far away.
    private int NearestTrackPoint(LoopTrackGenerator track, int count)
    {
        int best = FindNearestTrackPoint(track, count, assistTrackIndex < 0 ? 0 : assistTrackIndex - 5,
            assistTrackIndex < 0 ? count : Mathf.Min(26, count), out float distance);
        if (assistTrackIndex >= 0 && distance > 15f * 15f)
            best = FindNearestTrackPoint(track, count, 0, count, out distance);
        assistTrackIndex = best;
        return best;
    }

    private int FindNearestTrackPoint(LoopTrackGenerator track, int count, int from, int span, out float bestDistance)
    {
        bestDistance = float.MaxValue;
        int best = 0;
        for (int i = 0; i < span; i++)
        {
            int index = ((from + i) % count + count) % count;
            Vector3 difference = track.GetPoint(index) - body.position;
            if (difference.sqrMagnitude < bestDistance)
            {
                bestDistance = difference.sqrMagnitude;
                best = index;
            }
        }
        return best;
    }

    private void ApplyGroundedStability(float forwardSpeed, float speedSquared, float topSpeed)
    {
        if (GroundedWheelCount < 2)
            return;
        float contactFraction = GroundedWheelCount / (float)wheels.Length;
        float aero = Mathf.Clamp(speedSquared / (topSpeed * topSpeed), 0f, maxBoostGrip);
        body.AddForce(-transform.up * (downforceAcceleration * aero * contactFraction), ForceMode.Acceleration);

        // Damp only yaw beyond what the current steering asks for.
        float desiredYaw = forwardSpeed * Mathf.Tan(currentSteering * Mathf.Deg2Rad) / wheelbase;
        float yaw = Vector3.Dot(body.angularVelocity, transform.up);
        float excessYaw = yaw - Mathf.Clamp(desiredYaw, Mathf.Min(0f, yaw), Mathf.Max(0f, yaw));
        // Let a hit's spin show, then ease the stability back in so the car settles smoothly.
        body.AddTorque(-transform.up * (excessYaw * yawStability * contactFraction * ImpactRecovery), ForceMode.Acceleration);

        // Skipped right after a hit so bounces still carry.
        if (sideSlipDamping > 0f && !HasVehicleContact && Time.fixedTime - lastBounceTime > 0.4f)
        {
            Vector3 sideways = Vector3.Project(body.linearVelocity, transform.right);
            body.AddForce(-sideways * (sideSlipDamping * contactFraction), ForceMode.Acceleration);
        }
    }

    private void ConfigureChassisContacts()
    {
        if (!slidingChassisContacts)
            return;
        chassisMaterial = new PhysicsMaterial("Sliding vehicle chassis")
        {
            staticFriction = 0f,
            dynamicFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        foreach (Collider shape in GetComponentsInChildren<Collider>(true))
        {
            if (shape is WheelCollider || shape.isTrigger || shape.attachedRigidbody != body)
                continue;
            chassisMaterials.Add(shape, shape.sharedMaterial);
            shape.sharedMaterial = chassisMaterial;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        TrackVehicleContact(collision);
        BounceOffContact(collision, true);
    }

    private void OnCollisionStay(Collision collision)
    {
        TrackVehicleContact(collision);
        BounceOffContact(collision, false);
    }

    // Pushes the car away from a wall or car it hit sideways. Each car in a car-car
    // contact takes half the push.
    private void BounceOffContact(Collision collision, bool firstTouch)
    {
        if (!bounceOnContact || body == null || body.isKinematic || IsCountdownHeld || IsStopped)
            return;
        if (!firstTouch && Time.fixedTime - lastBounceTime < bounceCooldown)
            return;
        int contactCount = collision.contactCount;
        if (contactCount == 0)
            return;

        Rigidbody other = collision.rigidbody;
        CarDriver otherCar = other != null ? other.GetComponent<CarDriver>() : null;
        bool hitCar = otherCar != null;
        if (!hitCar && other != null && !other.isKinematic)
            return;

        Vector3 normal = Vector3.zero;
        Vector3 point = Vector3.zero;
        for (int i = 0; i < contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            normal += contact.normal;
            point += contact.point;
        }
        point /= contactCount;
        if (normal.sqrMagnitude < 0.0001f)
            return;
        normal.Normalize();
        if (Mathf.Abs(normal.y) > (hitCar ? 0.6f : 0.35f))
            return;
        normal.y = 0f;
        if (normal.sqrMagnitude < 0.0001f)
            return;
        normal.Normalize();
        Vector3 toSelf = body.worldCenterOfMass - point;
        toSelf.y = 0f;
        if (Vector3.Dot(normal, toSelf) < 0f)
            normal = -normal;

        Vector3 relative = body.GetPointVelocity(point) - (other != null ? other.GetPointVelocity(point) : Vector3.zero);
        float separating = Vector3.Dot(relative, normal);
        float impact = firstTouch ? Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)) : 0f;
        float wanted = Mathf.Min(Mathf.Max(impact * (hitCar ? carBounce : wallBounce), minSeparationSpeed), maxBounceSpeed);
        float needed = wanted - separating;
        if (needed <= 0f)
            return;
        bool otherPushes = hitCar && otherCar.bounceOnContact && otherCar.body != null && !otherCar.body.isKinematic
            && !otherCar.IsCountdownHeld && !otherCar.IsStopped;
        body.AddForce(normal * needed * (otherPushes ? 0.5f : 1f), ForceMode.VelocityChange);
        lastBounceTime = Time.fixedTime;
        if (firstTouch)
            ApplyImpactFeedback(normal, point, impact, otherPushes);
    }

    // 1 = full yaw stability, 0 = off right after a hit.
    private float ImpactRecovery => Mathf.Clamp01(
        (Time.fixedTime - lastImpactTime - impactWobbleSeconds) / impactRecoverSeconds);

    // Makes a real hit visible: a yaw kick from where the car was struck, a little lost
    // speed, and an event for the camera. Scales with impact speed, so taps stay subtle
    // and only hard hits get the full effect. Each car in a car-car hit runs this itself.
    private void ApplyImpactFeedback(Vector3 normal, Vector3 point, float impact, bool shared)
    {
        float strength = Mathf.Clamp01((impact - minSeparationSpeed) / Mathf.Max(hardImpactSpeed - minSeparationSpeed, 0.1f));
        if (strength <= 0f)
            return;
        PlayImpactSound(strength, shared);
        if (GroundedWheelCount < 2)
            return;
        // Off-centre hits spin the car; square-on hits (nose or tail) just push it.
        Vector3 lever = point - body.worldCenterOfMass;
        lever.y = 0f;
        float spinShare = Vector3.Dot(Vector3.Cross(lever, normal), transform.up) / Mathf.Max(lever.magnitude, 0.5f);
        float kick = Mathf.Clamp(spinShare, -1f, 1f) * strength * maxImpactYawKick * Mathf.Deg2Rad;
        body.AddTorque(transform.up * kick * (shared ? 0.75f : 1f), ForceMode.VelocityChange);
        Vector3 planar = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        body.AddForce(-planar * (impactSpeedLoss * strength), ForceMode.VelocityChange);
        // Hits within the wobble window don't stack into a long loss of stability.
        if (Time.fixedTime - lastImpactTime > impactWobbleSeconds)
            lastImpactTime = Time.fixedTime;
        Impacted?.Invoke(strength, normal);
    }

    private void TrackVehicleContact(Collision collision)
    {
        if (collision.rigidbody != null && collision.rigidbody.GetComponent<CarDriver>() != null)
            lastVehicleContact = Time.fixedTime;
    }

    private void OnDestroy()
    {
        VehicleBarrierContacts.RemoveCar(barrierBodyId);
        foreach (var entry in modifiableContacts)
            if (entry.Key != null)
                entry.Key.hasModifiableContacts = entry.Value;
        foreach (var entry in chassisMaterials)
            if (entry.Key != null && entry.Key.sharedMaterial == chassisMaterial)
                entry.Key.sharedMaterial = entry.Value;
        if (chassisMaterial != null)
        {
            if (Application.isPlaying) Destroy(chassisMaterial);
            else DestroyImmediate(chassisMaterial);
        }
    }

    private void PlayImpactSound(float strength, bool shared)
    {
        if (Time.time < nextImpactSoundTime)
            return;

        if (impactAudio == null)
        {
            AudioClip clip = Resources.Load<AudioClip>("VehicleBump");
            if (clip == null)
                return;

            impactAudio = gameObject.AddComponent<AudioSource>();
            impactAudio.clip = clip;
            impactAudio.playOnAwake = false;
            impactAudio.dopplerLevel = 0f;
            impactAudio.rolloffMode = AudioRolloffMode.Linear;
            impactAudio.minDistance = 5f;
            impactAudio.maxDistance = 40f;
        }

        nextImpactSoundTime = Time.time + 0.10f;
        impactAudio.spatialBlend = ExternalInput ? 1f : 0f;
        float volume = Mathf.Lerp(0.18f, 0.75f, strength);
        impactAudio.PlayOneShot(impactAudio.clip, volume * (shared ? 0.65f : 1f));
    }

    private void UpdateEngineAudio()
    {
        if (engineAudio == null)
        {
            AudioClip loop = Resources.Load<AudioClip>("EngineLoop");
            if (loop == null)
                return;

            engineAudio = gameObject.AddComponent<AudioSource>();
            engineAudio.playOnAwake = false;
            engineAudio.clip = loop;
            engineAudio.loop = true;
            engineAudio.dopplerLevel = 0f;
            engineAudio.rolloffMode = AudioRolloffMode.Linear;
            engineAudio.minDistance = 6f;
            engineAudio.maxDistance = 60f;
        }

        float speedFraction = Mathf.Clamp(Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude
            / TopSpeedMs, 0f, 1.35f);
        float blend = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
        // The clip has 30 combustion pulses per second. Playback rate sets the firing cadence.
        float firingRate = 20f + speedFraction * 35f;
        engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, firingRate / 30f, blend);

        // Control can switch between cars during a race.
        engineAudio.spatialBlend = ExternalInput ? 1f : 0f;
        engineAudio.volume = ExternalInput ? 0.18f : 0.70f;

        if (!engineAudio.isPlaying)
            engineAudio.Play();
    }

    private void LateUpdate()
    {
        UpdateEngineAudio();
        if (IsCountdownHeld || (IsStopped && body.isKinematic))
            return;
        foreach (Wheel wheel in wheels)
        {
            wheel.collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            wheel.mesh.SetPositionAndRotation(position + rotation * wheel.pivotOffset,
                rotation * wheel.rotationOffset);
        }
    }

    private void OnDisable()
    {
        if (engineAudio != null)
            engineAudio.Stop();
        if (impactAudio != null)
            impactAudio.Stop();

        all.Remove(this);
        VehicleBarrierContacts.RemoveCar(barrierBodyId);
        IsBraking = false;
        foreach (Wheel wheel in wheels)
        {
            if (wheel?.collider == null)
                continue;
            wheel.collider.motorTorque = 0;
            wheel.collider.brakeTorque = brakeTorque;
        }
    }

}
