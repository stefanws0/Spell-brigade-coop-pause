namespace SpellBrigadeCoopPause;

using BepInEx;
using BepInEx.Unity.IL2CPP;
using SpellBrigadeCoopPause.Game;

/// <summary>BepInEx entry point: config and the per-frame runner. No Harmony patches.</summary>
[BepInPlugin(Guid, Name, Version)]
[BepInDependency("com.stefanws0.spellbrigadetestkit", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Guid = "com.stefanws0.spellbrigadecooppause";
    public const string Name = "SpellBrigadeCoopPause";
    public const string Version = "0.1.3";

    public override void Load()
    {
        ModLog.Init(Log);
        ModLog.Step("Load: config");
        ModConfig.Init(Config);
        ModLog.Step("Load: registering PauseRunner");
        PauseRunner.Init();
        AddComponent<PauseRunner>();
        KitSelfTest.Register();
        ModLog.Step("Load: done");
        ModLog.Info($"{Name} {Version} loaded. Pause key: {ModConfig.PauseKey.Value}.");
    }
}
