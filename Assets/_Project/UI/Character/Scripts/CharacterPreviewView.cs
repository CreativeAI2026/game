using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.UI
{
    /// <summary>
    /// キャラクター画面のプレイヤーと武器の 3D プレビューに、今のプレイヤーの姿と選んだ武器を映す。
    /// </summary>
    public sealed class CharacterPreviewView : MonoBehaviour
    {
        [SerializeField]
        private ModelPreview _characterPreview;

        [SerializeField]
        private AnimationClip _unarmedIdle;

        [SerializeField]
        private AnimationClip _weaponIdle;

        [SerializeField]
        private AnimationClip _meleeAttack;

        [SerializeField]
        private AnimationClip _bowDraw;

        [SerializeField]
        private AnimationClip _bowFire;

        [SerializeField]
        private ModelPreview _weaponPreview;

        [SerializeField]
        private CharacterWeaponSelector _selector;

        [SerializeField]
        private GameObject _weaponPanel;

        [SerializeField]
        private GameObject _weaponChangeBar;
        private WeaponManager _weapons; // 持っている武器と選択(プレイの状態)
        private PlayerWeapons _playerWeapons; // 武器のモデル(プレイヤー)
        private PlayerController _player;
        private float _nextRefresh;
        private bool _dirty;
        private CharacterPreviewPose _posedModel;

        /// <summary>プレビューが攻撃の動きを流しているか。</summary>
        public bool PreviewIsAttacking => _posedModel != null && _posedModel.IsAttacking;

        /// <summary>プレビューが何かの動きを流しているか。</summary>
        public bool PreviewIsAnimating => _posedModel != null && _posedModel.IsAnimating;

        /// <summary>プレビューでいま流している攻撃クリップ。攻撃していなければ null。</summary>
        public AnimationClip PreviewAttackClip => _posedModel?.AttackClip;

        /// <summary>プレビューで流している動きの経過時間。</summary>
        public double PreviewAnimationTime => _posedModel != null ? _posedModel.AnimationTime : 0;

        /// <summary>プレビューのキャラクターに持たせている武器。</summary>
        public WeaponData PreviewWeapon => _posedModel != null ? _posedModel.Weapon : null;

        private void OnEnable()
        {
            if (_characterPreview != null)
                _characterPreview.Clicked += PlayPreviewAttack;
            PlayerRegistry.Changed += Bind;
            if (_selector != null)
                _selector.SelectionChanged += SelectionChanged;
            Bind(PlayerRegistry.Current);
        }

        private void PlayPreviewAttack()
        {
            // 選択・装備の反映待ちの間はクリックを無視する。
            if (_dirty || _posedModel == null)
                return;
            if (_posedModel.Weapon == null)
                return;
            // 弓だけ、引き絞り→発射を続けて流す。
            var weapon = _playerWeapons.GetWeaponObject(_posedModel.Weapon);
            if (weapon != null && weapon.TryGetComponent<BowController>(out _))
                _posedModel.PlayAttack(_bowDraw, _bowFire);
            else
                _posedModel.PlayAttack(_meleeAttack);
        }

        private void Bind(PlayerController player)
        {
            Unsubscribe();
            _posedModel?.Dispose();
            _posedModel = null;
            if (_characterPreview != null)
                _characterPreview.SetLiveTarget(null, null, default);
            _player = player;
            _playerWeapons = player != null ? player.GetComponent<PlayerWeapons>() : null;
            _weapons = _playerWeapons != null ? SessionState.Current?.Weapons : null;
            if (_weapons != null)
            {
                _weapons.OwnedChanged += OwnedChanged;
                _weapons.SelectionChanged += EquippedChanged;
            }
            RefreshOwnership();
        }

        private void OwnedChanged() => RefreshOwnership();

        private void EquippedChanged(bool previous) => _dirty = true;

        private void RefreshOwnership()
        {
            bool owned = _weapons != null && _weapons.Owned.Count > 0;
            if (_weaponPanel != null)
                _weaponPanel.SetActive(owned);
            if (_weaponChangeBar != null)
                _weaponChangeBar.SetActive(owned);
            if (_selector != null && _weapons != null)
                _selector.SetOwnedWeapons(_weapons);
            SelectionChanged(_selector != null ? _selector.SelectedWeapon : null);
            _dirty = true;
        }

        private void SelectionChanged(WeaponData data)
        {
            _dirty = true;
            // 隠れていても渡す(プレビュー側が覚えておき、表示されたときに映す)
            if (_weaponPreview == null)
                return;
            GameObject source = null;
            if (_playerWeapons != null && data != null)
                source = _playerWeapons.GetWeaponObject(data);
            _weaponPreview.SetSources(
                source != null ? source.transform : null,
                source != null ? VisibleRenderers(source.transform) : System.Array.Empty<Renderer>()
            );
        }

        private void LateUpdate()
        {
            if (_weapons == null || _player == null)
                return;
            if (_characterPreview == null)
                return;
            // モデルが差し替わったら準備し直す。
            if (_posedModel != null && _posedModel.Source == null)
                _dirty = true;
            if (_dirty)
                Prepare();
            else if (_posedModel != null && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + .25f;
                _posedModel.SynchronizeAppearance();
            }
            // モデルは作り直さず、ModelPreview がそのまま撮る。
            _posedModel?.Tick(Time.unscaledDeltaTime);
        }

        // モデル・武器が変わったときだけ呼ぶ。
        private void Prepare()
        {
            _dirty = false;
            _nextRefresh = Time.unscaledTime + .25f;
            var model = _player.GetComponentInChildren<PlayerModel>(true);
            if (model == null)
                return;
            if (_posedModel == null || _posedModel.Source != model)
            {
                _posedModel?.Dispose();
                _posedModel = new CharacterPreviewPose(
                    model,
                    _playerWeapons,
                    _unarmedIdle,
                    _weaponIdle
                );
            }
            // 画面で選んでいる武器を優先し、無ければ実際に選んでいる武器。1本も無ければ素手。
            WeaponData weapon =
                _weapons.Selected == null ? null
                : _selector != null && _selector.SelectedWeapon != null ? _selector.SelectedWeapon
                : _weapons.Selected;
            if (_posedModel.Weapon != weapon)
                _posedModel.SetWeapon(
                    weapon != null ? _playerWeapons.GetWeaponObject(weapon) : null,
                    weapon
                );
            _posedModel.SynchronizeAppearance();
            _characterPreview.SetLiveTarget(
                _posedModel.Root,
                _posedModel.Renderers,
                _posedModel.Framing
            );
        }

        // root から下で、途中に非表示のものがない Renderer。root 自身が非表示かは見ない。
        private static IEnumerable<Renderer> VisibleRenderers(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                bool visible = true;
                for (var current = renderer.transform; current != null; current = current.parent)
                {
                    if (current == root)
                        break;
                    if (!current.gameObject.activeSelf)
                    {
                        visible = false;
                        break;
                    }
                }
                if (visible)
                    yield return renderer;
            }
        }

        private void Unsubscribe()
        {
            if (_weapons == null)
                return;
            _weapons.OwnedChanged -= OwnedChanged;
            _weapons.SelectionChanged -= EquippedChanged;
        }

        private void OnDisable()
        {
            if (_characterPreview != null)
                _characterPreview.Clicked -= PlayPreviewAttack;
            PlayerRegistry.Changed -= Bind;
            if (_selector != null)
                _selector.SelectionChanged -= SelectionChanged;
            Unsubscribe();
            if (_characterPreview != null)
                _characterPreview.SetLiveTarget(null, null, default);
            _posedModel?.Dispose();
            _posedModel = null;
            _weapons = null;
            _playerWeapons = null;
        }
    }
}
