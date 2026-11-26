using System.Collections.Generic;
using UnityEngine;

public class TargetLockSystem : Singleton<TargetLockSystem>
{
    [Header("Parámetros de Enganche")]
    [SerializeField] float maxLockDistance = 3200f;
    [SerializeField] float lockConeAngle = 42f;
    [SerializeField] float timeToLock = 0.85f;

    public EnemyFighter CurrentTarget { get; private set; }
    public float LockProgress { get; private set; }
    public bool IsLocked => CurrentTarget != null && LockProgress >= 1f;

    int cycleIndex;

    void Update()
    {
        if (!IsPrimary) return;
        var player = PlaneController.Instance;
        if (player == null || !player.IsAlive || GameManager.Instance.State != GameState.Playing)
        {
            ClearTarget();
            return;
        }

        // Limpiar si el objetivo actual fue destruido
        if (CurrentTarget != null && !EnemyFighter.ActiveEnemies.Contains(CurrentTarget))
        {
            CurrentTarget = null;
            LockProgress = 0f;
        }

        // Ciclar entre TODOS los enemigos activos al pulsar C1 / Tab / Z
        if (GameInput.CycleTargetPressed)
        {
            CycleNextEnemy(player);
        }

        // Si no hay objetivo seleccionado, elegir automáticamente el más cercano
        if (CurrentTarget == null)
        {
            SelectNearestEnemy(player);
        }

        UpdateEnemyFlags();

        if (CurrentTarget == null)
        {
            LockProgress = 0f;
            return;
        }

        Vector3 toTarget = CurrentTarget.transform.position - player.transform.position;
        float dist = toTarget.magnitude;
        float angle = Vector3.Angle(player.transform.forward, toTarget.normalized);

        if (dist <= maxLockDistance && angle <= lockConeAngle)
        {
            LockProgress = Mathf.MoveTowards(LockProgress, 1f, Time.deltaTime / timeToLock);
        }
        else
        {
            LockProgress = Mathf.MoveTowards(LockProgress, 0f, (Time.deltaTime / timeToLock) * 1.4f);
        }
    }

    void CycleNextEnemy(PlaneController player)
    {
        var list = GetSortedEnemies(player);
        if (list.Count == 0)
        {
            CurrentTarget = null;
            LockProgress = 0f;
            return;
        }

        if (CurrentTarget != null)
        {
            int curIdx = list.IndexOf(CurrentTarget);
            cycleIndex = (curIdx + 1) % list.Count;
        }
        else
        {
            cycleIndex = 0;
        }

        CurrentTarget = list[cycleIndex];
        LockProgress = 0.25f;
        if (AudioManager.HasInstance) AudioManager.Instance.PlayWaypoint();
    }

    void SelectNearestEnemy(PlaneController player)
    {
        var list = GetSortedEnemies(player);
        if (list.Count > 0)
        {
            CurrentTarget = list[0];
            LockProgress = 0f;
        }
    }

    List<EnemyFighter> GetSortedEnemies(PlaneController player)
    {
        var list = new List<EnemyFighter>();
        for (int i = 0; i < EnemyFighter.ActiveEnemies.Count; i++)
        {
            var e = EnemyFighter.ActiveEnemies[i];
            if (e != null && e.HealthComp != null && e.HealthComp.IsAlive)
                list.Add(e);
        }

        Vector3 pPos = player.transform.position;
        list.Sort((a, b) => Vector3.SqrMagnitude(a.transform.position - pPos).CompareTo(Vector3.SqrMagnitude(b.transform.position - pPos)));
        return list;
    }

    void UpdateEnemyFlags()
    {
        for (int i = 0; i < EnemyFighter.ActiveEnemies.Count; i++)
        {
            var e = EnemyFighter.ActiveEnemies[i];
            if (e != null)
                e.IsLockedByPlayer = (e == CurrentTarget && IsLocked);
        }
    }

    void ClearTarget()
    {
        CurrentTarget = null;
        LockProgress = 0f;
        UpdateEnemyFlags();
    }
}