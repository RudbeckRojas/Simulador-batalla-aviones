using UnityEngine;

/// <summary>Singleton de efectos visuales (explosión con primitivas: esfera expansiva + escombros).</summary>
public class FXManager : Singleton<FXManager>
{
    public void SpawnExplosion(Vector3 pos, float scale = 1f)
    {
        var fireball = VisualUtil.CreatePrimitive(PrimitiveType.Sphere, "Explosion", pos, Vector3.one,
            new Color(1f, 0.55f, 0.1f));
        fireball.AddComponent<ExplosionFx>().Init(scale);

        for (int i = 0; i < 10; i++)
        {
            float s = Random.Range(0.4f, 1.2f) * scale;
            var d = VisualUtil.CreatePrimitive(PrimitiveType.Cube, "Debris", pos, Vector3.one * s,
                new Color(0.15f, 0.15f, 0.15f), null, true);
            var rb = d.AddComponent<Rigidbody>();
            rb.AddForce(Random.insideUnitSphere * 14f + Vector3.up * 8f, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.VelocityChange);
            Destroy(d, 3f);
        }
    }
}

/// <summary>Anima la bola de fuego: crece, se encoge y se oscurece.</summary>
public class ExplosionFx : MonoBehaviour
{
    float t, scale = 1f;
    Renderer rend;

    public void Init(float s)
    {
        scale = s;
        rend = GetComponent<Renderer>();
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = t / 1.0f;
        if (k >= 1f) { Destroy(gameObject); return; }

        float peak = 16f * scale;
        float size = k < 0.4f ? Mathf.Lerp(1f, peak, k / 0.4f) : Mathf.Lerp(peak, 0f, (k - 0.4f) / 0.6f);
        transform.localScale = Vector3.one * size;

        if (rend != null)
            VisualUtil.SetColor(rend, Color.Lerp(new Color(1f, 0.6f, 0.1f), new Color(0.2f, 0.2f, 0.2f), k));
    }
}
