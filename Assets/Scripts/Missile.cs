using UnityEngine;

/// <summary>Misil antiaéreo perseguidor (no es singleton: lo instancia HazardManager).</summary>
public class Missile : MonoBehaviour
{
    Transform target;
    float speed, turnRate, life;

    public void Init(Transform t, float missileSpeed, float missileTurnRate, float lifetime)
    {
        target = t;
        speed = missileSpeed;
        turnRate = missileTurnRate;
        life = lifetime;
    }

    void Update()
    {
        var plane = PlaneController.Instance;
        float dt = Time.deltaTime;
        life -= dt;

        if (target == null || !plane.IsAlive || GameManager.Instance.State != GameState.Playing || life <= 0f)
        {
            Detonate(true);
            return;
        }

        Vector3 to = target.position - transform.position;
        if (to.magnitude < 3f)
        {
            plane.Kill("Derribado por misil antiaéreo");
            Detonate(false); // la explosión del avión ya se generó
            return;
        }

        Vector3 dir = Vector3.RotateTowards(transform.forward, to.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
        transform.rotation = Quaternion.LookRotation(dir);
        transform.position += transform.forward * speed * dt;
    }

    void Detonate(bool spawnFx)
    {
        if (spawnFx) FXManager.Instance.SpawnExplosion(transform.position, 0.6f);
        Destroy(gameObject);
    }
}
