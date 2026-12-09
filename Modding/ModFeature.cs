using FruktSharedLibrary.UI;
using Il2CppData.Maps;
using MelonLoader;

namespace FruktSharedLibrary
{
    /// <summary>
    /// One part of a mod, like its guns, its settings or its right-click actions, in a class of its own. Every
    /// non-abstract <see cref="ModFeature"/> in a mod whose main class is an <see cref="FslMod"/> is made and started
    /// for you, right after the mod's <c>OnInitializeMelon</c>, and gets its updates and game events without being
    /// wired up anywhere. Override only the hooks you need.
    /// </summary>
    /// <remarks>
    /// Every hook runs in its own try/catch: an exception is logged (once per hook) and the other features carry
    /// on. A feature whose <see cref="OnInitialize"/> throws is switched off. A feature that needs constructor
    /// arguments isn't made automatically; add it yourself with <see cref="FslMod.AddFeature{T}"/>.
    /// </remarks>
    /// <example>
    /// <code>
    /// internal sealed class Trampolines : ModFeature
    /// {
    ///     private MelonPreferences_Entry&lt;float&gt; _bounce;
    ///
    ///     public override void OnInitialize()
    ///     {
    ///         _bounce = Settings.Slider("Bounce", 10f, 0f, 50f, "Bounce strength");
    ///         Page.Button("Spawn a trampoline", Spawn);
    ///     }
    ///
    ///     public override void OnUpdate() { /* every frame */ }
    ///     public override void OnSandboxExited() { /* forget anything from the old map */ }
    /// }
    /// </code>
    /// </example>
    public abstract class ModFeature
    {
        /// <summary>The mod this feature belongs to.</summary>
        public FslMod Mod { get; internal set; }

        /// <summary>The mod's settings (the same as <c>Mod.Settings</c>).</summary>
        protected ModSettings Settings => Mod.Settings;

        /// <summary>The mod's page in the mod menu (the same as <c>Mod.Page</c>).</summary>
        protected ModMenuPage Page => Mod.Page;

        /// <summary>The mod's logger, so lines show the mod's name.</summary>
        protected MelonLogger.Instance Log => Mod.LoggerInstance;

        /// <summary>The feature's name in the log. The class name unless overridden.</summary>
        public virtual string Name => GetType().Name;

        /// <summary>Features start in this order, lowest first; ties go by class name. 0 unless overridden.</summary>
        public virtual int Order => 0;

        /// <summary>
        /// While false, the feature gets no updates or game events. Things it registered (menu rows, tools, event
        /// handlers it subscribed itself) stay as they are.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Whether <see cref="OnInitialize"/> has run.</summary>
        public bool Initialized { get; internal set; }

        /// <summary>Runs once, right after the mod's <c>OnInitializeMelon</c>. Register tools, pages, settings and so on here.</summary>
        public virtual void OnInitialize() { }

        /// <summary>Every frame, after the library's own update.</summary>
        public virtual void OnUpdate() { }

        /// <summary>Every physics step.</summary>
        public virtual void OnFixedUpdate() { }

        /// <summary>Every frame, after the camera has moved.</summary>
        public virtual void OnLateUpdate() { }

        /// <summary>A map finished loading and the player and services are ready.</summary>
        public virtual void OnSandboxReady(MapID map) { }

        /// <summary>The player is leaving the map (back to the menu, or reloading). A good place to forget objects from it.</summary>
        public virtual void OnSandboxExited() { }

        /// <summary>The main menu opened.</summary>
        public virtual void OnMainMenuEntered() { }
    }
}
