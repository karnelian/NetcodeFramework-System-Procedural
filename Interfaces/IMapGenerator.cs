using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>모든 맵 토폴로지가 구현하는 공통 계약.</summary>
    public interface IMapGenerator
    {
        void Generate(int seed);
        void Clear();
        bool IsGenerated { get; }
        int CurrentSeed { get; }
        bool IsInsideBounds(Vector3 worldPosition);
        bool IsPlaceableAt(Vector3 worldPosition);
        IReadOnlyList<PlacedModule> GetPlacedModules();
        int GroundTileCount { get; }

        /// <summary>월드 좌표의 Zone 조회 (토폴로지 독립)</summary>
        MapZone GetZoneAt(Vector3 worldPosition);

        /// <summary>맵 설정 조회</summary>
        MapGeneratorSettings GetSettings();

        /// <summary>셀 크기</summary>
        float CellSize { get; }

        /// <summary>런타임 모듈 배치 가능 여부 (모듈 크기 고려)</summary>
        bool CanPlaceModule(Vector3 worldPosition, MapModuleData module);

        /// <summary>런타임 모듈 배치</summary>
        PlacedModule? PlaceModuleAt(Vector3 worldPosition, MapModuleData module);

        /// <summary>런타임 모듈 제거</summary>
        bool RemoveModuleAt(Vector3 worldPosition);
    }

    /// <summary>맵 생성 결과</summary>
    public struct GenerateResult
    {
        public bool Success;
        public string ErrorMessage;
        public int GroundTileCount;
        public int OverlayCount;
        public float GenerationTimeMs;
    }

    /// <summary>배치된 모듈 데이터</summary>
    public struct PlacedModule
    {
        public GameObject Instance;
        public MapModuleData Data;
        public Bounds WorldBounds;
        public MapZone Zone;
    }
}
