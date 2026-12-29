using System;
using System.Collections.Generic;
using CreativeAI.Gameplay;
using UnityEngine;

namespace CreativeAI.EditorTools
{
    /// <summary>ある時点の人物1人の置き場所と、そのとき再生している動き(無ければ null)。</summary>
    public readonly struct StagedActor
    {
        /// <summary>置き場所を作る。</summary>
        public StagedActor(Vector3 position, float yaw, string state = null)
        {
            Position = position;
            Yaw = yaw;
            State = state;
        }

        /// <summary>足元の位置。</summary>
        public Vector3 Position { get; }

        /// <summary>正面の向き(度)。</summary>
        public float Yaw { get; }

        /// <summary>character.play で再生した Animator の状態名(無ければ null)。</summary>
        public string State { get; }

        /// <summary>動きだけ変えたものを返す。</summary>
        public StagedActor WithState(string state) => new(Position, Yaw, state);
    }

    /// <summary>
    /// カメラを固定している1場面。camera.fix のたびと、固定中に人物が出入り・移動したり動きが変わったりしたときに区切る。
    /// </summary>
    public sealed class StagedMoment
    {
        /// <summary>場面を作る。</summary>
        public StagedMoment(
            string shotId,
            int stepIndex,
            int part,
            Dictionary<string, StagedActor> actors
        )
        {
            ShotId = shotId;
            StepIndex = stepIndex;
            Part = part;
            Actors = actors;
        }

        /// <summary>映している目印(EventShotPoint)の ID。</summary>
        public string ShotId { get; }

        /// <summary>この場面が始まるステップの位置。</summary>
        public int StepIndex { get; }

        /// <summary>同じ camera.fix の中で何番目の場面か(1 から)。</summary>
        public int Part { get; }

        /// <summary>出ている人物(名前 → 置き場所)。プレイヤーは <see cref="EventStagingSimulator.Player"/>。</summary>
        public Dictionary<string, StagedActor> Actors { get; }

        /// <summary>この場面で話す人(台詞の顔の名前の先頭。地の文は「-」)を順に。続けて同じ人は1回。</summary>
        public List<string> Speakers { get; } = new();

        /// <summary>
        /// この場面のどこかの台詞で画面に出ている立ち絵(顔の名前)。話している人と、反対側に残っている人を含む。
        /// 立ち絵の左右を渡したときだけ集める。
        /// </summary>
        public HashSet<string> Portraits { get; } = new();
    }

    /// <summary>
    /// イベントのステップを順にたどり、カメラを固定している場面ごとに、誰がどこにいるかを求める(エディタのプレビュー用)。
    /// 分岐・ジャンプはたどらず、並び順に読む。人物を動かす command だけを見て、ゲームの状態は変えない。
    /// </summary>
    public static class EventStagingSimulator
    {
        /// <summary>プレイヤー(アオイ)の名前。</summary>
        public const string Player = "Player";

        // 構えの command と、それで主人公が取る Animator の状態名(解く command は null)。
        private static readonly Dictionary<string, string> StanceStates = new(
            StringComparer.Ordinal
        )
        {
            [EventPlayerStance.GuardCommand] = "Guard",
            [EventPlayerStance.GuardEndCommand] = null,
            [EventPlayerStance.ReadyCommand] = "SwordReady",
            [EventPlayerStance.ReadyEndCommand] = null,
        };

        // 立ち絵を消す command(DialogueStageCommands)。
        private const string HideLeftPortrait = "portrait.left.hide";
        private const string HideRightPortrait = "portrait.right.hide";

