using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 全敵共通のステータス管理。ベースパラメータはEnemyParameterData ScriptableObjectで定義し、
    /// ランタイムではバフ・デバフによる変動分を加算する設計。
    /// </summary>
    public class EnemyStatus : MonoBehaviour, IDamageable
    {
        [SerializeField]
        private EnemyParameterData _enemyData;

        [SerializeField]
        private float _currentHp;

        private float _nextFlinchTime = 0f;
        public event Action OnFlinchTriggered;
        public event Action OnAlertTriggered;
        public event Action OnDeathTriggered;
        public event Action<float, float> HpChanged;
        public float MaxHp => _enemyData.baseMaxLife;

        /// <summary>現在の HP。</summary>
        public float CurrentHp => _currentHp;

        /// <summary>UI に出す名前(EnemyParameterData の characterName)。</summary>
        public string DisplayName => _enemyData.characterName;

        /// <summary>デバッグ用。true の間は、どの敵も一撃で倒れる。切り替えは DevTools の OneHitKillDebugToggle が行う。</summary>
        public static bool OneHitKill { get; set; }

        /// <summary>HP が 0 になったか。死亡後は被ダメージを受け付けない(破棄までの間に当たっても怯み・警戒・死亡を再発火させない)。</summary>
        public bool IsDead { get; private set; }

        /// <summary>
        /// true の間は攻撃を受けても HP が減らず、怯みもしない(クラゲボスのバリアなど)。切り替えるのは持ち主の敵の行動側。
        /// </summary>
        public bool IsInvulnerable { get; set; }

        public float CurrentAttackPower
        {
            get
            {
                float buffBonus = 0f;
                return _enemyData.baseAttackPower + buffBonus;
            }
        }

        public float CurrentDefense
        {
            get
            {
                float buffBonus = 0f;
                return _enemyData.baseDefense + buffBonus;
            }
        }

        // BattleEncounter は敵を SetActive(true) した直後に戦闘開始を通知する。その時点で Start はまだ走らないため、
        // 通知を受けた HP バーが正しい値を読めるよう Awake で満タンにする。
        void Awake()
        {
            _currentHp = MaxHp;
        }

        /// <summary>HP を回復する(最大HPを超えない)。死亡後は何もしない。</summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            _currentHp = Mathf.Min(_currentHp + amount, MaxHp);
            HpChanged?.Invoke(_currentHp, MaxHp);
            DevLog.Log(
                $"{_enemyData.characterName}は {amount} 回復した！ 残りHP: {_currentHp}/{MaxHp}"
            );
        }

        public void TakeDamage(float damage, bool isCritical, bool suppressFlinch = false)
        {
            if (IsDead || IsInvulnerable)
                return;

            float finalDamage = DamageFormula.ApplyDefense(damage, CurrentDefense);
            if (OneHitKill)
                finalDamage = Mathf.Max(finalDamage, _currentHp);

            _currentHp -= finalDamage;

            // 攻撃を受けた直後に現在のHPと最大HPとを一緒にHPの値が変わったことを知らせる(回復時は Heal が知らせる)。ここでは段階を変えることはしない。
            HpChanged?.Invoke(_currentHp, MaxHp);

            // StatusクラスがAIの現在の状態（未発見等）に依存するのを防ぎ、状態管理の責務をコントローラ側に集約するため、イベントは無条件で発火させる
            OnAlertTriggered?.Invoke();

            // 連続攻撃によるハメ状態（永続的な怯み）を防止し、反撃の機会を確保するためのスーパーアーマー設計
            if (Time.time >= _nextFlinchTime)
            {
                if (isCritical || finalDamage >= _enemyData.flinchDamageThreshold)
                {
                    OnFlinchTriggered?.Invoke();

                    _nextFlinchTime = Time.time + _enemyData.flinchCooldownTime;
                    DevLog.Log(
                        $"{_enemyData.characterName}が怯んだ！ {_enemyData.flinchCooldownTime}秒間スーパーアーマーになります。"
                    );
                }
            }
            DevLog.Log(
                $"{_enemyData.characterName}は {finalDamage} ダメージを受けた！ 残りHP: {_currentHp}/{MaxHp}"
            );

            if (_currentHp <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            IsDead = true;
            OnDeathTriggered?.Invoke();
            DevLog.Log($"{_enemyData.characterName}は死んだ");
            Destroy(gameObject, 5.0f);
        }
    }
}
