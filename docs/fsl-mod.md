# FslMod, features and settings

`FslMod`, `ModFeature` and `ModSettings` (namespace `FruktSharedLibrary`) take care of the setup code that every mod
ends up writing: wiring updates and game events into each part of the mod, making a settings category, and turning
it into a page in the mod menu. All of it is optional. A plain `MelonMod` that calls the library directly still
works exactly as before.

## FslMod

Derive your main class from `FslMod` instead of `MelonMod`. It is still a `MelonMod`, so `OnInitializeMelon`,
`OnUpdate`, `LoggerInstance` and the rest work as usual. Nothing needs to be overridden, and you never call `base`.

```csharp
using FruktSharedLibrary;
using FruktSharedLibrary.Gameplay;
using FruktSharedLibrary.UI;
using Il2CppData.Maps;
using MelonLoader;

[assembly: MelonInfo(typeof(MyMod.Main), "My Mod", "1.0.0", "Me")]
[assembly: MelonGame("tripledose", "FRUKT")]
[assembly: MelonAdditionalDependencies("FruktSharedLibrary")]

namespace MyMod
{
    public class Main : FslMod
    {
        private MelonPreferences_Entry<bool> _greet;

        public override void OnInitializeMelon()
        {
            _greet = Settings.Add("Greet", true, "Say hello", "Show a greeting when a map loads.");
            Page.Button("Spawn a human", () => Creatures.SpawnHumanInFront());
        }

        protected override void OnSandboxReady(MapID map)
        {
            if (_greet.Value)
                Notifications.Show("Hello!");
        }
    }
}
```

