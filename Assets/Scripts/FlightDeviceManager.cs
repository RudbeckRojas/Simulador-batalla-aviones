using System;
using System.Collections.Generic;
using UnityEngine;

public enum FlightAxis { Roll, Pitch, Throttle }

[Serializable]
public class AxisBinding
{
    public string axisName;
    public float min;
    public float center;
    public float max;
    public bool invert;

    public bool Valid => !string.IsNullOrEmpty(axisName);
}

[Serializable]
public class DigitalTriggerBinding
{
    public bool isAxis;
    public int buttonIndex = -1;
    public string axisName = "";
    public int axisSign = 1;

    public bool Valid => isAxis ? !string.IsNullOrEmpty(axisName) : buttonIndex >= 0;

    public override string ToString()
    {
        if (!Valid) return "sin asignar";
        return isAxis ? $"{axisName} ({(axisSign > 0 ? "+" : "-")})" : $"Botón {buttonIndex}";
    }
}

[DefaultExecutionOrder(-100)]
public class FlightDeviceManager : Singleton<FlightDeviceManager>
{
    [Header("Respuesta del yoke")]
    [SerializeField, Range(0f, 0.3f)] float deadZone = 0.04f;
    [SerializeField, Range(1f, 2.5f)] float responseExponent = 1.1f;

    public float Roll { get; private set; }
    public float Pitch { get; private set; }
    public float Throttle01 { get; private set; }
    public bool HasRoll { get; private set; }
    public bool HasPitch { get; private set; }
    public bool HasThrottle { get; private set; }

    const string PrefsPrefix = "SimCaza_Axis_";
    const string PrefsCycleTrig = "SimCaza_Trig_RollEvade"; // Reutiliza el slot ya guardado de C1
    const string PrefsUTurnTrig = "SimCaza_Trig_UTurnEvade";

    static readonly string[] CandidateAxes =
    {
        "JoyAxis1", "JoyAxis2", "JoyAxis3", "JoyAxis4", "JoyAxis5",
        "JoyAxis6", "JoyAxis7", "JoyAxis8", "JoyAxis9", "JoyAxis10"
    };

    enum Step { None, RollRest, RollPos, RollNeg, PitchRest, PitchPos, PitchNeg, ThrMin, ThrMax }

    readonly Dictionary<FlightAxis, AxisBinding> bindings = new Dictionary<FlightAxis, AxisBinding>();
    readonly HashSet<string> availableAxes = new HashSet<string>();
    readonly Dictionary<string, float> prevAxisVals = new Dictionary<string, float>();

    DigitalTriggerBinding cycleTargetTrigger = new DigitalTriggerBinding { isAxis = false, buttonIndex = 4 };
    DigitalTriggerBinding uTurnEvadeTrigger = new DigitalTriggerBinding { isAxis = false, buttonIndex = 5 };
    DigitalTriggerBinding lastDetectedTrigger = new DigitalTriggerBinding();

