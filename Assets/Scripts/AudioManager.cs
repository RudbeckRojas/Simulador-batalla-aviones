using UnityEngine;

/// <summary>
/// Singleton de audio. No necesita archivos: genera los sonidos proceduralmente
/// (motor, alarma, ametralladora, ding de waypoint, explosión, victoria).
/// Cuando tengas sonidos reales, reemplaza los AudioClip generados por los tuyos.
/// </summary>
public class AudioManager : Singleton<AudioManager>
{
    const int Rate = 44100;

    AudioSource engine, alarm, gunfire, sfx;
    AudioClip ding, explosion, win;

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        engine = MakeSource("Engine", Make("engine", 1f, EngineSample), true, 0.22f);
        alarm = MakeSource("Alarm", Make("alarm", 0.6f, AlarmSample), true, 0.30f);
        gunfire = MakeSource("Gunfire", Make("gunfire", 0.5f, GunSample), true, 0.35f);
        sfx = MakeSource("SFX", null, false, 1f);

        ding = Make("ding", 0.4f, DingSample);
        explosion = Make("explosion", 1.4f, ExplosionSample);
        win = Make("win", 1.2f, WinSample);
    }

    AudioSource MakeSource(string n, AudioClip clip, bool loop, float volume)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.volume = volume;
        s.spatialBlend = 0f;
        s.playOnAwake = false;
        return s;
    }

    // ------------------------------------------------------------ API pública
    public void SetEngine(bool on, float speed01)
    {
        if (engine == null) return;
        if (on && !engine.isPlaying) engine.Play();
        if (!on && engine.isPlaying) engine.Stop();
        engine.pitch = Mathf.Lerp(0.8f, 1.6f, speed01);
    }

    public void SetAlarm(bool on) => Toggle(alarm, on);
    public void SetGunfire(bool on) => Toggle(gunfire, on);
    public void PlayWaypoint() { if (sfx != null) sfx.PlayOneShot(ding); }
    public void PlayExplosion() { if (sfx != null) sfx.PlayOneShot(explosion); }
    public void PlayWin() { if (sfx != null) sfx.PlayOneShot(win); }

    public void PlayLaunch()
    {
        if (sfx != null) sfx.PlayOneShot(explosion, 0.35f);
    }

    static void Toggle(AudioSource s, bool on)
    {
        if (s == null) return;
        if (on && !s.isPlaying) s.Play();
        if (!on && s.isPlaying) s.Stop();
    }

    // -------------------------------------------------------- Síntesis simple
    static AudioClip Make(string n, float seconds, System.Func<float, float> f)
    {
        int count = (int)(seconds * Rate);
        var data = new float[count];
        for (int i = 0; i < count; i++)
            data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);

        var clip = AudioClip.Create(n, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Noise() => Random.value * 2f - 1f;

    static float EngineSample(float t)
    {
        float saw = Mathf.Repeat(t * 70f, 1f) * 2f - 1f;
        return saw * 0.4f + Mathf.Sin(2f * Mathf.PI * 35f * t) * 0.3f + Noise() * 0.12f;
    }

    static float AlarmSample(float t)
    {
        if (t >= 0.3f) return 0f;
        float env = Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (0.3f - t) * 200f);
        return Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.5f * env;
    }

    static float GunSample(float t)
    {
        return Noise() * Mathf.Exp(-(t % 0.1f) * 50f) * 0.8f;
    }

    static float DingSample(float t)
    {
        float e = Mathf.Exp(-t * 8f);
        return (Mathf.Sin(2f * Mathf.PI * 1100f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1650f * t) * 0.3f) * e;
    }

    static float ExplosionSample(float t)
    {
        float rumble = Mathf.Sin(2f * Mathf.PI * (60f - t * 20f) * t) * Mathf.Exp(-2.5f * t) * 0.8f;
        float crack = Noise() * Mathf.Exp(-5f * t) * 0.6f;
        return rumble + crack;
    }

    static float WinSample(float t)
    {
        float[] notes = { 523f, 659f, 784f };
        int idx = Mathf.Min((int)(t / 0.3f), notes.Length - 1);
        return Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * Mathf.Exp(-(t % 0.3f) * 4f) * 0.5f;
    }
}
