using System.Collections.Generic;
using UnityEngine;

public static class FighterVisualAssembler
{
    public const string PlayerFbxResourcePath = "Models/PlayerFighter";
    public const string EnemyFbxResourcePath = "Models/EnemyFighter";
    public const string AfterburnerVfxResourcePath = "VFX/VFX_JetThruster";

    public static Vector3 PlayerModelLocalEuler = new Vector3(-90f, 180f, 0f);
    public static float PlayerModelScale = 1f;

    public static Vector3 EnemyModelLocalEuler = new Vector3(-90f, 180f, 0f);
    public static float EnemyModelScale = 1f;

    public static float BurnerLocalZ = -5.6f;
    public static float BurnerLocalY = 0.05f;
    public static float BurnerOffsetX = 0.68f;

    static GameObject LoadFighterPrefab(bool isPlayer, GameObject customPrefab)
    {
        if (customPrefab != null)
            return customPrefab;

        string primaryPath = isPlayer ? PlayerFbxResourcePath : EnemyFbxResourcePath;
        GameObject loaded = Resources.Load<GameObject>(primaryPath);
        if (loaded != null)
            return loaded;

        string fallbackName = isPlayer ? "PlayerFighter" : "EnemyFighter";
        loaded = Resources.Load<GameObject>(fallbackName);
        if (loaded != null)
            return loaded;

        Debug.LogWarning($"[FighterVisualAssembler] No se encontró '{primaryPath}' ni '{fallbackName}' en Resources.");
        return null;
    }

    static ParticleSystem LoadAfterburnerPrefab(ParticleSystem customVfx)
    {
        if (customVfx != null)
            return customVfx;

        ParticleSystem loaded = Resources.Load<ParticleSystem>(AfterburnerVfxResourcePath);
        if (loaded != null)
            return loaded;

        GameObject loadedGO = Resources.Load<GameObject>(AfterburnerVfxResourcePath);
        if (loadedGO != null)
            return loadedGO.GetComponent<ParticleSystem>();

        return null;
    }

