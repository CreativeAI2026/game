using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// マップに出すピンの記号を、ピンの数だけ型から複製して使い回す。ミニマップと全画面マップで共用する。
    /// 位置の決め方と「いま見ている階か」はマップ側(<see cref="IPlacement"/>)が決め、別の階のピンは薄く出す。
    /// </summary>
    public sealed class MapPinIconPool
    {
        /// <summary>ピンの記号の置き方。マップごとに実装する。</summary>
        public interface IPlacement
        {
            /// <summary>ワールド座標のピンを、記号の anchoredPosition に変える。</summary>
            Vector2 ToIconPosition(Vector3 world);

            /// <summary>階の番号(<see cref="MinimapLayout.FindLevel"/> の結果)が、いま見ている階に当たるか。</summary>
            bool IsShownLevel(int levelIndex);
        }

        // 記号1つ分。ピンは置いた後に動かないので、どの階にあるかは担当のピンが替わったときだけ調べ直す
        private struct Slot
        {
            public MinimapIconGraphic Icon;
            public MapPin Pin;
            public Vector3 Anchor;
            public int Level;
        }

        private static readonly Color EnemyMarkerColor = new(0.9f, 0.15f, 0.15f, 1f);

        private readonly MinimapIconGraphic _template;
        private readonly List<Slot> _slots = new();
        private readonly List<MinimapIconGraphic> _enemyIcons = new(); // 敵の印(赤い丸)
        private int _shownCount; // 直近の Refresh で出した記号の数

        /// <summary>型を受け取り、型そのものは隠しておく。型が無ければ何も出さない。</summary>
        public MapPinIconPool(MinimapIconGraphic template)
        {
            _template = template;
            if (_template != null)
                _template.gameObject.SetActive(false);
        }

        /// <summary>ピンの数だけ記号を出して置き、余った記号を隠す。</summary>
        public void Refresh(MinimapLayout layout, IPlacement placement, float otherLevelAlpha)
        {
            if (_template == null)
                return;

            var shown = 0;
            // IReadOnlyList の foreach は毎フレーム数え上げ用のオブジェクトを作るので、添字で回す
            var active = MapPin.Active;
            for (var i = 0; i < active.Count; i++)
            {
                var pin = active[i];
                if (pin == null)
                    continue; // 会話・メニュー中でピンの 3D 表示が隠れていても、マップには出す

                var slot = GetSlot(shown);
                var anchor = pin.Anchor;
                if (slot.Pin != pin || slot.Anchor != anchor)
                {
                    slot.Pin = pin;
                    slot.Anchor = anchor;
                    slot.Level = layout.FindLevel(anchor);
                    _slots[shown] = slot;
                }
                shown++;

                slot.Icon.rectTransform.anchoredPosition = placement.ToIconPosition(anchor);
                var tint = slot.Icon.color;
                tint.a = placement.IsShownLevel(slot.Level) ? 1f : otherLevelAlpha;
                slot.Icon.color = tint;
            }

            for (var i = shown; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                slot.Icon.gameObject.SetActive(false);
                slot.Pin = null; // 消えたピンを持ち続けない
                _slots[i] = slot;
            }
            _shownCount = shown;

            RefreshEnemyMarkers(layout, placement, otherLevelAlpha);
        }

        // 追ってくる敵の印。動くので毎回位置と階を調べ直す。ピンとは別の枠で持ち、ピンの探索・階の印には混ぜない。
        private void RefreshEnemyMarkers(
            MinimapLayout layout,
            IPlacement placement,
            float otherLevelAlpha
        )
        {
            var enemies = MapEnemyMarkers.Active;
            var count = 0;
            for (var i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null)
                    continue;

                var icon = GetEnemyIcon(count++);
                var position = enemies[i].position;
                icon.rectTransform.anchoredPosition = placement.ToIconPosition(position);
                var tint = EnemyMarkerColor;
                tint.a = placement.IsShownLevel(layout.FindLevel(position)) ? 1f : otherLevelAlpha;
                icon.color = tint;
            }

            for (var i = count; i < _enemyIcons.Count; i++)
                _enemyIcons[i].gameObject.SetActive(false);
        }

        private MinimapIconGraphic GetEnemyIcon(int index)
        {
            while (_enemyIcons.Count <= index)
            {
                var icon = Object.Instantiate(_template, _template.transform.parent, false);
                icon.SetShape(MinimapIconGraphic.IconShape.Dot);
                _enemyIcons.Add(icon);
            }
            var found = _enemyIcons[index];
            found.gameObject.SetActive(true);
            return found;
        }

        /// <summary>
        /// 画面上の点 <paramref name="screenPoint"/> から <paramref name="radius"/>(px)以内にある、一番近い記号のピンを探す。
        /// 見つかれば、ピンの先端の位置と、そのピンのある階の番号も返す。
        /// </summary>
        public bool TryFindPinAt(
            Vector2 screenPoint,
            Camera eventCamera,
            float radius,
            out Vector3 anchor,
            out int level
        )
        {
            anchor = default;
            level = -1;
            var nearest = radius * radius;
            var found = false;
            for (var i = 0; i < _shownCount; i++)
            {
                var slot = _slots[i];
                var iconPoint = RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    slot.Icon.rectTransform.position
                );
                var distance = (iconPoint - screenPoint).sqrMagnitude;
                if (distance > nearest)
                    continue;
                nearest = distance;
                anchor = slot.Anchor;
                level = slot.Level;
                found = true;
            }
            return found;
        }

        /// <summary>
        /// 直近の <see cref="Refresh"/> で出したピンのある階を <paramref name="hasPin"/>(階の番号で引く)に記録する。
        /// 階の一覧のボタンの印に使う。階は記号が覚えているので、毎フレーム探し直さない。
        /// </summary>
        public void MarkLevelsWithPins(bool[] hasPin)
        {
            System.Array.Clear(hasPin, 0, hasPin.Length);
            for (var i = 0; i < _shownCount; i++)
            {
                var level = _slots[i].Level;
                if (level >= 0 && level < hasPin.Length)
                    hasPin[level] = true;
            }
        }

        private Slot GetSlot(int index)
        {
            while (_slots.Count <= index)
                _slots.Add(
                    new Slot
                    {
                        Icon = Object.Instantiate(_template, _template.transform.parent, false),
                    }
                );
            var slot = _slots[index];
            slot.Icon.gameObject.SetActive(true);
            return slot;
        }
    }
}
