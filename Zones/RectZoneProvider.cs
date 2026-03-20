using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>사각형 맵 Zone 판정. Center/Inner/Middle/Edge/Corner.</summary>
    public class RectZoneProvider : IZoneProvider
    {
        private readonly float _halfWidth;
        private readonly float _halfHeight;
        private readonly float _coreRadius;

        public RectZoneProvider(float width, float height, float coreRadius)
        {
            _halfWidth = width * 0.5f;
            _halfHeight = height * 0.5f;
            _coreRadius = coreRadius;
        }

        public MapZone GetZone(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;
            var ax = Mathf.Abs(offset.x);
            var az = Mathf.Abs(offset.z);
            var dist = new Vector2(offset.x, offset.z).magnitude;

            if (dist <= _coreRadius) return MapZone.Center;

            var nx = _halfWidth > 0.001f ? ax / _halfWidth : 0f;
            var nz = _halfHeight > 0.001f ? az / _halfHeight : 0f;

            if (nx > 0.8f && nz > 0.8f) return MapZone.Corner;
            if (nx > 0.8f || nz > 0.8f) return MapZone.Edge;
            if (nx > 0.5f || nz > 0.5f) return MapZone.Middle;

            return MapZone.Inner;
        }

        public bool IsInsideMap(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;
            return Mathf.Abs(offset.x) <= _halfWidth
                && Mathf.Abs(offset.z) <= _halfHeight;
        }
    }
}
