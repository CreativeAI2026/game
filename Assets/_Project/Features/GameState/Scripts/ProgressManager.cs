using System;
using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>イベント再生が読み書きするフラグと進行度の保存先。</summary>
    public interface IEventProgress
    {
        string GetFlag(string key);
        void SetFlag(string key, string value);
        void AdvanceTo(int progress);
    }

    /// <summary>
    /// コードから読み書きするフラグのキー(events.json の flag 条件と同じ文字列)。
    /// ここに足したら、documents リポジトリの ScenarioReference.md の「コードが立てるフラグ」の表にも足す
    /// (シナリオを書く人は、その表でしかこのキーを知れない)。
    /// </summary>
    public static class ProgressFlags
    {
        /// <summary>調合を1回でも終えたら "1"(合成チュートリアルの判定用)。</summary>
        public const string Crafted = "crafted";

        /// <summary><see cref="Seen"/> のフラグが立っているときの値。</summary>
        public const string SeenValue = "1";

        /// <summary>
        /// repeat が once のイベントを見終えたら <see cref="SeenValue"/> になるフラグのキー(イベントごとに1つ)。
        /// EventPlayer が書くだけで、events.json の作者は書かない。
        /// </summary>
        public static string Seen(string eventId) => "seen." + eventId;

        /// <summary>
        /// 合成の素材が足りないと craft.checkMaterials が判定したとき "1"、足りているとき空になるフラグのキー(素材のキーごとに1つ)。
        /// events.json は、このフラグで branch して足りない素材だけ giveItem する。
        /// </summary>
        public static string NeedMaterial(string itemKey) => "need_" + itemKey;
    }

    /// <summary>
    /// メインストーリーの進行度(整数1つ)とフラグ(key→値)を保持する常駐 SSOT。
    /// 状態を持つだけで、イベントの中身は知らない。進行度・フラグを読ませ／書かせ、
    /// 変わったら通知する。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ProgressManager : MonoBehaviour, IEventProgress
    {
        public static ProgressManager Instance { get; private set; }

        /// <summary>セッション常駐の進行度を1つだけ生成する(既存ならそれを返す)。</summary>
        public static ProgressManager EnsureResident()
        {
            if (Instance != null)
                return Instance;
            return new GameObject(nameof(ProgressManager)).AddComponent<ProgressManager>();
        }

        /// <summary>メイン進行度。イベントの発火条件(EventAvailability)と分岐が読む。</summary>
        public int Progress { get; private set; }

        /// <summary>進行度かフラグが変わったときに通知(引数なし。購読側は読み直す)。</summary>
        public event Action Changed;

        private readonly Dictionary<string, string> _flags = new();

        /// <summary>保存用にフラグ全体を読む(スナップショット)。</summary>
        public IReadOnlyDictionary<string, string> Flags => _flags;

        /// <summary>
        /// ロード時に進行度・フラグをまとめて復元する。値の異同に関わらず Changed を通知する
        /// (購読側に読み直させる)。
        /// </summary>
        public void LoadState(int progress, IReadOnlyDictionary<string, string> flags)
        {
            _flags.Clear();
            if (flags != null)
            {
                foreach (var kv in flags)
                    if (!string.IsNullOrEmpty(kv.Key))
                        _flags[kv.Key] = kv.Value;
            }
            Progress = progress;
            Changed?.Invoke();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>choice で書いた分岐結果を読む。未設定キーは空文字を返す。</summary>
        public string GetFlag(string key) =>
            key != null && _flags.TryGetValue(key, out var value) ? value : string.Empty;

        /// <summary>choice ステップで進行側(EventPlayer)がフラグを書く。</summary>
        public void SetFlag(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                Debug.LogWarning("[ProgressManager] SetFlag ignored: key is null or empty.");
                return;
            }
            if (_flags.TryGetValue(key, out var current) && current == value)
                return;
            _flags[key] = value;
            // フラグ条件のイベントも EventTrigger に見直させるため、進行度と同じ通知に乗せる。
            Changed?.Invoke();
        }

        /// <summary>
        /// イベント終了時に進行側(EventPlayer)が進行度を進める。
        /// 値が変わったときだけ Changed を通知する。
        /// デバッグで巻き戻せるよう、後退は弾かない。
        /// </summary>
        public void AdvanceTo(int progress)
        {
            if (progress == Progress)
                return;
            Progress = progress;
            Changed?.Invoke();
        }
    }
}
