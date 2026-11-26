using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Singleton de HUD táctico estilo Ace Combat:
/// radar/minimapa rotatorio con objetivos, retícula con hitmarker de cañón,
/// caja de fijación de objetivo, flecha direccional fuera de cámara,
/// lead indicator predictivo, telemetría de vuelo, alerta de techo operativo
/// y estado de armas/maniobras.
/// </summary>
public class HUDManager : Singleton<HUDManager>
{
    Canvas hudCanvas;
    RectTransform canvasRect;

    // Retícula y puntería
    Image crosshair;
    Image hitmarkerX;
    RectTransform targetBox;
    Image targetBoxImg;
    Text targetBoxLabel;
    RectTransform leadCircle;
    Image leadCircleImg;
    Text offscreenArrowText;

    // Radar / Minimapa
    RectTransform radarRoot;
    readonly List<Image> radarBlips = new List<Image>();
    Sprite blipSprite;

    // Telemetría y estado
    Text flightTelemetryText;
    Text weaponText;
    Text missionStatusText;
    Text alertText;
    Image glocVignette;

    GameObject centerOverlayPanel;
    Text overlayTitleText;
    Text overlaySubtitleText;

    const float RadarDiameter = 220f;
    const float RadarRangeMeters = 3500f;

    static readonly Color HudGreen = new Color(0.22f, 1.0f, 0.48f, 0.90f);
    static readonly Color HudRed = new Color(1.0f, 0.22f, 0.20f, 0.95f);
    static readonly Color HudAmber = new Color(1.0f, 0.82f, 0.22f, 0.95f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (!HasInstance)
        {
            var go = new GameObject("HUDManager");
            go.AddComponent<HUDManager>();
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        BuildHUD();
    }

    void BuildHUD()
    {
        var existing = GameObject.Find("TacticalHUDCanvas");
        if (existing != null) Destroy(existing);

        var canvasGO = new GameObject("TacticalHUDCanvas");
        canvasGO.transform.SetParent(transform, false);
        hudCanvas = canvasGO.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 100;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();
        canvasRect = canvasGO.GetComponent<RectTransform>();

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Consolas", 18);

        // 1. Viñeta G-LOC
        glocVignette = CreateImage("GLocVignette", canvasRect, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
        glocVignette.rectTransform.anchorMin = Vector2.zero;
        glocVignette.rectTransform.anchorMax = Vector2.one;
        glocVignette.rectTransform.sizeDelta = Vector2.zero;

        // 2. Retícula central + Hitmarker
        crosshair = CreateImage("Crosshair", canvasRect, Vector2.zero, new Vector2(36f, 36f), HudGreen);
        crosshair.sprite = CreateRingSprite(64, 4, true);

        hitmarkerX = CreateImage("Hitmarker", canvasRect, Vector2.zero, new Vector2(54f, 54f), new Color(1f, 0.35f, 0.1f, 0f));
        hitmarkerX.sprite = CreateCrossSprite(64, 5);

        // 3. Caja de objetivo fijado
        var boxGO = new GameObject("TargetBox");
        boxGO.transform.SetParent(canvasRect, false);
        targetBox = boxGO.AddComponent<RectTransform>();
        targetBox.sizeDelta = new Vector2(74f, 74f);
        targetBoxImg = boxGO.AddComponent<Image>();
        targetBoxImg.sprite = CreateBoxSprite(64, 4);
        targetBoxImg.color = HudGreen;

        targetBoxLabel = CreateText("TargetLabel", targetBox, new Vector2(0f, -52f), new Vector2(240f, 40f), 15, TextAnchor.UpperCenter, HudGreen, uiFont);
        boxGO.SetActive(false);

        // 4. Indicador de dirección fuera de pantalla
        offscreenArrowText = CreateText("OffscreenTarget", canvasRect, new Vector2(0f, -430f), new Vector2(650f, 50f), 20, TextAnchor.MiddleCenter, HudAmber, uiFont);

        // 5. Círculo predictivo para cañón (Lead Indicator)
        var leadGO = new GameObject("LeadCircle");
        leadGO.transform.SetParent(canvasRect, false);
        leadCircle = leadGO.AddComponent<RectTransform>();
        leadCircle.sizeDelta = new Vector2(32f, 32f);
        leadCircleImg = leadGO.AddComponent<Image>();
        leadCircleImg.sprite = CreateRingSprite(64, 5, false);
        leadCircleImg.color = HudAmber;
        leadGO.SetActive(false);

        // 6. Radar / Minimapa circular (esquina inferior izquierda)
        BuildRadar(uiFont);

        // 7. Telemetría, armas y estado de misión
        flightTelemetryText = CreateText("TelemetryLeft", canvasRect, new Vector2(-720f, 65f), new Vector2(380f, 220f), 21, TextAnchor.MiddleLeft, HudGreen, uiFont);
        weaponText = CreateText("WeaponsRight", canvasRect, new Vector2(710f, -20f), new Vector2(400f, 300f), 20, TextAnchor.MiddleRight, HudGreen, uiFont);
        missionStatusText = CreateText("MissionTop", canvasRect, new Vector2(0f, 485f), new Vector2(600f, 50f), 22, TextAnchor.MiddleCenter, HudGreen, uiFont);
        alertText = CreateText("Alerts", canvasRect, new Vector2(0f, 175f), new Vector2(720f, 60f), 28, TextAnchor.MiddleCenter, HudRed, uiFont);

        // 8. Pantalla central (Inicio / Derribo / Victoria)
        var panelGO = new GameObject("CenterOverlay");
        panelGO.transform.SetParent(canvasRect, false);
        var panelRect = panelGO.AddComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(880f, 350f);
        var panelBg = panelGO.AddComponent<Image>();
        panelBg.color = new Color(0.04f, 0.08f, 0.14f, 0.82f);

        overlayTitleText = CreateText("OverlayTitle", panelRect, new Vector2(0f, 70f), new Vector2(820f, 80f), 44, TextAnchor.MiddleCenter, HudGreen, uiFont);
        overlaySubtitleText = CreateText("OverlaySub", panelRect, new Vector2(0f, -45f), new Vector2(820f, 160f), 21, TextAnchor.MiddleCenter, Color.white, uiFont);
        centerOverlayPanel = panelGO;
    }

    void BuildRadar(Font uiFont)
    {
        var rGO = new GameObject("TacticalRadar");
        rGO.transform.SetParent(canvasRect, false);
        radarRoot = rGO.AddComponent<RectTransform>();
        radarRoot.anchoredPosition = new Vector2(-785f, -365f);
        radarRoot.sizeDelta = new Vector2(RadarDiameter, RadarDiameter);

        var bg = rGO.AddComponent<Image>();
        bg.sprite = CreateDiscSprite(128);
        bg.color = new Color(0.03f, 0.10f, 0.07f, 0.72f);

        var outerRing = CreateImage("RadarOuterRing", radarRoot, Vector2.zero, new Vector2(RadarDiameter, RadarDiameter), HudGreen);
        outerRing.sprite = CreateRingSprite(128, 3, false);

        var innerRing = CreateImage("RadarInnerRing", radarRoot, Vector2.zero, new Vector2(RadarDiameter * 0.5f, RadarDiameter * 0.5f), new Color(0.22f, 1.0f, 0.48f, 0.35f));
        innerRing.sprite = CreateRingSprite(128, 2, false);

        var coneL = CreateImage("ConeL", radarRoot, new Vector2(-24f, 44f), new Vector2(2f, 95f), new Color(0.22f, 1.0f, 0.48f, 0.40f));
        coneL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 28f);
        var coneR = CreateImage("ConeR", radarRoot, new Vector2(24f, 44f), new Vector2(2f, 95f), new Color(0.22f, 1.0f, 0.48f, 0.40f));
        coneR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -28f);

        blipSprite = CreateDiscSprite(32);
        var playerDot = CreateImage("PlayerDot", radarRoot, Vector2.zero, new Vector2(10f, 10f), Color.white);
        playerDot.sprite = blipSprite;

        CreateText("RadarLabel", radarRoot, new Vector2(0f, -RadarDiameter * 0.5f - 16f), new Vector2(200f, 26f), 14, TextAnchor.MiddleCenter, HudGreen, uiFont).text = "RADAR 3.5 KM";
    }

