using UnityEngine;

[RequireComponent(typeof(HealthComponent))]
public class PlaneController : Singleton<PlaneController>
{
    [Header("Velocidad e Inercia (m/s)")]
    [SerializeField] float stallSpeed = 42f;
    [SerializeField] float minCruiseSpeed = 65f;
    [SerializeField] float maxSpeed = 240f;
    [SerializeField] float startSpeed = 120f;
    [SerializeField] float thrustAcceleration = 65f;
    [SerializeField] float gravityEnergyFactor = 12f;

    [Header("Agilidad de Giro y Cabeceo")]
    [SerializeField] float maxTurnRate = 115f;
    [SerializeField] float maxPitchAngle = 70f;
    [SerializeField] float pitchResponse = 9.0f;
    [SerializeField] float turnResponse = 14.0f;
    [SerializeField] float maxVisualBank = 65f;
    [SerializeField] float maxPositiveG = 9.5f;

    [Header("Maniobra de Retorno 180° (C2 / V)")]
    [SerializeField] float maneuverCooldown = 3.5f;
    [SerializeField] float uTurnDuration = 1.15f;

    [Header("Límites del Mapa y Techo de Altitud")]
    [SerializeField] float minAltitude = 6f;
    [SerializeField] float maxAltitude = 1800f;
    [SerializeField] float mapRadius = 8000f;

    [Header("Modelo FBX/Prefab Opcional y Puntos de Arma")]
    [SerializeField] GameObject customPlayerFbx;
    [SerializeField] ParticleSystem afterburnerVfxPrefab;
    [SerializeField] Transform model;
    [SerializeField] Transform[] gunMuzzles;
    [SerializeField] Transform[] missileHardpoints;

    public HealthComponent HealthComp { get; private set; }

    public float Speed { get; private set; }
    public float Throttle01 { get; private set; }
    public float Altitude => transform.position.y;
    public float CurrentG { get; private set; } = 1f;
    public float GLocFactor { get; private set; }
    public Vector3 Velocity { get; private set; }
    public bool IsAlive => HealthComp != null && HealthComp.IsAlive;
    public bool IsStalling => Speed < stallSpeed + 5f;
    public bool IsNearCeiling => Altitude >= maxAltitude - 90f;

    public float PitchAngle { get; private set; }
    public float VisualBank { get; private set; }
    public bool IsPerformingManeuver => isUTurning;
    public float ManeuverCooldownRemaining { get; private set; }

    public float MinSpeed => minCruiseSpeed;
    public float MaxSpeed => maxSpeed;
    public float MinAltitude => minAltitude;
    public float MaxAltitude => maxAltitude;
    public Transform[] GunMuzzles => gunMuzzles;
    public Transform[] MissileHardpoints => missileHardpoints;

    Transform bankPivot;
    Quaternion modelBaseRotation = Quaternion.identity;

    bool isUTurning;
    float maneuverTimer;
    float uTurnStartYaw;
    float uTurnTargetYaw;
    float uTurnStartPitch;

    float currentYaw;
    float smoothTurnInput;
    float prevPitchAngle;
    float prevYaw;
    Vector3 velocityDir;
    TrailRenderer[] wingtipTrails;

    Transform GetOrCreateBankPivot()
    {
        if (bankPivot != null) return bankPivot;
        Transform existing = transform.Find("BankPivot");
        if (existing != null)
        {
            bankPivot = existing;
            return bankPivot;
        }
        var go = new GameObject("BankPivot");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        bankPivot = go.transform;
        return bankPivot;
    }

    void ApplyModelVisualRotation(float bankDegrees)
    {
        Transform pivot = GetOrCreateBankPivot();
        pivot.localRotation = Quaternion.Euler(0f, 0f, bankDegrees);

        if (model != null)
        {
            if (model.parent != pivot)
                model.SetParent(pivot, false);
            model.localRotation = modelBaseRotation;
        }
    }

    public void Configure(Transform modelTransform, Transform[] muzzles, Transform[] hardpoints)
    {
        Transform pivot = GetOrCreateBankPivot();
        model = FighterVisualAssembler.ReplaceVisualModel(pivot, true, out gunMuzzles, out missileHardpoints, customPlayerFbx, afterburnerVfxPrefab);
        if (model != null)
            modelBaseRotation = model.localRotation;
        SetupWingtipTrails();
        ApplyModelVisualRotation(0f);
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        HealthComp = GetComponent<HealthComponent>();
        HealthComp.Configure(100f, true, 1.5f);
        currentYaw = transform.eulerAngles.y;
        prevYaw = currentYaw;
        velocityDir = transform.forward;
        GetOrCreateBankPivot();
    }