    public static Transform ReplaceVisualModel(
        Transform parent,
        bool isPlayer,
        out Transform[] muzzles,
        out Transform[] hardpoints,
        GameObject customPrefab = null,
        ParticleSystem afterburnerVfxPrefab = null)
    {
        Transform fighterRoot = parent.name == "BankPivot" && parent.parent != null ? parent.parent : parent;

        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i);
            if (child.name == "JetModel" || child.name == "Model" ||
                child.name.StartsWith("Afterburner") || child.name.StartsWith("BurnerFlamePivot_") ||
                child.name.StartsWith("BurnerMount_") || child.name.StartsWith("WingtipTrail_") ||
                child.GetComponentInChildren<MeshRenderer>() != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(child.gameObject);
                else
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        for (int i = fighterRoot.childCount - 1; i >= 0; i--)
        {
            var child = fighterRoot.GetChild(i);
            if (child.name.StartsWith("Muzzle") || child.name.StartsWith("Hardpoint"))
            {
                if (Application.isPlaying)
                    Object.Destroy(child.gameObject);
                else
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        GameObject sourcePrefab = LoadFighterPrefab(isPlayer, customPrefab);

        GameObject modelGO;
        if (sourcePrefab != null)
        {
            modelGO = Object.Instantiate(sourcePrefab, parent, false);
            modelGO.name = "JetModel";
            modelGO.transform.localPosition = Vector3.zero;
            modelGO.transform.localRotation = Quaternion.Euler(isPlayer ? PlayerModelLocalEuler : EnemyModelLocalEuler);

            float baseScale = isPlayer ? PlayerModelScale : EnemyModelScale;
            Vector3 prefabScale = sourcePrefab.transform.localScale == Vector3.zero ? Vector3.one : sourcePrefab.transform.localScale;
            modelGO.transform.localScale = prefabScale * baseScale;
        }
        else
        {
            var fallback = new GameObject("JetModel");
            fallback.transform.SetParent(parent, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "TempHull";
            body.transform.SetParent(fallback.transform, false);
            body.transform.localScale = new Vector3(2.2f, 0.9f, 10f);
            var col = body.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            modelGO = fallback;
        }

        foreach (var col in modelGO.GetComponentsInChildren<Collider>(true))
        {
            if (col.gameObject != fighterRoot.gameObject)
                Object.Destroy(col);
        }

        if (!isPlayer)
        {
            var rig = modelGO.GetComponent<EnemyVisualRig>();
            if (rig == null) rig = modelGO.AddComponent<EnemyVisualRig>();
            rig.Init(fighterRoot, Quaternion.Euler(EnemyModelLocalEuler));
        }

        muzzles = CreateAlignedSockets(
            fighterRoot,
            new[] { "MuzzleL", "MuzzleR" },
            new[] { new Vector3(-0.9f, 0.0f, 5.5f), new Vector3(0.9f, 0.0f, 5.5f) }
        );

        hardpoints = CreateAlignedSockets(
            fighterRoot,
            new[] { "HardpointL", "HardpointR" },
            new[] { new Vector3(-3.2f, -0.35f, -0.8f), new Vector3(3.2f, -0.35f, -0.8f) }
        );

        Transform[] burnerMounts = ResolveBurnerMounts(parent, modelGO.transform);
        ParticleSystem vfxPrefabToUse = LoadAfterburnerPrefab(afterburnerVfxPrefab);

        var fx = fighterRoot.GetComponent<JetEngineVFX>();
        if (fx == null) fx = fighterRoot.gameObject.AddComponent<JetEngineVFX>();
        fx.Init(burnerMounts, isPlayer, vfxPrefabToUse);

        return modelGO.transform;
    }

    static Transform[] CreateAlignedSockets(Transform parent, string[] names, Vector3[] localPositions)
    {
        var result = new Transform[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var go = new GameObject(names[i]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPositions[i];
            go.transform.localRotation = Quaternion.identity;
            result[i] = go.transform;
        }
        return result;
    }

    static Transform[] ResolveBurnerMounts(Transform parent, Transform modelRoot)
    {
        string[] socketNames = { "BurnerL", "BurnerR", "Afterburner_0", "Afterburner_1" };
        var foundSockets = new List<Transform>();
        foreach (var n in socketNames)
        {
            var t = FindChildRecursive(modelRoot, n);
            if (t != null) foundSockets.Add(t);
        }

        if (foundSockets.Count > 0)
        {
            var mounts = new List<Transform>();
            for (int i = 0; i < foundSockets.Count; i++)
            {
                Transform socket = foundSockets[i];
                var mount = new GameObject($"BurnerMount_{i}");
                mount.transform.SetParent(parent, true);
                mount.transform.position = socket.position;
                mount.transform.localRotation = Quaternion.identity;
                mounts.Add(mount.transform);
            }
            return mounts.ToArray();
        }

        float[] nozzleX = { -BurnerOffsetX, BurnerOffsetX };
        var created = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            var mount = new GameObject($"BurnerMount_{i}");
            mount.transform.SetParent(parent, false);
            mount.transform.localPosition = new Vector3(nozzleX[i], BurnerLocalY, BurnerLocalZ);
            mount.transform.localRotation = Quaternion.identity;
            created[i] = mount.transform;
        }
        return created;
    }

    static Transform FindChildRecursive(Transform parent, string targetName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);
            if (child.name == targetName) return child;
            var deep = FindChildRecursive(child, targetName);
            if (deep != null) return deep;
        }
        return null;
    }
}

public class EnemyVisualRig : MonoBehaviour
{
    Transform fighterRoot;
    Quaternion baseLocalRot = Quaternion.identity;
    Vector3 lastPos;
    bool hasLastPos;

