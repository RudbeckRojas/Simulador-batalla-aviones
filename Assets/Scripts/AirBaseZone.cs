using UnityEngine;

/// <summary>
/// Zona de la base aérea: si el jugador pasa a baja altitud sobre la pista,
/// repara el casco y recarga todos los misiles.
/// </summary>
public class AirbaseZone : MonoBehaviour
{
    [SerializeField] float serviceRadius = 260f;
    [SerializeField] float maxServiceAltitude = 55f;
    [SerializeField] float healPerSecond = 25f;

    float rearmCooldown;

    void Update()
    {
        var player = PlaneController.Instance;
        if (player == null || !player.IsAlive || GameManager.Instance.State != GameState.Playing)
            return;

        if (rearmCooldown > 0f) rearmCooldown -= Time.deltaTime;

        Vector2 flatDist = new Vector2(
            player.transform.position.x - transform.position.x,
            player.transform.position.z - transform.position.z);

        if (flatDist.magnitude <= serviceRadius && player.Altitude <= maxServiceAltitude)
        {
            player.HealthComp.Heal(healPerSecond * Time.deltaTime);
            if (rearmCooldown <= 0f && WeaponManager.HasInstance)
            {
                WeaponManager.Instance.RefillAllAmmo();
                rearmCooldown = 5f;
                if (AudioManager.HasInstance) AudioManager.Instance.PlayWaypoint();
            }
        }
    }
}