using UnityEngine;

public class WeaponManager : Singleton<WeaponManager>
{
    [Header("Cañón Vulcan")]
    [SerializeField] float gunFireRate = 22f;
    [SerializeField] float gunRange = 1200f;
    [SerializeField] float gunDamage = 11f;
    [SerializeField] float gunHitRadius = 6.5f;
    [SerializeField] float gunAssistConeDeg = 6.5f;
    [SerializeField] float gunAssistMaxDist = 900f;

    [Header("Misiles Aire-Aire")]
    [SerializeField] int maxMissiles = 6;
    [SerializeField] float missileReloadTime = 6.0f;
    [SerializeField] float missileCooldown = 0.9f;

    [Header("Contramedidas (Bengalas / Flares)")]
    [SerializeField] int maxFlares = 4;
    [SerializeField] float flareCooldown = 6f;

    public int CurrentMissiles { get; private set; }
    public int MaxMissiles => maxMissiles;
    public float ReloadProgress { get; private set; }
    public bool IsFiringGun { get; private set; }

    public int CurrentFlares { get; private set; }
    public int MaxFlares => maxFlares;
    public float FlareCooldownRemaining { get; private set; }

    //Temporizador para mostrar marcador de impacto en el HUD.
    public float HitMarkerTimer { get; private set; }

