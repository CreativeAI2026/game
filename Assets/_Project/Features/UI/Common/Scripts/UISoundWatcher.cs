using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// どの画面のボタンでも、選択音と決定音を鳴らす常駐の見張り役。ボタンごとに部品を付けさせないため、
    /// EventSystem の選択と入力を見て鳴らす。音そのものは <see cref="SoundSet"/> の Select / Decide。
    /// ・選択音: 選択が別の物へ移り、それがキー・パッドの移動かマウスを動かしたことによるときだけ鳴らす
    ///   （画面を開いたときにプログラムが最初の物を選ぶ場合まで鳴らすと、開くたびに鳴ってうるさいため）。
    /// ・決定音: 押せるボタン・トグルを、決定キーで押したか、クリックして離したとき（ボタンが反応する瞬間）に鳴らす。
    ///   同じフレームにその場面の音（メニューを閉じる・セーブなど）が鳴っていれば、そちらを優先して鳴らさない。
    /// </summary>
    public sealed class UISoundWatcher : MonoBehaviour
    {
        private readonly List<RaycastResult> _hits = new();
        private GameObject _lastSelected;
        private Selectable _lastSelectable;
        private Vector2 _lastPointer;
        private Selectable _pressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(UISoundWatcher));
            DontDestroyOnLoad(go);
            go.AddComponent<UISoundWatcher>();
        }

        // EventSystem が入力を処理し終えた後に見る（Update の順番に左右されないため LateUpdate）
        private void LateUpdate()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            bool pointerMoved =
                UIInputActionMap.TryReadPointerPosition(out Vector2 pointer)
                && pointer != _lastPointer;
            _lastPointer = pointer;
            bool clicked = UIInputActionMap.WasClickPressedThisFrame();
            if (ShouldPlayDecide(eventSystem, pointer, clicked))
                GameSounds.Play(s => s.Decide, this);

            var selected = eventSystem.currentSelectedGameObject;
            if (selected == _lastSelected)
                return;
            bool byNavigate = UIInputActionMap.ReadNavigate() != Vector2.zero;
            bool byPointer = pointerMoved && !clicked;
            if (_lastSelected != null && selected != null && (byNavigate || byPointer))
                GameSounds.Play(s => s.Select, this);
            _lastSelected = selected;
            _lastSelectable = selected != null ? selected.GetComponent<Selectable>() : null;
        }

        private bool ShouldPlayDecide(EventSystem eventSystem, Vector2 pointer, bool clicked)
        {
            // 決定キーは、前のフレームまで選んでいた物に効く
            bool pressed =
                UIInputActionMap.WasSubmitPressedThisFrame() && IsPressable(_lastSelectable);

            // クリックは離したときにボタンが反応する。押したときに当たった物で決める
            // （離したときには、押されたボタンが自分の画面を閉じて消えていることがあるため）
            if (clicked)
                _pressed = SelectableUnderPointer(eventSystem, pointer);
            else if (_pressed != null && !UIInputActionMap.IsClickPressed())
            {
                pressed |= IsPressable(_pressed);
                _pressed = null;
            }

            return pressed && GameSounds.LastPlayedFrame != Time.frameCount;
        }

        // クリックを押したフレームだけ呼ぶ。一番手前に当たった UI から、押せる物を探す
        private Selectable SelectableUnderPointer(EventSystem eventSystem, Vector2 pointer)
        {
            var pointerData = new PointerEventData(eventSystem) { position = pointer };
            _hits.Clear();
            eventSystem.RaycastAll(pointerData, _hits);
            return _hits.Count > 0 ? _hits[0].gameObject.GetComponentInParent<Selectable>() : null;
        }

        private static bool IsPressable(Selectable selectable) =>
            selectable != null
            && selectable.IsInteractable()
            && (selectable is Button || selectable is Toggle);
    }
}
