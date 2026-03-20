namespace GenreFramework.Procedural
{
    /// <summary>모듈 배치 회전 타입</summary>
    public enum PlacementType
    {
        FreeRotation,   // 아무 방향 (바위, 잔해, 장식)
        AlignToEdge,    // 맵 경계를 따라 회전 (벽, 울타리)
        AlignToPath,    // 경로와 수직 배치 (바리케이드, 엄폐물)
        Fixed           // 회전 없이 0도 (건물, 특수 구조물)
    }
}
