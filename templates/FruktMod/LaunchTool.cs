using FruktSharedLibrary;
using FruktSharedLibrary.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FruktMod
{
    // A feature: one part of your mod in its own class. Every ModFeature in the mod is found and started for you,
    // right after Main.OnInitializeMelon, and gets updates and game events without any wiring. Add as many as you like.
    internal sealed class LaunchTool : ModFeature
    {
        private MelonLoader.MelonPreferences_Entry<float> _strength;
        private KeySetting _launchKey;

        public override void OnInitialize()
        {
            _strength = Settings.Slider("LaunchStrength", 15f, 1f, 50f, "Launch strength", "How hard things are launched.");
            _launchKey = Settings.Key("LaunchKey", Key.L, "Launch key", "Launches whatever you're looking at.");

            // A tool in the terminal. Put it on the toolbar and click.
            Inventory.AddTool("FruktMod tool")
                .WithDescription("Launches whatever you point at.")
                .OnLeftClick(Launch);
        }

        public override void OnUpdate()
        {
            if (_launchKey.WasPressed())
                Launch();
        }

        private void Launch()
        {
            if (LocalPlayer.Raycast(out var hit) && hit.rigidbody != null)
                hit.rigidbody.AddForce(Vector3.up * _strength.Value, ForceMode.VelocityChange);
        }
    }
}
