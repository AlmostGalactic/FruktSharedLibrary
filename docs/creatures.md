# Creatures and damage

These live in `FruktSharedLibrary.Entities` and `FruktSharedLibrary.Combat`.

FRUKT's bodies are simulated by a system the game calls LVA. A creature (`Il2CppLVA.Creatures.AbstractCreature`)
is a tree of limbs (`Il2CppLVA.Limbs.AbstractLimb`). Each limb is made of voxels and has organs inside it
(`Il2CppLVA.Organs.AbstractOrgan`). When a limb gets cut off, the piece becomes a creature of its own.

## Finding and spawning creatures

The `Creatures` class:

| Member | Description |
|--------|-------------|
| `All`, `Count` | Every creature in the world, cut-off pieces included. |
| `Humans`, `Living` | Just the humans, or just the ones still alive. |
| `GetNearest(position, maxDistance = ∞, livingOnly = false)` | The creature closest to a point. |
| `GetNearest(position, filter, maxDistance = ∞)` | The closest one `filter` accepts, like `c => c.IsHuman() && c != me`. |
| `GetAimedCreature(maxDistance = 500)`, `GetAimedLimb(out hit, maxDistance = 500)` | Whatever is under the crosshair. |
| `FromCollider`, `FromGameObject`, `LimbFromCollider`, `LimbFromGameObject` | Find the creature or limb a collider or object belongs to. |
| `SpawnHuman(position, rotation, onSpawned)` | Spawns a human. Humans take a few frames to put together, so you get the creature in `onSpawned` once it's ready. |
| `SpawnHumanInFront(distance = 3, onSpawned)` | Spawns one in front of the player, facing them. |
| `DeleteAll()`, `DeleteBodies()` | The terminal's "delete everyone" and "delete bodies". |

```csharp
Creatures.SpawnHumanInFront(onSpawned: human => human.SetWalking(true));

var target = Creatures.GetAimedCreature();
if (target != null && target.IsLiving())
    target.Kill();
```

## Creature extensions

With `using FruktSharedLibrary.Entities;` you get these on any `AbstractCreature`:

| | Members |
|-------|---------|
| State | `IsValid`, `IsLiving`, `IsDead`, `IsHuman`, `GetDisplayName`, `GetPosition` |
| Body | `GetLimbs`, `GetLimbCount`, `GetRootLimb`, `GetLimb(HumanoidNodeTagValue)`, `HasLimb(part)` |
| Vitals | `GetPain`, `GetCognition`, `GetBalance` |
| Blood | `GetBloodTank`, `GetBlood`, `GetBloodCapacity`, `SetBlood(amount)`, `RefillBlood`, `DrainBlood(amount)`, `StopBleeding` |
| Actions | `Heal`, `Kill`, `Delete` |
| Physics | `AddForce(force, mode)`, `AddExplosionForce(force, center, radius, upwards)`, `SetFrozen(bool)`, `TeleportTo(position)` |
| Walking | `HasPuppeteer`, `GetPuppeteer`, `GetWalkInteraction`, `IsWalking`, `SetWalking(bool)`, `WalkTowards(point)` |
| Facing | `GetFacing`, `SetFacing(degrees)`, `FaceTowards(point)` |

A few of these are worth knowing more about:

- `Heal` refills the blood and closes bleeding wounds. Destroyed tissue and missing limbs stay gone.
- `Kill` drains all the blood, so the body bleeds out the normal way rather than dropping instantly.
- `AddForce` splits the force across the limbs by their mass.
- `SetWalking(true)` only does anything while the creature still has its puppeteer (the part that animates the
  whole body) and is awake enough to walk.
- `SetFacing` turns them on their feet to a compass direction (0 is +Z, 90 is +X), and while they walk they walk
  that way. `WalkTowards(point)` does both; call it again as the point moves, and `SetWalking(false)` to stop.

```csharp
// Walk the nearest other person over to the player.
var other = Creatures.GetNearest(LocalPlayer.Position, c => c.IsLiving() && c.IsHuman());
other?.WalkTowards(LocalPlayer.Position);
```

