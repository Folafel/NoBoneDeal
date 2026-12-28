using System.Reflection;

using LabFusion.SDK.Gamemodes;

using MelonLoader;

// Register this assembly as a MelonLoader mod.
// MelonGame tells MelonLoader this mod is for BONELAB by Stress Level Zero.
// Note: the type is fully qualified because this attribute lives outside the namespace.
[assembly: MelonInfo(typeof(NoBoneDeal.NoBoneDealMod), "NoBoneDeal", "1.0.0", "YourName", "https://github.com/yourname/NoBoneDeal")]
[assembly: MelonGame("Stress Level Zero", "BONELAB")]

namespace NoBoneDeal;

/// <summary>
/// Entry point for the NoBoneDeal mod.
/// Registers any Gamemode classes defined in this assembly with Fusion so they
/// appear in the gamemode menu.
/// </summary>
public class NoBoneDealMod : MelonMod
{
    public const string ModName = "NoBoneDeal";
    public const string ModAuthor = "YourName";

    public static readonly Version Version = new(1, 0, 0);

    public static NoBoneDealMod Instance { get; private set; } = null!;
    public static Assembly ModAssembly { get; private set; } = null!;

    public override void OnEarlyInitializeMelon()
    {
        Instance = this;
        ModAssembly = MelonAssembly.Assembly;
    }

    public override void OnInitializeMelon()
    {
        // Scan this assembly for classes inheriting from LabFusion.SDK.Gamemodes.Gamemode
        // and register them with Fusion so they appear in the gamemode menu.
        GamemodeRegistration.LoadGamemodes(ModAssembly);

        LoggerInstance.Msg($"[{ModName}] v{Version} initialized - gamemodes registered.");
    }

    public override void OnDeinitializeMelon()
    {
        LoggerInstance.Msg($"[{ModName}] deinitialized.");
    }
}
