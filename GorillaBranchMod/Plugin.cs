using BepInEx;
using GorillaBranchMod.Patches;

namespace GorillaBranchMod;

[BepInPlugin(Constants.Name, Constants.Guid, Constants.Version)]
public class Plugin : BaseUnityPlugin
{
    private static Plugin _instance;
    private static BepInEx.Logging.ManualLogSource _staticLogger;

    private void Awake()
    {
        _instance = this;
        _staticLogger = Logger;
        Logger.LogInfo($"{Constants.Name} v{Constants.Version} loading...");
        HarmonyPatches.Patch();
        Logger.LogInfo("Harmony patches applied!");
    }

    public static void LogStatic(string msg)
    {
        if (_staticLogger != null)
            _staticLogger.LogInfo(msg);
    }
}
