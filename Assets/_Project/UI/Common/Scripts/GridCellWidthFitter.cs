using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 列数を保ったまま、グリッドのマスを親の幅に合わせた正方形にする。画面の比率が変わっても端まで揃う。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GridLayoutGroup))]
    public sealed class GridCellWidthFitter : MonoBehaviour
    {
        private GridLayoutGroup _grid;
        private RectTransform _rect;
        private float _lastWidth = -1f;

        private void Awake()
        {
            _grid = GetComponent<GridLayoutGroup>();
            _rect = (RectTransform)transform;
        }

        private void LateUpdate()
        {
            float width = _rect.rect.width;
            if (Mathf.Approximately(width, _lastWidth) || width <= 0f)
                return;
            _lastWidth = width;
            int columns = Mathf.Max(1, _grid.constraintCount);
            float cellWidth = Mathf.Max(
                1f,
                (width - _grid.padding.horizontal - (columns - 1) * _grid.spacing.x) / columns
            );
            _grid.cellSize = Vector2.one * cellWidth;
        }
    }
}
