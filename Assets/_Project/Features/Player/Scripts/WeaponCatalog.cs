using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 武器の定義(<see cref="WeaponData"/>)の一覧。<b>並び順 = 武器を切り替える順</b>(E = 次の武器 で進む向き)で、
    /// 武器切替 HUD の並びもこの順になる。
    /// 武器は所持品の外なので、ItemCatalog とは分けて Resources に置く。
    /// events.json とセーブは武器を <see cref="WeaponData.key"/> で指し、ここで定義に引き直す。
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponCatalog", menuName = "Scriptable Objects/WeaponCatalog")]
    public sealed class WeaponCatalog : ScriptableObject
    {
        private static WeaponCatalog _instance;
        private static WeaponCatalog _injected;

        /// <summary>Resources の WeaponCatalog。テストで差し替えたときはそれを返す。</summary>
        public static WeaponCatalog Instance
        {
            get
            {
                if (_injected != null)
                    return _injected;
                if (_instance == null)
                    _instance = Resources.Load<WeaponCatalog>("WeaponCatalog");
                return _instance;
            }
        }

        /// <summary>テスト専用: <see cref="Instance"/> を指定の一覧に差し替える。null で解除する。</summary>
        public static void InjectForTests(IReadOnlyList<WeaponData> weapons)
        {
            if (_injected != null)
                DestroyImmediate(_injected);
            _injected = null;
            if (weapons == null)
                return;
            _injected = CreateInstance<WeaponCatalog>();
            _injected._weapons = new List<WeaponData>(weapons).ToArray();
        }

        [Tooltip("並び順 = 武器を切り替える順(E で次へ進む向き)。武器切替 HUD の並びもこの順")]
        [SerializeField]
        private WeaponData[] _weapons = Array.Empty<WeaponData>();

        /// <summary>全武器の定義(切り替える順)。</summary>
        public IReadOnlyList<WeaponData> Weapons => _weapons;

        /// <summary>キーの武器の定義。未知のキー・空なら null。</summary>
        public WeaponData Find(string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            return Array.Find(_weapons, weapon => weapon != null && weapon.key == key);
        }

        /// <summary>切り替える順での位置。一覧に無ければ -1。</summary>
        public int IndexOf(WeaponData weapon) =>
            weapon != null ? Array.IndexOf(_weapons, weapon) : -1;

#if UNITY_EDITOR
        /// <summary>キーの未設定・重複は、events.json やセーブから引けなくなるので編集時に警告する。</summary>
        private void OnValidate()
        {
            var seen = new HashSet<string>();
            foreach (var weapon in _weapons)
            {
                if (weapon == null)
                    continue;
                if (string.IsNullOrEmpty(weapon.key))
                    Debug.LogWarning($"{name}: 武器「{weapon.name}」のキーが空です", this);
                else if (!seen.Add(weapon.key))
                    Debug.LogWarning($"{name}: 武器のキー「{weapon.key}」が重複しています", this);
            }
        }
#endif
    }
}
