using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(HealthComponent))]
public class EnemyFighter : MonoBehaviour
{
    public static readonly List<EnemyFighter> ActiveEnemies = new List<EnemyFighter>();

    public enum AIState { Patrol, Pursue, Evade, BreakOff }

    [Header("Vuelo IA")]
    [SerializeField] float cruiseSpeed = 105f;
    [SerializeField] float maxSpeed = 160f;
    [SerializeField] float turnSpeed = 48f;
    [SerializeField] float rollSpeed = 130f;
    [SerializeField] float breakOffDistance = 350f;
    [SerializeField] float minFlightAltitude = 90f;
    [SerializeField] float maxFlightAltitude = 1800f;

    [Header("Combate IA")]
    [SerializeField] float gunRange = 600f;
    [SerializeField] float gunDamage = 2.5f;
    [SerializeField] float fireInterval = 0.25f;
    [SerializeField] float missileCooldown = 20f;

    [Header("Visual")]
    [SerializeField] Transform model;

    public HealthComponent HealthComp { get; private set; }
    public Vector3 Velocity { get; private set; }
    public AIState State { get; private set; } = AIState.Patrol;
    public bool IsLockedByPlayer { get; set; }

    float currentSpeed;
    float fireTimer;
    float missileTimer;
    float evadeTimer;
    float breakOffTimer;
    Vector3 breakOffDir;

    void Awake()
    {
        HealthComp = GetComponent<HealthComponent>();
        HealthComp.Configure(60f, false, 1.3f);
        HealthComp.OnDestroyed += HandleDestroyed;
        currentSpeed = cruiseSpeed;
        missileTimer = Random.Range(7f, 14f);
    }

    void OnEnable()
    {
        if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
    }

    void OnDisable()
    {
        ActiveEnemies.Remove(this);
    }

    void HandleDestroyed(HealthComponent hc)
    {
        ActiveEnemies.Remove(this);
        if (WaveManager.HasInstance)
            WaveManager.Instance.NotifyEnemyKilled(this);
        Destroy(gameObject);
    }

    public void TriggerEvasion()
    {
        if (evadeTimer <= 0f)
        {
            evadeTimer = Random.Range(2.5f, 4.0f);
            float verticalBias = transform.position.y > maxFlightAltitude - 250f ? -0.35f : 0.25f;
            breakOffDir = (transform.right * (Random.value > 0.5f ? 1f : -1f) + Vector3.up * verticalBias).normalized;
        }
    }

    void StartBreakOff(Vector3 awayFromPlayer)
    {
        breakOffTimer = Random.Range(5.0f, 7.0f);
        Vector3 side = Vector3.Cross(awayFromPlayer, Vector3.up).normalized;
        if (Random.value > 0.5f) side = -side;
        float verticalBias = transform.position.y > maxFlightAltitude - 250f ? -0.3f : 0.2f;
        breakOffDir = (awayFromPlayer * 0.75f + side * 0.65f + Vector3.up * verticalBias).normalized;
    }

