using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CreativeAI.UI
{
    /// <summary>
    /// この GameObject 自身(子ではなく)が左クリックされたら <see cref="Clicked"/> を出す。
    /// </summary>
    public sealed class SelfClickNotifier : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>クリックされた。</summary>
        public event Action Clicked;

        /// <summary>押した所と離した所がどちらも自分自身のときだけ通す。</summary>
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
