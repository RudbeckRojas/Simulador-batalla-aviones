using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraController : Singleton<CameraController>
{
    [Header("Posición relativa al caza")]
    [SerializeField] Vector3 offset = new Vector3(0f, 4.2f, -15.5f);
    [SerializeField] float lookAhead = 55f;
    [SerializeField] float rollFollowFactor = 0.25f;

    [Header("Suavizado")]
    [SerializeField] float posSmooth = 12f;
    [SerializeField] float rotSmooth = 10f;

    [Header("Campo de visión")]
    [SerializeField] float baseFov = 60f;
    [SerializeField] float fovBoost = 16f;

    Camera cam;
    float shakeTime, shakeMagnitude;

    protected override void Awake()
    {
        base.Awake();
        if (!IsPrimary) return;

        cam = GetComponent<Camera>();
        cam.fieldOfView = baseFov;
        cam.farClipPlane = 15000f;
        cam.cullingMask &= ~(1 << VisualUtil.MinimapLayer);
    }

    void Start()
    {
        var plane = PlaneController.Instance;
        if (plane == null) return;
        transform.position = plane.transform.TransformPoint(offset);
        transform.rotation = plane.transform.rotation;
    }

    void LateUpdate()
    {
        var plane = PlaneController.Instance;
        if (plane == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 desiredPos = plane.transform.TransformPoint(offset);
        if (desiredPos.y < 2.0f) desiredPos.y = 2.0f;

        transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-posSmooth * dt));

        Vector3 lookTarget = plane.transform.position + plane.transform.forward * lookAhead;
        Quaternion baseLook = Quaternion.LookRotation(lookTarget - transform.position, Vector3.up);

        // Limitar el alabeo de cámara a +-65° para que los toneles de 360° se vean espectaculares sin marear
        float clampedRoll = Mathf.Clamp(plane.VisualBank, -65f, 65f);
        Quaternion tiltedLook = baseLook * Quaternion.Euler(0f, 0f, clampedRoll * rollFollowFactor);

        transform.rotation = Quaternion.Slerp(transform.rotation, tiltedLook, 1f - Mathf.Exp(-rotSmooth * dt));

        if (shakeTime > 0f)
        {
            transform.position += Random.insideUnitSphere * shakeMagnitude;
            shakeTime -= dt;
            if (shakeTime <= 0f) shakeMagnitude = 0f;
        }

        float speed01 = Mathf.InverseLerp(plane.MinSpeed, plane.MaxSpeed, plane.Speed);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov + fovBoost * speed01, 1f - Mathf.Exp(-4f * dt));
    }

    public void Shake(float duration, float magnitude)
    {
        shakeTime = Mathf.Max(shakeTime, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
    }
}