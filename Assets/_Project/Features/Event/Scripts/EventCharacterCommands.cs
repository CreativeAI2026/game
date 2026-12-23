using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話イベントの command のうち、人物(<see cref="EventCharacterPresence"/>)を名前で指して動かすもの。
    /// 消す・出す・目印へ移す・プレイヤーの斜め横に出す・置き物から起き上がらせる。
    /// 人物や目印が見つからなければ警告するだけで、何もしない。
    /// </summary>
    public static class EventCharacterCommands
    {
        /// <summary>人物を消す command 名。arg は人物のオブジェクトの名前。</summary>
        public const string HideCommand = "character.hide";

        /// <summary>人物を出す command 名。arg は人物のオブジェクトの名前。</summary>
        public const string ShowCommand = "character.show";

        /// <summary>
        /// 人物を <see cref="SpawnPoint"/> の位置・向きへ移す command 名。
        /// arg は「人物の名前」「<see cref="Separator"/>」「SpawnPoint の ID」を続けたもの。
        /// </summary>
        public const string MoveToCommand = "character.moveTo";

        /// <summary>
        /// 進行度に関係なく、いま再生中のイベントの間だけ人物をプレイヤーの斜め横に、プレイヤーのほうを向けて出す command 名。
        /// arg は人物の名前。イベントが終われば自動で消える。
        /// </summary>
        public const string AppearBesideCommand = "character.appearBeside";

        /// <summary>
        /// 進行度に関係なく、いま再生中のイベントの間だけ人物を <see cref="SpawnPoint"/> の位置・向きに出す command 名。戦闘中も隠さない(物陰から戦いを見ている人物に使う)。
        /// arg は「人物の名前」「<see cref="Separator"/>」「SpawnPoint の ID」を続けたもの。イベントが終われば自動で消える。
        /// </summary>
        public const string AppearAtCommand = "character.appearAt";

        /// <summary>
        /// 止まっていた人物(置き物)から、起動して浮き上がりながら目印へ移る command 名。
        /// arg は「出す人物の名前」「<see cref="Separator"/>」「元の置き物の名前」「<see cref="Separator"/>」「SpawnPoint の ID」を続けたもの。
        /// 元の置き物は消え、動きの終わりを待たずに次のステップへ進む。
        /// </summary>
        public const string RiseFromCommand = "character.riseFrom";

        /// <summary>
        /// 人物のモデルの Animator に、状態を再生させる command 名。
        /// arg は「人物の名前」「<see cref="Separator"/>」「Animator の状態名」を続けたもの。終わったら、その Animator の待機へ戻る。
        /// </summary>
        public const string PlayCommand = "character.play";

        /// <summary>状態を切り替えるときの、前の動きからなじませる秒数。</summary>
        private const float PlayBlendSeconds = 0.15f;

        /// <summary>arg の中で、名前や SpawnPoint の ID を分ける文字。</summary>
        public const char Separator = ':';

        /// <summary>
        /// プレイヤーの斜め横に出すときの、プレイヤーから見た位置(右 / 上 / 前、m)。
        /// 高さは、同行するときの浮かせ方(<see cref="CompanionFollower"/>)に合わせる。
        /// </summary>
        public static readonly Vector3 BesideOffset = new(1.8f, 2.8f, 1.5f);

        /// <summary>名前で指した人物を消す。</summary>
        public static void Hide(string characterName)
        {
            var found = EventCharacterPresence.Find(characterName);
            if (found != null)
                found.Hide();
        }

        /// <summary>名前で指した人物を出す(進行度の条件を満たしているときだけ)。</summary>
        public static void Show(string characterName)
        {
            var found = EventCharacterPresence.Find(characterName);
            if (found != null)
                found.Show();
        }

        /// <summary><see cref="MoveToCommand"/> の arg で指した人物を、その目印へ移す。</summary>
        public static void MoveTo(string arg)
        {
            if (!TrySplit(arg, MoveToCommand, $"名前{Separator}SpawnPoint の ID", 2, out var parts))
                return;
            var found = EventCharacterPresence.Find(parts[0]);
            if (found == null || !TryFindPoint(parts[1], parts[0], out var point))
                return;
            found.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
        }

        /// <summary>
        /// <see cref="RiseFromCommand"/> の arg で指した置き物を消し、同じ姿勢から人物を出して、目印へ起き上がらせる。
        /// </summary>
        public static void RiseFrom(string arg)
        {
            if (
                !TrySplit(
                    arg,
                    RiseFromCommand,
                    $"人物{Separator}置き物{Separator}SpawnPoint の ID",
                    3,
                    out var parts
                )
            )
                return;
            var found = EventCharacterPresence.Find(parts[0]);
            var source = EventCharacterPresence.Find(parts[1]);
            if (found == null || source == null || source.ModelRoot == null)
                return;
            if (!TryFindPoint(parts[2], parts[0], out var point))
                return;

            // 置き物のモデルと同じ組み立てなので、モデルの根の位置と向きに、人物の根を重ねればぴったり重なる。
            source.ModelRoot.transform.GetPositionAndRotation(
                out var startPosition,
                out var startRotation
            );
            source.Hide();
            found.transform.SetPositionAndRotation(startPosition, startRotation);
            found.Appear();
            found.StartCoroutine(
                CharacterRise.Play(
                    found.transform,
                    found.ModelRoot,
                    startPosition,
                    startRotation,
                    point.transform.position,
                    point.transform.rotation
                )
            );
        }

        /// <summary><see cref="PlayCommand"/> の arg で指した人物のモデルに、指した状態を再生させる。</summary>
        public static void Play(string arg)
        {
            if (!TrySplit(arg, PlayCommand, $"名前{Separator}Animator の状態名", 2, out var parts))
                return;
            var found = EventCharacterPresence.Find(parts[0]);
            if (found == null || found.ModelRoot == null)
                return;
            var animator = found.ModelRoot.GetComponentInChildren<Animator>();
            var state = Animator.StringToHash(parts[1]);
            if (animator == null || !animator.HasState(0, state))
            {
                Debug.LogWarning(
                    $"[EventCharacterCommands] '{parts[0]}' の Animator に状態 '{parts[1]}' が見つからないため、再生しません。"
                );
                return;
            }
            // 最初に動かすときだけ、そのときの状態(待機)を覚えておき、イベントの終わりにそこへ戻す。
            if (!PlayedAnimators.ContainsKey(animator))
                PlayedAnimators[animator] = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            animator.CrossFadeInFixedTime(state, PlayBlendSeconds);
        }

        // このイベントで動かした Animator と、動かす前の状態。イベントが終わったら戻して空にする。
        private static readonly Dictionary<Animator, int> PlayedAnimators = new();

        // Domain Reload を切った Editor で Play を繰り返したとき、前回の分を持ち越さない。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => PlayedAnimators.Clear();

        /// <summary>
        /// このイベントで <see cref="PlayCommand"/> で動かした人物を、動かす前の状態(待機など)へなじませて戻す。
        /// 会話が動きの途中で終わっても、会話のあとまで動きが残らないようにする。イベントの終わりに呼ぶ。
        /// </summary>
        public static void ReturnPlayedToIdle()
        {
            foreach (var pair in PlayedAnimators)
            {
                var animator = pair.Key;
                if (animator != null && animator.isActiveAndEnabled)
                    animator.CrossFadeInFixedTime(pair.Value, PlayBlendSeconds);
            }
            PlayedAnimators.Clear();
        }

        /// <summary><see cref="AppearAtCommand"/> の arg で指した人物を、その目印へ移し、戦闘中も隠さずに出す。</summary>
        public static void AppearAt(string arg)
        {
            if (
                !TrySplit(
                    arg,
                    AppearAtCommand,
                    $"名前{Separator}SpawnPoint の ID",
                    2,
                    out var parts
                )
            )
                return;
            var found = EventCharacterPresence.Find(parts[0]);
            if (found == null || !TryFindPoint(parts[1], parts[0], out var point))
                return;
            found.transform.SetPositionAndRotation(
                point.transform.position,
                point.transform.rotation
            );
            found.Appear(stayInBattle: true);
        }

        /// <summary>名前で指した人物を、プレイヤーの斜め横へ、プレイヤーのほうを向けて出す。</summary>
        public static void AppearBeside(string characterName)
        {
            var found = EventCharacterPresence.Find(characterName);
            if (found == null)
                return;
            var player = PlayerRegistry.Current;
            if (player == null)
            {
                Debug.LogWarning(
                    $"[EventCharacterCommands] プレイヤーが居ないため、{characterName} を斜め横に出しません。"
                );
                return;
            }
            BesidePose(
                player.transform.position,
                player.transform.rotation,
                out var position,
                out var rotation
            );
            found.transform.SetPositionAndRotation(position, rotation);
            found.Appear();
        }

        /// <summary>
        /// プレイヤーから見て <see cref="BesideOffset"/> の位置と、そこからプレイヤーのほうを向く向き(水平のみ)を返す。
        /// </summary>
        public static void BesidePose(
            Vector3 playerPosition,
            Quaternion playerRotation,
            out Vector3 position,
            out Quaternion rotation
        )
        {
            CompanionFollower.TargetPose(
                playerPosition,
                playerRotation,
                BesideOffset,
                out position,
                out _
            );
            var toPlayer = playerPosition - position;
            toPlayer.y = 0f;
            rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
        }

        // arg を区切り文字で分ける。個数が合わなければ、書き方を添えて警告する。
        private static bool TrySplit(
            string arg,
            string command,
            string format,
            int count,
            out string[] parts
        )
        {
            parts = arg.Split(Separator);
            if (parts.Length == count)
                return true;
            Debug.LogWarning(
                $"[EventCharacterCommands] {command} の arg は '{format}' で書いてください(arg='{arg}')。"
            );
            return false;
        }

        private static bool TryFindPoint(string id, string characterName, out SpawnPoint point)
        {
            point = SpawnPoint.Find(id);
            if (point != null)
                return true;
            Debug.LogWarning(
                $"[EventCharacterCommands] SpawnPoint '{id}' が見つからないため、'{characterName}' を動かしません。"
            );
            return false;
        }
    }
}
