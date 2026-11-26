using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Singleton que construye una atmósfera cinematográfica estilo Ace Combat:
/// cielo procedural con horizonte cálido, luz direccional solar, niebla de distancia
/// y capas volumétricas ligeras de nubes a distintas altitudes.
/// </summary>
public class AtmosphereManager : Singleton<AtmosphereManager>
{
    [Header("Cielo y Niebla")]
    [SerializeField] Color skyZenithColor = new Color(0.11f, 0.28f, 0.56f);
    [SerializeField] Color skyHorizonColor = new Color(0.58f, 0.74f, 0.90f);
    [SerializeField] Color groundColor = new Color(0.16f, 0.20f, 0.24f);
    [SerializeField] float fogDensity = 0.00014f;

    [Header("Nubes Estilizadas")]
    [SerializeField] int cloudClusters = 45;
    [SerializeField] float cloudSpreadRadius = 6500f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (!HasInstance)
        {
            var go = new GameObject("AtmosphereManager");
            go.AddComponent<AtmosphereManager>();
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        SetupLightingAndSky();
        GenerateCloudLayer();
    }

    void SetupLightingAndSky()
    {
        // 1. Skybox procedural con horizonte luminoso
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            Material skyMat = new Material(skyShader);
            skyMat.SetFloat("_SunDisk", 2f); // High quality sun disk
            skyMat.SetFloat("_SunSize", 0.035f);
            skyMat.SetFloat("_SunSizeConvergence", 6f);
            skyMat.SetFloat("_AtmosphereThickness", 1.15f);
            skyMat.SetColor("_SkyTint", skyZenithColor);
            skyMat.SetColor("_GroundColor", groundColor);
            skyMat.SetFloat("_Exposure", 1.25f);
            RenderSettings.skybox = skyMat;
        }

        // 2. Iluminación ambiental Trilight para evitar sombras negras planas
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = skyHorizonColor * 0.85f;
        RenderSettings.ambientEquatorColor = skyHorizonColor * 0.65f;
        RenderSettings.ambientGroundColor = groundColor * 0.8f;

        // 3. Niebla atmosférica exponencial que suaviza el horizonte
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = skyHorizonColor;
        RenderSettings.fogDensity = fogDensity;

        // 4. Sol direccional con ángulo dorado de tarde
        Light sun = FindFirstObjectByType<Light>();
        if (sun == null || sun.type != LightType.Directional)
        {
            var sunGo = new GameObject("DirectionalSun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        sun.transform.rotation = Quaternion.Euler(28f, -42f, 0f);
        sun.color = new Color(1.0f, 0.94f, 0.84f);
        sun.intensity = 1.45f;
        sun.shadows = LightShadows.Soft;
    }

    void GenerateCloudLayer()
    {
        var cloudsRoot = new GameObject("AtmosphericClouds").transform;
        cloudsRoot.SetParent(transform, false);

        Material cloudMat = VisualUtil.Shared(new Color(0.96f, 0.97f, 1f, 0.92f));

        for (int i = 0; i < cloudClusters; i++)
        {
            Vector2 rnd = Random.insideUnitCircle * cloudSpreadRadius;
            float alt = Random.Range(450f, 1850f);
            var cluster = new GameObject($"CloudCluster_{i}").transform;
            cluster.SetParent(cloudsRoot, false);
            cluster.position = new Vector3(rnd.x, alt, rnd.y);
            cluster.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            int puffs = Random.Range(3, 6);
            for (int p = 0; p < puffs; p++)
            {
                Vector3 offset = new Vector3(Random.Range(-180f, 180f), Random.Range(-22f, 25f), Random.Range(-140f, 140f));
                Vector3 scale = new Vector3(Random.Range(220f, 480f), Random.Range(28f, 65f), Random.Range(180f, 380f));
                var puff = VisualUtil.CreatePrimitive(PrimitiveType.Sphere, "Puff", cluster.position + offset, scale, Color.white, cluster);
                var mr = puff.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = cloudMat;
                var col = puff.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
        }
    }
}