| Member | Description |
|--------|-------------|
| `Settings` | The mod's [settings](#modsettings). They're saved, and listed on a Settings page in the mod menu. |
| `Page` | The mod's own page in the mod menu, titled with its name. Made the first time you use it. |
| `PageTitle` | Override it to give `Page` another title. |
| `Name` | The name from `MelonInfo`. |
| `Features` | Every [feature](#modfeature) of the mod, in the order they start. |
| `GetFeature<T>()` | The mod's feature of type `T`, or `null`. |
| `AddFeature(feature)` | Adds a feature that needs constructor arguments, which can't be made for you. |
| `FeaturesStarted` | Whether the features have started. |
| `OnSandboxReady(map)` | Override it: a map has loaded and the player and services are ready. |
| `OnSandboxExited()` | Override it: the player is leaving the map. |
| `OnMainMenuEntered()` | Override it: the main menu opened. |

The three hooks run inside a try/catch, before the features' own hooks. If you switch the mod off in the mod menu,
none of this runs, because the mod is never started.

## ModFeature

A feature is one part of a mod in a class of its own, such as its guns, its fist fights or its settings. Every
non-abstract `ModFeature` in an `FslMod`'s assembly is made and started for you, and gets updates and game events
without being registered or called from `Main`.

```csharp
internal sealed class Trampolines : ModFeature
{
    private MelonPreferences_Entry<float> _bounce;

    public override void OnInitialize()
    {
        _bounce = Settings.Slider("Bounce", 10f, 0f, 50f, "Bounce strength");
        Page.Button("Spawn a trampoline", Spawn);
    }

    public override void OnUpdate() { /* every frame */ }

    public override void OnSandboxExited() { /* forget anything from the old map */ }

    private void Spawn() { }
}
```

Without features, a mod with several parts ends up with a `Main` like this:

```csharp
public override void OnInitializeMelon()
{
    Guns.Create();
    Fights.Create();
    Teams.Create();
    GameEvents.SandboxExited += () => { Guns.Reset(); Fights.Reset(); Teams.Reset(); };
}

public override void OnUpdate()
{
    Guns.Update();
    Fights.Update();
    Teams.Update();
}
```

With features, `Main` needs none of that. Each part's `Create`, `Update` and `Reset` become that feature's
`OnInitialize`, `OnUpdate` and `OnSandboxExited`.

| Member | Description |
|--------|-------------|
| `OnInitialize()` | Runs once, right after the mod's `OnInitializeMelon`. Register tools, pages and settings here. |
| `OnUpdate()`, `OnFixedUpdate()`, `OnLateUpdate()` | Every frame, every physics step, and every frame after the camera has moved. |
| `OnSandboxReady(map)`, `OnSandboxExited()`, `OnMainMenuEntered()` | The same moments as the `FslMod` hooks. |
| `Mod` | The `FslMod` it belongs to. |
| `Settings`, `Page`, `Log` | Shortcuts for the mod's settings, its page and its logger. |
| `Order` | Override it to choose when it starts. Features start lowest first, and ties go by class name. The default is 0. |
| `Name` | Its name in the log. The class name unless you override it. |
| `Enabled` | While it's `false`, the feature gets no updates or events. |
| `Initialized` | Whether `OnInitialize` has run. |

Each hook runs in its own try/catch. If a hook throws, the error is logged once (later errors from that hook aren't
logged) and the other features keep running. A feature whose `OnInitialize` throws is switched off.

## ModSettings

Settings are `MelonPreferences` entries in a category named after the mod (letters and digits only, so
"Bunch-A-Stuff!" becomes `BunchAStuff`). They're shown on a Settings page in the mod's entry of the mod menu, and
the page updates as you add settings. Each setting gets a row that suits it:

```csharp
var fly   = Settings.Add("Fly", false, "Fly", "Lets you fly.");                    // a switch
var speed = Settings.Slider("Speed", 5f, 1f, 20f, "Speed", "How fast you fly.");   // a slider
var count = Settings.Slider("Count", 3, 1, 10, "How many");                        // a whole-number slider
var mode  = Settings.Add("Mode", Mode.Calm, "Mode");                               // a choice, from an enum
var name  = Settings.Add("Nickname", "Bob", "Nickname");                           // a text box
var boost = Settings.Key("Boost", Key.LeftShift, "Boost");                         // a key binding
var seen  = Settings.Hidden("SeenIntro", false);                                   // saved, not shown

if (fly.Value && boost.IsHeld())
    ...
```

| Member | Description |
|--------|-------------|
| `Add(id, default, name, description)` | Adds any setting. `name` is what the menu shows, and `description` is the hint under it. |
| `Slider(id, default, min, max, name, description)` | A `float` or `int` setting with a slider. |
| `Key(id, key or KeyBind, name, description)` | A [key binding](#keysetting) that players can change in the menu. |
| `Hidden(id, default)` | A value that's saved but not shown, for things the mod remembers itself. |
| `Category` | The `MelonPreferences_Category` behind it. |
| `Page` | The Settings page, or `null` until a setting that's shown has been added. |
| `Save()` | Writes the settings to `MelonPreferences.cfg` now. The menu saves after changes, and MelonLoader saves on quit. |
| `ModSettings.For(mod)` | Settings for a mod that isn't an `FslMod`: `ModSettings.For(this)`. Keep what it returns. |

Adding a setting that's already there returns the existing one, so it's safe to do from more than one feature. The
identifier is the name it's saved under. Don't change it after you've released the mod, or players lose that
setting.

### KeySetting

`Settings.Key` returns a `KeySetting`. It's saved as text ("G", "Ctrl+M") and shown in the menu as a key binding,
whatever you call it.

| Member | Description |
|--------|-------------|
| `WasPressed()` | True on the frame the key went down, with exactly its modifiers. |
| `IsHeld()` | True while it's held. |
| `Value` | The `KeyBind`, or `null` if the player cleared it. You can set it. |
| `Entry` | The `MelonPreferences_Entry<string>` behind it. |

`WasPressed` and `IsHeld` are always `false` while the mod menu is open, so changing a binding or typing in the menu
doesn't trigger them.

## Switching an existing mod over

1. Change `: MelonMod` to `: FslMod`, and add `using FruktSharedLibrary;`.
2. Move each part's `Create`, `Update` and `Reset` into a `ModFeature`. You can move one part at a time, because
   features and your own `OnUpdate` work side by side.
3. If you like, swap `MelonPreferences.CreateCategory` and `ModMenu.AddPreferencesPage` for `Settings`. Note that
   the category name changes to the mod's name, so settings players have already saved under the old category
   won't carry over. Keep your own category if that matters.
