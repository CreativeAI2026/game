using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// プレイヤーのステータス（HP、攻撃力、防御力等）を管理する。
    /// ベースパラメータはPlayerParameterData（ScriptableObject）で定義し、
    /// 装備やバフによる加算は各プロパティ内で計算する拡張ポイントを持つ。
    /// </summary>
    public class PlayerStatus : MonoBehaviour, IDamageable
    {
        [SerializeField]
        private PlayerParameterData _playerData;

        public float CurrentHp { get; private set; }

        /// <summary>HP が 0 になったか。死亡後は被ダメージ・回復を受け付けない。</summary>
        public bool IsDead { get; private set; }

        /// <summary>HP が 0 になった瞬間に1回だけ通知する(操作停止は PlayerDeathHandler、ゲームオーバー進行は購読側)。</summary>
        public event Action OnDied;

        /// <summary>
        /// ダメージを受けた瞬間に通知する(死亡時も含む)。
        /// 引数は継続ダメージ(毒・掴みの電撃・拘束の締め付けなど、一定間隔で入る避けようのないダメージ)か。
        /// </summary>
        public event Action<bool> Damaged;

        // 装備による補正合計(素の値に足すと最終ステータス)。装備変更で再計算する。
        private EquipmentBonus _equipment;

        /// <summary>装備品による補正合計(武器は含まない)。バフ表示などの読み取り用。</summary>
        public EquipmentBonus EquipmentBonus => _equipment;

        // 選択中武器による補正合計(素の値に足すと最終ステータス)。武器切替で再計算する。
        // 武器は在庫外なので装備品(_equipment)とは別ルート。出どころは WeaponManager。
        private EquipmentBonus _weapon;

        // HPが変動したときに通知するデリゲート。引数は（現在のHP、最大HP）
        public Action<float, float> OnHpChanged;

        // 装備変更などで攻撃/防御/最大HP等が変わったときの通知(HUD等が最終値を読み直す)。
        public event Action OnStatsChanged;

        private PlayerFlinchHandler _flinchHandler;

        private PlayerHitInvincibility _invincible;

        // 同じリグ上の武器管理(選択中武器の補正を読むだけ・改変しない)。武器を持たないリグでは null。
        private WeaponManager _weaponManager;

        private void Awake()
        {
            TryGetComponent(out _flinchHandler);
            TryGetComponent(out _weaponManager);
            TryGetComponent(out _invincible);
        }

        private void OnEnable()
        {
            // 静的イベント:InventoryManager が後から生成されても購読は成立する。
            InventoryManager.EquipmentChanged += RecalculateFromInventory;
            // 武器切替(装備品の EquipmentChanged と対称)。同じリグ上の WeaponManager を購読する。
            if (_weaponManager != null)
            {
                _weaponManager.OnWeaponSwitched += OnWeaponSwitched;
            }
        }

        private void OnDisable()
        {
            InventoryManager.EquipmentChanged -= RecalculateFromInventory;
            if (_weaponManager != null)
            {
                _weaponManager.OnWeaponSwitched -= OnWeaponSwitched;
            }
        }

        public float CurrentMaxHp
        {
            get
            {
                float buffBonus = 0f;
                float pct = _equipment.maxHpPct + _weapon.maxHpPct; // %ポイント合計
                return _playerData.baseMaxLife * (1f + pct / 100f) + buffBonus;
            }
        }

        /// <summary>
        /// 最大HPのうち、装備のバフ(最大HP%増加)で増えた分。HUD がバフ分のゲージを分けて表示するための読み取り用。
        /// 装備で最大HPが下がっている場合は負になる。
        /// </summary>
        public float EquipmentMaxHpBonus => _playerData.baseMaxLife * _equipment.maxHpPct / 100f;

        public float CurrentAttackPower
        {
            get
            {
                float buffBonus = 0f;
                float pct = _equipment.attackPct + _weapon.attackPct; // %ポイント合計
                return _playerData.baseAttackPower * (1f + pct / 100f) + buffBonus;
            }
        }

        public float CurrentDefense
        {
            get
            {
                float buffBonus = 0f;
                float pct = _equipment.defensePct + _weapon.defensePct; // %ポイント合計
                return _playerData.baseDefense * (1f + pct / 100f) + buffBonus;
            }
        }

        public float CurrentCriticalChance
        {
            get
            {
                float buffBonus = 0f;

                float finalCriticalChance =
                    _playerData.baseCriticalChance
                    + _equipment.criticalChance
                    + _weapon.criticalChance
                    + buffBonus;

                if (finalCriticalChance > 100f)
                {
                    return 100f;
                }
                else if (finalCriticalChance < 0f)
                {
                    return 0f;
                }

                return finalCriticalChance;
            }
        }

        public float CurrentCriticalDamageRatio
        {
            get
            {
                float buffBonus = 0f;
                return _playerData.baseCriticalDamageRatio
                    + _equipment.criticalDamage
                    + _weapon.criticalDamage
                    + buffBonus;
            }
        }

        private void Start()
        {
            _equipment =
                InventoryManager.Instance != null
                    ? InventoryManager.Instance.GetEquippedBonus()
                    : default;
            _weapon = _weaponManager != null ? _weaponManager.GetSelectedBonus() : default;
            CurrentHp = CurrentMaxHp; // 装備・武器込みの最大HPで満タン開始
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
            OnStatsChanged?.Invoke();
        }

        /// <summary>装備中アイテムから補正を引き直して最終ステータスへ反映する(装備変更時に呼ばれる)。</summary>
        public void RecalculateFromInventory()
        {
            SetEquipment(
                InventoryManager.Instance != null
                    ? InventoryManager.Instance.GetEquippedBonus()
                    : default
            );
        }

        /// <summary>
        /// 装備補正を差し替えて最終ステータスを更新する。
        /// 最大HPが増えたら増えた分だけ現在HPも増やし、減ったら現在HPをクランプする。
        /// </summary>
        public void SetEquipment(EquipmentBonus bonus)
        {
            float previousMaxHp = CurrentMaxHp;
            _equipment = bonus;
            ApplyMaxHpChange(previousMaxHp);
            OnStatsChanged?.Invoke();
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
        }

        /// <summary>武器切替時に選択中武器の補正を引き直して最終ステータスへ反映する(装備品の RecalculateFromInventory と対称)。</summary>
        private void OnWeaponSwitched(bool _)
        {
            SetWeaponBonus(_weaponManager != null ? _weaponManager.GetSelectedBonus() : default);
        }

        /// <summary>
        /// 武器補正を差し替えて最終ステータスを更新する。
        /// 最大HPが増えたら増えた分だけ現在HPも増やし、減ったら現在HPをクランプする。
        /// </summary>
        public void SetWeaponBonus(EquipmentBonus bonus)
        {
            float previousMaxHp = CurrentMaxHp;
            _weapon = bonus;
            ApplyMaxHpChange(previousMaxHp);
            OnStatsChanged?.Invoke();
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
        }

        // 敵の攻撃など IDamageable 経由のダメージは、継続ダメージではない
        void IDamageable.TakeDamage(float damage, bool isCritical, bool suppressFlinch) =>
            TakeDamage(damage, isCritical, suppressFlinch);

        /// <param name="isDamageOverTime">
        /// 毒・掴みの電撃・拘束の締め付けなど、一定間隔で入る継続ダメージなら true。
        /// 継続ダメージは被弾後の無敵時間でも止めない。<see cref="Damaged"/> でもそのまま知らせる
        /// (焦り度の「回避失敗」は避けようのない継続ダメージを数えないため)。
        /// </param>
        public void TakeDamage(
            float damage,
            bool isCritical,
            bool suppressFlinch = false,
            bool isDamageOverTime = false
        )
        {
            if (IsDead)
                return;

            // 無敵は攻撃の連続被弾を防ぐためのもの。毒・掴み・拘束などの継続ダメージは止めない。
            // 怯ませないだけの攻撃（はじき返しなど）は継続ダメージではないので、無敵中は止める
            if (!isDamageOverTime && _invincible != null && _invincible.IsInvincible)
                return;

            float finalDamage = DamageFormula.ApplyDefense(damage, CurrentDefense);

            CurrentHp = Mathf.Max(0f, CurrentHp - finalDamage);
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
            DevLog.Log(
                $"プレイヤーは {finalDamage} ダメージを受けた！ 残りHP: {CurrentHp}/{CurrentMaxHp}"
            );

            if (CameraShakeManager.Instance != null)
                CameraShakeManager.Instance.Shake(0.5f);
            // 画面演出(赤ビネット等)は UI 側がこのイベントを購読して行う(プレイヤーは UI を知らない)
            Damaged?.Invoke(isDamageOverTime);

            if (CurrentHp <= 0f)
            {
                Die();
                return; // 死亡時は怯ませない
            }

            if (!suppressFlinch)
            {
                if (_flinchHandler != null)
                    _flinchHandler.TriggerFlinch();
            }
        }

        /// <summary>
        /// 武器固有の倍率を受け取り、会心判定を含めた最終ダメージを算出する。
        /// ダメージ計算を一元化することで、装備やバフの影響を武器側に意識させない設計。
        /// </summary>
        /// <param name="weaponMultiplier">攻撃ごとの倍率（通常攻撃は1.0、ハンマーの叩きつけ等の大技のみ1.0超）</param>
        /// <param name="isCritical">会心が発生したかどうかの結果を返す</param>
        public float RollDamage(float weaponMultiplier, out bool isCritical)
        {
            float baseDmg = CurrentAttackPower * weaponMultiplier;

            // Random.Range(0,100) は両端を含むため、会心率0%のときは抽選しない(0 が出ると会心になってしまう)
            isCritical =
                CurrentCriticalChance > 0f
                && UnityEngine.Random.Range(0f, 100f) <= CurrentCriticalChance;
            if (isCritical)
            {
                // 会心ダメージは%ポイント(会心率と同スケール)。÷100 して攻撃力へ上乗せする。
                baseDmg += baseDmg * (CurrentCriticalDamageRatio / 100f);
            }

            return baseDmg;
        }

        public void Heal(float amount)
        {
            if (IsDead)
                return;

            CurrentHp = Mathf.Min(CurrentHp + amount, CurrentMaxHp);
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
            DevLog.Log($"プレイヤーは {amount} 回復した！ 残りHP: {CurrentHp}/{CurrentMaxHp}");
        }

        /// <summary>
        /// 装備の着脱やバフ終了等で最大HPが変動したときに呼ぶ。
        /// 最大HPが下がった場合に、現在HPが最大HPを超えないよう補正する。
        /// </summary>
        public void OnStatusChanged()
        {
            if (CurrentHp > CurrentMaxHp)
            {
                CurrentHp = CurrentMaxHp;
            }
        }

        /// <summary>
        /// 最大HPの変化を現在HPへ反映する。増えた分は現在HPにも足す
        /// (足さないと、途中で付けたバフの増加分が空のまま始まるため)。減ったときはクランプだけ行う。
        /// 死亡後は HP を戻さない。セーブの復元はこの後に RestoreHp で上書きされる。
        /// </summary>
        private void ApplyMaxHpChange(float previousMaxHp)
        {
            float gained = CurrentMaxHp - previousMaxHp;
            if (gained > 0f && !IsDead)
            {
                CurrentHp += gained;
            }
            OnStatusChanged(); // 現在HP > 最大HP のクランプ
        }

        /// <summary>
        /// ダメージを経ずに、その場で倒れる（時間切れの爆発など、被弾ではない理由で倒れる時に使う）。
        /// 被弾ではないので Damaged は出さない（焦り度の被弾の指標などに数えられないように）。
        /// </summary>
        public void DieImmediately()
        {
            if (IsDead)
                return;

            CurrentHp = 0f;
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
            Die();
        }

        private void Die()
        {
            IsDead = true;
            OnDied?.Invoke();
        }

        // --- セーブ(SaveService から呼ばれる) ---

        /// <summary>保存時の現在HPを返す。</summary>
        public float CaptureHp() => CurrentHp;

        /// <summary>
        /// 復元時に現在HPを設定する。装備込みの最大HPでクランプする
        /// (装備の復元が先に済んでいる前提。SaveService 側で順序を保証)。
        /// </summary>
        public void RestoreHp(float hp)
        {
            CurrentHp = Mathf.Clamp(hp, 0f, CurrentMaxHp);
            IsDead = CurrentHp <= 0f;
            OnHpChanged?.Invoke(CurrentHp, CurrentMaxHp);
        }
    }
}
