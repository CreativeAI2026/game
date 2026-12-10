using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的当て攻撃の「的をいくつ・どこに出し・どう回すか」を決める。
    /// パターンごとにアセットを作り、クラゲボスに並べた中から使うたびに1つ選ばれる。
    /// 的はボスの周りに出すので、ステージの形（広い足場か通路か）には依らない。
    /// </summary>
    public abstract class KurageBossTargetPattern : ScriptableObject
    {
        /// <param name="toPlayerYaw">ボスから見たプレイヤーの向き（度）。<see cref="KurageBossTargetOrbit.StartYaw"/> と同じ測り方</param>
        public abstract IReadOnlyList<KurageBossTargetOrbit> Build(float toPlayerYaw);

        /// <summary>Scene ビューで、ボスの中心から的が出る範囲を描く（調整用）。</summary>
        public virtual void DrawGizmos(Vector3 center) { }

        /// <summary>水平の向き（XZ）を <see cref="KurageBossTargetOrbit.StartYaw"/> と同じ測り方の角度（度）にする。</summary>
        public static float YawOf(Vector3 direction) =>
            Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }
}
