using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// どの画面のボタンでも、EventSystem の選択と入力を見て選択音・決定音を鳴らす常駐の見張り役。
    /// 選択音はキー・パッドの移動時だけ（開いた直後の自動選択で鳴らさないため）。
    /// 決定音は同じフレームに場面の音が鳴っていれば鳴らさない。
    /// </summary>
    public sealed class UISoundWatcher : MonoBehaviour
    {
        private readonly List<RaycastResult> _hits = new();

        // 毎フレーム GetComponent しないよう、当たった物・選んだ物から引いた Selectable を覚えておく
        private readonly Dictionary<GameObject, Selectable> _selectables = new();

        private GameObject _lastSelected;

        // 前のフレームの終わりに、選んでいた物が押せる状態だったか（決定キーはこれに効く）
        private bool _lastSelectedPressable;

        private bool _hasLastPointer;
        private Vector2 _lastPointer;

        private Selectable _hovered;

        private Selectable _pressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(UISoundWatcher));
            DontDestroyOnLoad(go);
            go.AddComponent<UISoundWatcher>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // 消えたシーンの物を持ち続けないよう、シーンを読み込むたびに忘れる
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _selectables.Clear();

        // EventSystem が入力を処理し終えた後に見る（Update の順番に左右されないため LateUpdate）
        private void LateUpdate()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            bool hasPointer = UIInputActionMap.TryReadPointerPosition(out Vector2 pointer);
            bool pointerMoved = hasPointer && _hasLastPointer && pointer != _lastPointer;
            if (hasPointer)
            {
                _lastPointer = pointer;
                _hasLastPointer = true;
            }
            bool clicked = UIInputActionMap.WasClickPressedThisFrame();
            bool held = UIInputActionMap.IsClickPressed();

            // マウスの下の物は、動いたときと押している間だけ調べ直す
            Selectable previousHover = _hovered;
            Selectable hover =
                hasPointer && (pointerMoved || clicked || held || _pressed != null)
                    ? SelectableUnderPointer(eventSystem, pointer)
                    : previousHover;

            if (ShouldPlayDecide(clicked, held, previousHover, hover))
                GameSounds.Play(s => s.Decide, this);
            _hovered = hover;

            var selected = eventSystem.currentSelectedGameObject;
            if (selected != _lastSelected)
            {
                if (
                    _lastSelected != null
                    && selected != null
                    && UIInputActionMap.ReadNavigate() != Vector2.zero
                )
                    GameSounds.Play(s => s.Select, this);
                _lastSelected = selected;
            }
            _lastSelectedPressable = selected != null && IsPressable(Lookup(selected));
        }

        private bool ShouldPlayDecide(
            bool clicked,
            bool held,
            Selectable previousHover,
            Selectable hover
        )
        {
            // 決定キーは、前のフレームの終わりに選んでいて押せた物に効く
            bool pressed = UIInputActionMap.WasSubmitPressedThisFrame() && _lastSelectedPressable;

            if (clicked)
                _pressed = hover;
            else if (_pressed != null && !held)
            {
                // 離したときにはボタンが画面ごと消えていることがあるので、前のフレームの位置で決める
                pressed |= _pressed == previousHover && IsPressable(_pressed);
                _pressed = null;
            }

            return pressed && GameSounds.LastPlayedFrame != Time.frameCount;
        }

        private Selectable SelectableUnderPointer(EventSystem eventSystem, Vector2 pointer)
        {
            var pointerData = new PointerEventData(eventSystem) { position = pointer };
            _hits.Clear();
            eventSystem.RaycastAll(pointerData, _hits);
            return _hits.Count > 0 ? Lookup(_hits[0].gameObject) : null;
        }

        // ボタンの中の文字や画像に当たったときは、そのボタンを返す
        private Selectable Lookup(GameObject go)
        {
            if (!_selectables.TryGetValue(go, out var selectable))
            {
                selectable = go.GetComponentInParent<Selectable>();
                _selectables[go] = selectable;
            }
            return selectable;
        }

        private static bool IsPressable(Selectable selectable) =>
            selectable != null
            && selectable.isActiveAndEnabled
            && selectable.IsInteractable()
            && (selectable is Button || selectable is Toggle);
    }
}
