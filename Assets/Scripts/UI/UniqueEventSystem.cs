using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public class UniqueEventSystem : MonoBehaviour
{
    private static bool initialized = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneCallbacks()
    {
        if (initialized) return;
        initialized = true;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        DeduplicateAll();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AfterSceneLoad()
    {
        DeduplicateAll();
    }

    public static void DeduplicateAll()
    {
        EventSystem[] systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (systems.Length <= 1) return;

        EventSystem primary = EventSystem.current != null ? EventSystem.current : systems[0];

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null && systems[i] != primary && systems[i].gameObject != null)
            {
                Debug.Log($"[UniqueEventSystem] Duplicate EventSystem detected on '{systems[i].gameObject.name}'. Destroying duplicate to ensure exactly one EventSystem.");
                Object.Destroy(systems[i].gameObject);
            }
        }
    }

    private void Awake()
    {
        DeduplicateAll();
    }

    private void OnEnable()
    {
        DeduplicateAll();
    }
}
