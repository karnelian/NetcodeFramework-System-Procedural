namespace GenreFramework.Procedural
{
    /// <summary>범용 맵 구역. 원형이든 사각형이든 사용 가능.</summary>
    public enum MapZone
    {
        Center,  // 맵 중앙 (코어존)
        Inner,   // 중앙 인접
        Middle,  // 중간
        Edge,    // 외곽/경계
        Corner   // 사각형 전용: 4 꼭짓점 영역
    }
}
