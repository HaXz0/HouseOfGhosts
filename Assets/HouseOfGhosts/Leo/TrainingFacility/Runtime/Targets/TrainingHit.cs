using UnityEngine;

namespace HouseOfGhosts.Training
{
    /// <summary>One real shot of a gameplay weapon, as reported by the weapon's own event.</summary>
    public struct TrainingShot
    {
        /// <summary>Unique per shot in this play session. One shot can score at most one hit.</summary>
        public int shotId;
        public Vector3 origin;
        public Vector3 direction;
        public Vector3 hitPoint;
        public Vector3 hitNormal;
        public float time;
        /// <summary>The training target this shot struck, or null (wall, ghost, nothing).</summary>
        public TrainingTarget target;
        /// <summary>True when the target accepted the hit (it was active, vulnerable and not already hit by this shot).</summary>
        public bool accepted;
    }

    /// <summary>What a target reports when a shot is accepted.</summary>
    public struct TrainingHit
    {
        public string targetId;
        public int shotId;
        public Vector3 position;
        public Vector3 normal;
        public float time;
        /// <summary>The target's base score value.</summary>
        public int basePoints;
        /// <summary>1 = outer ring, 2 = inner ring, 3 = bullseye. Always 1 for targets without rings.</summary>
        public int zone;
        public TrainingTarget target;
    }

    public enum TrainingTargetKind
    {
        Stationary,
        Moving,
        Reactive,
        Paranormal,
        Destructible,
    }
}
