using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 的の軌跡（ワールド座標に残るパーティクル）を、的が出し直されるたびに消して最初から出す。
    ///
    /// 的は非表示にして使い回され、次は別の場所から出てくる。前回の粒が残ったままだと古い場所に軌跡が浮き、
    /// 進んだ距離で粒を出す設定では前回の位置から線が伸びることがあるため、表示のたびに片付ける。
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class KurageShootingTargetTrailReset : MonoBehaviour
    {
        private ParticleSystem _trail;

        private void Awake()
        {
            _trail = GetComponent<ParticleSystem>();
            Assert.AreEqual(
                ParticleSystemSimulationSpace.World,
                _trail.main.simulationSpace,
                $"{name}: 軌跡はワールド座標で出す前提です"
            );
        }

        private void OnEnable()
        {
            // 止めてから再生し直すと、距離で出す計算の起点も今の位置から始まる
            _trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _trail.Play(true);
        }
    }
}
