using System;
using System.Collections.Generic;
using FruktSharedLibrary.Core;
using Il2CppLVA.Creatures;
using Il2CppLVA.Puppeteers.Variants.Humanoid;
using UnityEngine;

namespace FruktSharedLibrary.Entities
{
    /// <summary>
    /// How far a bone is turned away from where the animation puts it, in degrees, measured from the body:
    /// <see cref="Turn"/> twists it to the body's right round the up axis, <see cref="Bend"/> tips it forwards,
    /// and <see cref="Lean"/> tips it over to the body's right.
    /// </summary>
    public readonly struct BonePose
    {
        public readonly float Turn;
        public readonly float Bend;
        public readonly float Lean;

        public BonePose(float turn, float bend = 0f, float lean = 0f)
        {
            Turn = turn;
            Bend = bend;
            Lean = lean;
        }

        public static readonly BonePose None = new(0f);

        internal static BonePose Lerp(BonePose a, BonePose b, float t)
            => new(Mathf.Lerp(a.Turn, b.Turn, t), Mathf.Lerp(a.Bend, b.Bend, t), Mathf.Lerp(a.Lean, b.Lean, t));

        public override string ToString() => $"turn {Turn:0}, bend {Bend:0}, lean {Lean:0}";
    }

    /// <summary>
    /// Poses a person's body on top of what the game animates: twist the chest into a punch, tip the head back
    /// from a hit, bend over a wound. It goes through the game's own bone override layer, the same one its pain
    /// reactions use, so the physical body follows the pose with its own weight and balance instead of snapping
    /// to it. Poses blend in and out over a moment, and keep moving with the walk or idle underneath.
    /// </summary>
    /// <example>
    /// <code>
    /// // Wind up a right hook: chest turned away, then whipped round.
    /// person.SetBonePose(HPBoneType.Spine2, new BonePose(-25f, 5f), blendSeconds: 0.15f);
    /// Scheduler.After(0.2f, () => person.SetBonePose(HPBoneType.Spine2, new BonePose(35f, 10f), blendSeconds: 0.08f));
    /// Scheduler.After(0.6f, () => person.ClearBonePose(HPBoneType.Spine2));
    /// </code>
    /// </example>
    public static class BodyPoses
    {
        private sealed class Bone
        {
            internal HumanoidBoneOverride Override;
            internal Transform Original;
            internal BonePose Current, Target;
            internal float Weight, TargetWeight, Blend;
        }

        private sealed class Body
        {
            internal AbstractCreature Creature;
            internal HumanoidAnimationPipeline Pipeline;
            internal HumanoidReprojectorOverrideLayer Layer;
            internal Transform OriginalRoot;
            internal readonly Dictionary<HPBoneType, Bone> Bones = new();
        }

        private static readonly Dictionary<IntPtr, Body> Bodies = new();
        private static readonly List<IntPtr> Gone = new();
        private static readonly List<HPBoneType> Done = new();

        /// <summary>
        /// Turns <paramref name="bone"/> away from its animated pose. It stays until it's cleared or set again, and
        /// eases there over <paramref name="blendSeconds"/>. <paramref name="weight"/> (0 to 1) is how much of the
        /// pose is used. Returns false if the creature can't be posed (not a whole, animated person).
        /// </summary>
        public static bool SetBonePose(this AbstractCreature creature, HPBoneType bone, BonePose pose, float weight = 1f, float blendSeconds = 0.15f)
        {
            var body = BodyOf(creature);
            if (body == null)
                return false;
            if (!body.Bones.TryGetValue(bone, out var entry))
            {
                HumanoidBoneOverride boneOverride;
                try
                {
                    boneOverride = body.Layer.StartOverride(bone);
                }
                catch (Exception e)
                {
                    FruktLog.Debug($"Posing {bone} failed: {e.Message}");
                    return false;
                }
                if (boneOverride == null || boneOverride.Bone == null)
                    return false;
                var original = Find(body.OriginalRoot, boneOverride.Bone.name);
                if (original == null)
                {
                    body.Layer.StopOverride(boneOverride);
                    return false;
                }
                entry = new Bone { Override = boneOverride, Original = original };
                body.Bones[bone] = entry;
            }
            entry.Target = pose;
            entry.TargetWeight = Mathf.Clamp01(weight);
            entry.Blend = Mathf.Max(0f, blendSeconds);
            return true;
        }

        /// <summary>Eases a bone back to what the game animates.</summary>
        public static void ClearBonePose(this AbstractCreature creature, HPBoneType bone, float blendSeconds = 0.2f)
        {
            if (creature != null && Bodies.TryGetValue(creature.Pointer, out var body) && body.Bones.TryGetValue(bone, out var entry))
            {
                entry.TargetWeight = 0f;
                entry.Blend = Mathf.Max(0f, blendSeconds);
            }
        }