    public void Init(Transform root, Quaternion localRot)
    {
        fighterRoot = root;
        baseLocalRot = localRot;
        transform.localRotation = baseLocalRot;
        if (fighterRoot != null)
        {
            lastPos = fighterRoot.position;
            hasLastPos = true;
        }
    }

    void LateUpdate()
    {
        if (fighterRoot == null)
        {
            transform.localRotation = baseLocalRot;
            return;
        }

        Vector3 moveDir = fighterRoot.forward;
        if (hasLastPos)
        {
            Vector3 delta = fighterRoot.position - lastPos;
            if (delta.sqrMagnitude > 0.0001f)
                moveDir = delta.normalized;
            lastPos = fighterRoot.position;
        }
        else
        {
            lastPos = fighterRoot.position;
            hasLastPos = true;
        }

        if (transform.parent != null && moveDir.sqrMagnitude > 0.0001f)
        {
            transform.parent.rotation = Quaternion.LookRotation(moveDir, Vector3.up);
        }

        transform.localRotation = baseLocalRot;
    }
}

public class JetEngineVFX : MonoBehaviour
{
    Transform[] burnerMounts;
    ParticleSystem[] spawnedParticles;
    float[] baseEmissionRates;
    float[] baseStartSpeeds;
    bool isPlayer;

    public void Init(Transform[] mounts, bool playerJet, ParticleSystem afterburnerPrefab = null)
    {
        burnerMounts = mounts;
        isPlayer = playerJet;

        if (burnerMounts == null || afterburnerPrefab == null) return;

        spawnedParticles = new ParticleSystem[burnerMounts.Length];
        baseEmissionRates = new float[burnerMounts.Length];
        baseStartSpeeds = new float[burnerMounts.Length];

        for (int i = 0; i < burnerMounts.Length; i++)
        {
            if (burnerMounts[i] == null) continue;

            ParticleSystem ps = Object.Instantiate(afterburnerPrefab, burnerMounts[i], false);
            ps.transform.localPosition = Vector3.zero;
            ps.transform.localRotation = Quaternion.identity;

            spawnedParticles[i] = ps;
            baseEmissionRates[i] = ps.emission.rateOverTime.constant > 0f ? ps.emission.rateOverTime.constant : 55f;
            baseStartSpeeds[i] = ps.main.startSpeed.constant > 0f ? ps.main.startSpeed.constant : 35f;

            if (!ps.isPlaying) ps.Play();
        }
    }

    void Update()
    {
        if (spawnedParticles == null) return;

        float throttle = isPlayer && PlaneController.HasInstance ? PlaneController.Instance.Throttle01 : 0.80f;
        bool isBoost = isPlayer && (
            Input.GetKey(KeyCode.LeftShift) ||
            Input.GetKey(KeyCode.RightShift) ||
            GameInput.Throttle > 0.65f ||
            throttle > 0.85f
        );

        bool accelerating = !isPlayer || (
            Input.GetKey(KeyCode.W) ||
            GameInput.Throttle > 0.1f ||
            throttle > 0.55f ||
            isBoost
        );

        float intensity = accelerating ? (isBoost ? 2.1f : 1.35f) : 0.45f;

        for (int i = 0; i < spawnedParticles.Length; i++)
        {
            ParticleSystem ps = spawnedParticles[i];
            if (ps == null) continue;

            var emission = ps.emission;
            float baseRate = (baseEmissionRates != null && i < baseEmissionRates.Length) ? baseEmissionRates[i] : 55f;
            emission.rateOverTime = baseRate * intensity;

            var main = ps.main;
            float baseSpeed = (baseStartSpeeds != null && i < baseStartSpeeds.Length) ? baseStartSpeeds[i] : 35f;
            main.startSpeed = baseSpeed * Mathf.Lerp(0.75f, 1.65f, Mathf.Clamp01(throttle + (isBoost ? 0.35f : 0f)));
        }
    }
}