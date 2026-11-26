using UnityEngine;

public class BulletTracer : MonoBehaviour
{
    float speed = 650f;
    Vector3 dir;
    float life;

    public void Init(Vector3 from, Vector3 to, float tracerSpeed = 650f)
    {
        transform.position = from;
        speed = tracerSpeed;
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        dir = dist > 0.01f ? delta / dist : Vector3.forward;
        transform.rotation = Quaternion.LookRotation(dir);
        life = Mathf.Clamp(dist / speed, 0.05f, 1.2f);
    }

    void Update()
    {
        transform.position += dir * speed * Time.deltaTime;
        life -= Time.deltaTime;
        if (life <= 0f) Destroy(gameObject);
    }
}