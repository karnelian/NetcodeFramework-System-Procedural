using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>맵 생성 완료 이벤트</summary>
    public struct OnMapGenerated : IEvent
    {
        public int Seed;
        public int ModuleCount;
        public int GroundTileCount;
        public float MapRadius;
    }

    /// <summary>맵 제거 이벤트</summary>
    public struct OnMapCleared : IEvent
    {
    }
}
