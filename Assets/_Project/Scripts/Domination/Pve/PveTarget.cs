using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>Something a PvE unit can attack: a hero or bot of either team, or another PvE unit.</summary>
    public readonly struct PveTarget
    {
        public readonly TeamMember member;
        public readonly PveUnit unit;

        public PveTarget(TeamMember member)
        {
            this.member = member;
            unit = null;
        }

        public PveTarget(PveUnit unit)
        {
            member = null;
            this.unit = unit;
        }

        /// <summary>Units that just respawned are left alone, the same way squad bots leave them alone.</summary>
        public bool CanBeAttacked => member != null ? member.IsAlive && !member.HasRespawnGrace : unit != null && unit.IsAlive;
        public Vector3 Position => member != null ? member.transform.position : unit.transform.position;
        public Vector3 AimPoint => member != null ? member.AimPoint : unit.AimPoint;
        public Vector3 Velocity => member != null ? member.Velocity : unit.Velocity;

        public bool IsSame(PveTarget other)
        {
            return member == other.member && unit == other.unit;
        }
    }
}
