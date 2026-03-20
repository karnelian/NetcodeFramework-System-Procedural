using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>원형 맵 Zone 판정. ArenaRing → MapZone 매핑.</summary>
    public class CircleZoneProvider : IZoneProvider
    {
        private readonly float _coreRadius;
        private readonly float _innerRadius;
        private readonly float _middleRadius;
        private readonly float _outerRadius;

        public CircleZoneProvider(float core, float inner, float middle, float outer)
        {
            _coreRadius = core;
            _innerRadius = inner;
            _middleRadius = middle;
            _outerRadius = outer;
        }

        public MapZone GetZone(Vector3 worldPos, Vector3 mapCenter)
        {
            var dist = new Vector2(worldPos.x - mapCenter.x, worldPos.z - mapCenter.z).magnitude;
            if (dist <= _coreRadius) return MapZone.Center;
            if (dist <= _innerRadius) return MapZone.Inner;
            if (dist <= _middleRadius) return MapZone.Middle;
            return MapZone.Edge;
        }

        public bool IsInsideMap(Vector3 worldPos, Vector3 mapCenter)
        {
            var dist = new Vector2(worldPos.x - mapCenter.x, worldPos.z - mapCenter.z).magnitude;
            return dist <= _outerRadius;
        }
    }
}