    bool showOverlay;
    Step step = Step.None;
    Dictionary<string, float> snapA, snapB, snapC;
    string message = "";
    float messageUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoCreate()
    {
        if (!HasInstance)
        {
            var go = new GameObject("FlightDeviceManager_Persistent");
            DontDestroyOnLoad(go);
            go.AddComponent<FlightDeviceManager>();
        }
    }

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        ProbeAvailableAxes();
        LoadBindings();
    }

    protected override void OnDestroy()
    {
        if (IsPrimary)
        {
            GameInput.AnalogRoll = 0f;
            GameInput.AnalogPitch = 0f;
            GameInput.ThrottleLever = -1f;
            GameInput.Blocked = false;
            GameInput.ExtraConfirm = false;
            GameInput.ExtraRestart = false;
            GameInput.ExtraCycleTarget = false;
            GameInput.ExtraEvadeUTurn = false;
        }
        base.OnDestroy();
    }

    void ProbeAvailableAxes()
    {
        availableAxes.Clear();
        prevAxisVals.Clear();
        foreach (var ax in CandidateAxes)
        {
            try
            {
                float v = Input.GetAxisRaw(ax);
                availableAxes.Add(ax);
                prevAxisVals[ax] = v;
            }
            catch (ArgumentException) { }
        }
    }

    void LoadBindings()
    {
        foreach (FlightAxis axis in Enum.GetValues(typeof(FlightAxis)))
        {
            string key = PrefsPrefix + axis;
            AxisBinding b = null;
            if (PlayerPrefs.HasKey(key))
            {
                try { b = JsonUtility.FromJson<AxisBinding>(PlayerPrefs.GetString(key)); }
                catch { b = null; }
            }
            bindings[axis] = (b != null && b.Valid) ? b : null;
        }

        if (PlayerPrefs.HasKey(PrefsCycleTrig))
        {
            try { cycleTargetTrigger = JsonUtility.FromJson<DigitalTriggerBinding>(PlayerPrefs.GetString(PrefsCycleTrig)); }
            catch { }
        }
        if (PlayerPrefs.HasKey(PrefsUTurnTrig))
        {
            try { uTurnEvadeTrigger = JsonUtility.FromJson<DigitalTriggerBinding>(PlayerPrefs.GetString(PrefsUTurnTrig)); }
            catch { }
        }
    }

    void SaveBinding(FlightAxis axis, AxisBinding b)
    {
        bindings[axis] = b;
        PlayerPrefs.SetString(PrefsPrefix + axis, JsonUtility.ToJson(b));
        PlayerPrefs.Save();
    }

    void ResetBindings()
    {
        foreach (FlightAxis axis in Enum.GetValues(typeof(FlightAxis)))
        {
            PlayerPrefs.DeleteKey(PrefsPrefix + axis);
            bindings[axis] = null;
        }
        PlayerPrefs.DeleteKey(PrefsCycleTrig);
        PlayerPrefs.DeleteKey(PrefsUTurnTrig);
        cycleTargetTrigger = new DigitalTriggerBinding { isAxis = false, buttonIndex = 4 };
        uTurnEvadeTrigger = new DigitalTriggerBinding { isAxis = false, buttonIndex = 5 };
        PlayerPrefs.Save();
        Say("Calibración borrada. Presiona F2 para calibrar de nuevo.");
    }

    bool IsAxisUsedForFlight(string ax)
    {
        foreach (var kv in bindings)
        {
            if (kv.Value != null && kv.Value.axisName == ax)
                return true;
        }
        return false;
    }

    bool CheckTriggerPressed(DigitalTriggerBinding trig)
    {
        if (trig == null || !trig.Valid) return false;
        if (!trig.isAxis)
            return trig.buttonIndex >= 0 && trig.buttonIndex < 20 && Input.GetKeyDown(KeyCode.JoystickButton0 + trig.buttonIndex);

        if (!availableAxes.Contains(trig.axisName)) return false;
        float cur = Input.GetAxisRaw(trig.axisName);
        float prev = prevAxisVals.TryGetValue(trig.axisName, out float pv) ? pv : 0f;
        return trig.axisSign > 0 ? (prev <= 0.5f && cur > 0.5f) : (prev >= -0.5f && cur < -0.5f);
    }

    void DetectAnyHardwarePulse()
    {
        for (int i = 0; i < 20; i++)
        {
            if (Input.GetKeyDown(KeyCode.JoystickButton0 + i))
                lastDetectedTrigger = new DigitalTriggerBinding { isAxis = false, buttonIndex = i };
        }

        foreach (var ax in availableAxes)
        {
            if (IsAxisUsedForFlight(ax)) continue;
            float cur = Input.GetAxisRaw(ax);
            float prev = prevAxisVals.TryGetValue(ax, out float pv) ? pv : 0f;

            if (prev <= 0.5f && cur > 0.5f)
                lastDetectedTrigger = new DigitalTriggerBinding { isAxis = true, axisName = ax, axisSign = 1 };
            else if (prev >= -0.5f && cur < -0.5f)
                lastDetectedTrigger = new DigitalTriggerBinding { isAxis = true, axisName = ax, axisSign = -1 };
        }
    }

    void Update()
    {
        if (!IsPrimary) return;

        DetectAnyHardwarePulse();

        if (Input.GetKeyDown(KeyCode.F1)) showOverlay = !showOverlay;
        if (Input.GetKeyDown(KeyCode.F2) && step == Step.None && (!GameManager.HasInstance || GameManager.Instance.State != GameState.Playing))
            StartWizard();
        if (Input.GetKeyDown(KeyCode.F3) && step == Step.None)
            ResetBindings();

        if (showOverlay && lastDetectedTrigger != null && lastDetectedTrigger.Valid)
        {
            if (Input.GetKeyDown(KeyCode.F4))
            {
                cycleTargetTrigger = JsonUtility.FromJson<DigitalTriggerBinding>(JsonUtility.ToJson(lastDetectedTrigger));
                PlayerPrefs.SetString(PrefsCycleTrig, JsonUtility.ToJson(cycleTargetTrigger));
                PlayerPrefs.Save();
                Say($"Cambiar Objetivo asignado a {cycleTargetTrigger}");
            }
            if (Input.GetKeyDown(KeyCode.F5))
            {
                uTurnEvadeTrigger = JsonUtility.FromJson<DigitalTriggerBinding>(JsonUtility.ToJson(lastDetectedTrigger));
                PlayerPrefs.SetString(PrefsUTurnTrig, JsonUtility.ToJson(uTurnEvadeTrigger));
                PlayerPrefs.Save();
                Say($"Giro Drástico 180° asignado a {uTurnEvadeTrigger}");
            }
        }

        if (step != Step.None)
            HandleWizardKeys();

        ReadAxes();

        GameInput.Blocked = step != Step.None;
        GameInput.AnalogRoll = HasRoll ? Roll : 0f;
        GameInput.AnalogPitch = HasPitch ? Pitch : 0f;
        GameInput.ThrottleLever = HasThrottle ? Throttle01 : -1f;

        GameInput.ExtraCycleTarget = step == Step.None && CheckTriggerPressed(cycleTargetTrigger);
        GameInput.ExtraEvadeUTurn = step == Step.None && CheckTriggerPressed(uTurnEvadeTrigger);

        bool btn0 = step == Step.None && Input.GetKeyDown(KeyCode.JoystickButton0);
        GameInput.ExtraConfirm = btn0;
        GameInput.ExtraRestart = btn0;

        foreach (var ax in availableAxes)
            prevAxisVals[ax] = Input.GetAxisRaw(ax);
    }

    void ReadAxes()
    {
        HasRoll = ReadCentered(FlightAxis.Roll, out float r);
        Roll = HasRoll ? Shape(r) : 0f;

        HasPitch = ReadCentered(FlightAxis.Pitch, out float p);
        Pitch = HasPitch ? Shape(p) : 0f;

        HasThrottle = ReadLever(out float t);
        Throttle01 = t;
    }

    bool ReadCentered(FlightAxis axis, out float n)
    {
        n = 0f;
        if (!bindings.TryGetValue(axis, out var b) || b == null || !availableAxes.Contains(b.axisName))
            return false;

        float v = Input.GetAxisRaw(b.axisName);
        n = v >= b.center
            ? (v - b.center) / Mathf.Max(b.max - b.center, 1e-4f)
            : (v - b.center) / Mathf.Max(b.center - b.min, 1e-4f);
        n = Mathf.Clamp(n, -1f, 1f);
        if (b.invert) n = -n;
        return true;
    }

    bool ReadLever(out float n)
    {
        n = 0f;
        if (!bindings.TryGetValue(FlightAxis.Throttle, out var b) || b == null || !availableAxes.Contains(b.axisName))
            return false;

        float v = Input.GetAxisRaw(b.axisName);
        n = Mathf.InverseLerp(b.min, b.max, v);
        if (b.invert) n = 1f - n;
        n = Mathf.InverseLerp(0.02f, 0.98f, n);
        return true;
    }

    float Shape(float x)
    {
        float a = Mathf.Abs(x);
        if (a < deadZone) return 0f;
        a = (a - deadZone) / (1f - deadZone);
        a = Mathf.Pow(a, responseExponent);
        return Mathf.Sign(x) * a;
    }

    Dictionary<string, float> Snapshot()
    {
        var s = new Dictionary<string, float>();
        foreach (var ax in availableAxes)
            s[ax] = Input.GetAxisRaw(ax);
        return s;
    }

    static string BestAxis(Dictionary<string, float> a, Dictionary<string, float> b, string ex1, string ex2)
    {
        string best = null;
        float bestDelta = 0.20f;
        foreach (var kv in b)
        {
            if (kv.Key == ex1 || kv.Key == ex2) continue;
            if (!a.TryGetValue(kv.Key, out float av)) continue;
            float delta = Mathf.Abs(kv.Value - av);
            if (delta > bestDelta) { bestDelta = delta; best = kv.Key; }
        }
        return best;
    }

    void StartWizard()
    {
        ProbeAvailableAxes();
        if (availableAxes.Count == 0)
        {
            Say("Ejecuta primero: Tools > Simulador Cazas > Configurar Ejes Yoke (InputManager)");
            return;
        }
        showOverlay = true;
        step = Step.RollRest;
    }

    void HandleWizardKeys()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            step = Step.None;
            Say("Calibración cancelada.");
            return;
        }
        if (Input.GetKeyDown(KeyCode.Backspace))
        {
            if (step <= Step.RollNeg) step = Step.PitchRest;
            else if (step <= Step.PitchNeg) step = Step.ThrMin;
            else FinishWizard();
            return;
        }
        if (!Input.GetKeyDown(KeyCode.C)) return;

        switch (step)
        {
            case Step.RollRest: snapA = Snapshot(); step = Step.RollPos; break;
            case Step.RollPos: snapB = Snapshot(); step = Step.RollNeg; break;
            case Step.RollNeg:
                snapC = Snapshot();
                FinishCentered(FlightAxis.Roll, "", "");
                step = Step.PitchRest;
                break;

            case Step.PitchRest: snapA = Snapshot(); step = Step.PitchPos; break;
            case Step.PitchPos: snapB = Snapshot(); step = Step.PitchNeg; break;
            case Step.PitchNeg:
                snapC = Snapshot();
                string exRoll = bindings[FlightAxis.Roll] != null ? bindings[FlightAxis.Roll].axisName : "";
                FinishCentered(FlightAxis.Pitch, exRoll, "");
                step = Step.ThrMin;
                break;

            case Step.ThrMin: snapA = Snapshot(); step = Step.ThrMax; break;
            case Step.ThrMax:
                snapB = Snapshot();
                FinishLever();
                FinishWizard();
                break;
        }
    }

    void FinishWizard()
    {
        step = Step.None;
        Say("Calibración guardada PERMANENTEMENTE.");
    }

    void FinishCentered(FlightAxis axis, string ex1, string ex2)
    {
        string k = BestAxis(snapA, snapB, ex1, ex2);
        if (k == null)
        {
            Say("No detecté movimiento para " + axis + ".");
            return;
        }

        float center = snapA[k];
        float pos = snapB[k];
        float neg = snapC.TryGetValue(k, out float nv) ? nv : center - (pos - center);

        SaveBinding(axis, new AxisBinding
        {
            axisName = k,
            center = center,
            invert = pos < center,
            min = Mathf.Min(Mathf.Min(pos, neg), center),
            max = Mathf.Max(Mathf.Max(pos, neg), center)
        });
    }

    void FinishLever()
    {
        string ex1 = bindings[FlightAxis.Roll] != null ? bindings[FlightAxis.Roll].axisName : "";
        string ex2 = bindings[FlightAxis.Pitch] != null ? bindings[FlightAxis.Pitch].axisName : "";
        string k = BestAxis(snapA, snapB, ex1, ex2);
        if (k == null)
        {
            Say("No detecté movimiento en la palanca de aceleración.");
            return;
        }

        float vMin = snapA[k];
        float vMax = snapB[k];

        SaveBinding(FlightAxis.Throttle, new AxisBinding
        {
            axisName = k,
            min = Mathf.Min(vMin, vMax),
            max = Mathf.Max(vMin, vMax),
            center = Mathf.Min(vMin, vMax),
            invert = vMin > vMax
        });
    }

    void Say(string msg)
    {
        message = msg;
        messageUntil = Time.unscaledTime + 7f;
    }

    static string StepText(Step s)
    {
        switch (s)
        {
            case Step.RollRest: return "ALABEO / GIRO (1/3)\nDeja el volante CENTRADO y suelto.";
            case Step.RollPos: return "ALABEO / GIRO (2/3)\nGira el volante a fondo a la DERECHA y mantenlo.";
            case Step.RollNeg: return "ALABEO / GIRO (3/3)\nGira el volante a fondo a la IZQUIERDA y mantenlo.";
            case Step.PitchRest: return "CABECEO (1/3)\nVolante al CENTRO (sin empujar ni tirar).";
            case Step.PitchPos: return "CABECEO (2/3)\nTIRA del volante hacia ti a fondo (subir) y mantenlo.";
            case Step.PitchNeg: return "CABECEO (3/3)\nEMPUJA el volante hacia adelante a fondo (bajar) y mantenlo.";
            case Step.ThrMin: return "ACELERADOR (1/2)\nPalanca de aceleración al MÍNIMO.";
            case Step.ThrMax: return "ACELERADOR (2/2)\nPalanca de aceleración al MÁXIMO.";
        }
        return "";
    }

    void OnGUI()
    {
        if (!IsPrimary) return;
        bool showMsg = Time.unscaledTime < messageUntil;
        if (!showOverlay && step == Step.None && !showMsg) return;

        float sc = Mathf.Max(1f, Screen.height / 1080f);
        var label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16 * sc), wordWrap = true };
        var title = new GUIStyle(label) { fontSize = Mathf.RoundToInt(22 * sc), fontStyle = FontStyle.Bold };
        var big = new GUIStyle(label) { fontSize = Mathf.RoundToInt(26 * sc), fontStyle = FontStyle.Bold };

        GUILayout.BeginArea(new Rect(20f * sc, 200f * sc, 680f * sc, Screen.height - 240f * sc), GUI.skin.box);

        if (step != Step.None)
        {
            GUILayout.Label("CALIBRACIÓN DE CONTROLES", title);
            GUILayout.Label(StepText(step), big);
            GUILayout.Label("Tecla C = capturar · Backspace = omitir · Esc = cancelar", label);
        }

        if (showMsg) GUILayout.Label(message, label);

        if (showOverlay)
        {
            GUILayout.Label("DIAGNÓSTICO DE EJES Y C1/C2 (F1 ocultar · F2 calibrar)", title);
            string rName = bindings[FlightAxis.Roll] != null ? bindings[FlightAxis.Roll].axisName : "sin asignar";
            string pName = bindings[FlightAxis.Pitch] != null ? bindings[FlightAxis.Pitch].axisName : "sin asignar";
            string tName = bindings[FlightAxis.Throttle] != null ? bindings[FlightAxis.Throttle].axisName : "sin asignar";

            GUILayout.Label($"Alabeo: {Roll:+0.00;-0.00;0.00} ({rName})  |  Cabeceo: {Pitch:+0.00;-0.00;0.00} ({pName})", label);
            GUILayout.Label($"Acelerador: {Throttle01 * 100f:0}% ({tName})", label);
            GUILayout.Space(6);

            string lastStr = (lastDetectedTrigger != null && lastDetectedTrigger.Valid)
                ? lastDetectedTrigger.ToString()
                : "ninguno aún (pulsa C1 o C2 en tu Yoke)";
            GUILayout.Label($"Último botón / interruptor detectado: {lastStr}", title);
            GUILayout.Label($"Cambiar Objetivo: {cycleTargetTrigger} (F4 para reasignar)", label);
            GUILayout.Label($"Giro Drástico 180°: {uTurnEvadeTrigger} (F5 para reasignar)", label);
            GUILayout.Space(8);

            foreach (var ax in availableAxes)
            {
                float v = Input.GetAxisRaw(ax);
                int bars = Mathf.RoundToInt(Mathf.Clamp01(Mathf.Abs(v)) * 20f);
                GUILayout.Label($"{ax.PadRight(12)} {v:+0.00;-0.00;0.00}  {new string('|', bars)}", label);
            }
        }

        GUILayout.EndArea();
    }
}