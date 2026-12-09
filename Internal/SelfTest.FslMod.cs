using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FruktSharedLibrary.UI;
using MelonLoader;

namespace FruktSharedLibrary.Internal
{
    // FslMod, checked against the optional test mod from tools/FslTestMod. Skipped when it isn't installed.
    internal static partial class SelfTest
    {
        private static FslMod FslTestMod
            => MelonBase.RegisteredMelons.FirstOrDefault(m => m?.Info?.Name == "FSL Test Mod") as FslMod;

        private static object FslTestField(string type, string field)
            => FslTestMod?.GetType().Assembly.GetType("FslTestMod." + type)?.GetField(field, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);

        private static string FslTestEvents
            => string.Join(", ", FslTestField("TestMod", "Events") as List<string> ?? new List<string>());

        private static void TestFslModStartup()
        {
            var mod = FslTestMod;
            if (mod == null)
                return;
            Check("FslMod: features are found and start after OnInitializeMelon, in order",
                string.Join(", ", mod.Features.Select(f => f.Name)) == "First, Second, Manual"
                && FslTestEvents.StartsWith("mod.init, First.init, Second.init, Manual.init"), FslTestEvents);
            Check("FslMod: a feature that throws every frame doesn't stop the others",
                (int)FslTestField("First", "Updates") > 1 && (int)FslTestField("Second", "Updates") > 1);
            var kinds = mod.Settings.Page?.Items.Select(i => i.Kind).Take(3).ToList();
            Check("ModSettings: a Settings page with a row per shown setting",
                mod.Settings.Page?.Owner == mod
                && kinds.SequenceEqual(new[] { ModMenuItemKind.Toggle, ModMenuItemKind.KeyBinding, ModMenuItemKind.Slider }),
                kinds == null ? "no page" : string.Join(", ", kinds));
        }

        private static void TestFslModAfterMap()
        {
            if (FslTestMod != null)
                Check("FslMod: map and menu hooks run, the mod's before its features'",
                    FslTestEvents.EndsWith("mod.menu, First.menu, mod.ready, First.ready, mod.exited, First.exited, mod.menu, First.menu"), FslTestEvents);
        }
    }
}
