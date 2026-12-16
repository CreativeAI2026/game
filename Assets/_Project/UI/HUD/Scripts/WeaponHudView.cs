using System.Collections.Generic;
using System.Threading;
using CreativeAI.Gameplay;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

namespace CreativeAI.UI
{
    /// <summary>
    /// 武器切替UI。入手ずみの武器1本につき1枚のパネルを楕円上に並べ、選択中の武器を上に置く。
    /// 配置は通知のたびに入手ずみ武器と選択中から計算し直す(1枠ずつ回すと表示と実際がずれる)。
    /// </summary>
    public sealed class WeaponHudView : MonoBehaviour
    {
        [Header("パネル")]
        [Tooltip(
            "武器1本分のパネルの雛形。武器の数だけ複製して使う(雛形自体は非表示になる)。"
                + "背景の Image をこのオブジェクトに持ち、子にアイコン用の Image を持つこと"
        )]
        [SerializeField]
        private RectTransform _panelTemplate;

        [Tooltip("雛形の中の、武器アイコンを表示する Image(雛形の子孫)")]
        [SerializeField]
        private Image _templateIcon;

        [SerializeField]
        private float _rotateDuration = 0.3f;

        [SerializeField]
        [Tooltip("左右方向の楕円半径（px）。")]
        private float _radiusX = 150f;

        [SerializeField]
        [Tooltip("上下方向の楕円半径（px）。_switchHint は Y=_radiusY に配置すること。")]
        private float _radiusY = 100f;

        [Header("選択中以外のパネルの見え方")]
        [Tooltip("選択中以外のパネルの背景の色(選択中は白)")]
        [SerializeField]
        private Color _unselectedBackground = new Color(0.5f, 0.5f, 0.5f, 1f);

        [Tooltip(
            "選択中以外のパネルのアイコンに掛ける色。RGB を下げると暗く、A を下げると薄くなる。"
        )]
        [SerializeField]
        private Color _unselectedIconTint = new Color(0.6f, 0.6f, 0.6f, 1f);

        [Header("所持本数で出し入れする自分の CanvasGroup(0本=非表示)")]
        [SerializeField]
        private CanvasGroup _group;

        [SerializeField]
        [Tooltip(
            "Q/E・矢印をまとめた親オブジェクト。入手ずみが2本以上のとき表示、1本以下は非表示。常に最前面。"
                + "パネルの雛形と同じ親の下に置くこと"
        )]
        private GameObject _switchHint;

        private sealed class WeaponPanel
        {
            public WeaponData weapon;
            public RectTransform rect;
            public Image background;
            public Image icon;

            // 楕円上の現在の角度(ラジアン)。上(選択位置)が π/2
            public float angle;

            // 前回表示されていたか(新しく入手した武器は動かさずにその場へ出す)
            public bool wasShown;
        }

        private readonly List<WeaponPanel> _panels = new();
        private readonly List<WeaponPanel> _depthOrderBuffer = new(); // 毎フレームの確保を避ける

        // 並べ直しのたびに増やし、古いアニメーションを止めるための番号
        private int _layoutVersion;

        private WeaponManager _weaponManager;
        private GameModeManager _gameMode;

        private void Start()
        {
            Assert.IsNotNull(_panelTemplate, $"{name}: パネルの雛形(_panelTemplate)が未設定です");
            Assert.IsNotNull(
                _templateIcon,
                $"{name}: 雛形のアイコン Image(_templateIcon)が未設定です"
            );
            Assert.IsTrue(
                _templateIcon.transform != _panelTemplate
                    && _templateIcon.transform.IsChildOf(_panelTemplate),
                $"{name}: _templateIcon は雛形(_panelTemplate)の子孫(雛形自身以外)にしてください"
            );
            _panelTemplate.gameObject.SetActive(false);

            BuildPanels();
        }

        private void OnEnable()
        {
            _weaponManager = SessionState.Current?.Weapons;
            if (_weaponManager != null) // セッション開始前は null
            {
                _weaponManager.SelectionChanged += HandleWeaponSwitched;
                _weaponManager.OwnedChanged += HandleOwnedChanged;
            }
            // 会話中は隠す。会話の battle ステップ中は出す
            _gameMode = SessionState.Current?.GameMode;
            if (_gameMode != null)
                _gameMode.Changed += ApplyVisibility;
            // Start より先に来ても効くよう、購読と同時に現状を反映する
            ApplyVisibility();
        }

        private void OnDisable()
        {
            if (_weaponManager != null)
            {
                _weaponManager.SelectionChanged -= HandleWeaponSwitched;
                _weaponManager.OwnedChanged -= HandleOwnedChanged;
            }
            _weaponManager = null;
            if (_gameMode != null)
                _gameMode.Changed -= ApplyVisibility;
            _gameMode = null;
        }

        private void HandleOwnedChanged()
        {
            ApplyVisibility();
            Layout(animate: false, clockwise: true);
        }

        // true: 前の武器(Q) = 時計回り
        private void HandleWeaponSwitched(bool isLeftRotation)
        {
            Layout(animate: true, clockwise: isLeftRotation);
        }

        // SetActive で止めると購読が切れて戻れないので、CanvasGroup で隠す
        private void ApplyVisibility()
        {
            _group.SetShown(
                _weaponManager != null
                    && _weaponManager.Owned.Count > 0
                    && GameModeManager.Current != GameMode.Dialogue
            );
        }