Human body parts are `HumanoidNodeTagValue` values (in `Il2CppLVA.NodesHierarchy.Benchmark.Variants`): `Head`,
`Spine`, `Pelvis`, `LeftArm`, `LeftForearm`, `LeftHand`, `LeftLeg`, `LeftKnee`, `LeftFoot`, and the same on the
right.

```csharp
var head = human.GetLimb(HumanoidNodeTagValue.Head);
head?.Detach();
```

## Limb extensions

| | Members |
|-------|---------|
| Structure | `GetCreature`, `GetHumanPart`, `GetParentLimb`, `GetChildLimbs`, `GetNode` |
| Position | `GetPosition`, `GetMovingTransform` |
| Physics | `GetRigidbody`, `AddForce`, `AddForceAtPosition` |
| Tissue | `GetVoxelMesh`, `GetWholeness`, `Damage(worldPoint, radiusVoxels = 3, strength = 1, direction)` |
| Organs | `GetAllOrgans`, `GetOrgan<T>()`, for example `head.GetOrgan<Brain>()` |
| Blood | `GetBloodSystem`, `GetBleedingWoundCount`, `StopBleeding`, `AddBleeding(extraForce)` |
| Actions | `Detach`, `Delete` |

A limb's own `transform` stays where the body was put together and doesn't follow it as it moves. Use
`GetPosition()` for where a limb really is, and `GetMovingTransform()` for something to follow it with (a label, an
effect).

`Detach` uses the game's own detach action, so the piece that comes off becomes its own creature, just like when
it happens in normal play.

## Organ extensions

