using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// セッション常駐の武器の持ち物。どの武器を入手したかと、選んでいる1本を持つ。
    /// 武器の定義(補正の値・アイコン)と切り替える順は <see cref="WeaponCatalog"/>、プレイヤーに持たせる見た目は <see cref="PlayerWeapons"/> が受け持つ。
    ///
    /// 仕様:
    /// - 主人公は最初1本も持たない。イベントの giveWeapon(<see cref="IWeaponGiver"/>)で入手する。
    /// - 切り替えられるのは<b>入手ずみの武器だけ</b>。未入手はスキップされる(押しても変化なし)。
    /// - 最初の1本を入手したら、それを選ぶ。
    /// </summary>
    public sealed class WeaponManager : MonoBehaviour, IWeaponGiver
    {
        /// <summary>セッション常駐のインスタンス。セッション開始前は null。</summary>
        public static WeaponManager Instance { get; private set; }

        /// <summary>選んでいる武器が変わったとき。true: 前へ(左回転) / false: 次へ(右回転)。入手・復元で選び直したときも false。</summary>
        public event Action<bool> SelectionChanged;

        /// <summary>入手ずみの武器が変わったとき。武器切替 UI が 0本→非表示 / 1本以上→表示 に使う。</summary>
        public event Action OwnedChanged;

        // 入手ずみの武器。WeaponCatalog の並び(切り替える順)に並べておく。
        private readonly List<WeaponData> _owned = new();

        /// <summary>入手ずみの武器。切り替える順(E で進む順)に並んでいる。</summary>
        public IReadOnlyList<WeaponData> Owned => _owned;

        /// <summary>選んでいる武器。1本も持っていなければ null。</summary>
        public WeaponData Selected { get; private set; }

        /// <summary>選んでいる武器の補正。最終ステータスに乗るのは選択中の1本だけで、0本なら 0。</summary>
        public EquipmentBonus GetSelectedBonus() => Selected != null ? Selected.Bonus : default;

        /// <summary>セッション常駐の武器の持ち物を1つだけ生成する(既存ならそれを返す)。</summary>
        public static WeaponManager EnsureResident()
        {
            if (Instance != null)
                return Instance;
            return new GameObject(nameof(WeaponManager)).AddComponent<WeaponManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>入手ずみか。</summary>
        public bool IsOwned(WeaponData weapon) => weapon != null && _owned.Contains(weapon);

        /// <summary><see cref="Owned"/> の中で何番目か(切り替える順)。未所持・null なら -1。</summary>
        public int PositionOf(WeaponData weapon) => weapon != null ? _owned.IndexOf(weapon) : -1;

        /// <summary>
        /// IWeaponGiver。キー(<see cref="WeaponData.key"/>)の武器を1本入手する。既に所持なら何もしない。
        /// 最初の1本なら選択する。
        /// </summary>
        public void GiveWeapon(string weaponKey)
        {
            var weapon = Find(weaponKey);
            if (weapon == null)
            {
                Debug.LogWarning(
                    $"[WeaponManager] 未知の weaponKey '{weaponKey}'(WeaponCatalog に無い)。入手をスキップしました。"
                );
                return;
            }
            Give(weapon);
        }

        /// <summary>武器を1本入手する。null・既に所持・WeaponCatalog に無いなら何もしない。最初の1本なら選択する。</summary>
        public void Give(WeaponData weapon)
        {
            if (weapon == null || IsOwned(weapon))
                return;

            SetOwned(new HashSet<WeaponData>(_owned) { weapon });
            if (!IsOwned(weapon))
            {
                Debug.LogWarning(
                    $"[WeaponManager] 武器「{weapon.name}」は WeaponCatalog に無いため入手できません。"
                );
                return;
            }

            bool isFirst = _owned.Count == 1;
            if (isFirst)
                Selected = weapon;

            OwnedChanged?.Invoke();
            if (isFirst)
                SelectionChanged?.Invoke(false);
        }

        /// <summary>入手ずみ武器の並びで次の1本へ。切り替わったら true。</summary>
        public bool SelectNext() => TryStep(+1, false);

        /// <summary>入手ずみ武器の並びで前の1本へ。切り替わったら true。</summary>
        public bool SelectPrevious() => TryStep(-1, true);

        // --- セーブ(SaveService・LoadService から呼ばれる) ---

        /// <summary>保存用に入手ずみ武器のキーを返す。</summary>
        public IReadOnlyList<string> CaptureOwnedWeaponKeys()
        {
            var keys = new List<string>(_owned.Count);
            foreach (var weapon in _owned)
                keys.Add(weapon.key);
            return keys;
        }

        /// <summary>
        /// 入手ずみ武器と選択中の武器をキーでまとめて差し替える(ロード・はじめから)。
        /// 選択が未所持・未知なら所持の先頭に寄せる。
        /// </summary>
        public void RestoreWeapons(IReadOnlyList<string> ownedWeaponKeys, string selectedWeaponKey)
        {
            var owned = new HashSet<WeaponData>();
            if (ownedWeaponKeys != null)
            {
                foreach (var key in ownedWeaponKeys)
                {
                    var weapon = Find(key);
                    if (weapon != null)
                        owned.Add(weapon);
                }
            }
            SetOwned(owned);

            var selected = Find(selectedWeaponKey);
            Selected =
                IsOwned(selected) ? selected
                : _owned.Count > 0 ? _owned[0]
                : null;

            OwnedChanged?.Invoke();
            SelectionChanged?.Invoke(false);
        }

        /// <summary>1本も持たない状態に戻す(はじめから)。</summary>
        public void Clear() => RestoreWeapons(Array.Empty<string>(), null);

        /// <summary>
        /// 入手ずみ武器の並びの中で1つ進む/戻る。0本・1本のときは変化しない
        /// (未入手の武器は選べない = 押しても変化なし)。
        /// </summary>
        private bool TryStep(int direction, bool towardPrevious)
        {
            if (_owned.Count <= 1)
                return false;

            int position = Mathf.Max(0, PositionOf(Selected));
            var next = _owned[(position + direction + _owned.Count) % _owned.Count];
            if (next == Selected)
                return false;

            Selected = next;
            SelectionChanged?.Invoke(towardPrevious);
            return true;
        }

        private static WeaponData Find(string key)
        {
            var catalog = WeaponCatalog.Instance;
            return catalog != null ? catalog.Find(key) : null;
        }

        // 入手ずみを、WeaponCatalog の並び(切り替える順)で持ち直す。カタログに無い武器は持てない。
        private void SetOwned(HashSet<WeaponData> owned)
        {
            _owned.Clear();
            var catalog = WeaponCatalog.Instance;
            if (catalog == null)
                return;
            foreach (var weapon in catalog.Weapons)
            {
                if (weapon != null && owned.Contains(weapon))
                    _owned.Add(weapon);
            }
        }
    }
}