        // 武器1本につき1枚、雛形からパネルを作る。Start で1回だけ呼ぶ
        private void BuildPanels()
        {
            var catalog = WeaponCatalog.Instance;
            if (_weaponManager == null || catalog == null)
                return;

            string iconPath = RelativePath(_templateIcon.transform, _panelTemplate);
            foreach (WeaponData weapon in catalog.Weapons)
            {
                if (weapon == null)
                    continue;
                RectTransform rect = Instantiate(_panelTemplate, _panelTemplate.parent);
                rect.name = $"Panel_{weapon.key}";

                Image icon = rect.Find(iconPath).GetComponent<Image>();
                Sprite sprite = weapon.icon;
                icon.sprite = sprite;
                icon.enabled = sprite != null; // アイコン未設定の武器は空のパネルにする

                _panels.Add(
                    new WeaponPanel
                    {
                        weapon = weapon,
                        rect = rect,
                        background = rect.GetComponent<Image>(),
                        icon = icon,
                    }
                );
            }

            ApplyVisibility();
            Layout(animate: false, clockwise: true);
        }

        // clockwise: true で時計回り(Q = 前の武器。左隣が上へ来る)
        private void Layout(bool animate, bool clockwise)
        {
            if (_panels.Count == 0 || _weaponManager == null)
                return;

            int count = _weaponManager.Owned.Count;
            int selectedPosition = Mathf.Max(0, _weaponManager.PositionOf(_weaponManager.Selected));

            _switchHint.SetActive(count >= 2);

            var startAngles = new float[_panels.Count];
            var endAngles = new float[_panels.Count];

            for (int i = 0; i < _panels.Count; i++)
            {
                var panel = _panels[i];
                int position = _weaponManager.PositionOf(panel.weapon);
                bool shown = position >= 0;
                panel.rect.gameObject.SetActive(shown);
                if (!shown)
                {
                    panel.wasShown = false;
                    continue;
                }

                // 選択中の武器が slot 0(上)。入手ずみの並び(切り替え順)に、上から時計回りに並べる
                int slot = (position - selectedPosition + count) % count;
                float target = SlotAngle(slot, count);

                float start = panel.wasShown ? panel.angle : target;
                startAngles[i] = start;
                endAngles[i] = UnwrapToward(start, target, clockwise);
                panel.wasShown = true;

                if (panel.background != null)
                    panel.background.color = slot == 0 ? Color.white : _unselectedBackground;
                panel.icon.color =
                    slot == 0 ? _templateIcon.color : _templateIcon.color * _unselectedIconTint;
            }

            _layoutVersion++;
            if (animate)
            {
                AnimatePanels(startAngles, endAngles, _layoutVersion, destroyCancellationToken)
                    .Forget();
            }
            else
            {
                SetAngles(endAngles);
            }
        }

        private async UniTaskVoid AnimatePanels(
            float[] startAngles,
            float[] endAngles,
            int version,
            CancellationToken token
        )
        {
            float elapsed = 0f;
            while (elapsed < _rotateDuration)
            {
                // 途中で次の並べ直しが始まったら、この動きは捨てる(新しい動きが現在位置から引き継ぐ)
                if (version != _layoutVersion)
                    return;

                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _rotateDuration);
                float smoothT = t * t * (3f - 2f * t);

                for (int i = 0; i < _panels.Count; i++)
                {
                    if (_panels[i].wasShown)
                        SetAngle(_panels[i], Mathf.Lerp(startAngles[i], endAngles[i], smoothT));
                }
                ApplyDepthOrder();

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            if (version != _layoutVersion)
                return;
            SetAngles(endAngles);
        }

        // angles は _panels と同じ並び
        private void SetAngles(float[] angles)
        {
            for (int i = 0; i < _panels.Count; i++)
            {
                if (_panels[i].wasShown)
                    SetAngle(_panels[i], angles[i]);
            }
            ApplyDepthOrder();
        }

        private void SetAngle(WeaponPanel panel, float angle)
        {
            panel.angle = angle;
            panel.rect.anchoredPosition = new Vector2(
                _radiusX * Mathf.Cos(angle),
                _radiusY * Mathf.Sin(angle)
            );
        }

        // slot 0 = 上(π/2)、そこから時計回りに等間隔
        private static float SlotAngle(int slot, int count) =>
            Mathf.PI * 0.5f - slot * (2f * Mathf.PI / count);

        // start から target へ、指定の向きに 1 周未満で回る角度。時計回り = 角度が減る向き
        private static float UnwrapToward(float start, float target, bool clockwise)
        {
            const float fullTurn = 2f * Mathf.PI;
            float delta = Mathf.Repeat(target - start, fullTurn); // 反時計回りに進む量 [0, 2π)
            if (delta < 0.0001f)
                return start; // 位置が変わらない
            return clockwise ? start - (fullTurn - delta) : start + delta;
        }

        // 楕円の上にあるほど手前、選択中と _switchHint は最前面。回転中も毎フレーム呼んで重なりを入れ替える
        private void ApplyDepthOrder()
        {
            WeaponData selected = _weaponManager.Selected;
            WeaponPanel selectedPanel = null;
            _depthOrderBuffer.Clear();
            foreach (var panel in _panels)
            {
                if (!panel.wasShown)
                    continue;
                if (panel.weapon == selected)
                    selectedPanel = panel;
                else
                    _depthOrderBuffer.Add(panel);
            }

            _depthOrderBuffer.Sort((a, b) => Mathf.Sin(a.angle).CompareTo(Mathf.Sin(b.angle)));
            foreach (var panel in _depthOrderBuffer)
                panel.rect.SetAsLastSibling();

            if (selectedPanel != null)
                selectedPanel.rect.SetAsLastSibling();

            _switchHint.transform.SetAsLastSibling();
        }

        // Transform.Find 用の相対パス
        private static string RelativePath(Transform target, Transform root)
        {
            string path = target.name;
            for (Transform t = target.parent; t != root; t = t.parent)
                path = t.name + "/" + path;
            return path;
        }
    }
}