The organ classes are in `Il2CppLVA.Organs.Variants`: `Brain`, `Heart`, `Lung`, `Bone` and more. On any organ
you can call `GetOrganName`, `GetLimb`, `GetCreature`, `GetIntegrity` (how much of it is left) and
`GetEfficiency` (how well it's working).

## Posing bodies

`BodyPoses` bends a person's body on top of what the game animates: twist the chest into a punch, snap the head back
from a hit, double someone over. It goes through the game's own bone override layer, the one its pain reactions
use, so the physical body follows the pose with its own weight and balance instead of snapping to it, and the walk
or idle underneath keeps going.

```csharp
using Il2CppLVA.Puppeteers.Variants.Humanoid; // HPBoneType

// A right cross: the chest turns left through the punch, then back.
person.SetBonePose(HPBoneType.Spine2, new BonePose(-40f, 8f), blendSeconds: 0.08f);
Scheduler.After(0.3f, () => person.ClearBonePose(HPBoneType.Spine2));
```

A `BonePose` is in degrees, measured from the body: `Turn` twists the bone to the body's right round the up axis,
`Bend` tips it forwards and `Lean` tips it over to the body's right. Bones are the game's `HPBoneType`: `Pelvis`,
`Spine1` (lower back), `Spine2` (chest), `Head`, and the arms and legs. Turning a bone turns everything above it
too, so the head turns with the chest unless you turn it back.

| Member | Description |
|--------|-------------|
| `SetBonePose(bone, pose, weight, blendSeconds)` | Turns a bone away from its animated pose and keeps it there. `weight` (0 to 1) is how much of the pose is used. Calling it every frame with a changing pose is fine and cheap. Returns false for anything that isn't a whole, animated person. |
| `ClearBonePose(bone, blendSeconds)` | Eases one bone back to the animation. |
| `ClearBodyPose(blendSeconds)` | Eases every posed bone of the person back. |
| `GetBonePose(bone)` | The pose a bone is easing towards, or `BonePose.None`. |

Poses end by themselves when the person dies or is deleted, and when the map is left.

## Growing flesh back and eating it away

`Tissue.Regrow` brings back destroyed and damaged flesh, and the organs in it work again. It grows out from what's
left of each limb over a few seconds, like healing. Limbs that came off, and pieces that came away from a limb,
stay gone: only flesh that joins on to the body grows back.

`Tissue.Dissolve` does the opposite: it eats flesh away from the outside in. It can take just some organs, so
`organs: o => o.TryCast<Bone>() != null` takes the bones and leaves the rest (`Bone` is in
`Il2CppLVA.Organs.Variants.Human`).

| Member | Description |
|--------|-------------|
| `Regrow(creature, seconds = 3)` | Every limb the creature still has. Gives you a `Regrowth`. |
| `Regrow(limb, seconds = 3)` | Just one limb. |
| `Dissolve(creature, seconds = 3, amount = 1, organs = null)` | Eats away `amount` (0 to 1) of the flesh of the organs `organs` picks (all of them without it), on every limb. Gives you a `Dissolving`. |
| `Dissolve(limb, seconds = 3, amount = 1, organs = null)` | Just one limb. |
| `Dissolve(limb, from, seconds = 3, amount = 1, roughness = 0.5, organs = null)` | One limb, eaten from the point `from` outwards. `roughness` (0 to 1) makes the edge uneven. |
| `Active`, `StopAll()` | How many are going on, and stop them all. |
| `BudgetMs` | 2. All regrowth together takes at most this long each frame, so a big one takes longer rather than stalling the game. |

A `Regrowth` has `Creature`, `Seconds`, `Restored` (voxels grown back so far), `Done` and `Stop()`; a `Dissolving` has
`Destroyed` in place of `Restored`. Bleeding wounds on a
limb close and the blood on its skin is wiped off once it has healed. The blood itself isn't refilled; use
`RefillBlood` or `Heal` for that.

```csharp
var person = Creatures.GetAimedCreature();
if (person != null)
{
    person.Heal();
    Tissue.Regrow(person, 4f);
}
```

## The simulation underneath

Every creature, limb and organ is an LVA entity. Each one has parameters, which are numbers like pain, blood or
wholeness, and systems, which are the logic that updates those numbers. `LvaExtensions` works on all of them:

| Member | Description |
|--------|-------------|
| `GetParameter<T>()` | A parameter object, for example `creature.GetParameter<CreaturePain>()` or `limb.GetParameter<LimbWholeness>()`. |
| `GetParameterValue<T>()` | Just its value, or `null` if the entity doesn't have it. |
| `GetAllParameters()` | A snapshot of every parameter (`LvaParameterInfo` with `Name`, `Value`, `Min`, `Max` and `Normalized`). Useful when you're poking around. |
| `ForceValue(value)` | Overwrites a parameter. Most of them get recalculated every update, so your value might not stick; set it every frame if you need it to. |
| `GetSystem<T>()`, `GetAllSystems()` | The entity's systems, for example `creature.GetSystem<BloodTank>()`. |
| `IsLvaActive()` | Whether the entity's simulation is still running. |

```csharp
foreach (var parameter in creature.GetAllParameters())
    LoggerInstance.Msg(parameter.ToString());
```

## Damage

`Damage` destroys tissue the same way the game's weapons do: it sends the voxels the game's "destruction"
signal. Organs, pain, bleeding and limbs falling off all follow from that on their own.

| Member | Description |
|--------|-------------|
| `Apply(limb, worldPoint, radiusVoxels = 3, strength = 1, direction = null)` | A round wound on a limb. At strength 1 the middle of it is completely destroyed. |
| `Apply(collider, worldPoint, ...)` | The same, on whatever creature the collider belongs to. |
| `Apply(raycastHit, ...)` | The same, where a raycast hit. |
| `Apply(collider, wounds, direction = null)` | Several wounds on one part at once, each a `(point, radiusVoxels, strength)`. Much cheaper than one call for each: use it for blasts. |
| `MaxRadiusVoxels` | 16. Bigger radii are cut down to this. |
| `Explosion(center, radius, force = 30, maxRadiusVoxels = 5, strength = 1)` | Damages every limb in range (worse near the middle) and pushes things away. Returns how many limbs it hit. |

```csharp
if (LocalPlayer.Raycast(out var hit))
    Damage.Apply(hit, radiusVoxels: 4);
```

A wound takes a few milliseconds, and the time grows with the cube of its radius. To hurt someone more, raise the
strength rather than the radius: a 10-voxel wound at strength 100 tears off far more than a 16-voxel one at strength
10, in a quarter of the time. In a blast that hits many parts, spread them over a few frames.
