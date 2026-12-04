using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// フィールドに置かれた取得可能アイテム。プレイヤーが触れると在庫へ入れて自分を消す。拾えるのは移動中(Field)だけ。
    /// 装備品は拾った瞬間に付与ステータスをロールするので1個ずつ別スタックで持つ(食材・大事なものは数量ぶん積む)。
    /// 配置は ItemPickup Prefab を置いて Item と Count を選ぶだけ(識別子はエディタが自動で振る)。
    /// 拾ったことは <see cref="FieldItemManager"/> に記録されてセーブされ、拾い済みのものはフィールドに入ったとき出さない。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class FieldItemPickup : MonoBehaviour
    {
        [Tooltip(
            "拾えるアイテム(装備品 / 食材 / 大事なもの)。武器は在庫外なのでここには置けない。"
        )]
        [SerializeField]
        private ItemData _item;

        [Tooltip("拾える個数。装備品は1個ずつ別個体としてロールする。")]
        [SerializeField, Min(1)]
        private int _count = 1;

        [Tooltip("キラキラエフェクト(任意)。拾った瞬間に消す。")]
        [SerializeField]
        private GameObject _sparkle;

        [Tooltip(
            "拾い済みの記録に使う識別子。エディタが置いたとき・複製したときに自動で振るので手入力は不要。"
        )]
        [SerializeField]
        private string _pickupId;

        [SerializeField]
        private string _playerTag = "Player";

        [Tooltip("OFF にすると拾っても GameObject を残す(再配置・演出を配置側で管理したいとき)。")]
        [SerializeField]
        private bool _destroyOnPickup = true;

        private bool _picked;

        /// <summary>すでに拾われたか(二重取得防止)。</summary>
        public bool IsPicked => _picked;

        /// <summary>拾えるアイテム。配置ツール・テストからの確認用。</summary>
        public ItemData Item => _item;

        /// <summary>拾い済みの記録に使う識別子(エディタが自動で振る)。</summary>
        public string PickupId => _pickupId;

        private void Awake() => HideIfAlreadyPicked();

        /// <summary>前に拾い済み(セーブから復元された記録を含む)なら出さない。在庫は触らず記録だけを見る。</summary>
        public void HideIfAlreadyPicked()
        {
            var fieldItems = SessionState.Current?.PickedItems;
            if (fieldItems == null || !fieldItems.IsPicked(_pickupId))
                return;

            if (Application.isPlaying)
                Destroy(gameObject);
            else
                gameObject.SetActive(false); // EditMode(テスト)では Destroy を呼べない
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || !other.CompareTag(_playerTag))
                return;
            TryPickup();
        }

        /// <summary>
        /// 在庫へ入れて自分を片付ける。拾えたら true。
        /// 拾えない条件(既に拾われた / 未設定 / 戦闘中 / 会話イベント中 / 在庫・拾い済みの記録先が無い)では
        /// <b>何も消費・変更しない</b>。
        /// </summary>
        public bool TryPickup()
        {
            if (_picked)
                return false;

            if (_item == null)
            {
                Debug.LogWarning(
                    $"[FieldItemPickup] '{name}': Item が未設定のため拾得をスキップしました。"
                );
                return false;
            }

            // 探索中でメニューも開いていないときだけ。マネージャ未生成(開発シーン直 Play)は許可する。
            if (!GameModeManager.PlayerCanAct)
                return false;

            var inventory = SessionState.Current?.Inventory;
            if (inventory == null)
            {
                Debug.LogWarning(
                    $"[FieldItemPickup] '{name}': InventoryManager が無いため拾得をスキップしました。"
                );
                return false;
            }

            var fieldItems = SessionState.Current?.PickedItems;
            if (fieldItems == null)
            {
                Debug.LogWarning(
                    $"[FieldItemPickup] '{name}': FieldItemManager が無く拾い済みを記録できないため拾得をスキップしました。"
                );
                return false;
            }

            // 装備品は拾った瞬間にロールし、1個ずつ別スタックになる。
            inventory.AddAcquired(_item, _count);
            GameSounds.Play(s => s.ItemGet, this);

            _picked = true;
            fieldItems.MarkPicked(_pickupId);
            if (_sparkle != null)
                _sparkle.SetActive(false);

            if (!_destroyOnPickup)
                return true;

            if (Application.isPlaying)
                Destroy(gameObject);
            else
                gameObject.SetActive(false); // EditMode(テスト)では Destroy を呼べない
            return true;
        }
    }
}