    void Update()
    {
        if (!IsPrimary || hudCanvas == null) return;

        var gm = GameManager.Instance;
        var player = PlaneController.Instance;
        var wm = WeaponManager.Instance;
        var lockSys = TargetLockSystem.Instance;
        var waves = WaveManager.Instance;
        var cam = Camera.main;

        bool isPlaying = gm != null && gm.State == GameState.Playing && player != null && player.IsAlive;

        if (gm != null)
        {
            if (gm.State == GameState.Ready)
            {
                centerOverlayPanel.SetActive(true);
                overlayTitleText.color = HudGreen;
                overlayTitleText.text = "COMBATE AÉREO TÁCTICO";
                overlaySubtitleText.text =
                    "Presiona ESPACIO o Gatillo del Yoke para despegar\n\n" +
                    "Cañón Vulcan: Gatillo / Espacio   |   Misiles: Botón 1 / Clic Der.\n" +
                    "Cambiar Objetivo: C1 / Z / Tab   |   Giro 180°: C2 / V   |   Bengalas: X\n" +
                    "F1: Diagnóstico Yoke   |   F2: Calibrar Controles";
            }
            else if (gm.State == GameState.Playing)
            {
                centerOverlayPanel.SetActive(false);
            }
            else if (player != null && !player.IsAlive)
            {
                centerOverlayPanel.SetActive(true);
                overlayTitleText.color = HudRed;
                overlayTitleText.text = "CAZA DERRIBADO";
                overlaySubtitleText.text = $"Bajas confirmadas: {(waves != null ? waves.Kills : 0)}\n\nPresiona R o Gatillo del Yoke para volver a despegar";
            }
            else
            {
                centerOverlayPanel.SetActive(true);
                overlayTitleText.color = HudAmber;
                overlayTitleText.text = "CIELOS DESPEJADOS — MISIÓN CUMPLIDA";
                overlaySubtitleText.text = $"Escuadrón enemigo eliminado ({(waves != null ? waves.Kills : 0)} derribos)\n\nPresiona R o Gatillo del Yoke para jugar de nuevo";
            }
        }

        bool hitFlash = wm != null && wm.HitMarkerTimer > 0f;
        if (crosshair != null)
            crosshair.color = hitFlash ? new Color(1f, 0.35f, 0.1f, 1f) : HudGreen;
        if (hitmarkerX != null)
            hitmarkerX.color = new Color(1f, 0.38f, 0.1f, hitFlash ? 0.95f : 0f);

        if (radarRoot != null)
            radarRoot.gameObject.SetActive(isPlaying);

        if (!isPlaying)
        {
            if (targetBox != null) targetBox.gameObject.SetActive(false);
            if (leadCircle != null) leadCircle.gameObject.SetActive(false);
            if (alertText != null) alertText.text = "";
            if (offscreenArrowText != null) offscreenArrowText.text = "";
            if (glocVignette != null) glocVignette.color = Color.clear;
            return;
        }

        if (glocVignette != null)
            glocVignette.color = new Color(0f, 0f, 0f, Mathf.Clamp01(player.GLocFactor * 0.72f));

        float knots = player.Speed * 1.94384f;
        float altFeet = player.Altitude * 3.28084f;
        float hp = player.HealthComp != null ? player.HealthComp.CurrentHealth : 100f;
        flightTelemetryText.text =
            $"VELOCIDAD : {knots:0} KTS ({player.Throttle01 * 100f:0}%)\n" +
            $"ALTITUD   : {altFeet:0} FT\n" +
            $"FUERZA G  : {player.CurrentG:0.0} G\n" +
            $"INTEGRIDAD: {hp:0}%";

        if (wm != null)
        {
            string mslReload = wm.CurrentMissiles < wm.MaxMissiles ? $" ({wm.ReloadProgress * 100f:0}%)" : " [LISTO]";
            string flareStatus = wm.FlareCooldownRemaining > 0f ? $" ({wm.FlareCooldownRemaining:0.0}s)" : " [LISTO]";
            string uTurnStatus = player.ManeuverCooldownRemaining > 0f ? $"RECARGA {player.ManeuverCooldownRemaining:0.0}s" : "LISTO [C2]";

            weaponText.text =
                $"CAÑÓN VULCAN : ILIMITADO\n" +
                $"MISILES AIM  : {wm.CurrentMissiles}/{wm.MaxMissiles}{mslReload}\n" +
                $"BENGALAS [X] : {wm.CurrentFlares}/{wm.MaxFlares}{flareStatus}\n" +
                $"GIRO 180°    : {uTurnStatus}";
        }

        if (waves != null)
        {
            missionStatusText.text = $"OLEADA {waves.CurrentWave}/{waves.TotalWaves}   |   ENEMIGOS: {waves.RemainingInWave}   |   BAJAS: {waves.Kills}";
        }

        bool blink = Mathf.PingPong(Time.unscaledTime * 5f, 1f) > 0.4f;
        if (HomingMissile.AnyEnemyMissileIncoming)
        {
            alertText.color = HudRed;
            alertText.text = blink ? "⚠ MISSILE ALERT — USA BENGALAS [X] O GIRO 180° [C2] ⚠" : "";
        }
        else if (player.IsStalling)
        {
            alertText.color = HudAmber;
            alertText.text = blink ? "⚠ STALL WARNING — AUMENTA POTENCIA ⚠" : "";
        }
        else if (player.IsNearCeiling)
        {
            alertText.color = HudAmber;
            alertText.text = blink ? "⚠ TECHO OPERATIVO ALCANZADO — DESCIENDE ⚠" : "";
        }
        else
        {
            alertText.text = "";
        }

        UpdateRadarBlips(player, lockSys);
        UpdateTargetIndicators(cam, player, lockSys);
    }

