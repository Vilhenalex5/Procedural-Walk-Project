using UnityEngine;

public abstract class BaseSingleton<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T _instance;
    public static T Instance => _instance;


    [SerializeField] private bool _dontDestroyOnLoad = true;
    public bool DontDestroyOnLoad1 { get => _dontDestroyOnLoad; set => _dontDestroyOnLoad = value; }

    protected virtual void Awake()
    {
        if (_instance == null)
        {
            _instance = this as T;
            if(_dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }
}