    void Start()
    {
        if (!IsPrimary) return;
        Transform pivot = GetOrCreateBankPivot();
        model = FighterVisualAssembler.ReplaceVisualModel(pivot, true, out gunMuzzles, out missileHardpoints, customPlayerFbx, afterburnerVfxPrefab);
        if (model != null)
            modelBaseRotation = model.localRotation;
        SetupWingtipTrails();
        ApplyModelVisualRotation(0f);
    }

    void SetupWingtipTrails()
    {
        Transform pivot = GetOrCreateBankPivot();

        for (int i = pivot.childCount - 1; i >= 0; i--)
        {
            var c = pivot.GetChild(i);
            if (c.name.StartsWith("WingtipTrail_"))
            {
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
        }

        wingtipTrails = new TrailRenderer[2];
        float[] sides = { -6.8f, 6.8f };
        for (int i = 0; i < 2; i++)
        {
            var tip = new GameObject($"WingtipTrail_{i}");
            tip.transform.SetParent(pivot, false);
            tip.transform.localPosition = new Vector3(sides[i], 0.1f, -1.5f);
            var tr = tip.AddComponent<TrailRenderer>();
            tr.time = 0.35f;
            tr.startWidth = 0.14f;
            tr.endWidth = 0.01f;
            tr.minVertexDistance = 0.35f;
            tr.emitting = false;
            tr.material = VisualUtil.Shared(new Color(0.92f, 0.96f, 1f, 0.45f));
            wingtipTrails[i] = tr;
        }
    }

    public void Launch()
    {
        Speed = startSpeed;
        Throttle01 = Mathf.InverseLerp(minCruiseSpeed, maxSpeed, startSpeed);
        currentYaw = transform.eulerAngles.y;
        prevYaw = currentYaw;
        PitchAngle = 0f;
        prevPitchAngle = 0f;
        VisualBank = 0f;
        smoothTurnInput = 0f;
        isUTurning = false;
        ManeuverCooldownRemaining = 0f;
        velocityDir = transform.forward;
        transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);
        ApplyModelVisualRotation(0f);
        if (model != null) model.gameObject.SetActive(true);
    }

    void Update()
    {
        if (!IsPrimary) return;
        var gm = GameManager.Instance;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (IsAlive && gm.State == GameState.Playing)
        {
            if (ManeuverCooldownRemaining > 0f)
                ManeuverCooldownRemaining -= dt;

            if (!isUTurning && ManeuverCooldownRemaining <= 0f && GameInput.EvadeTurn180Pressed)
            {
                StartUTurn180();
            }

            SimulateAgileFlight(dt);
        }

        UpdateWingtipTrails();

        if (AudioManager.HasInstance)
        {
            bool engineOn = IsAlive && gm.State == GameState.Playing;
            AudioManager.Instance.SetEngine(engineOn, Mathf.InverseLerp(stallSpeed, maxSpeed, Speed));
        }
    }

    void StartUTurn180()
    {
        isUTurning = true;
        maneuverTimer = 0f;
        ManeuverCooldownRemaining = maneuverCooldown;
        uTurnStartYaw = currentYaw;
        uTurnTargetYaw = Mathf.Repeat(currentYaw + 180f, 360f);
        uTurnStartPitch = PitchAngle;
        Speed = Mathf.Max(stallSpeed + 12f, Speed * 0.80f);
        if (AudioManager.HasInstance) AudioManager.Instance.PlayLaunch();
    }

