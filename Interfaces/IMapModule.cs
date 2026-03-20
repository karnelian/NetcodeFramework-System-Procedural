using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 맵 모듈 프리팹이 구현하는 계약.
    /// 모듈의 물리적 범위와 속성(Walkable, Placeable)을 제공한다.
    /// </summary>
    public interface IMapModule
    {
        /// <summary>모듈의 월드 바운드</summary>
        Bounds GetBounds();

        /// <summary>NavMesh Walkable 여부</summary>
        bool IsWalkable { get; }

        /// <summary>터렛 등 오브젝트 배치 가능 여부</summary>
        bool IsPlaceable { get; }

        /// <summary>모듈 카테고리</summary>
        MapModuleCategory Category { get; }
    }

    /// <summary>맵 모듈 카테고리</summary>
    public enum MapModuleCategory
    {
        Ground,      // 바닥 — NavMesh Walkable, 배치 가능
        Wall,        // 외벽 — PerimeterWall 전용, 맵 경계 밀폐
        Obstacle,    // 내부 장애물 — Scatter/Cluster, 경로 보장
        Cover,       // 엄폐물 — NavMesh 부분 차단, 배치 불가
        Hazard,      // 위험 지역 — NavMesh Walkable, 피해 부여
        Decoration   // 장식 — 비주얼만, 충돌 없음
    }

    /// <summary>Arena 링 영역</summary>
    public enum ArenaRing
    {
        Core,    // 중앙 (코어존)
        Inner,   // Ring 1: 코어 인접
        Middle,  // Ring 2: 중간
        Outer    // Ring 3: 외곽
    }
}
