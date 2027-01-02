using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>One team's base: five spawn points facing into the arena, sized for future squads.</summary>
    public sealed class TeamSpawnZone : MonoBehaviour
    {
        [SerializeField] Team team = Team.Vanguard;
        [SerializeField] Transform[] spawnPoints = new Transform[0];

        public Team Team => team;
        public int SpawnPointCount => spawnPoints.Length;

        public Transform GetSpawnPoint(int index)
        {
            return spawnPoints.Length == 0 ? transform : spawnPoints[Mathf.Abs(index) % spawnPoints.Length];
        }

        void OnDrawGizmos()
        {
            Gizmos.color = team == Team.Vanguard ? Color.blue : Color.magenta;
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null)
                {
                    Gizmos.DrawWireSphere(spawnPoints[i].position, 1f);
                    Gizmos.DrawRay(spawnPoints[i].position + Vector3.up, spawnPoints[i].forward * 3f);
                }
            }
        }
    }
}
