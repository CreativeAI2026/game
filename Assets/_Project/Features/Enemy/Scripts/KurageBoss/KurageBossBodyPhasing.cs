using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当ての間、クラゲが力を的へ送って体の実体を失う。体は薄くなり、プレイヤーの矢は体をすり抜ける。
    /// 的が体の陰に回っても、体越しに撃てるようにするため（体に当たって止まると、的によっては壊せないまま終わる）。
    ///
    /// すり抜けがバグに見えないよう、矢が通った所には穴が開いて閉じ、光と空間の揺らぎが出て、本体に当たった時と違う音が鳴る。
    /// 時間切れで的が頭上へ集まり始めたら（力が的から離れたら）、実体を取り戻して矢が当たるように戻す。
    /// 筋道: 的の力はボスが送っている → 送っている間は体が空 → 全部壊されると送っていた力が散って怯む。
    /// </summary>
    [RequireComponent(typeof(KurageBossTargetAttack))]
    [RequireComponent(typeof(KurageBossArrowPassThrough))]
    [RequireComponent(typeof(KurageBossBodyPhasingLook))]
    [RequireComponent(typeof(KurageBossSounds))]
    public sealed class KurageBossBodyPhasing : MonoBehaviour
    {
        [Tooltip(
            "矢が体に入った所と抜けた所で出す、光と空間の揺らぎのエフェクト。的や溜めの光と同じ系統の色にする"
        )]
        [SerializeField]
        private GameObject _passEffect;

        private KurageBossTargetAttack _attack;
        private KurageBossArrowPassThrough _passThrough;
        private KurageBossBodyPhasingLook _look;
        private KurageBossSounds _sounds;

        private void Awake()
        {
            Assert.IsNotNull(
                _passEffect,
                $"{name}: 矢が通り抜けた所のエフェクトが設定されていません"
            );
            _attack = GetComponent<KurageBossTargetAttack>();
            _passThrough = GetComponent<KurageBossArrowPassThrough>();
            _look = GetComponent<KurageBossBodyPhasingLook>();
            _sounds = GetComponent<KurageBossSounds>();
        }

        private void OnEnable()
        {
            _attack.TelegraphStarted += Phase;
            _attack.TimedOut += Restore;
            _attack.Ended += Restore;
            _passThrough.ArrowEntered += OnArrowEntered;
            _passThrough.ArrowExited += OnArrowExited;
        }

        private void OnDisable()
        {
            _attack.TelegraphStarted -= Phase;
            _attack.TimedOut -= Restore;
            _attack.Ended -= Restore;
            _passThrough.ArrowEntered -= OnArrowEntered;
            _passThrough.ArrowExited -= OnArrowExited;
            Restore();
        }

        private void Phase()
        {
            _passThrough.Begin();
            _look.Phase();
        }

        private void Restore()
        {
            _passThrough.End();
            _look.Restore();
        }

        private void OnArrowEntered(Vector3 point)
        {
            _look.OpenHole(point);
            EffectPool.Play(_passEffect, point, Quaternion.identity);
            _sounds.PlayBodyPass(point);
        }

        private void OnArrowExited(Vector3 point) =>
            EffectPool.Play(_passEffect, point, Quaternion.identity);
    }
}
