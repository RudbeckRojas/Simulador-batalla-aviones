using System.Collections.Generic;
using UnityEngine;

/// <summary>Misil aire-aire con guiado proporcional (para jugador y enemigos).</summary>
public class HomingMissile : MonoBehaviour
{
    static readonly List<HomingMissile> ActiveMissiles = new List<HomingMissile>();

    Transform target;
    HealthComponent targetHealth;
    bool isPlayerMissile;
    float speed;
    float turnRate;
    float damage;
    float life;

    public static bool AnyEnemyMissileIncoming { get; private set; }

    public static void BreakAllEnemyLocks()
    {
        for (int i = 0; i < ActiveMissiles.Count; i++)
        {
            var m = ActiveMissiles[i];
            if (m != null && !m.isPlayerMissile)
                m.target = null;
        }
        UpdateIncomingFlag();
    }

    static void UpdateIncomingFlag()
    {
        bool incoming = false;
        for (int i = 0; i < ActiveMissiles.Count; i++)
        {
            var m = ActiveMissiles[i];
            if (m != null && !m.isPlayerMissile && m.target != null)
            {
                incoming = true;
                break;
            }
        }
        AnyEnemyMissileIncoming = incoming;
    }

    public void Init(Transform targetTransform, bool fromPlayer, float missileSpeed = 340f, float maxTurnDeg = 115f, float dmg = 65f, float lifetime = 7.5f)
    {
        target = targetTransform;
        targetHealth = target != null ? target.GetComponent<HealthComponent>() : null;
        isPlayerMissile = fromPlayer;
        speed = missileSpeed;
        turnRate = maxTurnDeg;
        damage = dmg;
        life = lifetime;

        if (!ActiveMissiles.Contains(this)) ActiveMissiles.Add(this);
        UpdateIncomingFlag();
    }

    void OnDestroy()
    {
        ActiveMissiles.Remove(this);
        UpdateIncomingFlag();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f)
        {
            Detonate(true);
            return;
        }

        if (target != null && (targetHealth == null || targetHealth.IsAlive))
        {
            Vector3 toTarget = target.position - transform.position;
            float dist = toTarget.magnitude;
            float hitRadius = isPlayerMissile ? 15f : 10f;

            if (dist < hitRadius)
            {
                if (targetHealth != null)
                    targetHealth.TakeDamage(damage, isPlayerMissile ? "Impacto de misil" : "Derribado por misil enemigo");
                Detonate(true);
                return;
            }

            // Los misiles enemigos pierden el enganche fácilmente si haces un viraje cerrado (65°)
            float maxConeAngle = isPlayerMissile ? 105f : 65f;
            if (Vector3.Angle(transform.forward, toTarget.normalized) > maxConeAngle && dist < 350f)
            {
                target = null;
                UpdateIncomingFlag();
            }
            else
            {
                Vector3 newDir = Vector3.RotateTowards(transform.forward, toTarget.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
                transform.rotation = Quaternion.LookRotation(newDir);
            }
        }

        transform.position += transform.forward * speed * dt;
    }

    void Detonate(bool spawnFx)
    {
        if (spawnFx && FXManager.HasInstance)
            FXManager.Instance.SpawnExplosion(transform.position, 0.8f);
        Destroy(gameObject);
    }
}