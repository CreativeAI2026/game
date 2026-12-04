using System;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    [Serializable]
    public sealed class CharacterWeaponSelection
    {
        [SerializeField]
        private MenuTabButton _button;

        [SerializeField]
        private WeaponData _data;

        public MenuTabButton Button => _button;
        public WeaponData Data => _data;

        public CharacterWeaponSelection(MenuTabButton button, WeaponData data)
        {
            _button = button;
            _data = data;
        }
    }

    /// <summary>
    /// キャラクター画面の武器ボタン、選択状態、武器詳細表示をまとめて管理する。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterWeaponSelector : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _weaponName;

        [SerializeField]
        private TMP_Text _weaponDescription;

        [SerializeField]
        private TMP_Text _attackValue;

        [SerializeField]
        private TMP_Text _criticalRateValue;

        [SerializeField]
        private TMP_Text _criticalDamageValue;

        [SerializeField]
        private Image _weaponPreview;

        [Tooltip("武器ボタンと武器の対応。左右キーで巡回する順はここではなく WeaponCatalog の並び")]
        [SerializeField]
        private List<CharacterWeaponSelection> _weapons = new();

        [Header("文字アニメーション")]
        [SerializeField]
        private bool _animateText = true;

        [SerializeField, Min(0f)]
        private float _textStartDelay = 0.05f;

        [SerializeField, Min(0.001f)]
        private float _characterInterval = 0.035f;

        [SerializeField, Min(0f)]
        private float _sectionDelay = 0.06f;

        // 選んでいない武器のアイコンと名前の色(選んでいる武器は白)。
        private static readonly Color DimmedIcon = new(.62f, .65f, .7f, 1);
        private static readonly Color DimmedLabel =
            UIVisualTheme.Muted * new Color(.7f, .7f, .7f, 1);

        public event Action<WeaponData> SelectionChanged;

        /// <summary>画面で選んでいる武器。未所持ばかりなら null。</summary>
        public WeaponData SelectedWeapon { get; private set; }

        private WeaponManager _ownership;
        private bool _initialized;
        private TmpTypewriterPlayer _typewriter;

        /// <summary>所持を反映する。未所持の武器のボタンは隠し、選んでいる武器が未所持なら選び直す。</summary>
        public void SetOwnedWeapons(WeaponManager manager)
        {
            _ownership = manager;
            foreach (var entry in _weapons)
                if (entry?.Button != null)
                    entry.Button.gameObject.SetActive(IsOwned(entry.Data));
            if (!IsOwned(SelectedWeapon))
                SelectedWeapon = DefaultWeapon();
            if (SelectedWeapon != null)
                ApplySelection();
            else
                SelectionChanged?.Invoke(null);
        }

        private bool IsOwned(WeaponData data) =>
            data != null && (_ownership == null || _ownership.IsOwned(data));

        // 開いたときに選ぶ武器: 実際に選んでいる武器。所持を知らない(テストで単体の prefab を開いた)ときは並びの先頭。
        private WeaponData DefaultWeapon() =>
            _ownership != null
                ? _ownership.Selected
                : _weapons.Find(entry => entry != null && entry.Data != null)?.Data;

        private void Awake()
        {
            _typewriter = new TmpTypewriterPlayer(this);
            Initialize();
        }

        private void OnEnable()
        {
            _typewriter ??= new TmpTypewriterPlayer(this);
            Initialize();
            Select(DefaultWeapon());
        }

        private void OnDisable()
        {
            _typewriter?.CompleteAll();
        }

        private void OnDestroy()
        {
            foreach (CharacterWeaponSelection weapon in _weapons)
            {
                if (weapon?.Button != null)
                    weapon.Button.Clicked -= OnButtonClicked;
            }
        }

        private void Update()
        {
            if (!UIInputActionMap.TryReadDiscreteMove(out Vector2Int step))
                return;

            int direction = step.x != 0 ? step.x : -step.y;
            if (direction != 0)
                SelectRelative(direction > 0 ? 1 : -1);
        }

        // 入手ずみの武器を、ゲーム中の切り替えと同じ順(WeaponCatalog の並び)で1つ進む/戻る。
        private void SelectRelative(int step)
        {
            var owned = _ownership != null ? _ownership.Owned : null;
            if (owned == null || owned.Count <= 1)
                return;

            int position = 0;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] == SelectedWeapon)
                    position = i;
            Select(owned[(position + step + owned.Count) % owned.Count]);
        }

        /// <summary>武器を選んで詳細を表示する。未所持・null なら何もしない。</summary>
        public void Select(WeaponData weapon)
        {
            if (!IsOwned(weapon))
                return;

            SelectedWeapon = weapon;
            ApplySelection();
        }

        private void Initialize()
        {
            if (_initialized)
                return;

            foreach (CharacterWeaponSelection weapon in _weapons)
            {
                if (weapon?.Button != null)
                    weapon.Button.Clicked += OnButtonClicked;
            }

            _initialized = true;
        }

        private void OnButtonClicked(MenuTabButton button) =>
            Select(_weapons.Find(weapon => weapon?.Button == button)?.Data);

        private void ApplySelection()
        {
            foreach (CharacterWeaponSelection weapon in _weapons)
            {
                if (weapon?.Button == null)
                    continue;
                bool selected = weapon.Data == SelectedWeapon;
                weapon.Button.SetSelected(selected);
                var icon = weapon.Button.transform.Find("WeaponIcon");
                if (icon != null && icon.TryGetComponent<Image>(out var image))
                    image.color = selected ? Color.white : DimmedIcon;
                if (weapon.Button.Label != null)
                    weapon.Button.Label.color = selected ? Color.white : DimmedLabel;
            }

            WeaponData data = SelectedWeapon;
            if (data == null)
                return;

            SelectionChanged?.Invoke(data);

            if (_weaponPreview != null)
            {
                _weaponPreview.sprite = data.icon;
                _weaponPreview.gameObject.SetActive(data.icon != null);
            }

            PlayText(_weaponName, data.itemName, 0);
            PlayText(_weaponDescription, data.description, 1);
            SetModifier(_attackValue, data.attack, 2);
            SetModifier(_criticalRateValue, data.criticalRate, 3);
            SetModifier(_criticalDamageValue, data.criticalDamage, 4);
        }

        private void SetModifier(TMP_Text text, float value, int sectionIndex)
        {
            string sign = value >= 0f ? "+" : string.Empty;
            PlayText(text, $"{sign}{value:0.##}%", sectionIndex);
        }

        private void PlayText(TMP_Text text, string value, int sectionIndex)
        {
            _typewriter ??= new TmpTypewriterPlayer(this);
            _typewriter.Play(
                text,
                value,
                _textStartDelay + _sectionDelay * sectionIndex,
                _characterInterval,
                _animateText
            );
        }
    }
}
