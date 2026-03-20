using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 맵 모듈 프리팹에 붙는 컴포넌트. IMapModule 구현.
    /// Renderer에서 자동으로 Bounds를 계산한다.
    /// </summary>
    public class MapModule : MonoBehaviour, IMapModule
    {
        [Header("=== Module Properties ===")]
        [Tooltip("모듈 카테고리")]
        [SerializeField] private MapModuleCategory _category;

        [Tooltip("NavMesh Walkable 여부")]
        [SerializeField] private bool _isWalkable = true;

        [Tooltip("터렛 등 오브젝트 배치 가능 여부")]
        [SerializeField] private bool _isPlaceable = true;

        public MapModuleCategory Category => _category;
        public bool IsWalkable => _isWalkable;
        public bool IsPlaceable => _isPlaceable;

        /// <summary>모듈의 월드 바운드 계산</summary>
        public Bounds GetBounds()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(transform.position, Vector3.one);

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = _category switch
            {
                MapModuleCategory.Ground => new Color(0.2f, 0.8f, 0.2f, 0.3f),
                MapModuleCategory.Wall => new Color(0.3f, 0.3f, 0.7f, 0.3f),
                MapModuleCategory.Obstacle => new Color(0.8f, 0.2f, 0.2f, 0.3f),
                MapModuleCategory.Cover => new Color(0.8f, 0.8f, 0.2f, 0.3f),
                MapModuleCategory.Hazard => new Color(0.8f, 0.4f, 0f, 0.3f),
                MapModuleCategory.Decoration => new Color(0.5f, 0.5f, 0.5f, 0.3f),
                _ => Color.white
            };
            var bounds = GetBounds();
            Gizmos.DrawCube(bounds.center, bounds.size);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
#endif
    }
}
