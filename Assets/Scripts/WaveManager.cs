using System.Collections.Generic;
using UnityEngine;

public class WaveManager : Singleton<WaveManager>
{
    [Header("Configuración de Oleadas")]
    [SerializeField] int totalWaves = 3;
    [SerializeField] int baseEnemiesPerWave = 3;
    [SerializeField] int enemiesIncrementPerWave = 1;
    [SerializeField] float nextWaveDelay = 2.5f;

    [Header("Distribución de Aparición")]
    [SerializeField] float minSpawnDistance = 950f;
    [SerializeField] float maxSpawnDistance = 1750f;
    [SerializeField] float minSpawnAltitude = 260f;
    [SerializeField] float maxSpawnAltitude = 1150f;

    [Header("Modelo FBX/Prefab Enemigo Opcional")]
    [SerializeField] ParticleSystem enemyAfterburnerVfxPrefab;
    [SerializeField] GameObject customEnemyFbx;

    public int CurrentWave { get; private set; }
    public int TotalWaves => totalWaves;
    public int Kills { get; private set; }
    public int RemainingInWave => aliveInWave.Count;

    readonly List<EnemyFighter> aliveInWave = new List<EnemyFighter>();
    bool waveSpawning;
    float waveDelayTimer;
    bool missionCleared;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (!HasInstance)
        {
            var go = new GameObject("WaveManager");
            go.AddComponent<WaveManager>();
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;
    }

    public void StartMission()
    {
        ClearAllEnemies();
        Kills = 0;
        CurrentWave = 0;
        missionCleared = false;
        waveDelayTimer = 0f;
        StartNextWave();
    }

    public void ClearAllEnemies()
    {
        for (int i = aliveInWave.Count - 1; i >= 0; i--)
        {
            if (aliveInWave[i] != null)
                Destroy(aliveInWave[i].gameObject);
        }
        aliveInWave.Clear();

        for (int i = EnemyFighter.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (EnemyFighter.ActiveEnemies[i] != null)
                Destroy(EnemyFighter.ActiveEnemies[i].gameObject);
        }
        EnemyFighter.ActiveEnemies.Clear();
    }

    void Update()
    {
        if (!IsPrimary) return;

        var gm = GameManager.Instance;
        if (gm == null || gm.State != GameState.Playing || missionCleared)
            return;

        for (int i = aliveInWave.Count - 1; i >= 0; i--)
        {
            if (aliveInWave[i] == null || aliveInWave[i].HealthComp == null || !aliveInWave[i].HealthComp.IsAlive)
                aliveInWave.RemoveAt(i);
        }

        if (aliveInWave.Count == 0 && !waveSpawning)
        {
            if (CurrentWave < totalWaves)
            {
                waveDelayTimer += Time.deltaTime;
                if (waveDelayTimer >= nextWaveDelay)
                {
                    waveDelayTimer = 0f;
                    StartNextWave();
                }
            }
            else
            {
                missionCleared = true;
                gm.SendMessage("NotifyVictory", SendMessageOptions.DontRequireReceiver);
            }
        }
    }

    void StartNextWave()
    {
        CurrentWave++;
        waveSpawning = true;

        int count = baseEnemiesPerWave + (CurrentWave - 1) * enemiesIncrementPerWave;
        for (int i = 0; i < count; i++)
        {
            SpawnEnemyFighter(i, count);
        }

        waveSpawning = false;
    }

    void SpawnEnemyFighter(int index, int totalInWave)
    {
        var player = PlaneController.Instance;
        Vector3 center = player != null ? player.transform.position : Vector3.zero;
        float ceiling = (player != null && player.MaxAltitude > 0f) ? player.MaxAltitude : 1800f;

        float angleStep = 360f / Mathf.Max(1, totalInWave);
        float angleRad = (angleStep * index + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
        float dist = Random.Range(minSpawnDistance, maxSpawnDistance);

        Vector3 spawnPos = new Vector3(
            center.x + Mathf.Cos(angleRad) * dist,
            Mathf.Clamp(Random.Range(minSpawnAltitude, maxSpawnAltitude), 150f, ceiling - 150f),
            center.z + Mathf.Sin(angleRad) * dist
        );

        var go = new GameObject($"EnemyFighter_W{CurrentWave}_{index + 1}");
        go.transform.position = spawnPos;

        Vector3 lookDir = (center - spawnPos).normalized;
        if (lookDir.sqrMagnitude < 0.001f) lookDir = Vector3.forward;
        go.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);

        var bankPivot = new GameObject("BankPivot");
        bankPivot.transform.SetParent(go.transform, false);
        bankPivot.transform.localPosition = Vector3.zero;
        bankPivot.transform.localRotation = Quaternion.identity;

        var enemy = go.AddComponent<EnemyFighter>();

        FighterVisualAssembler.ReplaceVisualModel(bankPivot.transform, false, out _, out _, customEnemyFbx, enemyAfterburnerVfxPrefab);

        var modelField = typeof(EnemyFighter).GetField("model",
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public);
        if (modelField != null)
        {
            Transform jetModel = bankPivot.transform.Find("JetModel");
            if (jetModel != null) modelField.SetValue(enemy, jetModel);
        }

        aliveInWave.Add(enemy);
    }

    public void NotifyEnemyKilled(EnemyFighter enemy)
    {
        Kills++;
        if (enemy != null)
            aliveInWave.Remove(enemy);
    }
}