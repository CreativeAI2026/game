using System.Collections;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度検証用に、クラゲの的当てを焦らせる場面として必ず出す（検証用シーン PanicVerify_Kurage にだけ置く）。
    /// 本番の的当ては抽選なので、1度も出ない戦闘がある。ここでは HP の段階が進むたびに1回予約する。
    /// 的当ての間は戦闘曲を緊迫曲に替え、段階ごとに最初の1回だけ、最中の場面を振り返りに入れる。
    ///
    /// 画面は赤くしない（的が見えにくくなり、焦りと関係なく狙いの難しさが変わるため）。
    /// </summary>
    public sealed class KurageTargetStressor : MonoBehaviour
    {
        private const string NoteKey = "焦らせる演出";

        // 振り返りに入れる場面を、制限時間が減り始めてから何秒の間で選ぶか
        private const float ReviewMomentDelayMin = 2f;
        private const float ReviewMomentDelayMax = 5f;

        [SerializeField]
        private KurageBossController _boss;

        [SerializeField]
        private KurageBossBattleBgm _battleBgm;

        [Tooltip("的当ての間だけ、戦闘曲の代わりに流す緊迫曲")]
        [SerializeField]
        private SoundCue _tenseBgm;

        [Tooltip("緊迫曲へ替える・戦闘曲へ戻すクロスフェードの時間（秒）")]
        [SerializeField, Min(0f)]
        private float _bgmFadeSeconds = 1.5f;

        // ボスは戦闘が始まるまで非アクティブで、KurageBossController の参照はそれまで空なので、部品を直接取る
        private KurageBossTargetAttack _attack;
        private EnemyHpPhaseTracker _phase;
        private int _reservedPhaseIndex;
        private int _reviewedPhaseIndex;
        private Coroutine _reviewRequest;

        private void Awake()
        {
            Assert.IsNotNull(_boss, $"{name}: クラゲ（_boss）が未設定です");
            Assert.IsNotNull(_battleBgm, $"{name}: 戦闘曲（_battleBgm）が未設定です");
            Assert.IsNotNull(_tenseBgm, $"{name}: 緊迫曲（_tenseBgm）が未設定です");
            _attack = _boss.GetComponent<KurageBossTargetAttack>();
            _phase = _boss.GetComponent<EnemyHpPhaseTracker>();
        }

        private void OnEnable()
        {
            _attack.TelegraphStarted += OnTelegraphStarted;
            _attack.CountdownStarted += OnCountdownStarted;
            _attack.TimedOut += OnTimedOut;
            _attack.Ended += OnEnded;
            PanicSessionNotes.Set(NoteKey, "的当て（クラゲ）");
        }

        private void OnDisable()
        {
            _attack.TelegraphStarted -= OnTelegraphStarted;
            _attack.CountdownStarted -= OnCountdownStarted;
            _attack.TimedOut -= OnTimedOut;
            _attack.Ended -= OnEnded;
            PanicSessionNotes.Remove(NoteKey);
        }

        private void Update()
        {
            if (_phase.CurrentPhaseIndex <= _reservedPhaseIndex)
                return;
            _reservedPhaseIndex = _phase.CurrentPhaseIndex;
            _boss.ReserveTargetAttack();
        }

        private void OnTelegraphStarted()
        {
            PanicStressorLog.Mark("的当て:開始");
            _battleBgm.PlayTemporary(_tenseBgm, _bgmFadeSeconds);
        }

        private void OnCountdownStarted()
        {
            if (_phase.CurrentPhaseIndex <= _reviewedPhaseIndex)
                return;
            _reviewedPhaseIndex = _phase.CurrentPhaseIndex;
            _reviewRequest = StartCoroutine(RequestReviewMomentLater());
        }

        private IEnumerator RequestReviewMomentLater()
        {
            yield return new WaitForSeconds(
                Random.Range(ReviewMomentDelayMin, ReviewMomentDelayMax)
            );
            RequestReviewMoment();
        }

        private void RequestReviewMoment()
        {
            _reviewRequest = null;
            PanicStressorLog.RequestReviewMoment();
        }

        private void OnTimedOut() => PanicStressorLog.Mark("的当て:時間切れ");

        private void OnEnded()
        {
            // 場面を頼む前に全部撃ち終えた時は、撃ち終えた瞬間を場面にする
            if (_reviewRequest != null)
            {
                StopCoroutine(_reviewRequest);
                RequestReviewMoment();
            }
            PanicStressorLog.Mark("的当て:終了");
            // シーンを閉じる時は、戦闘曲の部品が先に消えていることがある
            if (_battleBgm != null)
                _battleBgm.EndTemporary(_bgmFadeSeconds);
        }
    }
}
