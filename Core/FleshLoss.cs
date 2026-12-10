using System.Collections.Generic;
using Il2CppLVA.Limbs;
using Il2CppVoxelMeshGeneration;
using UnityEngine;

namespace FruktSharedLibrary.Core
{
    /// <summary>
    /// Flesh a body part lost, from <see cref="GameEvents.FleshLost"/>: where every voxel that went was, in the world.
    /// Whatever did it (a bullet, a blade, an explosion, a cut, acid), this is where the body is now open.
    /// </summary>
    public sealed class FleshLoss
    {
        internal FleshLoss(AbstractLimb limb, VoxelMesh mesh, List<Vector3> points, float voxelSize)
        {
            Limb = limb;
            Mesh = mesh;
            Points = points;
            VoxelSize = voxelSize;
            var sum = Vector3.zero;
            foreach (var point in points)
                sum += point;
            Center = points.Count > 0 ? sum / points.Count : Vector3.zero;
        }

        /// <summary>The body part that lost them.</summary>
        public AbstractLimb Limb { get; }

        /// <summary>The body part's voxel mesh.</summary>
        public VoxelMesh Mesh { get; }

        /// <summary>The middle of each voxel that went, in world space. A big blast can be thousands.</summary>
        public IReadOnlyList<Vector3> Points { get; }

        /// <summary>The middle of them all.</summary>
        public Vector3 Center { get; }

        /// <summary>How big one of the body part's voxels is, in metres.</summary>
        public float VoxelSize { get; }

        /// <summary>How many voxels went.</summary>
        public int Count => Points.Count;
    }
}