    void SimulateAgileFlight(float dt)
    {
        if (GameInput.HasThrottleLever)
            Throttle01 = Mathf.Clamp01(GameInput.ThrottleLever);
        else
            Throttle01 = Mathf.Clamp01(Throttle01 + GameInput.Throttle * 0.65f * dt);

        float targetSpeed = Mathf.Lerp(minCruiseSpeed, maxSpeed, Throttle01);
        float climbSin = Mathf.Sin(PitchAngle * Mathf.Deg2Rad);
        Speed = Mathf.MoveTowards(Speed, targetSpeed, thrustAcceleration * dt) - (climbSin * gravityEnergyFactor * dt);
        Speed = Mathf.Clamp(Speed, stallSpeed * 0.75f, maxSpeed * 1.1f);

        if (isUTurning)
        {
            maneuverTimer += dt;
            float t = Mathf.Clamp01(maneuverTimer / uTurnDuration);
            float ease = Mathf.SmoothStep(0f, 1f, t);

            currentYaw = Mathf.LerpAngle(uTurnStartYaw, uTurnTargetYaw, ease);
            float arcDir = Altitude > maxAltitude - 260f ? -1f : 1f;
            float arcPitch = Mathf.Sin(t * Mathf.PI) * 52f * arcDir;
            PitchAngle = Mathf.Lerp(uTurnStartPitch, 0f, ease) + arcPitch;

            transform.rotation = Quaternion.Euler(-PitchAngle, currentYaw, 0f);

            VisualBank = Mathf.Sin(t * Mathf.PI) * 145f;
            ApplyModelVisualRotation(VisualBank);

            if (t >= 1f)
            {
                isUTurning = false;
                VisualBank = 0f;
                ApplyModelVisualRotation(0f);
            }
        }
        else
        {
            float rawTurn = Mathf.Clamp(GameInput.Roll + GameInput.Yaw * 0.75f, -1f, 1f);
            smoothTurnInput = Mathf.Lerp(smoothTurnInput, rawTurn, 1f - Mathf.Exp(-turnResponse * dt));

            float speedRatio = Mathf.InverseLerp(minCruiseSpeed, maxSpeed, Speed);
            float agilityBoost = Mathf.Lerp(1.25f, 0.85f, speedRatio);
            currentYaw += smoothTurnInput * maxTurnRate * agilityBoost * dt;

            float rawPitch = GameInput.Pitch;
            float targetPitch = rawPitch * maxPitchAngle;

            if (Altitude > maxAltitude - 180f && targetPitch > 0f)
            {
                float ceilingFactor = Mathf.InverseLerp(maxAltitude, maxAltitude - 180f, Altitude);
                targetPitch *= ceilingFactor;
            }

            if (Speed < stallSpeed)
            {
                float stallSeverity = 1f - Mathf.InverseLerp(stallSpeed * 0.75f, stallSpeed, Speed);
                targetPitch = Mathf.Lerp(targetPitch, -28f, stallSeverity);
            }

            PitchAngle = Mathf.Lerp(PitchAngle, targetPitch, 1f - Mathf.Exp(-pitchResponse * dt));

            transform.rotation = Quaternion.Euler(-PitchAngle, currentYaw, 0f);


            //Aplica el alabeo al pivote visual, sin alterar el rumbo del caza
            float targetBank = -smoothTurnInput * maxVisualBank;
            VisualBank = Mathf.Lerp(VisualBank, targetBank, 1f - Mathf.Exp(-12f * dt));
            ApplyModelVisualRotation(VisualBank);
        }

        float pitchRateRad = ((PitchAngle - prevPitchAngle) / dt) * Mathf.Deg2Rad;
        float yawRateRad = (Mathf.DeltaAngle(prevYaw, currentYaw) / dt) * Mathf.Deg2Rad;
        prevPitchAngle = PitchAngle;
        prevYaw = currentYaw;

        float turnAccel = Speed * Mathf.Sqrt(pitchRateRad * pitchRateRad + yawRateRad * yawRateRad);
        float maneuverGBoost = isUTurning ? 3.8f : 0f;
        CurrentG = Mathf.Lerp(CurrentG, 1f + (turnAccel / 9.81f) + maneuverGBoost, 9f * dt);

        float gStress = CurrentG > 6.8f ? Mathf.InverseLerp(6.8f, maxPositiveG, CurrentG) : 0f;
        GLocFactor = Mathf.MoveTowards(GLocFactor, gStress, (gStress > GLocFactor ? 1.2f : 2.5f) * dt);

        float sr = Mathf.InverseLerp(minCruiseSpeed, maxSpeed, Speed);
        float driftSmooth = Mathf.Lerp(6.5f, 11.0f, sr);
        velocityDir = Vector3.Slerp(velocityDir, transform.forward, 1f - Mathf.Exp(-driftSmooth * dt)).normalized;
        Velocity = velocityDir * Speed;

        Vector3 nextPos = transform.position + Velocity * dt;

        if (nextPos.y < minAltitude)
        {
            if (PitchAngle < -42f && Speed > 80f && !isUTurning)
            {
                HealthComp.Die("Impacto contra el terreno");
                return;
            }
            nextPos.y = minAltitude;
            if (PitchAngle < 0f) PitchAngle = Mathf.Lerp(PitchAngle, 0f, 15f * dt);
        }
        else if (nextPos.y > maxAltitude)
        {
            nextPos.y = maxAltitude;
            if (PitchAngle > 0f) PitchAngle = Mathf.Lerp(PitchAngle, -3f, 12f * dt);
        }

        Vector2 flatPos = new Vector2(nextPos.x, nextPos.z);
        if (flatPos.magnitude > mapRadius)
        {
            Vector3 toCenter = new Vector3(-nextPos.x, 0f, -nextPos.z).normalized;
            float centerYaw = Quaternion.LookRotation(toCenter).eulerAngles.y;
            currentYaw = Mathf.MoveTowardsAngle(currentYaw, centerYaw, 55f * dt);
        }

        transform.position = nextPos;
    }

    void UpdateWingtipTrails()
    {
        if (wingtipTrails == null) return;
        bool emit = IsAlive && (CurrentG > 4.2f || isUTurning);
        for (int i = 0; i < wingtipTrails.Length; i++)
        {
            if (wingtipTrails[i] != null)
                wingtipTrails[i].emitting = emit;
        }
    }

    public void Kill(string reason)
    {
        if (HealthComp != null) HealthComp.Die(reason);
    }
}