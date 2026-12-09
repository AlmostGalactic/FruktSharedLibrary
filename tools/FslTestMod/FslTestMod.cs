using System;
using System.Collections.Generic;
using System.IO;
using FruktSharedLibrary;
using Il2CppData.Maps;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(FslTestMod.TestMod), "FSL Test Mod", "1.0.0", "FruktSharedLibrary")]
[assembly: MelonGame("tripledose", "FRUKT")]
[assembly: MelonAdditionalDependencies("FruktSharedLibrary")]

// A mod built on FslMod for the library's self-test (Internal/SelfTest.FslMod.cs). Install: dotnet build tools\FslTestMod
namespace FslTestMod
{
    public class TestMod : FslMod
    {
        public static readonly List<string> Events = new();

        public override void OnInitializeMelon()
        {
            Events.Add("mod.init");
            Settings.Category.SetFilePath(Path.Combine(MelonEnvironment.UserDataDirectory, "FslTestMod.cfg"), true, false);
            Settings.Add("Flag", true);
            Settings.Key("Boost", Key.B); // no "key" in the name: a key binding only because Settings.Key made it
            Settings.Slider("Power", 2f, 0f, 5f);
            AddFeature(new Manual());
        }

        protected override void OnSandboxReady(MapID map) => Events.Add("mod.ready");
        protected override void OnSandboxExited() => Events.Add("mod.exited");
        protected override void OnMainMenuEntered() => Events.Add("mod.menu");
    }

    public class First : ModFeature
    {
        public static int Updates;

        public override int Order => -1;
        public override void OnInitialize() => TestMod.Events.Add("First.init");
        public override void OnUpdate() => Updates++;
        public override void OnSandboxReady(MapID map) => TestMod.Events.Add("First.ready");
        public override void OnSandboxExited() => TestMod.Events.Add("First.exited");
        public override void OnMainMenuEntered() => TestMod.Events.Add("First.menu");
    }

    public class Second : ModFeature
    {
        public static int Updates;

        public override void OnInitialize() => TestMod.Events.Add("Second.init");

        public override void OnUpdate()
        {
            Updates++;
            throw new InvalidOperationException("Thrown on purpose (self-test).");
        }
    }

    // Has no parameterless constructor, so it isn't found automatically; the mod adds it.
    public class Manual : ModFeature
    {
        public Manual(int unused = 0) { }

        public override void OnInitialize() => TestMod.Events.Add("Manual.init");
    }
}
