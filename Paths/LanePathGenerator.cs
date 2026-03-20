using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// N개 레인의 Waypoint 경로를 생성한다.
    /// 직선/곡선(사인파+랜덤 jitter) 지원.
    /// </summary>
    public static class LanePathGenerator
    {
        /// <summary>
        /// 레인 경로들을 생성한다.
        /// </summary>
        /// <returns>lanes[laneIndex] = waypoints 리스트</returns>
        public static List<List<Vector3>> GenerateLanes(LaneMapSettings settings, Vector3 center, System.Random rng)
        {
            var lanes = new List<List<Vector3>>();
            var halfLength = settings.MapLength * 0.5f;
            var laneSpacing = settings.MapWidth / (settings.LaneCount + 1);

            for (int i = 0; i < settings.LaneCount; i++)
            {
                var laneOffset = -settings.MapWidth * 0.5f + laneSpacing * (i + 1);
                var waypoints = new List<Vector3>();

                for (int w = 0; w <= settings.WaypointCount; w++)
                {
                    var t = (float)w / settings.WaypointCount;
                    var along = Mathf.Lerp(-halfLength, halfLength, t);

                    // 곡선: 사인파 + 랜덤 jitter
                    var curve = Mathf.Sin(t * Mathf.PI * 2f) * settings.LaneCurve * laneSpacing;
                    var jitter = (float)(rng.NextDouble() - 0.5) * settings.LaneCurve * laneSpacing * 0.3f;
                    var across = laneOffset + curve + jitter;

                    // Direction에 따라 좌표 변환
                    var pos = settings.Direction switch
                    {
                        LaneDirection.LeftToRight => new Vector3(along, 0f, across),
                        LaneDirection.RightToLeft => new Vector3(-along, 0f, across),
                        LaneDirection.BottomToTop => new Vector3(across, 0f, along),
                        LaneDirection.TopToBottom => new Vector3(across, 0f, -along),
                        _ => new Vector3(along, 0f, across)
                    };

                    waypoints.Add(pos + center);
                }
                lanes.Add(waypoints);
            }
            return lanes;
        }

        /// <summary>
        /// 경로 위의 모든 셀을 HashSet으로 반환 (PathReservation 호환용)
        /// </summary>
        public static HashSet<Vector2Int> GetLaneCells(List<List<Vector3>> lanes,
            Vector3 center, float cellSize, float laneWidth)
        {
            var cells = new HashSet<Vector2Int>();
            var halfWidth = Mathf.CeilToInt(laneWidth * 0.5f / cellSize);

            foreach (var lane in lanes)
            {
                for (int w = 0; w < lane.Count - 1; w++)
                {
                    var from = lane[w];
                    var to = lane[w + 1];
                    var dist = Vector3.Distance(from, to);
                    var steps = Mathf.CeilToInt(dist / cellSize);

                    for (int s = 0; s <= steps; s++)
                    {
                        var t = (float)s / steps;
                        var pos = Vector3.Lerp(from, to, t);
                        var gx = Mathf.RoundToInt((pos.x - center.x) / cellSize);
                        var gz = Mathf.RoundToInt((pos.z - center.z) / cellSize);

                        // 레인 폭만큼 셀 추가
                        for (int dx = -halfWidth; dx <= halfWidth; dx++)
                        {
                            for (int dz = -halfWidth; dz <= halfWidth; dz++)
                            {
                                cells.Add(new Vector2Int(gx + dx, gz + dz));
                            }
                        }
                    }
                }
            }
            return cells;
        }
    }
}
