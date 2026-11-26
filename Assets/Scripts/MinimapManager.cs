using System.Collections.Generic;
using UnityEngine;

public class MinimapManager : Singleton<MinimapManager>
{
    [SerializeField] int textureSize = 320;
    [SerializeField] float radarRange = 2800f;

    RenderTexture texture;
    Camera cam;
    Transform playerIcon;
    Transform baseIcon;
    readonly Dictionary<EnemyFighter, GameObject> enemyIcons = new Dictionary<EnemyFighter, GameObject>();
    readonly List<EnemyFighter> staleKeys = new List<EnemyFighter>();

    public RenderTexture Texture
    {
        get
        {
            if (texture == null)
            {
                texture = new RenderTexture(textureSize, textureSize, 16, RenderTextureFormat.ARGB32);
                texture.name = "RadarRT";
                texture.Create();
            }
            return texture;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        var go = new GameObject("RadarCamera");
        go.transform.SetParent(transform, false);
        cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = radarRange;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.08f, 0.06f);
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 2000f;
        cam.depth = -10f;
        cam.allowHDR = false;
        cam.cullingMask = 1 << VisualUtil.MinimapLayer;
        cam.targetTexture = Texture;

        CreateStaticIcons();
    }

    void CreateStaticIcons()
    {
        // Icono del jugador (flecha cian en el centro del radar)
        var p = new GameObject("RadarPlayer").transform;
        p.SetParent(transform, false);
        VisualUtil.CreatePrimitive(PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(45f, 1f, 160f), new Color(0.2f, 1f, 0.9f), p);
        VisualUtil.CreatePrimitive(PrimitiveType.Cube, "Wings", new Vector3(0f, 0f, -15f), new Vector3(170f, 1f, 45f), new Color(0.2f, 1f, 0.9f), p);
        MakeIcon(p.gameObject);
        playerIcon = p;

        // Icono de la base aérea en (0, 0, 0)
        var b = VisualUtil.CreatePrimitive(PrimitiveType.Cube, "RadarBase", new Vector3(0f, 500f, 0f),
            new Vector3(140f, 1f, 520f), new Color(0.25f, 0.65f, 1f));
        MakeIcon(b);
        b.transform.SetParent(transform, true);
        baseIcon = b.transform;
    }

    static void MakeIcon(GameObject go)
    {
        VisualUtil.SetLayerRecursive(go, VisualUtil.MinimapLayer);
        VisualUtil.StripShadows(go);
    }

    void LateUpdate()
    {
        var player = PlaneController.Instance;
        if (player == null) return;

        Vector3 pp = player.transform.position;
        float yaw = player.transform.eulerAngles.y;

        // Cámara del radar centrada en el jugador y rotando con su rumbo
        cam.transform.position = new Vector3(pp.x, 1200f, pp.z);
        cam.transform.rotation = Quaternion.Euler(90f, yaw, 0f);

        if (playerIcon != null)
        {
            playerIcon.position = new Vector3(pp.x, 800f, pp.z);
            playerIcon.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        SyncEnemyIcons(pp);
    }

    void SyncEnemyIcons(Vector3 playerPos)
    {
        // Crear o actualizar iconos de enemigos activos
        foreach (var enemy in EnemyFighter.ActiveEnemies)
        {
            if (enemy == null || !enemy.HealthComp.IsAlive) continue;

            if (!enemyIcons.TryGetValue(enemy, out var icon) || icon == null)
            {
                icon = VisualUtil.CreatePrimitive(PrimitiveType.Cube, "BanditIcon", Vector3.zero,
                    new Vector3(110f, 1f, 110f), new Color(1f, 0.2f, 0.2f));
                MakeIcon(icon);
                icon.transform.SetParent(transform, true);
                enemyIcons[enemy] = icon;
            }

            Vector3 ep = enemy.transform.position;
            // Limitar posición al borde del radar si está más lejos que radarRange
            Vector2 delta = new Vector2(ep.x - playerPos.x, ep.z - playerPos.z);
            if (delta.magnitude > radarRange * 0.92f)
                delta = delta.normalized * (radarRange * 0.92f);

            icon.transform.position = new Vector3(playerPos.x + delta.x, 750f, playerPos.z + delta.y);
            icon.transform.rotation = Quaternion.Euler(0f, enemy.transform.eulerAngles.y + 45f, 0f);

            bool isTarget = TargetLockSystem.HasInstance && TargetLockSystem.Instance.CurrentTarget == enemy;
            VisualUtil.SetColor(icon.GetComponent<Renderer>(), isTarget ? new Color(1f, 0.9f, 0.1f) : new Color(1f, 0.2f, 0.2f));
        }

        // Limpiar iconos de enemigos destruidos
        staleKeys.Clear();
        foreach (var kv in enemyIcons)
        {
            if (kv.Key == null || !kv.Key.HealthComp.IsAlive)
            {
                if (kv.Value != null) Destroy(kv.Value);
                staleKeys.Add(kv.Key);
            }
        }
        foreach (var k in staleKeys) enemyIcons.Remove(k);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (texture != null)
        {
            texture.Release();
            Destroy(texture);
        }
    }
}