using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1イベントの定義(条件 + 会話ステップ + 終了時進行度)。
    /// </summary>
    public sealed class EventDefinition : ScriptableObject
    {
        [SerializeField]
        private string _id;

        [SerializeField]
        private EventCondition[] _conditions = Array.Empty<EventCondition>();

        [SerializeField]
        private EventStep[] _steps = Array.Empty<EventStep>();

        [SerializeField]
        private int _nextProgress;

        // 既定は「進行度で1回きり・終了で進行度を進める・入ったら自動で発火」。
        [SerializeField]
        private EventRepeat _repeat;

        [SerializeField]
        private bool _keepsProgress;

        [SerializeField]
        private EventActivation _activation;

        /// <summary>イベントの ID(events.json の id)。</summary>
        public string Id => _id;

        private string _seenKey;
        private string _seenKeyId;

        /// <summary>このイベントの完了を記録するフラグのキー。</summary>
        public string SeenKey
        {
            get
            {
                if (_seenKey == null || _seenKeyId != _id)
                {
                    _seenKeyId = _id;
                    _seenKey = ProgressFlags.Seen(_id);
                }
                return _seenKey;
            }
        }

        /// <summary>何をきっかけに発火するか。</summary>
        public EventActivation Activation => _activation;

        /// <summary>発火条件(すべて満たすと発火できる)。</summary>
        public IReadOnlyList<EventCondition> Conditions => _conditions;

        /// <summary>再生するステップを並び順に。</summary>
        public IReadOnlyList<EventStep> Steps => _steps;

        /// <summary>何回発火するか。</summary>
        public EventRepeat Repeat => _repeat;

        /// <summary>終了時に進行度を進めるか。進めないイベントは <see cref="NextProgress"/> を使わない。</summary>
        public bool AdvancesProgress => !_keepsProgress;

        /// <summary>終了時に進める進行度(<see cref="AdvancesProgress"/> のとき Importer が検証済み)。</summary>
        public int NextProgress => _nextProgress;

        /// <summary>
        /// 全条件を満たす(AND)と発火可。条件が空なら常に満たす。
        /// <see cref="EventRepeat.Once"/> のイベントは、見終えた印(<see cref="ProgressFlags.Seen"/>)があると満たさない。
        /// <paramref name="hasItem"/> は hasItem 条件用(itemKey→大事なもの所持か)。未指定なら
        /// hasItem 条件は不成立扱い(progress/flag だけのイベントは所持品が無くても判定できる)。
        /// </summary>
        public bool ConditionsMet(
            int progress,
            Func<string, string> getFlag,
            Func<string, bool> hasItem = null
        )
        {
            if (
                _repeat == EventRepeat.Once
                && !string.IsNullOrEmpty(getFlag?.Invoke(SeenKey))
            )
                return false;
            if (_conditions == null)
                return true;
            foreach (var condition in _conditions)
            {
                if (condition != null && !condition.IsMet(progress, getFlag, hasItem))
                    return false;
            }
            return true;
        }

        /// <summary>条件のみの構築用(テスト・Importer)。</summary>
        public static EventDefinition Create(string id, params EventCondition[] conditions)
        {
            var def = CreateInstance<EventDefinition>();
            def._id = id;
            def._conditions = conditions ?? Array.Empty<EventCondition>();
            return def;
        }

        /// <summary>
        /// ステップ・進行度まで含めた構築用(テスト・Importer)。
        /// <paramref name="advancesProgress"/> が false なら終了時に進行度を進めず、<paramref name="nextProgress"/> は使わない。
        /// </summary>
        public static EventDefinition Create(
            string id,
            EventCondition[] conditions,
            EventStep[] steps,
            int nextProgress,
            EventRepeat repeat = EventRepeat.Progress,
            bool advancesProgress = true,
            EventActivation activation = EventActivation.Auto
        )
        {
            var def = CreateInstance<EventDefinition>();
            def._id = id;
            def._conditions = conditions ?? Array.Empty<EventCondition>();
            def._steps = steps ?? Array.Empty<EventStep>();
            def._nextProgress = nextProgress;
            def._repeat = repeat;
            def._keepsProgress = !advancesProgress;
            def._activation = activation;
            return def;
        }
    }

    /// <summary>イベントを何がきっかけに発火するか。</summary>
    public enum EventActivation
    {
        /// <summary>トリガーに入ったら自動で。</summary>
        Auto,

        /// <summary>近づいてキー([E])を押したら。</summary>
        Interact,
    }

    /// <summary>イベントが何回発火するか。</summary>
    public enum EventRepeat
    {
        /// <summary>進行度で1回きり(終了で進行度が進み、条件を外れる)。</summary>
        Progress,

        /// <summary>1回だけ。見終えた印をセーブされるフラグに残し、二度と発火しない。進行度は任意。</summary>
        Once,

        /// <summary>条件を満たす限り何度でも。進行度は進めない。</summary>
        Always,
    }

    /// <summary>会話ステップの種類。種類によって <see cref="EventStep"/> の使うフィールドが変わる。</summary>
    public enum StepKind
    {
        /// <summary>台詞を1つ出す。</summary>
        Line,

        /// <summary>選択肢を出し、選んだ値をフラグに書く。</summary>
        Choice,

        /// <summary>アイテムを渡す。</summary>
        GiveItem,

        /// <summary>武器を渡す。</summary>
        GiveWeapon,

        /// <summary>戦闘を始め、終わるまで待つ。</summary>
        Battle,

        /// <summary>演出コマンドを実行する。</summary>
        Command,

        /// <summary>フラグの値か大事なものの所持で、飛び先のステップを選ぶ。</summary>
        Branch,

        /// <summary>指定したステップへ飛ぶ。</summary>
        Jump,

        /// <summary>フラグに値を書く。</summary>
        SetFlag,

        /// <summary>持ち物から1つ選んで使わせ、正解なら進む。やめる・間違えて終了ではイベントを打ち切る。</summary>
        UseItem,
    }

    /// <summary>useItem ステップの正解候補1つ(アイテムのキー + 必要な個数)。</summary>
    [Serializable]
    public sealed class UseItemCandidate
    {
        [SerializeField]
        private string _itemKey;

        [SerializeField]
        private int _count;

        /// <summary>正解候補を作る。</summary>
        /// <param name="itemKey">正解のアイテムのキー(ItemData.key)。</param>
        /// <param name="count">正解に必要な個数(1以上)。</param>
        public UseItemCandidate(string itemKey, int count)
        {
            _itemKey = itemKey;
            _count = count;
        }

        /// <summary>正解のアイテムのキー(ItemData.key)。</summary>
        public string ItemKey => _itemKey;

        /// <summary>正解に必要な個数(1以上)。</summary>
        public int Count => _count;
    }

    /// <summary>branch ステップの分岐先1つ(フラグの値 + その値のときの飛び先)。</summary>
    [Serializable]
    public sealed class EventBranchCase
    {
        [SerializeField]
        private string _value;

        [SerializeField]
        private int _target;

        /// <summary>この分岐先を選ぶフラグの値。</summary>
        public string Value => _value;

        /// <summary>飛び先のステップの位置。</summary>
        public int Target => _target;

        /// <summary>分岐先を作る。</summary>
        public EventBranchCase(string value, int target)
        {
            _value = value;
            _target = target;
        }
    }

    /// <summary>choice ステップの選択肢1つ(表示文 + 書き込む値)。</summary>
    [Serializable]
    public sealed class ChoiceOption
    {
        [SerializeField]
        private string _text;

        [SerializeField]
        private string _value;

        public ChoiceOption() { }

        public ChoiceOption(string text, string value)
        {
            _text = text;
            _value = value;
        }

        public string Text => _text;
        public string Value => _value;
    }

    /// <summary>
    /// 会話の1ステップ。kind に応じて使うフィールドが変わる(union 的)。
    /// ファクトリはテスト・Importer が構築に使う。
    /// </summary>
    [Serializable]
    public sealed class EventStep
    {
        [SerializeField]
        private StepKind _kind;

        [SerializeField]
        private string _speaker; // line

        [SerializeField]
        private string _portrait; // line

        [SerializeField]
        private string _text; // line

        [SerializeField]
        private string _flagKey; // choice / setFlag: 書き込むフラグ

        [SerializeField]
        private string _flagValue; // setFlag: 書き込む値(空文字ならフラグを空に戻す)

        [SerializeField]
        private ChoiceOption[] _options = Array.Empty<ChoiceOption>(); // choice

        [SerializeField]
        private string _itemKey; // giveItem

        [SerializeField]
        private string _weaponKey; // giveWeapon(剣/弓/鎌/ハンマー = sword/bow/scythe/hammer)

        [SerializeField]
        private string _encounterId; // battle: 呼ぶ BattleEncounter の名前(events.json の arena)

        [SerializeField]
        private string _message; // giveItem / giveWeapon: 入手演出に出す文。省略時は UI 側が既定文を作る

        [SerializeField]
        private string _command; // command: 演出コマンド名(window.hide 等)

        [SerializeField]
        private string _arg; // command: コマンド引数(wait の秒数など。不要なら空)

        [SerializeField]
        private EventBranchCase[] _cases = Array.Empty<EventBranchCase>();

        [SerializeField]
        private int _thenTarget;

        [SerializeField]
        private int _elseTarget;

        [SerializeField]
        private int _joinTarget;

        [SerializeField]
        private UseItemCandidate[] _accept = Array.Empty<UseItemCandidate>(); // useItem

        [SerializeField]
        private bool _consume; // useItem: 正解のとき消費するか

        [SerializeField]
        private string _prompt; // useItem: ピッカーの案内文(省略可)

        [SerializeField]
        private bool _endOnWrong; // useItem: 間違えたらイベントを打ち切るか(false なら選び直し)

        [SerializeField]
        private string _usedText; // useItem: 正解で使ったあとのセリフ(省略可)

        [SerializeField]
        private string _cancelText; // useItem: やめたときのセリフ(省略可)

        public static EventStep BranchFlag(string flag, EventBranchCase[] cases, int join) =>
            new()
            {
                _kind = StepKind.Branch,
                _flagKey = flag,
                _cases = cases,
                _joinTarget = join,
            };

        public static EventStep BranchItem(string key, int thenTarget, int elseTarget, int join) =>
            new()
            {
                _kind = StepKind.Branch,
                _itemKey = key,
                _thenTarget = thenTarget,
                _elseTarget = elseTarget,
                _joinTarget = join,
            };

        /// <summary>
        /// 持ち物から1つ選んで使わせるステップ。間違いのセリフは line と同じ speaker / portrait / text で持つ。
        /// </summary>
        public static EventStep UseItem(
            UseItemCandidate[] accept,
            bool consume,
            string wrongText,
            string speaker = null,
            string portrait = null,
            string prompt = null,
            bool endOnWrong = false,
            string usedText = null,
            string cancelText = null
        ) =>
            new()
            {
                _kind = StepKind.UseItem,
                _accept = accept ?? Array.Empty<UseItemCandidate>(),
                _consume = consume,
                _text = wrongText,
                _speaker = speaker,
                _portrait = portrait,
                _prompt = prompt,
                _endOnWrong = endOnWrong,
                _usedText = usedText,
                _cancelText = cancelText,
            };

        public static EventStep Jump(int target) =>
            new() { _kind = StepKind.Jump, _joinTarget = target };

        public int ResolveTarget(Func<string, string> getFlag, Func<string, bool> hasItem)
        {
            if (_kind == StepKind.Jump)
                return _joinTarget;
            if (!string.IsNullOrEmpty(_itemKey))
                return hasItem?.Invoke(_itemKey) == true ? _thenTarget : _elseTarget;
            string value = getFlag?.Invoke(_flagKey);
            foreach (var option in _cases ?? Array.Empty<EventBranchCase>())
                if (string.Equals(option.Value, value, StringComparison.Ordinal))
                    return option.Target;
            return _joinTarget;
        }

        public EventStep() { }

        public static EventStep Line(string speaker, string portrait, string text) =>
            new()
            {
                _kind = StepKind.Line,
                _speaker = speaker,
                _portrait = portrait,
                _text = text,
            };

        public static EventStep Choice(string flagKey, params ChoiceOption[] options) =>
            new()
            {
                _kind = StepKind.Choice,
                _flagKey = flagKey,
                _options = options ?? Array.Empty<ChoiceOption>(),
            };

        /// <summary>
        /// フラグを書くステップ。value が空文字ならフラグを空に戻す(「合成した」を書き直す、など)。
        /// </summary>
        public static EventStep SetFlag(string flagKey, string value) =>
            new()
            {
                _kind = StepKind.SetFlag,
                _flagKey = flagKey,
                _flagValue = value,
            };

        public static EventStep GiveItem(string itemKey, string message = null) =>
            new()
            {
                _kind = StepKind.GiveItem,
                _itemKey = itemKey,
                _message = message,
            };

        /// <summary>
        /// 武器を渡すステップ。weaponKey は剣/弓/鎌/ハンマー(sword/bow/scythe/hammer)のいずれか。
        /// 実体はプレイの状態の WeaponManager(IWeaponGiver)で入手処理する。
        /// </summary>
        public static EventStep GiveWeapon(string weaponKey, string message = null) =>
            new()
            {
                _kind = StepKind.GiveWeapon,
                _weaponKey = weaponKey,
                _message = message,
            };

        /// <summary>
        /// 戦闘ステップ。encounterId はボスシーンの BattleEncounter の名前。敵と戦闘エリアはそのシーン側に置く。
        /// </summary>
        public static EventStep Battle(string encounterId) =>
            new() { _kind = StepKind.Battle, _encounterId = encounterId };

        /// <summary>
        /// command ステップ1つ(window.hide / player.moveTo / wait など)。振り分けは EventPlayer が行う。
        /// </summary>
        public static EventStep Command(string command, string arg = null) =>
            new()
            {
                _kind = StepKind.Command,
                _command = command,
                _arg = arg,
            };

        public StepKind Kind => _kind;
        public string Speaker => _speaker;
        public string Portrait => _portrait;
        public string Text => _text;
        public string FlagKey => _flagKey;

        /// <summary>setFlag ステップが書く値。</summary>
        public string FlagValue => _flagValue;
        public IReadOnlyList<ChoiceOption> Options => _options;
        public string ItemKey => _itemKey;
        public string WeaponKey => _weaponKey;

        /// <summary>battle ステップが呼ぶ BattleEncounter の名前(ボスシーンの BattleEncounter の encounterId と同じ)。</summary>
        public string EncounterId => _encounterId;

        /// <summary>giveItem / giveWeapon の入手演出に出す文(省略可)。</summary>
        public string Message => _message;

        /// <summary>command ステップの演出コマンド名。</summary>
        public string CommandName => _command;

        /// <summary>command ステップの引数(不要なら null)。</summary>
        public string Arg => _arg;

        /// <summary>useItem ステップの正解候補(どれか1つを満たせば正解)。</summary>
        public IReadOnlyList<UseItemCandidate> Accept => _accept;

        /// <summary>useItem ステップで、正解のとき選んだ候補の個数を消費するか。</summary>
        public bool Consume => _consume;

        /// <summary>useItem ステップのピッカーの案内文(省略時は null / 空)。</summary>
        public string Prompt => _prompt;

        /// <summary>useItem ステップで、間違えたらイベントを打ち切るか(false なら選び直し)。</summary>
        public bool EndOnWrong => _endOnWrong;

        /// <summary>useItem: 正解で使ったあとに出すセリフ(省略可)。speaker / portrait は間違いのセリフと同じ。</summary>
        public string UsedText => _usedText;

        /// <summary>useItem: 「やめる」を選んだときに出すセリフ(省略可)。speaker / portrait は間違いのセリフと同じ。</summary>
        public string CancelText => _cancelText;
    }

    public enum ConditionType
    {
        Progress,
        Flag,
        HasItem,
    }

    /// <summary>
    /// イベント発火条件の1つ。progress(進行度が値にちょうど一致) / flag(指定キーが指定値) /
    /// hasItem(指定 itemKey の「大事なもの」を所持) のいずれか。
    /// ファクトリ(Progress / Flag / HasItem)はテストと Importer が構築に使う。
    /// </summary>
    [Serializable]
    public sealed class EventCondition
    {
        [SerializeField]
        private ConditionType _type;

        [SerializeField]
        private int _progressValue; // type == Progress(範囲でないとき): 進行度がこの値にちょうど一致で成立

        [SerializeField]
        private bool _isRange; // type == Progress: true なら _min 以上 _max 以下で成立(_progressValue は使わない)

        [SerializeField]
        private int _min = int.MinValue; // 範囲の下限(含む)。書かなければ下限なし

        [SerializeField]
        private int _max = int.MaxValue; // 範囲の上限(含む)。書かなければ上限なし

        [SerializeField]
        private string _flagKey; // type == Flag: 対象フラグのキー

        [SerializeField]
        private string _flagValue; // type == Flag: 一致すべき値

        [SerializeField]
        private string _itemKey; // type == HasItem: 所持を問う「大事なもの」の itemKey

        [SerializeField]
        private bool _negate; // true なら「満たさないとき」成立(not)

        public EventCondition() { } // Unity シリアライズ用

        public static EventCondition Progress(int value, bool not = false) =>
            new()
            {
                _type = ConditionType.Progress,
                _progressValue = value,
                _negate = not,
            };

        /// <summary>
        /// 進行度が <paramref name="min"/> 以上 <paramref name="max"/> 以下で成立する条件(events.json の <c>"min"</c> / <c>"max"</c>)。
        /// 片方を null にすると、その側は無制限(min だけなら「以上」、max だけなら「以下」)。
        /// </summary>
        public static EventCondition ProgressRange(int? min, int? max, bool not = false) =>
            new()
            {
                _type = ConditionType.Progress,
                _isRange = true,
                _min = min ?? int.MinValue,
                _max = max ?? int.MaxValue,
                _negate = not,
            };

        public static EventCondition Flag(string key, string value, bool not = false) =>
            new()
            {
                _type = ConditionType.Flag,
                _flagKey = key,
                _flagValue = value,
                _negate = not,
            };

        public static EventCondition HasItem(string itemKey, bool not = false) =>
            new()
            {
                _type = ConditionType.HasItem,
                _itemKey = itemKey,
                _negate = not,
            };

        public ConditionType Type => _type;

        /// <summary>progress 条件が「ちょうど一致」のときの進行度。範囲(<see cref="IsRange"/>)のときは使わない。</summary>
        public int ProgressValue => _progressValue;

        /// <summary>progress 条件が範囲(min / max)で書かれているか。false なら「ちょうど一致」。</summary>
        public bool IsRange => _isRange;

        /// <summary>範囲の下限(含む)。下限なしなら <see cref="int.MinValue"/>。</summary>
        public int Min => _min;

        /// <summary>範囲の上限(含む)。上限なしなら <see cref="int.MaxValue"/>。</summary>
        public int Max => _max;

        public string FlagKey => _flagKey;
        public string FlagValue => _flagValue;
        public string ItemKey => _itemKey;

        /// <summary>「満たさないとき」成立する条件か(events.json の <c>"not": true</c>)。</summary>
        public bool Negated => _negate;

        /// <summary>
        /// この条件を満たすか。進行度は == 比較なので AdvanceTo 後は一致せず、各イベントは1回だけ発火する。
        /// hasItem は <paramref name="hasItem"/> に委譲し、null なら不成立扱い。
        /// <see cref="Negated"/> なら、その判定結果を反転する(hasItem 未供給の「不成立」も反転して成立になる)。
        /// </summary>
        public bool IsMet(
            int progress,
            Func<string, string> getFlag,
            Func<string, bool> hasItem = null
        ) => Matches(progress, getFlag, hasItem) != _negate;

        private bool Matches(
            int progress,
            Func<string, string> getFlag,
            Func<string, bool> hasItem
        ) =>
            _type switch
            {
                ConditionType.Progress => _isRange
                    ? progress >= _min && progress <= _max
                    : progress == _progressValue,
                ConditionType.Flag => string.Equals(
                    getFlag?.Invoke(_flagKey),
                    _flagValue,
                    StringComparison.Ordinal
                ),
                ConditionType.HasItem => hasItem?.Invoke(_itemKey) ?? false,
                _ => false,
            };
    }
}