    float gunTimer;
    float missileFireCooldown;
    float reloadTimer;
    int muzzleIndex;
    int hardpointIndex;

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;
        CurrentMissiles = maxMissiles;
        CurrentFlares = maxFlares;
    }

    public void RefillAllAmmo()
    {
        CurrentMissiles = maxMissiles;
        CurrentFlares = maxFlares;
        reloadTimer = 0f;
        FlareCooldownRemaining = 0f;
    }

    void Update()
    {
        if (!IsPrimary) return;
        var player = PlaneController.Instance;
        var gm = GameManager.Instance;

        float dt = Time.deltaTime;
        if (HitMarkerTimer > 0f) HitMarkerTimer -= dt;

        if (player == null || !player.IsAlive || gm == null || gm.State != GameState.Playing)
        {
            SetGunFiring(false);
            return;
        }

        if (gunTimer > 0f) gunTimer -= dt;
        if (missileFireCooldown > 0f) missileFireCooldown -= dt;
        if (FlareCooldownRemaining > 0f) FlareCooldownRemaining -= dt;

        // Recarga progresiva de misiles
        if (CurrentMissiles < maxMissiles)
        {
            reloadTimer += dt;
            ReloadProgress = reloadTimer / missileReloadTime;
            if (reloadTimer >= missileReloadTime)
            {
                reloadTimer = 0f;
                CurrentMissiles++;
            }
        }
        else
        {
            reloadTimer = 0f;
            ReloadProgress = 1f;
        }

        // Disparo de cañón
        bool wantGun = GameInput.FireCannonHeld;
        SetGunFiring(wantGun);
        if (wantGun && gunTimer <= 0f)
        {
            gunTimer = 1f / gunFireRate;
            FirePlayerCannon(player);
        }

        // Lanzamiento de misil
        if (GameInput.FireMissilePressed && missileFireCooldown <= 0f && CurrentMissiles > 0)
        {
            FirePlayerMissile(player);
        }

        // Despliegue de bengalas
        if (GameInput.DeployFlaresPressed && FlareCooldownRemaining <= 0f && CurrentFlares > 0)
        {
            DeployFlares(player);
        }
    }

    void DeployFlares(PlaneController player)
    {
        CurrentFlares--;
        FlareCooldownRemaining = flareCooldown;
        HomingMissile.BreakAllEnemyLocks();

        for (int i = 0; i < 6; i++)
        {
            Vector3 spread = (-player.transform.forward * 6f)
                           + (player.transform.right * Random.Range(-5f, 5f))
                           + (-player.transform.up * Random.Range(1f, 4f));
            var flare = VisualUtil.CreatePrimitive(PrimitiveType.Sphere, "Flare",
                player.transform.position + spread, Vector3.one * 0.9f, new Color(1f, 0.92f, 0.4f));
            var rb = flare.AddComponent<Rigidbody>();
            rb.AddForce(spread * 6f + Vector3.down * 12f, ForceMode.VelocityChange);

            var trail = flare.AddComponent<TrailRenderer>();
            trail.time = 1.6f;
            trail.startWidth = 0.8f;
            trail.endWidth = 0.1f;
            trail.material = VisualUtil.Shared(new Color(0.95f, 0.95f, 0.9f));

            Destroy(flare, 2.5f);
        }

        if (AudioManager.HasInstance)
            AudioManager.Instance.PlayLaunch();
    }

    void SetGunFiring(bool active)
    {
        if (IsFiringGun == active) return;
        IsFiringGun = active;
        if (AudioManager.HasInstance)
            AudioManager.Instance.SetGunfire(active);
    }

    void FirePlayerCannon(PlaneController player)
    {
        Vector3 origin = GetNextMuzzlePos(player);
        Vector3 dir = player.transform.forward;

        // Asistencia magnética: si el objetivo fijado está cerca del centro de la mira,
        var lockSys = TargetLockSystem.Instance;
        if (lockSys != null && lockSys.CurrentTarget != null)
        {
            EnemyFighter tgt = lockSys.CurrentTarget;
            Vector3 toTgt = tgt.transform.position - origin;
            float dist = toTgt.magnitude;
            if (dist <= gunAssistMaxDist)
            {

                // Calcula el punto futuro del objetivo y corrige suavemente el disparo dentro del cono
                float timeOfFlight = dist / 750f;
                Vector3 leadPos = tgt.transform.position + tgt.Velocity * timeOfFlight;
                Vector3 toLead = (leadPos - origin).normalized;
                float angle = Vector3.Angle(player.transform.forward, toLead);

                if (angle <= gunAssistConeDeg)
                {
                    dir = Vector3.RotateTowards(player.transform.forward, toLead, gunAssistConeDeg * Mathf.Deg2Rad, 0f);
                }

            }
        }

        Quaternion spreadRot = Quaternion.Euler(Random.Range(-0.45f, 0.45f), Random.Range(-0.45f, 0.45f), 0f);
        dir = (Quaternion.LookRotation(dir) * spreadRot) * Vector3.forward;

        Vector3 endPoint = origin + dir * gunRange;

        if (Physics.SphereCast(origin, gunHitRadius, dir, out RaycastHit hit, gunRange))
        {
            endPoint = hit.point;
            var hc = hit.collider.GetComponentInParent<HealthComponent>();
            if (hc != null && hc != player.HealthComp)
            {
                hc.TakeDamage(gunDamage, "Derribado por cañón Vulcan");
                HitMarkerTimer = 0.14f;
                if (FXManager.HasInstance)
                    FXManager.Instance.SpawnExplosion(hit.point, 0.35f);
            }
        }

        SpawnTracer(origin, endPoint, true);
    }

    void FirePlayerMissile(PlaneController player)
    {
        CurrentMissiles--;
        missileFireCooldown = missileCooldown;

        Vector3 spawnPos = GetNextHardpointPos(player);
        var lockSys = TargetLockSystem.Instance;
        Transform target = (lockSys != null && lockSys.IsLocked && lockSys.CurrentTarget != null)
            ? lockSys.CurrentTarget.transform
            : null;

        var missileGO = CreateMissileVisual("PlayerMissile", spawnPos, player.transform.rotation, new Color(1f, 0.85f, 0.2f));
        var hm = missileGO.AddComponent<HomingMissile>();
        hm.Init(target, true, 350f, 115f, 65f, 8f);

        if (AudioManager.HasInstance)
            AudioManager.Instance.PlayLaunch();
    }

    public void SpawnEnemyMissile(Vector3 pos, Quaternion rot, Transform playerTarget)
    {
        var missileGO = CreateMissileVisual("EnemyMissile", pos, rot, new Color(1f, 0.25f, 0.2f));
        var hm = missileGO.AddComponent<HomingMissile>();
        hm.Init(playerTarget, false, 225f, 48f, 28f, 6.5f);
    }

    GameObject CreateMissileVisual(string name, Vector3 pos, Quaternion rot, Color trailColor)
    {
        var go = VisualUtil.CreatePrimitive(PrimitiveType.Capsule, name, pos, new Vector3(0.45f, 1.8f, 0.45f), Color.white);
        go.transform.rotation = rot;
        var meshChild = new GameObject("Mesh");
        meshChild.transform.SetParent(go.transform, false);
        meshChild.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        meshChild.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
        meshChild.AddComponent<MeshRenderer>().sharedMaterial = mr.sharedMaterial;
        Destroy(mf);
        Destroy(mr);

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 1.4f;
        trail.startWidth = 0.7f;
        trail.endWidth = 0.05f;
        trail.material = VisualUtil.Shared(trailColor);
        return go;
    }

    public void SpawnTracer(Vector3 from, Vector3 to, bool isPlayer)
    {
        Color c = isPlayer ? new Color(1f, 0.92f, 0.25f) : new Color(1f, 0.3f, 0.2f);
        Vector3 size = isPlayer ? new Vector3(0.32f, 0.32f, 14f) : new Vector3(0.22f, 0.22f, 10f);
        var go = VisualUtil.CreatePrimitive(PrimitiveType.Cube, "Tracer", from, size, c);
        var tr = go.AddComponent<BulletTracer>();
        tr.Init(from, to, isPlayer ? 750f : 600f);
    }

    Vector3 GetNextMuzzlePos(PlaneController player)
    {
        var muzzles = player.GunMuzzles;
        if (muzzles != null && muzzles.Length > 0)
        {
            var t = muzzles[muzzleIndex % muzzles.Length];
            muzzleIndex++;
            if (t != null) return t.position;
        }
        return player.transform.position + player.transform.forward * 7f;
    }

    Vector3 GetNextHardpointPos(PlaneController player)
    {
        var hps = player.MissileHardpoints;
        if (hps != null && hps.Length > 0)
        {
            var t = hps[hardpointIndex % hps.Length];
            hardpointIndex++;
            if (t != null) return t.position;
        }
        float side = (hardpointIndex++ % 2 == 0) ? -2.5f : 2.5f;
        return player.transform.position + player.transform.right * side + player.transform.forward * 3f - player.transform.up * 0.8f;
    }
}