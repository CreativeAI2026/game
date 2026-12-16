using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 有効な間、プレイヤーの矢だけがクラゲの体（当たり判定）をすり抜けるようにし、通り抜けた所を知らせる。
    /// 近接・鎌投げは今まで通り当たる（体の当たり判定ごと外すと、矢以外もすり抜けるため）。
    ///
    /// 矢は 1 回の物理の更新で数 m 進むので、体に触れてから外すのでは間に合わない。
    /// 物理の更新の前（FixedUpdate）に体の周りの飛んでいる矢を探し、その矢と体の衝突を先に切っておく。
    /// 通り抜けた所は、前の更新からの矢の道筋を体の当たり判定へ当てて求める（1 回の更新で体を丸ごと抜けても拾える）。
    /// </summary>
    public sealed class KurageBossArrowPassThrough : MonoBehaviour
    {
        [Tooltip("矢をすり抜けさせる体の当たり判定")]
        [SerializeField]
        private Collider _body;

        [Tooltip(
            "体の当たり判定の外側の、矢を探す範囲の厚み（m）。矢が物理の1回の更新で進む距離（秒速200m × 0.02秒 = 4m）より十分大きくする"
        )]
        [SerializeField, Min(0f)]
        private float _searchMargin = 10f;

        [Tooltip("矢の当たり判定のレイヤー")]
        [SerializeField]
        private LayerMask _arrowLayers;

        private sealed class TrackedArrow
        {
            public ArrowProjectile Arrow;
            public Collider Collider;
            public Rigidbody Body;
            public Vector3 LastPosition;
        }

        private readonly List<TrackedArrow> _tracked = new();

        // 探した矢の当たり判定を入れる。数本同時に飛んでも足りる数
        private readonly Collider[] _found = new Collider[16];

        /// <summary>矢が体に入った。引数は入った所（体の当たり判定の表面）。</summary>
        public event Action<Vector3> ArrowEntered;

        /// <summary>矢が体から抜けた。引数は抜けた所（体の当たり判定の表面）。</summary>
        public event Action<Vector3> ArrowExited;

        /// <summary>矢をすり抜けさせているか。</summary>
        public bool IsActive { get; private set; }

        private void Awake()
        {
            Assert.IsNotNull(
                _body,
                $"{name}: 矢をすり抜けさせる体の当たり判定が設定されていません"
            );
            Assert.AreNotEqual(0, _arrowLayers.value, $"{name}: 矢のレイヤーが設定されていません");
        }

        /// <summary>矢をすり抜けさせ始める。</summary>
        public void Begin() => IsActive = true;

        /// <summary>矢をすり抜けさせるのをやめ、すり抜け中の矢も体に当たるように戻す。</summary>
        public void End()
        {
            IsActive = false;
            for (int i = _tracked.Count - 1; i >= 0; i--)
                Release(i);
        }

        private void FixedUpdate()
        {
            if (!IsActive)
                return;

            TraceTracked();
            FindNewArrows();
        }

        private void FindNewArrows()
        {
            Bounds bounds = _body.bounds;
            float radius = bounds.extents.magnitude + _searchMargin;
            int count = Physics.OverlapSphereNonAlloc(
                bounds.center,
                radius,
                _found,
                _arrowLayers,
                QueryTriggerInteraction.Ignore
            );
            for (int i = 0; i < count; i++)
            {
                Collider found = _found[i];
                Rigidbody body = found.attachedRigidbody;
                if (
                    body == null
                    || !body.TryGetComponent(out ArrowProjectile arrow)
                    || !arrow.IsFlying
                    || IsTracked(found)
                )
                    continue;

                Physics.IgnoreCollision(found, _body, true);
                _tracked.Add(
                    new TrackedArrow
                    {
                        Arrow = arrow,
                        Collider = found,
                        Body = body,
                        LastPosition = body.position,
                    }
                );
            }
        }

        private void TraceTracked()
        {
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                TrackedArrow tracked = _tracked[i];
                // 的に当たった・刺さった・寿命で消えた矢は、次に撃たれた時のために体との衝突を戻す
                if (!tracked.Arrow.IsFlying || !tracked.Arrow.gameObject.activeInHierarchy)
                {
                    Release(i);
                    continue;
                }

                Vector3 from = tracked.LastPosition;
                Vector3 to = tracked.Body.position;
                tracked.LastPosition = to;
                ReportCrossings(from, to);
            }
        }

        /// <summary>from から to への道筋が体の表面を横切った所を知らせる（入る・抜けるの順）。</summary>
        private void ReportCrossings(Vector3 from, Vector3 to)
        {
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length <= 0f)
                return;

            // Collider.Raycast は外から当てた面だけを拾う。前向きで入った所、後ろ向きで抜けた所になる
            if (_body.Raycast(new Ray(from, path), out RaycastHit entry, length))
                ArrowEntered?.Invoke(entry.point);
            if (_body.Raycast(new Ray(to, -path), out RaycastHit exit, length))
                ArrowExited?.Invoke(exit.point);
        }

        private bool IsTracked(Collider arrowCollider)
        {
            foreach (TrackedArrow tracked in _tracked)
            {
                if (tracked.Collider == arrowCollider)
                    return true;
            }
            return false;
        }

        private void Release(int index)
        {
            TrackedArrow tracked = _tracked[index];
            if (tracked.Collider != null)
                Physics.IgnoreCollision(tracked.Collider, _body, false);
            _tracked.RemoveAt(index);
        }

        private void OnDisable() => End();
    }
}
