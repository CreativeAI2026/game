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
    /// ・決定音: 押せるボタン・トグルを、決定キーで押したか、クリックしたときに鳴らす。
    /// </summary>
    public sealed class UISoundWatcher : MonoBehaviour
    {
        private readonly List<RaycastResult> _hits = new();
        private GameObject _lastSelected;
        private Selectable _lastSelectable;
        private Vector2 _lastPointer;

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

            // 決定キーは、前のフレームまで選んでいた物に効く
            if (UIInputActionMap.WasSubmitPressedThisFrame() && IsPressable(_lastSelectable))
                GameSounds.Play(s => s.Decide, this);
            else if (clicked && IsPressable(SelectableUnderPointer(eventSystem, pointer)))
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

        // クリックしたフレームだけ呼ぶ。一番手前に当たった UI から、押せる物を探す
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
