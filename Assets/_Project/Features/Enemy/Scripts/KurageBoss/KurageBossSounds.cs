using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// クラゲボスの攻撃に合わせて鳴らす音をまとめて持ち、鳴らす。KurageBossController と同じ GameObject に置く。
    /// 地面の触手・輪っかの音は、本体ではなくその位置(出現位置・落下地点)から鳴らす。
    /// </summary>
    public class KurageBossSounds : MonoBehaviour
    {
        [Header("触手の突き")]
        [Tooltip("触手を一気に伸ばす音")]
        [SerializeField]
        private SoundCue _stabSound;

        [Header("地面からの触手")]
        [Tooltip("地面にポータルが開く音。出現位置を知らせる警告を兼ねる")]
        [SerializeField]
        private SoundCue _portalOpenSound;

        [Tooltip("触手が地面から突き出る音")]
        [SerializeField]
        private SoundCue _tentacleEmergeSound;

        [Tooltip("触手が薙ぎ払う音")]
        [SerializeField]
        private SoundCue _tentacleSweepSound;

        [Header("輪っか")]
        [Tooltip("輪っかを投げ上げる音")]
        [SerializeField]
        private SoundCue _ringThrowSound;

        [Tooltip("落下地点の警告が出た時の音")]
        [SerializeField]
        private SoundCue _ringWarningSound;

        [Tooltip("輪っかがプレイヤーの胸の高さまで降りてきた音")]
        [SerializeField]
        private SoundCue _ringLandSound;

        [Tooltip("輪っかがプレイヤーを締め付けた瞬間の音")]
        [SerializeField]
        private SoundCue _ringSqueezeSound;

        [Tooltip("レバガチャで輪っかを振りほどいた音")]
        [SerializeField]
        private SoundCue _ringBreakSound;

        [Header("的当て")]
        [Tooltip("的が現れ始めた音。攻撃の予兆を兼ねる")]
        [SerializeField]
        private SoundCue _targetAppearSound;

        [Tooltip("矢で的を1つ壊した音")]
        [SerializeField]
        private SoundCue _targetBreakSound;

        [Tooltip(
            "実体を失った体を矢が通り抜けた音。本体に当たった音（ダメージ）と聞き分けられる音にする"
        )]
        [SerializeField]
        private SoundCue _bodyPassSound;

        [Tooltip("時間内に的を全部壊した音")]
        [SerializeField]
        private SoundCue _targetsClearedSound;

        [Tooltip("的を壊し切れずに時間が切れた音")]
        [SerializeField]
        private SoundCue _targetsFailedSound;

        [Tooltip(
            "制限時間の間、繰り返し鳴らすカウントダウン。1秒ちょうどのクリップ（カチ1回とエコー）にすると、1秒ごとに鳴る"
        )]
        [SerializeField]
        private SoundCue _targetCountdownSound;

        [Header("光の弾（的当ての失敗）")]
        [Tooltip("残った的が集まってきらっと光る音")]
        [SerializeField]
        private SoundCue _starDropFlashSound;

        [Tooltip("光の弾がマップ中央の上空へテレポートした音")]
        [SerializeField]
        private SoundCue _starDropTeleportSound;

        [Tooltip("光の弾が着地して大爆発した音")]
        [SerializeField]
        private SoundCue _starDropExplosionSound;

        [Header("バリア")]
        [Tooltip("バリアを張る音")]
        [SerializeField]
        private SoundCue _barrierRaiseSound;

        [Tooltip("バリアにダメージが入る音")]
        [SerializeField]
        private SoundCue _barrierDamageSound;

        [Header("バリア")]
        [Tooltip("バリアが割れる音")]
        [SerializeField]
        private SoundCue _barrierBreakSound;

        [Tooltip("ポータルから弾を撃ち出す音")]
        [SerializeField]
        private SoundCue _ballFireSound;

        [Tooltip("弾がプレイヤーに当たる音")]
        [SerializeField]
        private SoundCue _ballHitSound;

        // 制限時間の間だけ鳴らすカウントダウン
        private LoopingSound _countdownLoop;

        private void Awake() => _countdownLoop = new LoopingSound(gameObject);

        private void OnDisable() => _countdownLoop.StopImmediately();

        /// <summary>的当ての制限時間のカウントダウンを鳴らし始める。最初のカチをはっきり鳴らすためフェードしない。</summary>
        public void StartTargetCountdown() => _countdownLoop.Play(_targetCountdownSound, this, 0f);

        /// <summary>カウントダウンを止める。鳴っていなければ何もしない。</summary>
        public void StopTargetCountdown() => _countdownLoop.Stop();

        public void PlayStab() => PlayAt(_stabSound, transform.position);

        public void PlayPortalOpen(Vector3 position) => PlayAt(_portalOpenSound, position);

        public void PlayTentacleEmerge(Vector3 position) => PlayAt(_tentacleEmergeSound, position);

        public void PlayTentacleSweep(Vector3 position) => PlayAt(_tentacleSweepSound, position);

        public void PlayRingThrow(Vector3 position) => PlayAt(_ringThrowSound, position);

        public void PlayRingWarning(Vector3 position) => PlayAt(_ringWarningSound, position);

        public void PlayRingLand(Vector3 position) => PlayAt(_ringLandSound, position);

        public void PlayRingSqueeze(Vector3 position) => PlayAt(_ringSqueezeSound, position);

        public void PlayRingBreak(Vector3 position) => PlayAt(_ringBreakSound, position);

        public void PlayTargetAppear(Vector3 position) => PlayAt(_targetAppearSound, position);

        public void PlayTargetBreak(Vector3 position) => PlayAt(_targetBreakSound, position);

        public void PlayBodyPass(Vector3 position) => PlayAt(_bodyPassSound, position);

        public void PlayTargetsCleared(Vector3 position) => PlayAt(_targetsClearedSound, position);

        public void PlayTargetsFailed(Vector3 position) => PlayAt(_targetsFailedSound, position);

        public void PlayStarDropFlash(Vector3 position) => PlayAt(_starDropFlashSound, position);

        public void PlayStarDropTeleport(Vector3 position) =>
            PlayAt(_starDropTeleportSound, position);

        public void PlayStarDropExplosion(Vector3 position) =>
            PlayAt(_starDropExplosionSound, position);

        public void PlayBarrierRaise(Vector3 position) => PlayAt(_barrierRaiseSound, position);

        public void PlayBarrierBreak(Vector3 position) => PlayAt(_barrierBreakSound, position);

        public void PlayBarrierDamage(Vector3 position) => PlayAt(_barrierDamageSound, position);

        public void PlayBallFire(Vector3 position) => PlayAt(_ballFireSound, position);

        public void PlayBallHit(Vector3 position) => PlayAt(_ballHitSound, position);

        private void PlayAt(SoundCue cue, Vector3 position) =>
            GameAudio.PlaySe(cue, position, this);
    }
}
