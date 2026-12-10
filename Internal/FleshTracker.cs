using System;
using System.Collections.Generic;
using System.Diagnostics;
using FruktSharedLibrary.Core;
using FruktSharedLibrary.Entities;
using FruktSharedLibrary.Interop;
using Il2CppLVA.Creatures;
using Il2CppLVA.Limbs;
using Il2CppVoxelMeshGeneration;
using Il2CppVoxelMeshGeneration.Tools;
using UnityEngine;

namespace FruktSharedLibrary.Internal
{
    /// <summary>
    /// Works out where bodies lose flesh, for <see cref="GameEvents.FleshLost"/>. Every way the game hurts a body (bullets,
    /// blades, saws, explosions, acid, cuts) ends in the body part's voxels being switched off, so a copy of each body
    /// part's voxels is kept and compared after the game changes them. Only runs while something listens to the event.
    /// </summary>
    internal static unsafe class FleshTracker
    {
        private sealed class Copy
        {
            internal VoxelMesh Mesh;
            internal AbstractLimb Limb;
            internal Vector3Int Size;
            internal bool[] Enabled;
        }

        private static readonly Dictionary<IntPtr, Copy> Copies = new();
        private static readonly HashSet<IntPtr> Dirty = new();
        private static readonly Dictionary<IntPtr, VoxelMesh> DirtyMeshes = new();
        private static readonly List<IntPtr> Done = new();
        private static readonly Stopwatch Clock = new();
        private static bool[] _now = new bool[0];
        private const double BudgetMs = 1.0;

        internal static bool Listening => GameEvents.HasFleshLostHandlers;

        /// <summary>Copies the body parts of a creature that just appeared, so its first wound can be found.</summary>
        internal static void CreatureSpawned(AbstractCreature creature)
        {
            if (!Listening || !creature.IsValid())
                return;
            foreach (var limb in creature.GetLimbs())
            {
                var mesh = limb.GetVoxelMesh();
                if (mesh.Exists())
                    Take(mesh, limb);
            }
        }

        /// <summary>From the game's hooks: a voxel mesh's voxels changed.</summary>
        internal static void Changed(VoxelMesh mesh)
        {
            if (mesh == null || !Listening)
                return;
            _changes++;
            if (Dirty.Add(mesh.Pointer))
                DirtyMeshes[mesh.Pointer] = mesh;
        }

        // A summary in the debug log every so often, for when a mod's FleshLost handling seems to stop.
        private static int _changes, _compares, _raised, _late;
        private static float _nextReport;

        internal static void Update()
        {
            if (Time.unscaledTime >= _nextReport)
            {
                _nextReport = Time.unscaledTime + 30f;
                if (_changes > 0)
                    FruktLog.Debug($"FleshLost: last 30 s: {_changes} body changes, {_compares} checked, {_raised} losses, {_late} first seen changed, {Copies.Count} body parts copied, {Dirty.Count} waiting");
                _changes = _compares = _raised = _late = 0;
            }
            if (Dirty.Count == 0)
                return;
            Clock.Restart();
            Done.Clear();
            foreach (var key in Dirty)
            {
                if (Clock.Elapsed.TotalMilliseconds >= BudgetMs)
                    break;
                Done.Add(key);
                _compares++;
                try
                {
                    Compare(DirtyMeshes[key]);
                }
                catch (Exception e)
                {
                    FruktLog.Debug("Looking for lost flesh failed: " + e.Message);
                }
            }
            foreach (var key in Done)
            {
                Dirty.Remove(key);
                DirtyMeshes.Remove(key);
            }
        }

        internal static void Clear()
        {
            Copies.Clear();
            Dirty.Clear();
            DirtyMeshes.Clear();
        }

        private static void Compare(VoxelMesh mesh)
        {
            if (!mesh.Exists())
            {
                Copies.Remove(mesh.Pointer);
                return;
            }
            if (!Copies.TryGetValue(mesh.Pointer, out var copy))
            {
                // Not seen before (a piece just cut off, or a body from before anyone listened): from now on.
                _late++;
                var limb = Creatures.LimbFromGameObject(mesh.gameObject);
                if (limb != null)
                    Take(mesh, limb);
                return;
            }
            if (!Read(mesh, out var size, ref _now) || size != copy.Size)
            {
                Take(mesh, copy.Limb);
                return;
            }
            List<Vector3> lost = null;
            int total = size.x * size.y * size.z;
            // Voxel index to world, worked out once from three neighbours: the grid is a plain affine transform.
            Vector3 origin = default, ex = default, ey = default, ez = default;
            for (int i = 0; i < total; i++)
            {
                bool was = copy.Enabled[i], now = _now[i];
                if (was == now)
                    continue;
                copy.Enabled[i] = now;
                if (!was)
                    continue;
                if (lost == null)
                {
                    lost = new List<Vector3>();
                    origin = World(mesh, 0, 0, 0);
                    ex = World(mesh, 1, 0, 0) - origin;
                    ey = World(mesh, 0, 1, 0) - origin;
                    ez = World(mesh, 0, 0, 1) - origin;
                }
                int x = i % size.x, y = i / size.x % size.y, z = i / (size.x * size.y);
                lost.Add(origin + ex * x + ey * y + ez * z);
            }
            if (lost != null && copy.Limb.Exists())
            {
                _raised++;
                GameEvents.RaiseFleshLost(new FleshLoss(copy.Limb, mesh, lost, ex.magnitude));
            }
        }

        private static Vector3 World(VoxelMesh mesh, int x, int y, int z)
            => VoxelTools.VoxelIndexToWorldPosition(mesh, new Unity.Mathematics.int3(x, y, z));

        private static void Take(VoxelMesh mesh, AbstractLimb limb)
        {
            bool[] enabled = null;
            if (!Read(mesh, out var size, ref enabled))
                return;
            Copies[mesh.Pointer] = new Copy { Mesh = mesh, Limb = limb, Size = size, Enabled = enabled };
        }

        // The voxels sit in one block of memory, read straight from there (x fastest, then y, then z); reading them one
        // at a time goes through the game for each one.
        private static bool Read(VoxelMesh mesh, out Vector3Int size, ref bool[] enabled)
        {
            size = Vector3Int.zero;
            var data = mesh?.Data;
            if (data == null)
                return false;
            var grid = data.Size;
            size = new Vector3Int(grid.x, grid.y, grid.z);
            int total = size.x * size.y * size.z;
            if (total <= 0)
                return false;
            if (enabled == null || enabled.Length != total)
                enabled = new bool[total];
            var array = data.m_voxels;
            var buffer = (VoxelMesh.Voxel*)array.m_Buffer;
            int length = array.m_Length;
            if (buffer == null || length < total)
                return false;
            int start = data.GetIntIndex(0, 0, 0);
            int sx = data.GetIntIndex(Math.Min(1, size.x - 1), 0, 0) - start;
            int sy = data.GetIntIndex(0, Math.Min(1, size.y - 1), 0) - start;
            int sz = data.GetIntIndex(0, 0, Math.Min(1, size.z - 1)) - start;
            int i = 0;
            for (int z = 0; z < size.z; z++)
            for (int y = 0; y < size.y; y++)
            {
                int row = start + y * sy + z * sz;
                for (int x = 0; x < size.x; x++, i++)
                {
                    int at = row + x * sx;
                    enabled[i] = at >= 0 && at < length && buffer[at].enabled;
                }
            }
            return true;
        }
    }
}
