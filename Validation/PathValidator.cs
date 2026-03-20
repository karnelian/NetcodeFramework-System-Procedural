using UnityEngine;
using UnityEngine.AI;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// NavMesh 경로 검증. 토폴로지 독립.
    /// MapGeneratorSettings.GetMaxReach()로 검증 범위 결정.
    /// </summary>
    public static class PathValidator
    {
        /// <summary>두 지점 간 NavMesh 경로가 존재하는지 확인</summary>
        public static bool IsPathConnected(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (NavMesh.SamplePosition(from, out var startHit, 5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(to, out var endHit, 5f, NavMesh.AllAreas))
            {
                if (NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path))
                    return path.status == NavMeshPathStatus.PathComplete;
            }
            return false;
        }

        /// <summary>중앙에서 4방향으로 경로가 존재하는지 확인</summary>
        public static bool Validate(MapGeneratorSettings settings, Transform parent)
        {
            var center = parent.position + Vector3.up * 0.5f;
            var reach = settings.GetMaxReach();

            var directions = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            int passCount = 0;

            foreach (var dir in directions)
            {
                var target = center + dir * reach;
                var path = new NavMeshPath();

                if (NavMesh.SamplePosition(center, out var startHit, 5f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(target, out var endHit, 5f, NavMesh.AllAreas))
                {
                    if (NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, path))
                    {
                        if (path.status == NavMeshPathStatus.PathComplete)
                            passCount++;
                    }
                }
            }

            return passCount >= 2;
        }
    }
}
