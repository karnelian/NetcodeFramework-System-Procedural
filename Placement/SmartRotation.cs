using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>PlacementType에 따라 컨텍스트 기반 회전을 계산하는 정적 클래스</summary>
    public static class SmartRotation
    {
        public static Quaternion Calculate(
            MapModuleData module,
            Vector3 position,
            Vector3 mapCenter,
            Vector3 nearestPathDir,
            System.Random rng)
        {
            return module.PlacementType switch
            {
                PlacementType.FreeRotation => FreeRotation(rng),
                PlacementType.AlignToEdge => AlignToEdge(position, mapCenter, module),
                PlacementType.AlignToPath => AlignToPath(nearestPathDir, module),
                PlacementType.Fixed => Quaternion.identity,
                _ => Quaternion.identity
            };
        }

        private static Quaternion FreeRotation(System.Random rng)
            => Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);

        private static Quaternion AlignToEdge(Vector3 position, Vector3 center, MapModuleData module)
        {
            var outward = position - center;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.001f) return Quaternion.identity;
            outward.Normalize();

            var front = GetFrontDirection(module);
            return Quaternion.LookRotation(outward) * Quaternion.FromToRotation(front, Vector3.forward);
        }

        private static Quaternion AlignToPath(Vector3 pathDir, MapModuleData module)
        {
            if (pathDir.sqrMagnitude < 0.001f) return Quaternion.identity;

            var front = GetFrontDirection(module);
            var perpendicular = Vector3.Cross(Vector3.up, pathDir).normalized;
            return Quaternion.LookRotation(perpendicular) * Quaternion.FromToRotation(front, Vector3.forward);
        }

        /// <summary>모듈 정면 방향. SO 설정 우선, 없으면 gridSize에서 자동 감지.</summary>
        private static Vector3 GetFrontDirection(MapModuleData module)
        {
            if (module.FrontDirection.sqrMagnitude > 0.001f)
                return module.FrontDirection.normalized;

            // 자동 감지: gridSize 짧은 쪽이 정면
            return module.GridSize.x >= module.GridSize.y
                ? Vector3.forward
                : Vector3.right;
        }
    }
}
