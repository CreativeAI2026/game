using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 会話イベントを順に再生し、終了時に進行度を進める指揮役。
    /// イベントの間で持ち越す状態は無いので常駐させず、発火する側(EventTrigger / EventInteractor)が持って
    /// <see cref="Play"/> を自分のコルーチンとして回す。発火側が無効になったら <see cref="Abort"/> で後始末する。
    /// 同時に再生できるのは1本だけで、いま再生しているものは <see cref="Playing"/> が持つ。
    /// </summary>
    public sealed class EventPlayer
    {
        /// <summary>いまイベントを再生している EventPlayer。再生していなければ null。</summary>
        public static EventPlayer Playing { get; private set; }

        /// <summary>いま再生しているイベントの ID。再生していなければ null。</summary>
        public static string PlayingEventId => Playing?._playingId;

        /// <summary>再生中のイベントが、もうアイテムか武器を渡したか(拾う物の見た目を、渡した時点で消すため)。</summary>
        public bool HasHandedOver { get; private set; }

        /// <summary>この EventPlayer がイベントを再生中か。</summary>
        public bool IsPlaying => Playing == this;

        // Domain Reload を切った Editor で Play を繰り返したとき、前回の再生中を持ち越さないよう、Play 開始時に戻す
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetState() => Playing = null;

        // 渡されたものがあればそれを、無ければ本番のプレイの状態を毎回見る。
        private readonly ProgressManager _progress;
        private readonly GameModeManager _gameMode;
        private readonly IDialogueView _view;
        private readonly IItemGiver _items;
        private readonly IWeaponGiver _weapons;
        private readonly IEventBattle _battle;
        private readonly EventPlayerMovement _movement = new();
        private readonly EventFlowCommands _flow;
        private string _playingId; // 再生中のイベントの ID(二重発火の警告に出す)

        /// <summary>
        /// 依存を指定して作る(プレビュー / テスト用)。null の依存は本番のプレイの状態を使う。
        /// </summary>
        public EventPlayer(
            ProgressManager progress = null,
            GameModeManager gameMode = null,
            IDialogueView view = null,
            IItemGiver items = null,
            IWeaponGiver weapons = null,
            IEventBattle battle = null,
            EventFlowCommands flow = null
        )
        {
            _progress = progress;
            _gameMode = gameMode;
            _view = view;
            _items = items;
            _weapons = weapons;
            _battle = battle ?? new EncounterBattle();
            _flow = flow ?? new EventFlowCommands();
        }

        private IDialogueView View =>
            _view ?? (UIRoot.Instance != null ? UIRoot.Instance.DialogueView : null);
        private IItemGiver Items => _items ?? SessionState.Current?.Inventory;
        private IWeaponGiver Weapons => _weapons ?? SessionState.Current?.Weapons;
        private ProgressManager Progress => _progress ?? SessionState.Current?.Progress;
        private GameModeManager GameModes => _gameMode ?? SessionState.Current?.GameMode;

        // 台詞を出す。出している間は話している人として載せ、話す動き(EventTalkMotion)を付けさせる。
        private static IEnumerator ShowLine(IDialogueView view, EventStep step, string text)
        {
            EventSpeech.Begin(step.Portrait, text, Time.time);
            try
            {
                yield return view.ShowLine(step.Speaker, step.Portrait, text);
            }
            finally
            {
                EventSpeech.End(Time.time);
            }
        }

        // 持ち物から選ばせ、正解なら true で返る。やめた・間違えて終了(EndOnWrong)・UI が無いときは false。
        // 間違いは消費せずセリフを出し、既定では選び直させる。
        private IEnumerator RunUseItem(
            EventDefinition ev,
            EventStep step,
            IDialogueView view,
            Action<bool> done
        )
        {
            bool hasView = view is not NullDialogueView;
            if (!hasView || Items == null)
            {
                Debug.LogWarning(
                    $"[EventPlayer] useItem を実行できません(event={ev.Id}, 会話UI={(hasView ? "あり" : "なし")}, IItemGiver={(Items != null ? "あり" : "なし")})。"
                );
                done(false);
                yield break;
            }

            while (true)
            {
                string picked = null;
                yield return view.ShowItemPicker(step.Prompt, value => picked = value);
                if (picked == null)
                {
                    // やめた: セリフがあれば出してから打ち切る。
                    if (!string.IsNullOrEmpty(step.CancelText))
                        yield return ShowLine(view, step, step.CancelText);
                    done(false);
                    yield break;
                }

                if (IsCorrectUse(step, picked))
                {
                    // 使った実感を出す: セリフがあれば、次のステップへ進む前に出す。
                    if (!string.IsNullOrEmpty(step.UsedText))
                        yield return ShowLine(view, step, step.UsedText);
                    done(true);
                    yield break;
                }

                yield return ShowLine(view, step, step.Text);
                if (step.EndOnWrong)
                {
                    done(false);
                    yield break;
                }
            }
        }

        // 選んだアイテムが正解の候補で、個数が足りれば true(消費する設定ならここで消費する)。
        private bool IsCorrectUse(EventStep step, string itemKey)
        {
            UseItemCandidate match = null;
            foreach (var candidate in step.Accept)
            {
                if (candidate != null && candidate.ItemKey == itemKey)
                {
                    match = candidate;
                    break;
                }
            }
            if (match == null || Items.CountItem(itemKey) < match.Count)
                return false;
            return !step.Consume || Items.Consume(itemKey, match.Count);
        }

        /// <summary>
        /// 会話ステップを順に再生し、終了時に進行度を進める(コルーチン)。
        /// battle ステップは、ボスシーンの BattleEncounter を名前(arena)で呼んで戦う。
        /// 別のイベントを再生中か、フィールド以外(戦闘・メニューの最中)なら何もしない。
        /// </summary>
        public IEnumerator Play(EventDefinition ev)
        {
            if (ev == null)
                yield break;

            // 同時に再生できるのは1本だけ。2本目が会話UIを取り合い、先に終わった側がモードを戻してしまうため弾く。
            if (Playing != null)
            {
                Debug.LogWarning(
                    $"[EventPlayer] 別のイベント('{Playing._playingId}')を再生中のため '{ev.Id}' を無視しました。"
                );
                yield break;
            }
            // 会話はメニューを閉じた探索中からだけ始まる(戦闘中・メニュー中は GameModeManager が断る)。
            if (GameModes != null && !GameModes.TryStartDialogue())
            {
                Debug.LogWarning(
                    $"[EventPlayer] 探索中ではない({GameModeManager.Current})ため '{ev.Id}' を無視しました。"
                );
                yield break;
            }

            // 会話UIが無い場面(テスト等)でも同じ流れで進めるよう、何もしない会話UIを代わりに使う。
            IDialogueView view = View;
            if (view == null)
            {
                Debug.LogWarning(
                    $"[EventPlayer] IDialogueView 未設定 (event={ev.Id}). 会話は表示されません。"
                );
                view = NullDialogueView.Instance;
            }

            // ここで会話になっている(操作不能)。途中で打ち切っても finally で必ず会話を終える。
            Playing = this;
            _playingId = ev.Id;
            HasHandedOver = false;
            try
            {
                for (int stepIndex = 0; stepIndex < ev.Steps.Count; stepIndex++)
                {
                    var step = ev.Steps[stepIndex];
                    if (step == null)
                        continue;

                    if (step.Kind == StepKind.Branch || step.Kind == StepKind.Jump)
                    {
                        int target = step.ResolveTarget(
                            key => Progress?.GetFlag(key),
                            key => Items?.HasImportantItem(key) ?? false
                        );
                        if (target <= stepIndex || target > ev.Steps.Count)
                        {
                            Debug.LogError(
                                $"[EventPlayer] 分岐先 {target} が不正です（位置={stepIndex}, event={ev.Id}）。"
                            );
                            yield return view.Close();
                            yield break;
                        }
                        stepIndex = target - 1;
                        continue;
                    }

                    // 戦闘中に会話ウィンドウが残らないよう、battle の前に閉じる。
                    if (step.Kind == StepKind.Battle)
                        yield return view.Close();

                    switch (step.Kind)
                    {
                        case StepKind.Line:
                            yield return ShowLine(view, step, step.Text);
                            break;

                        case StepKind.Choice:
                            string picked = null;
                            yield return view.ShowChoice(step.Options, v => picked = v);
                            if (!string.IsNullOrEmpty(picked))
                            {
                                Progress?.SetFlag(step.FlagKey, picked);
                            }
                            break;

                        case StepKind.SetFlag:
                            Progress?.SetFlag(step.FlagKey, step.FlagValue ?? string.Empty);
                            break;

                        case StepKind.GiveItem:
                            if (Items == null)
                                Debug.LogWarning(
                                    $"[EventPlayer] 所持品が無い (event={ev.Id}). giveItem '{step.ItemKey}' は演出だけで所持品には入りません。"
                                );
                            else
                                Items.Give(step.ItemKey);
                            HasHandedOver = true;
                            // 入手演出は会話UI側(絵と名前は itemKey から UI が引く)。
                            // 会話UIが無い場面(テスト等)は在庫に入るだけで演出は出ない。
                            yield return view.ShowItemGet(step.ItemKey, step.Message);
                            break;

                        case StepKind.GiveWeapon:
                            if (Weapons == null)
                                Debug.LogWarning(
                                    $"[EventPlayer] 武器の届け先が無い (event={ev.Id}). giveWeapon '{step.WeaponKey}' をスキップ。"
                                        + " プレイの状態(SessionState)が無いシーンでは武器は渡されません。"
                                );
                            else
                                Weapons.GiveWeapon(step.WeaponKey);
                            HasHandedOver = true;
                            yield return view.ShowWeaponGet(step.WeaponKey, step.Message);
                            break;

                        case StepKind.Battle:
                            // 戦闘モードの出入りは BattleEncounter が行い、決着したら会話モードへ戻す。
                            yield return _battle.Fight(step.EncounterId);
                            break;

                        case StepKind.UseItem:
                            bool useItemDone = false;
                            yield return RunUseItem(ev, step, view, ok => useItemDone = ok);
                            if (!useItemDone)
                            {
                                // やめた・間違えて終了: 進行度も 1 回きりの印も進めずに打ち切る。
                                yield return view.Close();
                                yield break;
                            }
                            break;

                        case StepKind.Command:
                            if (EventWorldCommands.Handles(step.CommandName))
                                EventWorldCommands.Run(step.CommandName, step.Arg, Progress);
                            else if (EventPlayerMovement.Handles(step.CommandName))
                                yield return _movement.Run(step.CommandName, step.Arg);
                            else if (EventFlowCommands.Handles(step.CommandName))
                                yield return _flow.Run(step.CommandName, step.Arg);
                            else
                                yield return view.RunCommand(step.CommandName, step.Arg);
                            break;
                    }
                }

                // 最後の台詞を出したまま終わらないよう、会話ウィンドウを閉じてから進行度を進める。
                yield return view.Close();
                // 1回きりのイベントは、見終えた印をセーブされるフラグに残す(二度と発火しなくなる)。
                if (ev.Repeat == EventRepeat.Once)
                    Progress?.SetFlag(ProgressFlags.Seen(ev.Id), ProgressFlags.SeenValue);
                if (ev.AdvancesProgress)
                    Progress?.AdvanceTo(ev.NextProgress);
            }
            finally
            {
                Finish();
            }
        }

        /// <summary>
        /// 再生中なら途中で打ち切る(進行度は進めない)。会話ウィンドウはその場で消し、フィールドへ戻す。
        /// 再生を回していたコルーチンが止まったとき(発火側が無効になった・シーンごと消えた)に発火側が呼ぶ。
        /// </summary>
        public void Abort()
        {
            if (!IsPlaying)
                return;
            Debug.LogWarning("[EventPlayer] 再生中のイベントを打ち切りました(進行度は進めない)。");
            View?.HideImmediate();
            Finish();
        }

        private void Finish()
        {
            _movement.Stop();
            EventPlayerStance.GuardEnd();
            EventPlayerStance.ReadyEnd();
            EventCharacterCommands.ReturnPlayedToIdle();
            if (Playing == this)
                Playing = null;
            _playingId = null;
            GameModes?.EndDialogue();
        }

        // 会話UIが無いときの代わり。表示はせず、選択肢やアイテム選択は何も選ばずに返る。
        private sealed class NullDialogueView : IDialogueView
        {
            public static readonly NullDialogueView Instance = new();

            public IEnumerator ShowLine(string speaker, string portrait, string text) => Done();

            public IEnumerator ShowChoice(
                IReadOnlyList<ChoiceOption> options,
                Action<string> onSelected
            ) => Done();

            public IEnumerator ShowPrompt(
                string question,
                IReadOnlyList<ChoiceOption> options,
                Action<string> onSelected
            ) => Done();

            public IEnumerator ShowItemPicker(string prompt, Action<string> onPicked) => Done();

            public IEnumerator ShowItemGet(string itemKey, string message) => Done();

            public IEnumerator ShowWeaponGet(string weaponKey, string message) => Done();

            public IEnumerator RunCommand(string command, string argument) => Done();

            public IEnumerator Close() => Done();

            public void HideImmediate() { }

            private static IEnumerator Done()
            {
                yield break;
            }
        }

        // 本番の戦闘。シーンに置いた BattleEncounter を名前で呼ぶ。
        private sealed class EncounterBattle : IEventBattle
        {
            public IEnumerator Fight(string encounterId) =>
                BattleEncounter.FightFromEvent(encounterId);
        }
    }
}
