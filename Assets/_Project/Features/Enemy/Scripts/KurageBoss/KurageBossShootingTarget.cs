using System;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当て攻撃の的1つ。プレイヤーの矢が当たったら壊れたことを知らせる。
    /// 位置・出現・片付けは <see cref="KurageBossTargetAttack"/> が動かす。
    ///
    /// 敵（Enemy レイヤー）にしないのは、敵として扱われると近接の踏み込みや鎌投げの狙い、焦り度の交戦判定の
    /// 対象に入ってしまうため。弓で狙わせたいので、矢だけを受け付ける。
    /// 矢は Enemy 以外に当たると刺さる作りなので、当たった矢はここでプールへ返す（的が消えた後に宙へ残らないように）。
    ///
    /// 見た目は仮。プレハブのモデルとマテリアルを差し替えればよく、このコンポーネントは見た目に依らない。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class KurageBossShootingTarget : MonoBehaviour
    {
        private Collider[] _colliders;
        private Vector3 _baseScale;

        /// <summary>矢が当たって壊れた。</summary>
        public event Action<KurageBossShootingTarget> Shot;

        /// <summary>矢を受け付けているか。出てくる途中と、壊れた後は受け付けない。</summary>
        public bool IsShootable { get; private set; }

        private void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>(true);
            _baseScale = transform.localScale;
            // 動かすのはスクリプトなので、物理で押されたり落ちたりしないようにする
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Assert.IsTrue(_colliders.Length > 0, $"{name}: 当たり判定がありません");
        }

        /// <summary>出てくる途中の見た目にする。progress は 0（見えない）〜1（出切った）。その間は撃てない。</summary>
        public void ShowAppearing(float progress)
        {
            transform.localScale = _baseScale * Mathf.Clamp01(progress);
            SetShootable(false);
        }

        /// <summary>出切って撃てるようにする。</summary>
        public void Activate()
        {
            transform.localScale = _baseScale;
            SetShootable(true);
        }

        /// <summary>撃てなくする（片付ける前など）。</summary>
        public void Deactivate() => SetShootable(false);

        private void SetShootable(bool shootable)
        {
            IsShootable = shootable;
            foreach (Collider targetCollider in _colliders)
                targetCollider.enabled = shootable;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (
                collision.rigidbody == null
                || !collision.rigidbody.TryGetComponent(out ArrowProjectile arrow)
            )
                return;

            // 矢の側が先に刺さる処理をしていても、まだ飛んでいても、ここで返す。
            // 同じ物理の更新で2回届いた時に2回返さないよう、返した矢（非アクティブ）は無視する
            if (arrow.gameObject.activeSelf)
                arrow.ReturnToPool();

            if (!IsShootable)
                return;
            SetShootable(false);
            Shot?.Invoke(this);
        }
    }
}
