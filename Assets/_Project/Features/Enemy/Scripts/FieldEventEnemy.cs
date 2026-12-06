using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 戦闘に入らず、会話イベントの command でフィールドに出し入れする敵(追ってくるボスなど)。
    /// 出すまで隠しておき、出したらプレイヤーを追わせる。あとは敵自身の AI が動く(触れて倒されればゲームオーバー)。
    /// 出ている間は「追われている」状態にして、戦闘と同じくメニューを隠しセーブを止める(<see cref="GameModeManager.IsPursued"/>)。
    /// 戦闘に入る敵は <see cref="BattleEncounter"/> の担当で、こちらは使わない。
    /// </summary>
    // 敵の Awake/Start より先に隠す(BattleEncounter と同じ理由)。
    [DefaultExecutionOrder(-1000)]
    public sealed class FieldEventEnemy : MonoBehaviour
    {
        /// <summary>敵を出す、イベントの command 名。arg は <see cref="_enemyId"/>。</summary>
        public const string AppearCommand = "enemy.appear";

        /// <summary>敵を消す、イベントの command 名。arg は <see cref="_enemyId"/>。</summary>
        public const string VanishCommand = "enemy.vanish";

        // プレイヤーの居場所を敵に教え直す間隔(秒)
        private const float TrackIntervalSeconds = 0.2f;

        // シーン上の敵。イベントが名前で指すために、Awake から OnDestroy の間だけ載せる。
        private static readonly List<FieldEventEnemy> Registered = new();

        [Tooltip("イベントの command(enemy.appear / enemy.vanish)が arg で指す名前")]
        [SerializeField]
        private string _enemyId = "";

        [Tooltip("イベントで出し入れする敵(シーンに置いた敵のルート)")]
        [SerializeField]
        private EnemyBaseController _enemy;

        private EnemyStatus _status; // 出している間だけ持つ(倒されたら追われている状態をやめる)
        private Coroutine _tracking; // 居場所を教え続ける処理(出している間だけ)
        private bool _isPursuing; // この敵が「追われている状態」を始めて、まだ終えていない

        private void Awake()
        {
            Assert.IsFalse(string.IsNullOrEmpty(_enemyId), $"{name}: 敵の名前が空です");
            Assert.IsNotNull(_enemy, $"{name}: 出し入れする敵が未設定です");
            Registered.Add(this);
            _enemy.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            Registered.Remove(this);
            EndPursuit();
        }

        /// <summary>名前で指した敵を出して、プレイヤーへ向かわせる。見つからなければ警告するだけ。</summary>
        public static void AppearByName(string enemyId)
        {
            var found = Find(enemyId);
            if (found != null)
                found.Appear();
        }

        /// <summary>名前で指した敵を消す。見つからなければ警告するだけ。</summary>
        public static void VanishByName(string enemyId)
        {
            var found = Find(enemyId);
            if (found != null)
                found.Vanish();
        }

        private static FieldEventEnemy Find(string enemyId)
        {
            Registered.RemoveAll(e => e == null);
            var found = Registered.Find(e => e._enemyId == enemyId);
            if (found == null)
                Debug.LogWarning(
                    $"[FieldEventEnemy] 敵 '{enemyId}' が見つかりません。FieldEventEnemy の名前を確認してください。"
                );
            return found;
        }

        private void Appear()
        {
            if (_enemy.gameObject.activeSelf)
                return;
            _enemy.gameObject.SetActive(true);
            _status = _enemy.GetComponentInChildren<EnemyStatus>();
            if (_status != null)
                _status.OnDeathTriggered += EndPursuit;
            MapEnemyMarkers.Add(_enemy.transform);
            SessionState.Current?.GameMode.SetPursued(true);
            _isPursuing = true;
            _tracking = StartCoroutine(TrackPlayerWhileAppeared());
        }

        // 追われている状態をやめる(消したとき・倒されたとき・シーンごと消えたとき)。
        // この敵が始めた分だけ終える(出していない敵を消しても、ほかの敵に追われている状態は解かない)。
        private void EndPursuit()
        {
            if (!_isPursuing)
                return;
            _isPursuing = false;

            if (_tracking != null)
                StopCoroutine(_tracking);
            _tracking = null;
            if (_status != null)
                _status.OnDeathTriggered -= EndPursuit;
            _status = null;
            if (_enemy != null)
                MapEnemyMarkers.Remove(_enemy.transform);
            SessionState.Current?.GameMode.SetPursued(false);
        }

        // 消えるまで、プレイヤーの居場所を教え続ける(見失っても追う)。
        // Start で初期状態(巡回など)に入るのを待ってから始める。先に呼ぶと巡回に上書きされる。
        private IEnumerator TrackPlayerWhileAppeared()
        {
            yield return null;
            var interval = new WaitForSeconds(TrackIntervalSeconds);
            while (_enemy != null && _enemy.gameObject.activeInHierarchy)
            {
                _enemy.KeepTrackingPlayer();
                yield return interval;
            }
        }

        private void Vanish()
        {
            _enemy.gameObject.SetActive(false);
            EndPursuit();
        }
    }
}
