using UnityEngine;

/// <summary>
/// Base genérica del patrón Singleton para MonoBehaviours.
/// Uso:  public class MiManager : Singleton&lt;MiManager&gt; { ... }
///       MiManager.Instance.Metodo();
///
/// - Si ya existe uno en la escena, lo reutiliza.
/// - Si no existe, lo crea automáticamente (lazy).
/// - Si aparece un duplicado, el duplicado se elimina.
/// - Opcionalmente persiste entre escenas (persistAcrossScenes).
/// Los managers que sobrescriban Awake deben llamar a base.Awake() y
/// comprobar IsPrimary antes de inicializar.
/// </summary>
public abstract class Singleton<T> : MonoBehaviour where T : MonoBehaviour
{
    static T _instance;
    static bool _shuttingDown;

    [SerializeField] bool persistAcrossScenes = false;

    public static bool HasInstance => _instance != null;

    public static T Instance
    {
        get
        {
            if (_instance != null) return _instance;
            if (_shuttingDown) return null;

#if UNITY_2023_1_OR_NEWER
            _instance = FindFirstObjectByType<T>();
#else
            _instance = FindObjectOfType<T>();
#endif
            if (_instance == null)
            {
                var go = new GameObject(typeof(T).Name);
                _instance = go.AddComponent<T>();
            }
            return _instance;
        }
    }

    /// <summary>True si este componente es la instancia única vigente.</summary>
    protected bool IsPrimary => _instance == this;

    protected virtual void Awake()
    {
        _shuttingDown = false;

        if (_instance != null && _instance != this)
        {
            Debug.LogWarning($"[Singleton] Duplicado de {typeof(T).Name} eliminado en '{name}'.");
            Destroy(this);
            return;
        }

        _instance = this as T;

        if (persistAcrossScenes)
        {
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
    }

    protected virtual void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    protected virtual void OnApplicationQuit()
    {
        _shuttingDown = true;
    }
}
