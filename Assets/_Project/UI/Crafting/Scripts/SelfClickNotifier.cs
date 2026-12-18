using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreativeAI.UI
{
    /// <summary>
    /// 自分自身(子ではなくこの GameObject)を左クリックされたら、<see cref="Clicked"/> を出す。
    /// </summary>
    public sealed class SelfClickNotifier : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>この GameObject 自身が左クリックされたときに呼ばれる。</summary>
        public event Action Clicked;

        /// <summary>押したところと離したところが、どちらもこの GameObject 自身なら <see cref="Clicked"/> を出す。</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (
                eventData.button != PointerEventData.InputButton.Left
                || eventData.pointerPressRaycast.gameObject != gameObject
                || eventData.pointerCurrentRaycast.gameObject != gameObject
            )
            {
                return;
            }

            Clicked?.Invoke();
        }
    }
}
