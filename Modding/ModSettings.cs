using System;
using System.Text;
using FruktSharedLibrary.Controls;
using FruktSharedLibrary.UI;
using MelonLoader;
using MelonLoader.Preferences;
using UnityEngine.InputSystem;

namespace FruktSharedLibrary
{
    /// <summary>
    /// A mod's settings: <see cref="MelonPreferences"/> entries in a category named after the mod, shown on a
    /// Settings page in the mod's entry of the mod menu, which updates by itself as settings are added. Get it from
    /// <see cref="FslMod.Settings"/>, or make one for any <see cref="MelonMod"/> with
    /// <see cref="ModSettings.For(MelonBase)"/>.
    /// </summary>
    /// <remarks>
    /// Every method returns the existing setting if one with that identifier was already added, so it's safe to
    /// call them more than once. The identifier is what's saved in MelonPreferences.cfg; don't change it once
    /// players have your mod, or their value is lost.
    /// </remarks>
    /// <example>
    /// <code>
    /// var fly = Settings.Add("Fly", false, "Fly", "Lets you fly.");                  // a switch
    /// var speed = Settings.Slider("Speed", 5f, 1f, 20f, "Speed", "How fast you fly."); // a slider
    /// var mode = Settings.Add("Mode", Mode.Calm, "Mode");                             // a choice, from an enum
    /// var boost = Settings.Key("Boost", Key.LeftShift, "Boost key");                  // a key binding
    /// if (fly.Value &amp;&amp; boost.IsHeld()) ...
    /// </code>
    /// </example>
    public sealed class ModSettings
    {
        private readonly MelonBase _mod;
        private readonly System.Reflection.Assembly _assembly;
        private readonly string _identifier;
        private readonly string _displayName;
        private MelonPreferences_Category _category;
        private ModMenuPage _page;

        /// <summary>Title of the settings page in the mod's entry of the mod menu.</summary>
        public const string PageTitle = "Settings";

        internal ModSettings(FslMod mod) : this(mod, mod.ModAssembly) { }

        private ModSettings(MelonBase mod, System.Reflection.Assembly assembly)
        {
            _mod = mod;
            _assembly = assembly;
            _displayName = mod.Info?.Name ?? mod.GetType().Name;
            _identifier = MakeIdentifier(_displayName, mod.GetType().Name);
        }

        /// <summary>
        /// Settings for a mod that doesn't derive from <see cref="FslMod"/>: <c>ModSettings.For(this)</c> in your
        /// <c>OnInitializeMelon</c>. Keep what it returns; calling it again makes a second object for the same
        /// category.
        /// </summary>
        public static ModSettings For(MelonBase mod)
        {
            if (mod == null)
                throw new ArgumentNullException(nameof(mod));
            return mod is FslMod fsl ? fsl.Settings : new ModSettings(mod, mod.MelonAssembly?.Assembly ?? mod.GetType().Assembly);
        }

        /// <summary>The MelonPreferences category the settings are saved in (made the first time it's used).</summary>
        public MelonPreferences_Category Category
            => _category ??= MelonPreferences.GetCategory(_identifier) ?? MelonPreferences.CreateCategory(_identifier, _displayName);

        /// <summary>The settings page in the mod menu, or null until a setting that's shown has been added.</summary>
        public ModMenuPage Page => _page;

        /// <summary>
        /// Adds a setting. How it's shown depends on its type: <c>bool</c> is a switch, an enum is a choice,
        /// <c>string</c> is a text box, and numbers without a range are shown read-only (use <see cref="Slider(string, float, float, float, string, string)"/>
        /// for those).
        /// </summary>
        /// <param name="identifier">The name it's saved under. Letters, digits and underscores.</param>
        /// <param name="defaultValue">The value until the player changes it.</param>
        /// <param name="name">What the mod menu calls it. The identifier if left out.</param>
        /// <param name="description">The hint shown under it in the mod menu.</param>
        public MelonPreferences_Entry<T> Add<T>(string identifier, T defaultValue, string name = null, string description = null)
            => Create(identifier, defaultValue, name, description, false, null);

        /// <summary>A number setting shown as a slider from <paramref name="min"/> to <paramref name="max"/>.</summary>
        public MelonPreferences_Entry<float> Slider(string identifier, float defaultValue, float min, float max, string name = null, string description = null)
            => Create(identifier, defaultValue, name, description, false, new ValueRange<float>(min, max));