    void UpdateRadarBlips(PlaneController player, TargetLockSystem lockSys)
    {
        if (radarRoot == null) return;

        var enemies = EnemyFighter.ActiveEnemies;
        while (radarBlips.Count < enemies.Count)
        {
            var blip = CreateImage($"RadarBlip_{radarBlips.Count}", radarRoot, Vector2.zero, new Vector2(10f, 10f), HudRed);
            blip.sprite = blipSprite;
            radarBlips.Add(blip);
        }

        float maxRadiusPx = (RadarDiameter * 0.5f) - 10f;
        Vector3 flatFwd = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
        flatFwd.Normalize();
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatFwd).normalized;

        for (int i = 0; i < radarBlips.Count; i++)
        {
            if (i >= enemies.Count || enemies[i] == null || !enemies[i].HealthComp.IsAlive)
            {
                radarBlips[i].gameObject.SetActive(false);
                continue;
            }

            radarBlips[i].gameObject.SetActive(true);
            Vector3 offset = enemies[i].transform.position - player.transform.position;
            float xMeters = Vector3.Dot(offset, flatRight);
            float zMeters = Vector3.Dot(offset, flatFwd);

            Vector2 norm = new Vector2(xMeters / RadarRangeMeters, zMeters / RadarRangeMeters);
            if (norm.magnitude > 1f) norm.Normalize();

            radarBlips[i].rectTransform.anchoredPosition = norm * maxRadiusPx;

            bool isSelected = lockSys != null && lockSys.CurrentTarget == enemies[i];
            radarBlips[i].color = isSelected ? HudAmber : HudRed;
            radarBlips[i].rectTransform.sizeDelta = isSelected ? new Vector2(14f, 14f) : new Vector2(9f, 9f);
        }
    }

    void UpdateTargetIndicators(Camera cam, PlaneController player, TargetLockSystem lockSys)
    {
        if (cam == null || lockSys == null || lockSys.CurrentTarget == null)
        {
            targetBox.gameObject.SetActive(false);
            leadCircle.gameObject.SetActive(false);
            offscreenArrowText.text = "";
            return;
        }

        EnemyFighter tgt = lockSys.CurrentTarget;
        float dist = Vector3.Distance(player.transform.position, tgt.transform.position);
        Vector3 localDir = player.transform.InverseTransformPoint(tgt.transform.position);
        Vector3 screenPos = cam.WorldToScreenPoint(tgt.transform.position);

        bool onScreen = screenPos.z > 0f &&
                        screenPos.x >= 0f && screenPos.x <= Screen.width &&
                        screenPos.y >= 0f && screenPos.y <= Screen.height;

        if (!onScreen)
        {
            targetBox.gameObject.SetActive(false);
            leadCircle.gameObject.SetActive(false);

            string dirHint = localDir.z < 0f ? "DETRÁS DE TI (USA C2 PARA GIRO 180°)" : (localDir.x < 0f ? "◄ A LA IZQUIERDA" : "A LA DERECHA ►");
            offscreenArrowText.text = $"OBJETIVO FIJADO [{tgt.name}]: {dist:0}m — {dirHint}";
            return;
        }

        offscreenArrowText.text = "";
        targetBox.gameObject.SetActive(true);
        targetBox.position = screenPos;

        bool inMissileRange = lockSys.IsLocked && dist <= 1850f;
        Color boxColor = inMissileRange ? HudRed : (lockSys.IsLocked ? HudAmber : HudGreen);
        targetBoxImg.color = boxColor;
        targetBoxLabel.color = boxColor;

        string stateTag = inMissileRange ? "SHOOT" : (lockSys.IsLocked ? "LOCK" : "TGT");
        targetBoxLabel.text = $"{stateTag}  {dist:0}m";

        if (dist <= 1150f)
        {
            float bulletFlightTime = dist / 750f;
            Vector3 leadWorld = tgt.transform.position + tgt.Velocity * bulletFlightTime;
            Vector3 leadScreen = cam.WorldToScreenPoint(leadWorld);
            if (leadScreen.z > 0f)
            {
                leadCircle.gameObject.SetActive(true);
                leadCircle.position = leadScreen;
                leadCircleImg.color = dist <= 850f ? HudAmber : new Color(1f, 0.82f, 0.22f, 0.45f);
            }
            else
            {
                leadCircle.gameObject.SetActive(false);
            }
        }
        else
        {
            leadCircle.gameObject.SetActive(false);
        }
    }

    static Image CreateImage(string name, RectTransform parent, Vector2 anchoredPos, Vector2 size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    static Text CreateText(string name, RectTransform parent, Vector2 anchoredPos, Vector2 size, int fontSize, TextAnchor align, Color color, Font font)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        var txt = go.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.alignment = align;
        txt.color = color;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return txt;
    }

    static Sprite CreateDiscSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        float c = (size - 1) * 0.5f;
        float r = c - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                tex.SetPixel(x, y, d <= r ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static Sprite CreateRingSprite(int size, int thickness, bool withCenterDot)
    {
        var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        float c = (size - 1) * 0.5f;
        float outerR = c - 1f;
        float innerR = outerR - thickness;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                bool onRing = d <= outerR && d >= innerR;
                bool onDot = withCenterDot && d <= 2.5f;
                tex.SetPixel(x, y, (onRing || onDot) ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static Sprite CreateBoxSprite(int size, int thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        int corner = size / 4;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool border = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness;
                bool inCorner = (x < corner || x >= size - corner) && (y < corner || y >= size - corner);
                tex.SetPixel(x, y, (border && inCorner) ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static Sprite CreateCrossSprite(int size, int thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - c);
                float dy = Mathf.Abs(y - c);
                bool onDiag = Mathf.Abs(dx - dy) <= thickness * 0.6f && dx >= 6f && dx <= c - 3f;
                tex.SetPixel(x, y, onDiag ? Color.white : Color.clear);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}