    //coordina qué caza tiene prioridad de ataque para evitar saturar al jugador
    bool HasAttackSlot(PlaneController player)
    {
        float myDistSqr = (player.transform.position - transform.position).sqrMagnitude;
        for (int i = 0; i < ActiveEnemies.Count; i++)
        {
            var other = ActiveEnemies[i];
            if (other == null || other == this || other.breakOffTimer > 0f) continue;
            float otherDistSqr = (player.transform.position - other.transform.position).sqrMagnitude;
            if (otherDistSqr < myDistSqr)
                return false;
        }
        return true;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        var player = PlaneController.Instance;
        if (gm == null || gm.State != GameState.Playing || player == null || !player.IsAlive)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float ceiling = player.MaxAltitude > 0f ? player.MaxAltitude : maxFlightAltitude;

        missileTimer -= dt;
        if (evadeTimer > 0f) evadeTimer -= dt;
        if (breakOffTimer > 0f) breakOffTimer -= dt;

        if (IsLockedByPlayer && Random.value < 0.015f) TriggerEvasion();

        Vector3 toPlayer = player.transform.position - transform.position;
        float dist = toPlayer.magnitude;
        bool canAttack = HasAttackSlot(player);

        if (dist < breakOffDistance && breakOffTimer <= 0f)
        {
            StartBreakOff(-toPlayer.normalized);
        }

        if (evadeTimer > 0f)
            State = AIState.Evade;
        else if (breakOffTimer > 0f)
            State = AIState.BreakOff;
        else if (canAttack && dist < 4200f)
            State = AIState.Pursue;
        else
            State = AIState.Patrol;

        Vector3 targetPos;
        float desiredSpeed = cruiseSpeed;

        switch (State)
        {
            case AIState.Patrol:
                Vector3 orbitOffset = Quaternion.Euler(0f, Time.time * 22f + GetEntityId() * 47f, 0f) * (Vector3.forward * 1250f);
                targetPos = player.transform.position + orbitOffset + Vector3.up * 120f;
                desiredSpeed = cruiseSpeed * 0.95f;
                break;

            case AIState.Pursue:
                float leadTime = Mathf.Clamp(dist / 450f, 0.1f, 1.0f);
                targetPos = player.transform.position + player.Velocity * leadTime;
                desiredSpeed = dist > 900f ? maxSpeed : cruiseSpeed * 1.15f;
                break;

            case AIState.Evade:
                targetPos = transform.position + breakOffDir * 600f;
                desiredSpeed = maxSpeed;
                break;

            default:
                targetPos = transform.position + breakOffDir * 850f;
                desiredSpeed = maxSpeed * 0.95f;
                break;
        }

        // Mantener el objetivo de vuelo siempre dentro del corredor vertical permitido
        targetPos.y = Mathf.Clamp(targetPos.y, minFlightAltitude + 40f, ceiling - 120f);

        Vector3 desiredDir = (targetPos - transform.position).normalized;
        if (desiredDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);

            if (model != null)
            {
                Vector3 localTarget = transform.InverseTransformDirection(desiredDir);
                float targetBank = Mathf.Clamp(-localTarget.x * 85f, -65f, 65f);
                Quaternion bankRot = Quaternion.Euler(0f, 0f, targetBank);
                model.localRotation = Quaternion.Slerp(model.localRotation, bankRot, rollSpeed * Mathf.Deg2Rad * dt);
            }
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, 30f * dt);
        Velocity = transform.forward * currentSpeed;
        Vector3 nextPos = transform.position + Velocity * dt;

        // Topes físicos exactos de altitud para los enemigos
        nextPos.y = Mathf.Clamp(nextPos.y, minFlightAltitude, ceiling);
        transform.position = nextPos;

        if (State == AIState.Pursue && canAttack)
        {
            float angle = Vector3.Angle(transform.forward, toPlayer.normalized);
            if (dist <= gunRange && angle < 12f)
            {
                fireTimer -= dt;
                if (fireTimer <= 0f)
                {
                    fireTimer = fireInterval;
                    FireAtPlayer(player);
                }
            }

            if (dist > 680f && dist < 1800f && angle < 15f && missileTimer <= 0f)
            {
                missileTimer = missileCooldown;
                WeaponManager.Instance.SpawnEnemyMissile(transform.position + transform.forward * 6f, transform.rotation, player.transform);
            }
        }
    }

    void FireAtPlayer(PlaneController player)
    {
        Vector3 muzzle = transform.position + transform.forward * 6f;
        Vector3 spread = Random.insideUnitSphere * 8.5f;
        Vector3 aimPoint = player.transform.position + spread;
        WeaponManager.Instance.SpawnTracer(muzzle, aimPoint, false);

        if (Vector3.Distance(aimPoint, player.transform.position) < 8f)
        {
            player.HealthComp.TakeDamage(gunDamage, "Derribado por fuego de caza enemigo");
        }
    }
}