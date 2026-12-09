using FruktSharedLibrary;
using FruktSharedLibrary.Gameplay;
using FruktSharedLibrary.UI;
using Il2CppData.Maps;
using MelonLoader;

[assembly: MelonInfo(typeof(FruktMod.Main), "FruktMod", FruktMod.Main.Version, "MOD_AUTHOR")]
[assembly: MelonGame("tripledose", "FRUKT")]
// Loads FruktSharedLibrary first, and warns players who don't have it.
[assembly: MelonAdditionalDependencies("FruktSharedLibrary")]

namespace FruktMod
{
    // FslMod is a MelonMod with extras: Settings, Page, and features (see LaunchTool.cs) that start by themselves.
    public class Main : FslMod
    {
        public const string Version = "1.0.0";

        private MelonPreferences_Entry<bool> _greet;

        public override void OnInitializeMelon()
        {
            // A setting, saved between games and shown on a Settings page in the mod menu (F8, or MODS in the pause menu).
            _greet = Settings.Add("Greet", true, "Say hello", "Show a greeting when a map loads.");

            // Your mod's own page in the mod menu.
            Page.Label("Your mod's buttons go here.")
                .Button("Say hello", () => Notifications.Show("Hello from FruktMod!"));
        }

        protected override void OnSandboxReady(MapID map)
        {
            if (_greet.Value)
                Notifications.Show($"FruktMod is ready in {World.GetMapDisplayName(map)}");
        }
    }
}
