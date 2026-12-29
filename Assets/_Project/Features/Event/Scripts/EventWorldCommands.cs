using System;
using System.Collections.Generic;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話UIを介さず、ゲーム側の状態を直接動かす command(扉を閉じる・素材を調べるなど、すぐ終わるもの)の一覧。
    /// 歩かせる命令のように着くまで待つものは <see cref="EventPlayerMovement"/>、待つ・タイトルへ戻るは <see cref="EventFlowCommands"/>、画面演出は会話UIが受け持つ。
    /// 足すときは、ここに command 名と処理を1行足すだけでよい(EventPlayer と取り込みは一覧を見る)。
    /// 足した command は、<see cref="NoArgCommands"/> のものを除いて arg が必須。
    /// </summary>
    public static class EventWorldCommands
    {
        private static readonly Dictionary<string, Action<string, ProgressManager>> Handlers = new(
            StringComparer.Ordinal
        )
        {
            [SwingDoor.CloseCommand] = (arg, _) => SwingDoor.CloseByName(arg),
            [SwingDoor.OpenCommand] = (arg, _) => SwingDoor.OpenByName(arg),
            [CraftMaterialCheck.Command] = (arg, progress) =>
                CraftMaterialCheck.Run(arg, SessionState.Current?.Inventory, progress),
            [FieldEventEnemy.AppearCommand] = (arg, _) => FieldEventEnemy.AppearByName(arg),
            [FieldEventEnemy.VanishCommand] = (arg, _) => FieldEventEnemy.VanishByName(arg),
            [BattleEncounter.ClearCommand] = (arg, _) => BattleEncounter.ClearByName(arg),
            [EventCharacterCommands.HideCommand] = (arg, _) => EventCharacterCommands.Hide(arg),
            [EventCharacterCommands.ShowCommand] = (arg, _) => EventCharacterCommands.Show(arg),
            [EventCharacterCommands.MoveToCommand] = (arg, _) => EventCharacterCommands.MoveTo(arg),
            [EventCharacterCommands.RiseFromCommand] = (arg, _) =>
                EventCharacterCommands.RiseFrom(arg),
            [EventCharacterCommands.PlayCommand] = (arg, _) => EventCharacterCommands.Play(arg),
            [EventCharacterCommands.AppearAtCommand] = (arg, _) =>
                EventCharacterCommands.AppearAt(arg),
            [EventCharacterCommands.AppearBesideCommand] = (arg, _) =>
                EventCharacterCommands.AppearBeside(arg),
            [EventPlayerStance.GuardCommand] = (_, _) => EventPlayerStance.Guard(),
            [EventPlayerStance.GuardEndCommand] = (_, _) => EventPlayerStance.GuardEnd(),
            [EventPlayerStance.ReadyCommand] = (_, _) => EventPlayerStance.Ready(),
            [EventPlayerStance.ReadyEndCommand] = (_, _) => EventPlayerStance.ReadyEnd(),
            [EventShotCamera.FixCommand] = (arg, _) => EventShotCamera.FixByName(arg),
            [EventShotCamera.ReleaseCommand] = (_, _) => EventShotCamera.ReleaseNow(),
        };

        // arg を取らない command。ここに無いものは、arg が必須(取り込みで弾く)。
        private static readonly HashSet<string> NoArgCommands = new(StringComparer.Ordinal)
        {
            EventShotCamera.ReleaseCommand,
            EventPlayerStance.GuardCommand,
            EventPlayerStance.GuardEndCommand,
            EventPlayerStance.ReadyCommand,
            EventPlayerStance.ReadyEndCommand,
        };

        /// <summary>command がここで扱うものか。</summary>
        public static bool Handles(string command) => Handlers.ContainsKey(command);

        /// <summary>command に arg が必須か。ここで扱う command のうち、arg を取らないもの以外は必須。</summary>
        public static bool RequiresArg(string command) =>
            Handlers.ContainsKey(command) && !NoArgCommands.Contains(command);

        /// <summary>command を実行する。<see cref="Handles"/> が true のものだけ渡す。</summary>
        public static void Run(string command, string arg, ProgressManager progress) =>
            Handlers[command](arg, progress);
    }
}