        /// <summary>
        /// 場面の一覧を作る。<paramref name="resolvePoint"/> は SpawnPoint の ID から位置と向きを返す(無ければ null)。
        /// <paramref name="initial"/> は、イベントの始めから出ている人物(シーンに置いてある人物など)。
        /// <paramref name="isLeftPortrait"/> は顔の名前が左の立ち絵か(渡せば <see cref="StagedMoment.Portraits"/> を集める)。
        /// 立ち絵は会話の画面と同じに扱う: 台詞で話す人の側に出て反対側は残り、地の文で両方消える。
        /// </summary>
        public static List<StagedMoment> Run(
            IReadOnlyList<EventStep> steps,
            Func<string, (Vector3 position, float yaw)?> resolvePoint,
            IReadOnlyDictionary<string, StagedActor> initial = null,
            Func<string, bool> isLeftPortrait = null
        )
        {
            var actors = new Dictionary<string, StagedActor>();
            var hidden = new Dictionary<string, StagedActor>();
            if (initial != null)
                foreach (var pair in initial)
                    actors[pair.Key] = pair.Value;

            var moments = new List<StagedMoment>();
            string shot = null;
            var part = 0;
            var changed = false;
            string lastSpeaker = null;
            string leftPortrait = null,
                rightPortrait = null;

            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (step.Kind == StepKind.Line)
                {
                    if (string.IsNullOrEmpty(step.Portrait))
                        leftPortrait = rightPortrait = null;
                    else if (isLeftPortrait != null && isLeftPortrait(step.Portrait))
                        leftPortrait = step.Portrait;
                    else
                        rightPortrait = step.Portrait;
                    if (shot == null)
                        continue;
                    if (changed)
                    {
                        moments.Add(Snapshot(shot, i, ++part, actors));
                        changed = false;
                        lastSpeaker = null;
                    }
                    var speaker = SpeakerOf(step);
                    if (speaker != lastSpeaker)
                        moments[^1].Speakers.Add(speaker);
                    lastSpeaker = speaker;
                    if (isLeftPortrait != null)
                    {
                        if (leftPortrait != null)
                            moments[^1].Portraits.Add(leftPortrait);
                        if (rightPortrait != null)
                            moments[^1].Portraits.Add(rightPortrait);
                    }
                    continue;
                }
                if (step.Kind != StepKind.Command)
                    continue;

                var arg = step.Arg ?? "";
                switch (step.CommandName)
                {
                    case EventShotCamera.FixCommand:
                        shot = EventShotCamera.ParseFixArg(arg).shotId;
                        part = 0;
                        changed = true;
                        break;
                    case EventShotCamera.ReleaseCommand:
                        shot = null;
                        break;
                    case HideLeftPortrait:
                        leftPortrait = null;
                        break;
                    case HideRightPortrait:
                        rightPortrait = null;
                        break;
                    case EventPlayerMovement.MoveCommand:
                    case EventPlayerMovement.WalkCommand:
                    case EventPlayerMovement.RunCommand:
                        changed |= Place(actors, Player, arg, resolvePoint);
                        break;
                    case EventCharacterCommands.MoveToCommand:
                    case EventCharacterCommands.AppearAtCommand:
                    {
                        var (name, point) = Split2(arg);
                        hidden.Remove(name);
                        changed |= Place(actors, name, point, resolvePoint);
                        break;
                    }
                    case EventCharacterCommands.RiseFromCommand:
                    {
                        var parts = arg.Split(EventCharacterCommands.Separator);
                        if (parts.Length == 3)
                        {
                            changed |= actors.Remove(parts[1]);
                            changed |= Place(actors, parts[0], parts[2], resolvePoint);
                        }
                        break;
                    }
                    case EventCharacterCommands.AppearBesideCommand:
                        if (actors.TryGetValue(Player, out var player))
                        {
                            var yaw = Quaternion.Euler(0f, player.Yaw, 0f);
                            var position =
                                player.Position + yaw * EventCharacterCommands.BesideOffset;
                            var face =
                                Mathf.Atan2(
                                    player.Position.x - position.x,
                                    player.Position.z - position.z
                                ) * Mathf.Rad2Deg;
                            actors[arg] = new StagedActor(position, face);
                            changed = true;
                        }
                        break;
                    case EventCharacterCommands.HideCommand:
                        if (actors.TryGetValue(arg, out var gone))
                        {
                            hidden[arg] = gone;
                            actors.Remove(arg);
                            changed = true;
                        }
                        break;
                    case EventCharacterCommands.ShowCommand:
                        if (hidden.TryGetValue(arg, out var back))
                        {
                            actors[arg] = back;
                            hidden.Remove(arg);
                            changed = true;
                        }
                        break;
                    case EventPlayerStance.GuardCommand:
                    case EventPlayerStance.GuardEndCommand:
                    case EventPlayerStance.ReadyCommand:
                    case EventPlayerStance.ReadyEndCommand:
                    {
                        // 構えたら、その姿勢でも調べるように区切る。
                        var state = StanceStates[step.CommandName];
                        if (actors.TryGetValue(Player, out var aoi) && aoi.State != state)
                        {
                            actors[Player] = aoi.WithState(state);
                            changed = true;
                        }
                        break;
                    }
                    case EventCharacterCommands.PlayCommand:
                    {
                        // 固定中に動きが変わったら(うずくまるなど)、その姿勢でも調べるように区切る。
                        var (name, state) = Split2(arg);
                        if (actors.TryGetValue(name, out var actor) && actor.State != state)
                        {
                            actors[name] = actor.WithState(state);
                            changed = true;
                        }
                        break;
                    }
                }
            }
            return moments;
        }

        private static StagedMoment Snapshot(
            string shot,
            int step,
            int part,
            Dictionary<string, StagedActor> actors
        ) => new(shot, step, part, new Dictionary<string, StagedActor>(actors));

        // 目印の位置へ置く(目印が無ければ置かない)。置いたら true。
        private static bool Place(
            Dictionary<string, StagedActor> actors,
            string name,
            string pointId,
            Func<string, (Vector3 position, float yaw)?> resolvePoint
        )
        {
            var point = resolvePoint(pointId);
            if (point == null || string.IsNullOrEmpty(name))
                return false;
            actors.TryGetValue(name, out var before);
            actors[name] = new StagedActor(point.Value.position, point.Value.yaw, before.State);
            return true;
        }

        private static (string first, string second) Split2(string arg)
        {
            var at = arg.IndexOf(EventCharacterCommands.Separator);
            return at < 0 ? (arg, "") : (arg[..at], arg[(at + 1)..]);
        }

        // 顔の名前の先頭(aoi_smile → aoi)。顔が無ければ話す人の名前、どちらも無ければ地の文。
        private static string SpeakerOf(EventStep step)
        {
            if (!string.IsNullOrEmpty(step.Portrait))
            {
                var at = step.Portrait.IndexOf('_');
                return at < 0 ? step.Portrait : step.Portrait[..at];
            }
            return string.IsNullOrEmpty(step.Speaker) ? "-" : step.Speaker;
        }
    }
}
