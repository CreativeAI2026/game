using CreativeAI.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 一覧で選んだアイテムの詳細欄。右下に、そのアイテムにできる操作(登録・入れるなど)のボタンを1つ出す。
    /// </summary>
    public sealed class ItemActionDetailView : MonoBehaviour
    {
        [Header("アイテム")]
        [SerializeField]
        private GameObject _iconArea;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _emptyHint; // 何も選んでいないときだけ出す案内

        [SerializeField]
        private TMP_Text _count;

        [SerializeField]
        private Button _actionButton;

        [SerializeField]
        private TMP_Text _actionLabel;

        [Header("パラメータ")]
        [SerializeField]
        private GameObject _parameterRow;

        [SerializeField]
        private GameObject _quickParameterPattern;

        [SerializeField]
        private TMP_Text _quickParameterLabel;

        [SerializeField]
        private TMP_Text _quickParameterValue;

        [SerializeField]
        private GameObject _equipmentParameterPattern;

        [SerializeField]
        private TMP_Text _attackValue;

        [SerializeField]
        private TMP_Text _defenseValue;

        [SerializeField]
        private TMP_Text _maxHpValue;

        [SerializeField]
        private TMP_Text _criticalRateValue;

        [SerializeField]
        private TMP_Text _criticalDamageValue;

        [Header("文字送り")]
        [SerializeField, Min(0f)]
        private float _textStartDelay = 0.05f;

        [SerializeField, Min(0.001f)]
        private float _characterInterval = 0.035f;

        [SerializeField, Min(0f)]
        private float _sectionDelay = 0.06f; // 名前の次に案内を出すまでの遅れ

        private TextTypewriter _typewriter;

        private TextTypewriter Typewriter => _typewriter ??= new TextTypewriter(this);

        /// <summary>詳細欄のボタンが押されたときの処理を足す。</summary>
        public void AddActionListener(UnityAction action) =>
            _actionButton.onClick.AddListener(action);

        /// <summary>詳細欄のボタンが押されたときの処理を外す。</summary>
        public void RemoveActionListener(UnityAction action) =>
            _actionButton.onClick.RemoveListener(action);

        /// <summary>アイテムの詳細と、actionLabel と書いたボタンを出す。stack は中身があるものを渡す。</summary>
        public void Show(ItemStack stack, string actionLabel)
        {
            ItemData item = stack.Data;
            _iconArea.SetActive(true);

            _icon.sprite = item.icon;
            _icon.color = item.icon != null ? Color.white : Color.clear;
            _icon.preserveAspect = true;

            PlayText(_name, item.itemName, 0);
            _emptyHint.gameObject.SetActive(false);
            // 重ねて持てない物(装備)は必ず1個なので出さない
            _count.gameObject.SetActive(item.MaxStack > 1);
            _count.SetText("x{0}", stack.Count);

            RefreshParameters(stack);
            _actionLabel.text = actionLabel;
        }

        /// <summary>何も選んでいないときの案内を出す。</summary>
        public void ShowEmpty(bool replayText = false)
        {
            _iconArea.SetActive(false);
            _icon.sprite = null;
            _icon.color = Color.clear;

            PlayText(_name, "アイテムを選択", 0, replayText);
            _emptyHint.gameObject.SetActive(true);
            PlayText(_emptyHint, "一覧からアイテムを選んでください。", 1, replayText);
            _count.gameObject.SetActive(false);

            RefreshParameters(null);
        }

        /// <summary>文字送りの途中なら、最後まで出しきる。</summary>
        public void CompleteText() => Typewriter.CompleteAll();

        private void RefreshParameters(ItemStack stack)
        {
            ItemData item = stack?.Data;
            bool showsQuick = item is FoodData;
            bool showsEquipment = item != null && item.category == ItemCategory.Equipment;
            _parameterRow.SetActive(showsQuick || showsEquipment);
            _quickParameterPattern.SetActive(showsQuick);
            _equipmentParameterPattern.SetActive(showsEquipment);

            if (item is FoodData food)
            {
                _quickParameterLabel.text = "回復量";
                SetParameterValue(_quickParameterValue, food.HealFraction * 100f);
            }
            else if (showsEquipment)
            {
                EquipmentBonus bonus = ItemStatTextFormatter.BonusOf(stack);

                SetEquipmentValue(_attackValue, bonus.attackPct);
                SetEquipmentValue(_defenseValue, bonus.defensePct);
                SetEquipmentValue(_maxHpValue, bonus.maxHpPct);
                SetEquipmentValue(_criticalRateValue, bonus.criticalChance);
                SetEquipmentValue(_criticalDamageValue, bonus.criticalDamage);
            }
        }

        private static void SetParameterValue(TMP_Text text, float value)
        {
            text.text = ItemStatTextFormatter.SignedPercent(value);
        }

        // 装備の能力1つ分。値の文字の親が、その能力の枠。上がらない(0%)能力は枠ごと隠す。
        private static void SetEquipmentValue(TMP_Text text, float value)
        {
            SetParameterValue(text, value);
            text.transform.parent.gameObject.SetActive(value != 0f);
        }

        private void PlayText(TMP_Text text, string value, int sectionIndex, bool replay = false)
        {
            string content = value ?? string.Empty;
            if (!replay && text.text == content)
                return;

            Typewriter.Play(
                text,
                content,
                _textStartDelay + _sectionDelay * sectionIndex,
                _characterInterval
            );
        }
    }
}
