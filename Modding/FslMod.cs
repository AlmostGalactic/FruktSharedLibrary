using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FruktSharedLibrary.Core;
using FruktSharedLibrary.UI;
using Il2CppData.Maps;
using MelonLoader;

namespace FruktSharedLibrary
{
    /// <summary>
    /// An optional base class for mods that use the library, in place of <see cref="MelonMod"/>. It's still a
    /// <see cref="MelonMod"/>, so everything you know from MelonLoader works as before, and nothing has to be
    /// overridden or called for it to work. On top of that it gives your mod:
    /// <list type="bullet">
    /// <item><see cref="Settings"/>: saved settings that show up on a page in the mod menu by themselves.</item>
    /// <item><see cref="Page"/>: your mod's own page in the mod menu.</item>
    /// <item>Features: every <see cref="ModFeature"/> class in your mod is found and started for you, and gets
    /// its updates and game events without any wiring.</item>
    /// <item><see cref="OnSandboxReady"/>, <see cref="OnSandboxExited"/> and <see cref="OnMainMenuEntered"/> to
    /// override instead of subscribing to <see cref="GameEvents"/>.</item>
    /// </list>
    /// </summary>
    /// <example>
    /// <code>
    /// [assembly: MelonInfo(typeof(MyMod.Main), "My Mod", "1.0.0", "Me")]
    /// [assembly: MelonGame("tripledose", "FRUKT")]
    /// [assembly: MelonAdditionalDependencies("FruktSharedLibrary")]
    ///
    /// public class Main : FslMod
    /// {
    ///     public override void OnInitializeMelon()
    ///     {
    ///         var gravity = Settings.Slider("Gravity", 9.81f, 0f, 30f, "Gravity");
    ///         Page.Button("Spawn a human", () => Creatures.SpawnHumanInFront());
    ///     }
    ///
    ///     protected override void OnSandboxReady(MapID map) => Notifications.Show("Hello!");
    /// }
    /// </code>
    /// </example>
    public abstract class FslMod : MelonMod
    {
        private readonly List<ModFeature> _features = new();
        private readonly HashSet<string> _reportedErrors = new();
        private ModSettings _settings;
        private ModMenuPage _page;
        private bool _started;

        /// <summary>The mod's name, from its <see cref="MelonInfoAttribute"/>.</summary>
        public string Name => Info?.Name ?? GetType().Name;

        /// <summary>
        /// The mod's settings. They're saved to MelonPreferences.cfg in a category named after the mod, and listed on
        /// a Settings page in the mod's entry of the mod menu. Nothing is made until the first setting is added.
        /// </summary>
        public ModSettings Settings => _settings ??= new ModSettings(this);

        /// <summary>
        /// The mod's own page in the mod menu, titled with its name (made the first time it's used). Add rows to it
        /// like any other <see cref="ModMenuPage"/>.
        /// </summary>
        public ModMenuPage Page => _page ??= ModMenu.AddPage(PageTitle, ModAssembly);

        /// <summary>The title of <see cref="Page"/>. The mod's name unless overridden.</summary>
        protected virtual string PageTitle => Name;

        /// <summary>Every feature of the mod, in the order they start.</summary>
        public IReadOnlyList<ModFeature> Features => _features;

        /// <summary>Whether the mod's features have been started (right after <c>OnInitializeMelon</c>).</summary>
        public bool FeaturesStarted { get; private set; }

        /// <summary>The mod's feature of type <typeparamref name="T"/>, or null if it has none.</summary>
        public T GetFeature<T>() where T : ModFeature
        {
            foreach (var feature in _features)
            {
                if (feature is T match)
                    return match;
            }
            return null;
        }

        /// <summary>
        /// Adds a feature by hand: one that needs constructor arguments, so it couldn't be found and made for you.
        /// If the features have already started, this one starts straight away.
        /// </summary>
        public T AddFeature<T>(T feature) where T : ModFeature
        {
            if (feature == null)
                throw new ArgumentNullException(nameof(feature));
            if (_features.Contains(feature))
                return feature;
            feature.Mod = this;
            _features.Add(feature);
            if (FeaturesStarted)
                InitializeFeature(feature);
            return feature;
        }

        // ------------------------------------------------------------ hooks

        /// <summary>A map finished loading and the player and services are ready. Runs before the features' own.</summary>
        protected virtual void OnSandboxReady(MapID map) { }

        /// <summary>The player is leaving the map (back to the menu, or reloading). Runs before the features' own.</summary>
        protected virtual void OnSandboxExited() { }

        /// <summary>The main menu opened. Runs before the features' own.</summary>
        protected virtual void OnMainMenuEntered() { }

        // ------------------------------------------------------------ plumbing

        internal Assembly ModAssembly => MelonAssembly?.Assembly ?? GetType().Assembly;

