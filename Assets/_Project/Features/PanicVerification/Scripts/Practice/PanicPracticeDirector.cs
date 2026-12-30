using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.InputSystem;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 焦り度の検証で、最初の戦闘の前に行う操作の練習を進める。課題を1つずつ出し、実際に操作できたら次へ進む。
    /// 操作が分からずに迷った動きは焦りの動きと見分けられないため、戦う前に一通り体験してもらう。
    /// 練習のシーンには記録の部品（PanicSessionLogger）を置かず、練習の操作は記録に混ぜない。
    /// </summary>
    public sealed class PanicPracticeDirector : MonoBehaviour
    {
        // 歩く・走るの課題で、その操作を続ける合計の時間（秒）
        private const float MoveSeconds = 1.5f;

        // 「できました」を出しておく時間（秒）
        private const float DoneSeconds = 1f;

        // これより HP の割合が下がったら満タンに戻す（練習中に倒れないように。弾1発では0にならない値）
        private const float RefillHpRatio = 0.5f;

        // 回復の課題を始める時の HP の割合。回復したことが見て分かるように減らしておく
        private const float HpRatioForHealing = 0.5f;

        [SerializeField]
        private PanicPracticeTarget _target;

        [SerializeField]
        private PanicPracticeBarrier _barrier;

        [Tooltip("防御・パリィで、この数だけ弾を受けてもできなければ先へ進める")]
        [SerializeField, Min(1)]
        private int _maxShotsPerStep = 5;

        private PanicPracticePanel _panel;
        private PlayerStatus _playerStatus;
        private PlayerInputHandler _input;
        private PlayerWeapons _weapons;
        private int _weaponSwitchCount;
        private int _foodUseCount;
        private int _shotsAtStepBegin;

        private IEnumerator Start()
        {
            Assert.IsNotNull(_target, $"{name}: 的（_target）が未設定です");
            Assert.IsNotNull(_barrier, $"{name}: バリア（_barrier）が未設定です");
            PlayerController player = PlayerRegistry.Current;
            Assert.IsNotNull(player, $"{name}: シーンにプレイヤーがいません");

            _playerStatus = player.GetComponent<PlayerStatus>();
            _input = player.GetComponent<PlayerInputHandler>();
            _weapons = player.GetComponent<PlayerWeapons>();
            _playerStatus.Damaged += OnPlayerDamaged;
            _input.QuickFoodPressed += OnQuickFoodPressed;
            _weapons.WeaponSwitchedByInput += OnWeaponSwitched;

            // 装備を変えて強さがばらつかないよう、戦闘中と同じくメニューを開けない状態にする
            SessionState.Current.GameMode.SetPursued(true);

            _panel = new PanicPracticePanel(transform);
            List<PanicPracticeStep> steps = BuildSteps(player);
            for (int i = 0; i < steps.Count; i++)
            {
                string header = $"操作の練習  {i + 1} / {steps.Count}";
                _panel.Show(header, steps[i].Instruction);
                steps[i].Begin();
                while (!steps[i].Tick(Time.deltaTime))
                    yield return null;

                _panel.Show(header, "できました");
                yield return new WaitForSeconds(DoneSeconds);
            }

            _panel.Show("操作の練習は終わりです", "Enter を押すと、戦いが始まります");
            while (!WasEnterPressed())
                yield return null;

            if (PanicVerificationFlow.IsRunning)
                PanicVerificationFlow.FinishPractice();
            else
                _panel.Show(
                    "操作の練習は終わりです",
                    "（検証用ビルドではここで最初の戦闘へ進みます）"
                );
        }

        private void OnDestroy()
        {
            if (_playerStatus == null)
                return;
            _playerStatus.Damaged -= OnPlayerDamaged;
            _input.QuickFoodPressed -= OnQuickFoodPressed;
            _weapons.WeaponSwitchedByInput -= OnWeaponSwitched;
            SessionState.Current?.GameMode.SetPursued(false);
        }

        private List<PanicPracticeStep> BuildSteps(PlayerController player)
        {
            var sword = player.GetComponentInChildren<SwordController>(true);
            return new List<PanicPracticeStep>
            {
                new PanicPracticeHoldStep(
                    "W A S D で歩く",
                    MoveSeconds,
                    () => _input.move != Vector2.zero
                ),
                new PanicPracticeHoldStep(
                    "Shift を押しながら動いて走る",
                    MoveSeconds,
                    () => _input.sprint && _input.move != Vector2.zero
                ),
                new PanicPracticeCountStep(
                    "Q か E で武器を切り替える",
                    2,
                    () => _weaponSwitchCount
                ),
                new PanicPracticeCountStep(
                    "奥の的に近づいて、左クリックで3回攻撃を当てる\n（弓以外の武器）",
                    3,
                    () => _target.HitCountOf(PlayerAttackKind.Melee)
                ),
                SkillStep(
                    "弓：右クリック長押しで構えて、左クリックで的に当てる",
                    PlayerAttackKind.Arrow
                ),
                SkillStep("鎌：右クリックで投げて、的に当てる", PlayerAttackKind.Thrown),
                SkillStep("ハンマー：右クリックで跳んで、的に叩きつける", PlayerAttackKind.Slam),
                new PanicPracticeCountStep(
                    "剣に持ち替えて、右クリック長押しで弾を防ぐ\n（剣を持つと弾が飛んできます）",
                    1,
                    () => sword.BlockedAttackCount,
                    onBegin: () =>
                    {
                        _barrier.Raise(player.gameObject);
                        BeginCountingShots();
                    },
                    canMoveOn: HasUsedUpShots
                ),
                new PanicPracticeCountStep(
                    "剣：弾が当たる直前に右クリックを押して、弾き返す",
                    1,
                    () => _barrier.ParryCount,
                    onBegin: BeginCountingShots,
                    // 前の課題で弾き返していれば、バリアはもう割れている
                    canMoveOn: () => !_barrier.IsActive || HasUsedUpShots()
                ),
                new PanicPracticeCountStep(
                    "1・2・3 のどれかを押して、食べ物で回復する",
                    1,
                    () => _foodUseCount,
                    onBegin: () =>
                    {
                        _barrier.Cancel();
                        _playerStatus.RestoreHp(_playerStatus.CurrentMaxHp * HpRatioForHealing);
                    }
                ),
            };
        }

        private PanicPracticeStep SkillStep(string instruction, PlayerAttackKind kind) =>
            new PanicPracticeCountStep(instruction, 1, () => _target.HitCountOf(kind));

        private void BeginCountingShots() => _shotsAtStepBegin = _barrier.FinishedShotCount;

        private bool HasUsedUpShots() =>
            _barrier.FinishedShotCount - _shotsAtStepBegin >= _maxShotsPerStep;

        private void OnWeaponSwitched(int direction) => _weaponSwitchCount++;

        private void OnQuickFoodPressed(int slot) => _foodUseCount++;

        private void OnPlayerDamaged(bool isDamageOverTime)
        {
            if (_playerStatus.CurrentHp < _playerStatus.CurrentMaxHp * RefillHpRatio)
                _playerStatus.Heal(_playerStatus.CurrentMaxHp);
        }

        private static bool WasEnterPressed()
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.enterKey.wasPressedThisFrame;
        }
    }
}