        /// <summary>Eases every posed bone of the creature back.</summary>
        public static void ClearBodyPose(this AbstractCreature creature, float blendSeconds = 0.2f)
        {
            if (creature == null || !Bodies.TryGetValue(creature.Pointer, out var body))
                return;
            foreach (var entry in body.Bones.Values)
            {
                entry.TargetWeight = 0f;
                entry.Blend = Mathf.Max(0f, blendSeconds);
            }
        }

        /// <summary>The pose a bone is easing towards, or <see cref="BonePose.None"/>.</summary>
        public static BonePose GetBonePose(this AbstractCreature creature, HPBoneType bone)
            => creature != null && Bodies.TryGetValue(creature.Pointer, out var body) && body.Bones.TryGetValue(bone, out var entry) && entry.TargetWeight > 0f
                ? entry.Target
                : BonePose.None;

        private static Body BodyOf(AbstractCreature creature)
        {
            if (!creature.IsLiving())
                return null;
            if (Bodies.TryGetValue(creature.Pointer, out var body))
                return body;
            try
            {
                var animation = creature.GetPuppeteer()?.HumanoidReferences?.Animation;
                var layer = animation?.Pipeline?.OverrideLayer;
                var root = animation?.ArmatureOriginal?.transform;
                if (layer == null || root == null)
                    return null;
                body = new Body { Creature = creature, Pipeline = animation.Pipeline, Layer = layer, OriginalRoot = root };
                Bodies[creature.Pointer] = body;
                return body;
            }
            catch
            {
                return null;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>Runs every physics step, when the game's animation pipeline runs.</summary>
        internal static void FixedUpdate()
        {
            if (Bodies.Count == 0)
                return;
            float dt = Time.fixedDeltaTime;
            Gone.Clear();
            foreach (var pair in Bodies)
            {
                var body = pair.Value;
                if (!body.Creature.IsLiving() || body.OriginalRoot == null)
                {
                    Gone.Add(pair.Key);
                    continue;
                }
                try
                {
                    Apply(body, dt);
                }
                catch (Exception e)
                {
                    FruktLog.Debug("Posing a body failed: " + e.Message);
                    Gone.Add(pair.Key);
                }
            }
            foreach (var key in Gone)
                Drop(key);
        }

        private static void Apply(Body body, float dt)
        {
            float facing = body.Creature.GetFacing() ?? body.OriginalRoot.eulerAngles.y;
            var frame = Quaternion.Euler(0f, facing, 0f);
            Vector3 up = Vector3.up, right = frame * Vector3.right, forward = frame * Vector3.forward;
            // The pipeline only runs for bodies something has said it's using, and stops a few frames after the
            // last report.
            body.Pipeline.ReportInUse();
            Done.Clear();
            foreach (var pair in body.Bones)
            {
                var entry = pair.Value;
                float t = entry.Blend <= 0f ? 1f : 1f - Mathf.Exp(-dt * 3f / entry.Blend);
                entry.Weight = Mathf.Lerp(entry.Weight, entry.TargetWeight, t);
                if (entry.TargetWeight > 0f)
                    entry.Current = BonePose.Lerp(entry.Current, entry.Target, t);
                if (entry.TargetWeight <= 0f && entry.Weight < 0.01f)
                {
                    Done.Add(pair.Key);
                    continue;
                }
                var animatedWorld = entry.Original.rotation;
                var turn = Quaternion.AngleAxis(entry.Current.Turn * entry.Weight, up)
                           * Quaternion.AngleAxis(entry.Current.Bend * entry.Weight, right)
                           * Quaternion.AngleAxis(-entry.Current.Lean * entry.Weight, forward);
                // The body-space turn seen from the bone itself, on top of its animated local rotation.
                var inBone = Quaternion.Inverse(animatedWorld) * turn * animatedWorld;
                entry.Override.Pull(entry.Original.localRotation * inBone, 1f);
            }
            foreach (var bone in Done)
            {
                body.Layer.StopOverride(body.Bones[bone].Override);
                body.Bones.Remove(bone);
            }
        }

        private static void Drop(IntPtr key)
        {
            if (!Bodies.TryGetValue(key, out var body))
                return;
            foreach (var entry in body.Bones.Values)
            {
                try
                {
                    body.Layer.StopOverride(entry.Override);
                }
                catch
                {
                    // The body is already gone.
                }
            }
            Bodies.Remove(key);
        }

        internal static void Clear()
        {
            foreach (var key in new List<IntPtr>(Bodies.Keys))
                Drop(key);
        }
    }
}
