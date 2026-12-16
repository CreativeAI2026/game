using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// イベントを起こす場所(<see cref="EventTrigger"/> / <see cref="EventInteractor"/>)が持つマップピン1本の出し入れ。
    /// 人物が指定されていれば、その頭上に出して人物に追従させる。無ければ、目印(pinPoint)か Collider の中心に出す。
    /// </summary>
    public sealed class EventPinHolder
    {
        private MapPin _pin;

        /// <summary>ピンが出ているか。</summary>
        public bool Visible => _pin != null;

        /// <summary>
        /// 出すべきなら(出ていなければ)ピンを作り、出すべきでなければ消す。
        /// </summary>
        /// <param name="shouldShow">いま出すべきか。</param>
        /// <param name="owner">イベントを起こす場所。位置の既定(Collider の中心)に使う。</param>
        /// <param name="pinPoint">ピンを出す目印(任意)。</param>
        /// <param name="character">頭上に出す人物(任意)。指定があれば目印より優先する。</param>
        public void Refresh(
            bool shouldShow,
            Component owner,
            Transform pinPoint,
            EventCharacterPresence character
        )
        {
            if (!shouldShow)
            {
                Hide();
                return;
            }
            if (_pin != null)
                return;

            if (character != null)
            {
                _pin = MapPin.Create(character.transform.position);
                if (_pin != null)
                    _pin.Follow(character);
                return;
            }

            var position =
                pinPoint != null ? pinPoint.position : owner.GetComponent<Collider>().bounds.center;
            _pin = MapPin.Create(position);
        }

        /// <summary>ピンを消す。</summary>
        public void Hide()
        {
            if (_pin != null)
                _pin.Remove();
            _pin = null;
        }
    }
}
