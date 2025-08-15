using UnityEngine;
#if !UNITY_WEBGL
using Unity.WebRTC;
#endif

/// <summary>
/// A manager class to handle WebRTC initialization and cleanup.
/// This script no longer contains explicit calls to WebRTC.Initialize() or WebRTC.Dispose()
/// as these methods appear to be removed or handled differently in your package version.
/// </summary>
public class WebRTCManager : MonoBehaviour
{
    // Singleton instance for easy access from other scripts.
    public static WebRTCManager Instance { get; private set; }

    /// <summary>
    /// Awake is called when the script instance is being loaded.
    /// Used here to set up the singleton pattern.
    /// </summary>
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // Uncomment the line below if you want this manager to persist across scene changes.
            // DontDestroyOnLoad(gameObject);
        }
        else
        {
            // If another instance already exists, destroy this one.
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Start is called before the first frame update.
    /// </summary>
    void Start()
    {
        // Request microphone permission for WebGL builds.
        // This is necessary to access the user's microphone.
#if UNITY_WEBGL && !UNITY_EDITOR
        Application.RequestUserAuthorization(UserAuthorization.Microphone);
#endif
    }

    /// <summary>
    /// OnDestroy is called when the MonoBehaviour will be destroyed.
    /// We use this for cleanup, though explicit WebRTC disposal is not needed here
    /// in this version of the package.
    /// </summary>
    void OnDestroy()
    {
        // No explicit disposal call is needed here, as the WebRTC package
        // appears to handle it automatically or through a different API.
    }
}
