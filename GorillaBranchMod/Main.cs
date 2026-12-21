using BepInEx;

namespace GorillaBranchMod;

/// <summary>
/// Main entry point for the mod. Provides access to the Plugin instance.
/// </summary>
public class Main : BaseUnityPlugin
{
    private static Main _instance;
    
    public static Main Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<Main>();
            }
            return _instance;
        }
    }

    /// <summary>
    /// Log a message to the BepInEx log.
    /// </summary>
    public void Log(string message)
    {
        Logger.LogInfo(message);
    }

    private void Awake()
    {
        _instance = this;
    }
}
