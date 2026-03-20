using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>맵 구역 판정 인터페이스. 토폴로지별 구현.</summary>
    public interface IZoneProvider
    {
        MapZone GetZone(Vector3 worldPos, Vector3 mapCenter);
        bool IsInsideMap(Vector3 worldPos, Vector3 mapCenter);
    }
}
