using System;
using UnityEngine;

/// <summary>
/// Sistema de vida y daño compartible entre el jugador y los cazas enemigos.
/// </summary>
public class HealthComponent : MonoBehaviour
{
    [SerializeField] float maxHealth = 100f;
    [SerializeField] float explosionScale = 1.2f;
    [SerializeField] bool isPlayer = false;

    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public float Health01 => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
    public bool IsAlive { get; private set; } = true;

    public event Action<float, float> OnDamaged; // (daño, vidaRestante)
    public event Action<HealthComponent> OnDestroyed;

    void Awake()
    {
        ResetHealth();
    }

    public void Configure(float maxHp, bool playerFlag, float fxScale = 1.2f)
    {
        maxHealth = maxHp;
        isPlayer = playerFlag;
        explosionScale = fxScale;
        ResetHealth();
    }

    public void ResetHealth()
    {
        CurrentHealth = maxHealth;
        IsAlive = true;
    }

    public void Heal(float amount)
    {
        if (!IsAlive) return;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
    }

    public void TakeDamage(float amount, string sourceReason = "Impacto en combate")
    {
        if (!IsAlive || amount <= 0f) return;

        CurrentHealth -= amount;
        OnDamaged?.Invoke(amount, Mathf.Max(0f, CurrentHealth));

        if (isPlayer && CameraController.HasInstance)
            CameraController.Instance.Shake(0.15f, 0.4f);

        if (CurrentHealth <= 0f)
        {
            CurrentHealth = 0f;
            Die(sourceReason);
        }
    }

    public void Die(string reason = "Destruido")
    {
        if (!IsAlive) return;
        IsAlive = false;

        if (FXManager.HasInstance)
            FXManager.Instance.SpawnExplosion(transform.position, explosionScale);

        if (AudioManager.HasInstance)
            AudioManager.Instance.PlayExplosion();

        if (isPlayer)
        {
            if (CameraController.HasInstance)
                CameraController.Instance.Shake(0.8f, 1.4f);
            if (GameManager.HasInstance)
                GameManager.Instance.Lose(reason);
        }

        OnDestroyed?.Invoke(this);
    }
}