        /// <summary>
        /// Called by the library when MelonLoader has registered the mod: after its OnEarlyInitializeMelon, before its
        /// OnInitializeMelon. Hooking in from the library, rather than from an override, means a mod never has to
        /// call base. (Subscribing from the constructor doesn't work: MelonLoader only sets MelonAssembly after
        /// making the mod, and quietly drops subscriptions it can't tie to one.) A mod the player switched off is
        /// never registered, so none of this happens for it.
        /// </summary>
        internal static void OnMelonRegistered(MelonBase melon)
        {
            if (melon is FslMod mod)
                mod.Start();
        }

        private void Start()
        {
            if (_started)
                return;
            _started = true;
            FindFeatures();

            GameEvents.SandboxReady += map =>
            {
                Guard(this, nameof(OnSandboxReady), () => OnSandboxReady(map));
                ForEachFeature(nameof(ModFeature.OnSandboxReady), f => f.OnSandboxReady(map));
            };
            GameEvents.SandboxExited += () =>
            {
                Guard(this, nameof(OnSandboxExited), OnSandboxExited);
                ForEachFeature(nameof(ModFeature.OnSandboxExited), f => f.OnSandboxExited());
            };
            GameEvents.MainMenuEntered += () =>
            {
                Guard(this, nameof(OnMainMenuEntered), OnMainMenuEntered);
                ForEachFeature(nameof(ModFeature.OnMainMenuEntered), f => f.OnMainMenuEntered());
            };
            GameEvents.Update += () => ForEachFeature(nameof(ModFeature.OnUpdate), f => f.OnUpdate());
            GameEvents.FixedUpdate += () => ForEachFeature(nameof(ModFeature.OnFixedUpdate), f => f.OnFixedUpdate());
            GameEvents.LateUpdate += () => ForEachFeature(nameof(ModFeature.OnLateUpdate), f => f.OnLateUpdate());

            // Features start right after the mod's own OnInitializeMelon. MelonLoader runs OnInitializeMelon from
            // OnApplicationStart at the mod's priority, so the features go in just behind it. A mod registered after
            // the game has started has had OnInitializeMelon called already by the time the next frame comes.
            if (MelonEvents.OnApplicationStart.Disposed)
                Scheduler.NextFrame(StartFeatures);
            else
                MelonEvents.OnApplicationStart.Subscribe(StartFeatures, Priority == int.MaxValue ? Priority : Priority + 1, true);
        }

        private void FindFeatures()
        {
            Type[] types;
            try
            {
                types = ModAssembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
            }

            var found = new List<ModFeature>();
            foreach (var type in types)
            {
                if (type.IsAbstract || type.ContainsGenericParameters || !typeof(ModFeature).IsAssignableFrom(type))
                    continue;
                if (type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null) == null)
                    continue; // Needs arguments: the mod adds it itself with AddFeature.
                try
                {
                    var feature = (ModFeature)Activator.CreateInstance(type, true);
                    feature.Mod = this;
                    found.Add(feature);
                }
                catch (Exception e)
                {
                    LoggerInstance.Error($"Couldn't create the feature {type.Name}", e.InnerException ?? e);
                }
            }
            found.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.GetType().FullName, b.GetType().FullName));
            _features.InsertRange(0, found);
        }

        private void StartFeatures()
        {
            if (FeaturesStarted)
                return;
            FeaturesStarted = true;
            // A copy: a feature may add another while it starts.
            foreach (var feature in _features.ToArray())
                InitializeFeature(feature);
            if (_features.Count > 0)
                FruktLog.Debug($"{Name}: started {_features.Count} feature(s): {string.Join(", ", _features.Select(f => f.Name))}");
        }

        private void InitializeFeature(ModFeature feature)
        {
            if (feature.Initialized)
                return;
            feature.Initialized = true;
            if (!Guard(feature, nameof(ModFeature.OnInitialize), feature.OnInitialize))
            {
                feature.Enabled = false;
                LoggerInstance.Warning($"The feature {feature.Name} is switched off because it failed to start.");
            }
        }

        private void ForEachFeature(string hook, Action<ModFeature> call)
        {
            if (!FeaturesStarted)
                return;
            // Index loop: the list can grow while it's walked (AddFeature from inside a hook).
            for (int i = 0; i < _features.Count; i++)
            {
                var feature = _features[i];
                if (feature.Enabled && feature.Initialized)
                    Guard(feature, hook, () => call(feature));
            }
        }

        /// <summary>Runs one hook. An exception is logged once per hook, so a broken update can't flood the log.</summary>
        private bool Guard(object owner, string hook, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e)
            {
                string who = owner is ModFeature feature ? feature.Name : Name;
                if (_reportedErrors.Add(who + "." + hook))
                    LoggerInstance.Error($"{who}.{hook} threw (further errors from it aren't logged)", e);
                return false;
            }
        }
    }
}