        /// <summary>A whole-number setting shown as a slider from <paramref name="min"/> to <paramref name="max"/>.</summary>
        public MelonPreferences_Entry<int> Slider(string identifier, int defaultValue, int min, int max, string name = null, string description = null)
            => Create(identifier, defaultValue, name, description, false, new ValueRange<int>(min, max));

        /// <summary>A key binding, like "G" or "Ctrl+M", which players can rebind in the mod menu.</summary>
        public KeySetting Key(string identifier, Key defaultKey, string name = null, string description = null)
            => Key(identifier, defaultKey == UnityEngine.InputSystem.Key.None ? null : new KeyBind(defaultKey), name, description);

        /// <summary>A key binding with modifiers (or none, when <paramref name="defaultBind"/> is null).</summary>
        public KeySetting Key(string identifier, KeyBind defaultBind, string name = null, string description = null)
        {
            var entry = Category.GetEntry<string>(identifier);
            if (entry == null)
            {
                entry = Category.CreateEntry(identifier, defaultBind?.ToString() ?? string.Empty, name ?? identifier, description);
                // Shown as a key binding whatever it's called (otherwise only names with "key" in them are).
                ModMenu.KeyEntries.Add(entry);
                Refresh();
            }
            else
            {
                ModMenu.KeyEntries.Add(entry);
            }
            return new KeySetting(entry);
        }

        /// <summary>A value that's saved but not shown in the mod menu: things the mod remembers for itself.</summary>
        public MelonPreferences_Entry<T> Hidden<T>(string identifier, T defaultValue)
            => Create(identifier, defaultValue, null, null, true, null);

        /// <summary>Writes the settings to MelonPreferences.cfg now. The mod menu also saves after changes, and MelonLoader on quit.</summary>
        public void Save() => _category?.SaveToFile(false);

        private MelonPreferences_Entry<T> Create<T>(string identifier, T defaultValue, string name, string description, bool hidden, ValueValidator validator)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                throw new ArgumentException("A setting needs an identifier.", nameof(identifier));
            var existing = Category.GetEntry<T>(identifier);
            if (existing != null)
                return existing;
            var entry = Category.CreateEntry(identifier, defaultValue, name ?? identifier, description, hidden, false, validator);
            if (!hidden)
                Refresh();
            return entry;
        }

        /// <summary>Builds the page again with every shown setting (cheap: a few rows).</summary>
        private void Refresh()
            => _page = ModMenu.AddPreferencesPage(Category, PageTitle, _assembly);

        // MelonPreferences identifiers end up as TOML table names, so keep them to letters, digits and underscores.
        private static string MakeIdentifier(string name, string fallback)
        {
            var builder = new StringBuilder();
            foreach (char c in name ?? string.Empty)
            {
                if (char.IsLetterOrDigit(c) && c < 128)
                    builder.Append(c);
                else if (c == '_')
                    builder.Append(c);
            }
            return builder.Length > 0 ? builder.ToString() : fallback;
        }
    }

    /// <summary>
    /// A key-binding setting from <see cref="ModSettings.Key(string, Key, string, string)"/>. It's saved as text
    /// ("G", "Ctrl+M") and shown in the mod menu as a binding players can change.
    /// </summary>
    public sealed class KeySetting
    {
        private string _parsedText;
        private KeyBind _bind;

        internal KeySetting(MelonPreferences_Entry<string> entry) => Entry = entry;

        /// <summary>The saved entry behind it.</summary>
        public MelonPreferences_Entry<string> Entry { get; }

        /// <summary>The current binding, or null if the player cleared it.</summary>
        public KeyBind Value
        {
            get
            {
                var text = Entry.Value ?? string.Empty;
                if (!ReferenceEquals(text, _parsedText) && text != _parsedText)
                {
                    _parsedText = text;
                    _bind = KeyBind.TryParse(text, out var bind) ? bind : null;
                }
                return _bind;
            }
            set => Entry.Value = value?.ToString() ?? string.Empty;
        }

        /// <summary>
        /// True on the frame the key was pressed (with exactly its modifiers). Always false while the mod menu is open,
        /// so rebinding a key or typing in the menu doesn't set it off.
        /// </summary>
        public bool WasPressed() => !ModMenu.IsOpen && (Value?.WasPressed() ?? false);

        /// <summary>True while the key is held. Always false while the mod menu is open.</summary>
        public bool IsHeld() => !ModMenu.IsOpen && (Value?.IsHeld() ?? false);

        /// <summary>The binding as text, like "Ctrl+M", or "none".</summary>
        public override string ToString() => Value?.ToString() ?? "none";
    }
}
