using System.Collections.Generic;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 全画面マップ。北を上にして1つの階を描き、現在地とマップピンを重ねる。ホイールで拡大、ドラッグで移動する。
    /// </summary>
    public sealed class MapPanel
        : MonoBehaviour,
            IPointerClickHandler,
            IBeginDragHandler,
            IDragHandler,
            IEndDragHandler,
            MapPinIconPool.IPlacement
    {
        [SerializeField]
        private MinimapLayout _layout;

        [SerializeField, Tooltip("地図を見せる範囲(RectMask2D 付き)")]
        private RectTransform _viewport;

        [SerializeField]
        private MinimapMap _map;

        [SerializeField]
        private RectTransform _playerIcon;

        [SerializeField, Tooltip("ピンの記号の型。実行時に複製して使う")]
        private MinimapIconGraphic _pinTemplate;

        [SerializeField, Tooltip("階ボタンの型。実行時に階の数だけ複製する")]
        private Button _floorButtonTemplate;

        [SerializeField]
        private TMP_Text _floorTitle;

        [SerializeField]
        private Button _closeButton;

        [SerializeField, Range(0.5f, 1f), Tooltip("階全体を収めるとき、表示範囲のどれだけを使うか")]
        private float _fitRatio = 0.94f;

        [SerializeField, Range(0f, 1f), Tooltip("別の階を見ているときのプレイヤーの不透明度")]
        private float _otherFloorAlpha = 0.35f;

        [SerializeField]
        private Color _floorButtonColor = new(0.12f, 0.15f, 0.2f, 0.95f);

        [SerializeField]
        private Color _floorButtonSelectedColor = new(0.2f, 0.42f, 0.66f, 1f);

        [SerializeField, Tooltip("選んでいる階のボタンを、左へずらす幅(px)")]
        private float _selectedPopOut = 14f;

        [SerializeField, Tooltip("選んでいる階の左に出す、三角のカーソルの色")]
        private Color _cursorColor = new(1f, 0.82f, 0.25f, 1f);

        [SerializeField, Tooltip("ボタンのスライドとカーソルの上下の速さ(大きいほど速い)")]
        private float _slideSpeed = 16f;

        [SerializeField, Tooltip("建物が替わるところに足す、区切りの高さ(px)")]
        private float _buildingGap = 20f;

        [
            SerializeField,
            Range(1.5f, 10f),
            Tooltip("拡大できる上限(階全体が収まる大きさを 1 とした倍率)")
        ]
        private float _maxZoom = 5f;

        [SerializeField, Range(1.05f, 2f), Tooltip("ホイールを1目盛り回したときの拡大・縮小の倍率")]
        private float _zoomStep = 1.25f;

        [
            SerializeField,
            Tooltip("階を替えたとき、地図が薄い状態から戻るまでの秒数(0 でフェードしない)")
        ]
        private float _fadeSeconds = 0.18f;

        [SerializeField, Range(0f, 1f), Tooltip("階を替えた直後の、地図の不透明度")]
        private float _fadeStartAlpha = 0.15f;

        private const float PinHoverRadius = 18f; // px

        private readonly List<MinimapLayout.Level> _shown = new(); // 見せている階(1つの階と見なす別の建物の階も含む)
        private Canvas _rootCanvas;
        private MapPanZoom _view;
        private MapFloorList _floorList;
        private MapPinTooltip _tooltip;
        private MapPinIconPool _pins;
        private Transform _player;
        private Graphic _playerGraphic;
        private int _floorIndex = -1; // 見せている階を代表する番号(MinimapLayout.FloorOf)
        private Rect _bounds; // 見せている階全体の範囲
        private bool _opening; // 開いた直後(拡大を戻すだけでフェードしない)
        private bool _dragging;
        private CanvasGroup _viewGroup;
        private float _fadeTime;

        private void Awake()
        {
            _playerGraphic = _playerIcon.GetComponent<Graphic>();
            var canvas = GetComponentInParent<Canvas>();
            _rootCanvas = canvas != null ? canvas.rootCanvas : null;
            _view = new MapPanZoom(_fitRatio, _maxZoom);
            _pins = new MapPinIconPool(_pinTemplate);
            _viewGroup = ResidentUIVisibility.GetOrAddGroup(_viewport.gameObject);
            _floorButtonTemplate.gameObject.SetActive(false);
            _floorList = new MapFloorList(
                _layout,
                _floorButtonTemplate,
                new MapFloorList.Style
                {
                    ButtonColor = _floorButtonColor,
                    SelectedColor = _floorButtonSelectedColor,
                    CursorColor = _cursorColor,
                    PinColor = _pinTemplate.color,
                    HereColor = _playerGraphic.color,
                    SelectedPopOut = _selectedPopOut,
                    SlideSpeed = _slideSpeed,
                    BuildingGap = _buildingGap,
                },
                IsPointerOver,
                ShowFloor
            );
            _tooltip = new MapPinTooltip((RectTransform)transform, _floorTitle.font);
        }

        private void OnEnable()
        {
            _closeButton.onClick.AddListener(Close);
            PlayerRegistry.Changed += Bind;
            Bind(PlayerRegistry.Current);
            _opening = true;
            _floorList.SnapNextUpdate();

            if (_player != null)
                ShowFloor(PlayerFloor);
            else
                ShowFloor(_layout.Levels.Count > 0 ? 0 : -1);
        }

        private void OnDisable()
        {
            _closeButton.onClick.RemoveListener(Close);
            PlayerRegistry.Changed -= Bind;
        }

        // UIRoot はパネルのオン・オフの通知を受けるので、ここで閉じてよい
        private void Close() => gameObject.SetActive(false);

        private void Bind(PlayerController player) =>
            _player = player != null ? player.transform : null;

        private void LateUpdate()
        {
            if (_floorIndex < 0)
                return;
            Fit(); // 画面の大きさが変わっても収まるよう毎回合わせる
            HandleZoomInput();
            var content = _map.RectTransform;
            content.localScale = new Vector3(_view.PixelsPerUnit, _view.PixelsPerUnit, 1f);
            content.anchoredPosition = -_view.Center * _view.PixelsPerUnit;
            UpdatePlayer();
            _pins.Refresh(_layout, this, _otherFloorAlpha);
            _floorList.UpdateMarks(_pins, PlayerFloor);
            _floorList.Animate(_floorIndex);
            UpdateFade();
            UpdatePinTooltip();
            _opening = false;
        }

        private int PlayerFloor =>
            _player != null ? _layout.FloorOf(_layout.FindLevel(_player.position)) : -1;

        // 階を替えた直後は地図を薄くして戻す
        private void UpdateFade()
        {
            if (_fadeTime >= _fadeSeconds)
                return;
            _fadeTime = Mathf.Min(_fadeTime + Time.unscaledDeltaTime, _fadeSeconds);
            var t = _fadeSeconds > 0f ? _fadeTime / _fadeSeconds : 1f;
            _viewGroup.alpha = Mathf.Lerp(_fadeStartAlpha, 1f, t);
        }

        // 階ボタンの上のホイールは階の切り替えに使う
        private void HandleZoomInput()
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return;
            var scroll = mouse.scroll.ReadValue().y;
            if (scroll == 0f)
                return;
            var pointer = mouse.position.ReadValue();
            if (_floorList.IsOver(pointer) || !IsPointerOver(_viewport, pointer))
                return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _viewport,
                pointer,
                EventCamera(),
                out var local
            );
            _view.ZoomAt(local - _viewport.rect.center, scroll > 0f ? _zoomStep : 1f / _zoomStep);
        }

        /// <summary>左ボタンのドラッグを始める(階ボタンの上から始めたものは除く)。</summary>
        public void OnBeginDrag(PointerEventData eventData) =>
            _dragging =
                eventData.button == PointerEventData.InputButton.Left
                && !_floorList.IsOver(eventData.position);

        /// <summary>ドラッグを終える。</summary>
        public void OnEndDrag(PointerEventData eventData) => _dragging = false;

        /// <summary>ドラッグした分だけ地図を動かす。</summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _floorIndex < 0)
                return;
            var scale = _rootCanvas != null ? _rootCanvas.scaleFactor : 1f;
            _view.Drag(eventData.delta / scale);
        }

        // Overlay のキャンバスはカメラを使わない
        private Camera EventCamera() =>
            _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _rootCanvas.worldCamera
                : null;

        private bool IsPointerOver(RectTransform rect, Vector2 screenPoint) =>
            RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, EventCamera());

        /// <summary>ダブルクリックで閉じる。</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && eventData.clickCount >= 2)
                Close();
        }

        private void UpdatePinTooltip()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pointer = mouse.position.ReadValue();
                if (
                    IsPointerOver(_viewport, pointer)
                    && !_floorList.IsOver(pointer)
                    && _pins.TryFindPinAt(
                        pointer,
                        EventCamera(),
                        PinHoverRadius,
                        out var anchor,
                        out var level
                    )
                )
                {
                    var meters =
                        _player != null
                            ? Mathf.RoundToInt(
                                Vector2.Distance(
                                    new Vector2(_player.position.x, _player.position.z),
                                    new Vector2(anchor.x, anchor.z)
                                )
                            )
                            : -1;
                    var title = level >= 0 ? _layout.Levels[level].Title : "ピン";
                    _tooltip.Show(pointer, EventCamera(), title, meters, level);
                    return;
                }
            }
            _tooltip.Hide();
        }

        private void ShowFloor(int index)
        {
            if (index == _floorIndex && !_opening)
                return;
            _floorIndex = index;
            _view.Reset();
            _fadeTime = _opening ? _fadeSeconds : 0f;
            if (_opening)
                _viewGroup.alpha = 1f; // 前回の途中で閉じても、薄いまま開かない
            _layout.LevelsOnFloor(index, _shown);
            _map.Show(_shown);
            if (_shown.Count == 0)
                return;

            _bounds = _shown[0].Bounds;
            foreach (var level in _shown)
                _bounds = Rect.MinMaxRect(
                    Mathf.Min(_bounds.xMin, level.Bounds.xMin),
                    Mathf.Min(_bounds.yMin, level.Bounds.yMin),
                    Mathf.Max(_bounds.xMax, level.Bounds.xMax),
                    Mathf.Max(_bounds.yMax, level.Bounds.yMax)
                );
            Fit();
            _floorTitle.text = _shown[0].Title;
        }

        private void Fit() => _view.Fit(_bounds, _viewport.rect.size);

        private void UpdatePlayer()
        {
            if (_player == null)
            {
                _playerIcon.gameObject.SetActive(false);
                return;
            }
            _playerIcon.gameObject.SetActive(true);
            var position = _player.position;
            _playerIcon.anchoredPosition = _view.ToViewport(position);
            var forward = _player.forward;
            _playerIcon.localRotation = Quaternion.Euler(
                0f,
                0f,
                -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg
            );
            SetAlpha(_playerGraphic, PlayerFloor == _floorIndex ? 1f : _otherFloorAlpha);
        }

        Vector2 MapPinIconPool.IPlacement.ToIconPosition(Vector3 world) => _view.ToViewport(world);

        bool MapPinIconPool.IPlacement.IsShownLevel(int levelIndex) =>
            _layout.FloorOf(levelIndex) == _floorIndex;

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            var tint = graphic.color;
            tint.a = alpha;
            graphic.color = tint;
        }
    }
}
