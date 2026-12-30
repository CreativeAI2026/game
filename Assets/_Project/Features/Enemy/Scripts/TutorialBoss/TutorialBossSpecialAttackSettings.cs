using System;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// TutorialBoss の特殊攻撃（ワイヤーの触手で捕まえる）の射程・選びやすさ・再使用間隔・当たり判定・各フェーズの長さの調整値。
    /// </summary>
    [Serializable]
    public sealed class TutorialBossSpecialAttackSettings
    {
        [Tooltip("特殊攻撃（触手）の最大射程。")]
        [SerializeField]
        private float _range = 10f;

        [Tooltip("攻撃ステート選択時に特殊攻撃を選ぶ確率（0〜1）。")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _chance = 0.3f;

        [Tooltip("特殊攻撃を選択できるようになるまでの再使用間隔（秒）。")]
        [SerializeField]
        private float _cooldown = 8f;

        [Tooltip(
            "ワイヤー先端の当たり判定の半径（m）。先端の軌跡に沿ってこの太さで掃引し、プレイヤーに触れたら捕獲する。\n"
                + "攻撃前の射線チェックも同じ太さで行う。"
        )]
        [SerializeField]
        private float _wireHitRadius = 1f;

        [Tooltip(
            "構えてプレイヤーを狙っている時間（秒）。この前の振り上げと、この後の打ち出しの長さは変わらない。"
        )]
        [SerializeField, Min(0f)]
        private float _aimDuration = 0.87f;

        [Tooltip(
            "モーションの中で、振り上げが終わって構えた時刻（秒）。クリップを差し替えたら合わせ直す。"
        )]
        [SerializeField, Min(0f)]
        private float _clipAimStart = 0.833f;

        [Tooltip(
            "モーションの中で、構えを解いて打ち出し始める時刻（秒）。クリップを差し替えたら合わせ直す。"
        )]
        [SerializeField, Min(0f)]
        private float _clipAimEnd = 1.7f;

        [Tooltip("特殊攻撃の射出フェーズの時間（秒）。")]
        [SerializeField]
        private float _shootDuration = 0.3f;

        /// <summary>特殊攻撃の最大射程（m）。</summary>
        public float Range => _range;

        /// <summary>攻撃の抽選で特殊攻撃を選ぶ重み。</summary>
        public float Chance => _chance;

        /// <summary>特殊攻撃の再使用間隔（秒）。</summary>
        public float Cooldown => _cooldown;

        /// <summary>ワイヤー先端の当たり判定の半径（m）。</summary>
        public float WireHitRadius => _wireHitRadius;

        /// <summary>構えてプレイヤーを狙っている時間（秒）。</summary>
        public float AimDuration => _aimDuration;

        /// <summary>モーションの中で、振り上げが終わって構えた時刻（秒）。</summary>
        public float ClipAimStart => _clipAimStart;

        /// <summary>射出フェーズの時間（秒）。</summary>
        public float ShootDuration => _shootDuration;

        /// <summary>
        /// モーションを deltaTime の間に進める量（秒）。
        /// 構えて狙っている区間だけ、狙い時間の長さになるよう進み方を変える。ほぼ静止しているので、変えても早送りには見えない。
        /// </summary>
        /// <param name="clipTime">今のモーションの時刻（秒）</param>
        /// <param name="deltaTime">進める時間（秒）</param>
        public float ClipAdvance(float clipTime, float deltaTime)
        {
            float next = clipTime + deltaTime;
            if (_clipAimEnd <= _clipAimStart || next <= _clipAimStart || clipTime >= _clipAimEnd)
                return deltaTime;

            // 1フレームの途中で構えに入る・構えを解く時も、はみ出した分は元の速さで進める
            float from = Mathf.Max(clipTime, _clipAimStart);
            float beforeAim = from - clipTime;
            float aimTimeLeft = _aimDuration * (_clipAimEnd - from) / (_clipAimEnd - _clipAimStart);
            float aimTime = deltaTime - beforeAim;
            if (aimTime >= aimTimeLeft)
                return _clipAimEnd - clipTime + (aimTime - aimTimeLeft);
            return beforeAim + aimTime * (_clipAimEnd - _clipAimStart) / _aimDuration;
        }
    }
}
