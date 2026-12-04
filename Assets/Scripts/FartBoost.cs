using UnityEngine;
using UnityEngine.Rendering;

// Fuel side effects on the car. A fart pushes it forward past its normal top
// speed. Turbo emits a fading beam from the exhaust.
// Runs after CarDriver so it can override the wheel torques CarDriver sets.
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Rigidbody))]
public class FartBoost : MonoBehaviour
{
    public float acceleration = 12f;
    public float maxBoostKph = 100f;
    [Tooltip("Longest a boost can be held back in bends; the held time is used after the bend.")]
    public float maxHeldSeconds = 4f;

    [Header("Boost exhaust")]
    [SerializeField] Vector3 boostExhaustOffset = new Vector3(0f, .4606f, -1.7f);

    // Inner opening of the revised StarterCar exhaust, measured in car-local meters.
    static readonly Vector3 ExhaustBeamSize = new Vector3(.36f, .16f, 5.8f);

    Rigidbody body;
    CarDriver driver;
    WheelCollider[] wheels;
    float fartUntil;
    float heldSeconds;
    Material exhaustMaterial;
    GameObject exhaustBeam;
    AudioSource boostAudio;
    AudioClip ignitionClip;

    public bool IsFarting => Time.time < fartUntil;
    public bool IsBoosting => isActiveAndEnabled && IsFarting
        && (driver == null || driver.CanDrive);

    internal void ClearBoost()
    {
        fartUntil = 0f;
        heldSeconds = 0f;
        if (boostAudio != null)
            boostAudio.Stop();
        if (exhaustBeam != null)
            exhaustBeam.SetActive(false);
    }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        driver = GetComponent<CarDriver>();
        wheels = GetComponentsInChildren<WheelCollider>();
        if (driver != null)
            driver.Respawned += ClearBoost;
    }

    // Farts stack.
    public void Fart(float seconds)
    {
        if (!isActiveAndEnabled || seconds <= 0f || (driver != null && !driver.CanDrive))
            return;
        if (!IsFarting)
            heldSeconds = 0f;
        fartUntil = Mathf.Max(fartUntil, Time.time) + seconds;
    }

    void UpdateBoostSound()
    {
        if (boostAudio == null)
        {
            AudioClip clip = Resources.Load<AudioClip>("NitroBoost");
            if (clip == null)
                return;

            boostAudio = gameObject.AddComponent<AudioSource>();
            boostAudio.clip = clip;
            ignitionClip = Resources.Load<AudioClip>("NitroIgnition");
            boostAudio.playOnAwake = false;
            boostAudio.loop = true;
            boostAudio.dopplerLevel = 0f;
            boostAudio.rolloffMode = AudioRolloffMode.Linear;
            boostAudio.minDistance = 6f;
            boostAudio.maxDistance = 45f;
        }

        bool rival = driver != null && driver.ExternalInput;
        boostAudio.spatialBlend = rival ? 1f : 0f;
        boostAudio.volume = rival ? .25f : .70f;
        if (!boostAudio.isPlaying)
        {
            boostAudio.Play();
            if (ignitionClip != null)
                boostAudio.PlayOneShot(ignitionClip, 1.6f);
        }
    }


    void FixedUpdate()
    {
        if (driver != null && !driver.CanDrive)
            return;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 velocity = body.linearVelocity;

        if (IsFarting)
        {
            // Without throttle, CarDriver's idle brake and PhysX's low-speed tyre grip
            // hold a parked car in place and swallow the push. Release the wheels and
            // signal a tiny drive torque, unless the player is braking on purpose.
            if (driver == null || !driver.IsBraking)
            {
                foreach (WheelCollider wheel in wheels)
                {
                    wheel.brakeTorque = 0;
                    if (wheel.motorTorque == 0)
                        wheel.motorTorque = 1;
                }
            }
            // Don't push past the corner's safe speed. Pause the timer while held back
            // so the rest of the boost fires on the corner exit.
            float boostLimit = maxBoostKph / 3.6f;
            // Read the bend ahead whether or not the player is steering yet, so the boost
            // backs off before the turn-in instead of pushing the car wide.
            float cornerLimit = driver != null ? driver.BoostCornerSafeSpeed() : float.PositiveInfinity;
            float speed = Vector3.Dot(velocity, forward);
            // Boost speed carried into a bend: take back only the extra the boost added
            // (never below the car's normal top speed), at the corner-entry braking rate.
            if (driver != null && driver.GroundedWheelCount >= 2)
            {
                float floor = Mathf.Max(cornerLimit, driver.TopSpeedMs);
                float excess = speed - floor;
                if (excess > 0f)
                    body.AddForce(-forward * Mathf.Min(driver.CornerEntryDecel * Mathf.Clamp01(excess / 1.5f),
                        excess / Time.fixedDeltaTime), ForceMode.Acceleration);
            }
            float headroom = Mathf.Min(boostLimit, cornerLimit) - speed;
            if (headroom > 0f && (driver == null || !driver.IsBraking))
            {
                // Ease out over the final 2 m/s instead of switching full thrust
                // on and off at the limit. Never add more than this step's headroom.
                float thrust = Mathf.Min(acceleration * Mathf.Clamp01(headroom / 2f),
                    headroom / Time.fixedDeltaTime);
                body.AddForce(forward * thrust, ForceMode.Acceleration);
            }
            if (cornerLimit < boostLimit && speed >= cornerLimit - .1f && heldSeconds < maxHeldSeconds)
            {
                fartUntil += Time.fixedDeltaTime;
                heldSeconds += Time.fixedDeltaTime;
            }
        }
    }

    void Update()
    {
        if (IsBoosting)
        {
            UpdateBoostSound();
            UpdateExhaust();
            return;
        }

        if (boostAudio != null && boostAudio.isPlaying)
            boostAudio.Stop();
        if (exhaustBeam != null && exhaustBeam.activeSelf)
            exhaustBeam.SetActive(false);
    }

    void UpdateExhaust()
    {
        if (exhaustBeam == null)
        {
            exhaustBeam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            exhaustBeam.name = "Boost Exhaust Beam";
            Collider beamCollider = exhaustBeam.GetComponent<Collider>();
            beamCollider.enabled = false;
            Destroy(beamCollider);

            Transform beam = exhaustBeam.transform;
            beam.SetParent(transform, false);
            beam.localPosition = boostExhaustOffset + Vector3.back * (ExhaustBeamSize.z * .5f);
            beam.localScale = ExhaustBeamSize;

            exhaustMaterial = new Material(Resources.Load<Shader>("BoostExhaust"));
            MeshRenderer renderer = exhaustBeam.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = exhaustMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        exhaustBeam.SetActive(true);
    }

    void OnDisable() => ClearBoost();

    void OnDestroy()
    {
        if (driver != null)
            driver.Respawned -= ClearBoost;
        if (exhaustBeam != null)
            Destroy(exhaustBeam);
        Destroy(exhaustMaterial);
    }
}
