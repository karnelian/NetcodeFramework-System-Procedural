namespace GenreFramework.Procedural
{
    /// <summary>맵 형태</summary>
    public enum MapShape
    {
        Circle,      // 원형 — outerRadius 기반
        Rectangle    // 사각형 — width × height 기반
    }

    /// <summary>Obstacle 배치 전략 (Flags로 복합 선택 가능)</summary>
    [System.Flags]
    public enum ObstaclePlacementStrategy
    {
        None = 0,
        Scatter = 1 << 0,        // 개별 랜덤 배치
        PerimeterWall = 1 << 1,  // 외곽 경계 벽
        Cluster = 1 << 2         // 군집 배치
    }
}
