using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Lane 맵 Zone 판정.
    /// Path(경로 위) / Inner(경로 근처) / Middle(중간) / Edge(외곽)
    /// </summary>
    public class LaneZoneProvider : IZoneProvider
    {
        private readonly List<List<Vector3>> _lanes;
        private readonly float _laneWidth;
        private readonly float _halfLength;
        private readonly float _halfWidth;

        public LaneZoneProvider(List<List<Vector3>> lanes, float laneWidth, float mapLength, float mapWidth)
        {
            _lanes = lanes;
            _laneWidth = laneWidth;
            _halfLength = mapLength * 0.5f;
            _halfWidth = mapWidth * 0.5f;
        }

        public MapZone GetZone(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;

            // 맵 경계 (외곽 10%)
            var nx = Mathf.Abs(offset.x) / _halfLength;
            var nz = Mathf.Abs(offset.z) / _halfWidth;
            if (nx > 0.9f || nz > 0.9f) return MapZone.Edge;

            // 경로까지 최소 거리 계산
            var minDist = float.MaxValue;
            foreach (var lane in _lanes)
            {
                for (int i = 0; i < lane.Count - 1; i++)
                {
                    var d = DistanceToSegment(worldPos, lane[i], lane[i + 1]);
                    if (d < minDist) minDist = d;
                }
            }

            if (minDist <= _laneWidth * 0.5f) return MapZone.Center;  // 경로 위
            if (minDist <= _laneWidth * 1.5f) return MapZone.Inner;   // 경로 근처
            return MapZone.Middle;                                     // 나머지
        }

        public bool IsInsideMap(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;
            return Mathf.Abs(offset.x) <= _halfLength
                && Mathf.Abs(offset.z) <= _halfWidth;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var ap = point - a;
            var t = Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude);
            var closest = a + ab * t;
            return Vector3.Distance(new Vector3(point.x, 0, point.z),
                                    new Vector3(closest.x, 0, closest.z));
        }
    }
}
