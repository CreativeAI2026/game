using System.Collections.Generic;
using System.Linq;
using CreativeAI.EditorTools;
using CreativeAI.Gameplay;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// events.json の取り込み検証(書式チェック・キー照合・EventDefinition への変換)。
    /// ファイル IO・AssetDatabase を伴わない純粋パーサ部分(EventImporter.Parse)だけを検証する。
    /// </summary>
    public class EventImporterTests
    {
        [Test]
        public void Parse_DocExample_StationAwakening_BuildsDefinitionWithSteps()
        {
            // 例(station_awakening)がそのまま取り込めることを担保する。
            // 地の文(portrait 省略) / ？？？ + obscure・reveal / 演出タグ / battle / giveWeapon + message /
            // choice まで一通り含む。battle は敵を書かず arena(ボスシーンの BattleEncounter の名前)だけを書く。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""station_awakening"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""text"": ""雨音の向こうで、古いレコードが途切れ途切れに鳴っている。"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_surprised"", ""text"": ""……知らない天井だ。"" },
                        { ""kind"": ""command"", ""command"": ""portrait.right.obscure"" },
                        { ""kind"": ""line"", ""speaker"": ""？？？"", ""portrait"": ""sumire_fear"",
                          ""text"": ""<whisper>あの……倒れていたあなたを運んだのは、その子です。</whisper>"" },
                        { ""kind"": ""command"", ""command"": ""portrait.right.reveal"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""command"", ""command"": ""portrait.left.hide"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_surprised"",
                          ""text"": ""<wait=0.25><shake><shout>蓄音機までしゃべるのか……。</shout></shake>"" },
                        { ""kind"": ""giveWeapon"", ""weaponKey"": ""scythe"", ""message"": ""錆びた鎌を手に入れた。"" },
                        { ""kind"": ""choice"", ""flag"": ""girl_choice"", ""options"": [
                            { ""text"": ""一緒に行く"", ""value"": ""together"" },
                            { ""text"": ""ひとりで行く"", ""value"": ""alone"" }
                        ]},
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""…そうか。"" }
                    ],
                    ""nextProgress"": 6
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(1, report.Events.Count);

            var def = report.Events[0];
            Assert.AreEqual("station_awakening", def.Id);
            Assert.AreEqual(11, def.Steps.Count);
            // 地の文は portrait 空のまま通る(実行時にナレーション表示になる)。
            Assert.IsTrue(string.IsNullOrEmpty(def.Steps[0].Portrait));
            Assert.AreEqual("portrait.right.obscure", def.Steps[2].CommandName);
            Assert.AreEqual(StepKind.Battle, def.Steps[5].Kind);
            Assert.AreEqual("boss_arena", def.Steps[5].EncounterId);
            Assert.AreEqual("錆びた鎌を手に入れた。", def.Steps[8].Message);
            Assert.AreEqual("girl_choice", def.Steps[9].FlagKey);
            Assert.AreEqual(2, def.Steps[9].Options.Count);
            Assert.AreEqual(6, def.NextProgress);
        }

        [Test]
        public void Parse_DocExample_RobotSupply_SceneTransitionCommands()
        {
            // 同じく doc の例(robot_supply)。battle が無いイベントは command で始まってよい。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""robot_supply"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 7 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""window.hide"" },
                        { ""kind"": ""command"", ""command"": ""wait"", ""arg"": ""0.45"" },
                        { ""kind"": ""line"", ""text"": ""少女と蓄音機が、旅支度を運んできた。"" },
                        { ""kind"": ""giveItem"", ""itemKey"": ""apple"", ""message"": ""傷のあるりんごを手に入れた。"" },
                        { ""kind"": ""giveItem"", ""itemKey"": ""umbrella"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_smile"", ""text"": ""助かるよ。"" }
                    ],
                    ""nextProgress"": 8
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var steps = report.Events[0].Steps;
            Assert.AreEqual("0.45", steps[1].Arg);
            // message 省略時は null のまま渡り、既定文の組み立ては UI 側が行う。
            Assert.IsNull(steps[5].Message);
        }

        [Test]
        public void Parse_GiveWeapon_ValidKey_BuildsStep()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""girl_gift"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""speaker"": ""少女"", ""portrait"": ""sumire_resolve"", ""text"": ""身を守って。"" },
                        { ""kind"": ""giveWeapon"", ""weaponKey"": ""scythe"" },
                        { ""kind"": ""line"", ""speaker"": ""主人公"", ""portrait"": ""aoi_normal"", ""text"": ""ありがとう。"" }
                    ],
                    ""nextProgress"": 6
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var def = report.Events[0];
            Assert.AreEqual(StepKind.GiveWeapon, def.Steps[1].Kind);
            Assert.AreEqual("scythe", def.Steps[1].WeaponKey);
        }

        [Test]
        public void Parse_GiveWeapon_InvalidKey_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_weapon"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""speaker"": ""x"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""giveWeapon"", ""weaponKey"": ""axe"" },
                        { ""kind"": ""line"", ""speaker"": ""x"", ""portrait"": ""aoi_normal"", ""text"": ""b"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("axe")));
        }

        [Test]
        public void Parse_GiveWeapon_MissingKey_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""no_weapon_key"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""speaker"": ""x"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""giveWeapon"" },
                        { ""kind"": ""line"", ""speaker"": ""x"", ""portrait"": ""aoi_normal"", ""text"": ""b"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("weaponKey")));
        }

        [Test]
        public void Parse_SetFlag_BuildsStep()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""reset_flag"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""setFlag"", ""flag"": ""crafted"", ""value"": """" },
                        { ""kind"": ""line"", ""text"": ""a"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var step = report.Events[0].Steps[0];
            Assert.AreEqual(StepKind.SetFlag, step.Kind);
            Assert.AreEqual("crafted", step.FlagKey);
            Assert.AreEqual(string.Empty, step.FlagValue);
        }

        [Test]
        public void Parse_SetFlag_MissingFlagOrValue_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_set_flag"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""setFlag"", ""value"": ""1"" },
                        { ""kind"": ""setFlag"", ""flag"": ""crafted"" },
                        { ""kind"": ""line"", ""text"": ""a"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(2, report.Diagnostics.Count(d => d.Message.Contains("setFlag")));
        }

        [Test]
        public void Parse_OmittedNextProgress_IsError()
        {
            // nextProgress は必須(省略はエラー)。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""girl_reunion"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 8 } ],
                    ""steps"": [ { ""kind"": ""line"", ""speaker"": ""少女"", ""portrait"": ""sumire_smile"", ""text"": ""来られたね。"" } ]
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("nextProgress")));
        }

        [Test]
        public void Parse_NextProgressNotGreaterThanProgress_IsError()
        {
            // nextProgress は progress の value より大きくなければならない(== 発火 → 進めて二度と一致しない)。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""no_advance"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" } ],
                    ""nextProgress"": 5
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("nextProgress")));
        }

        private const string RepeatSteps =
            @"""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" } ]";

        [Test]
        public void Parse_RepeatAlways_NoProgressNoNextProgress_IsOk()
        {
            // 章を問わず何度でも調べられる。progress も nextProgress も書かない。
            const string json =
                @"{ ""events"": [ { ""id"": ""shelf_check"", ""repeat"": ""always"",
                    ""conditions"": [], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var def = report.Events.Single();
            Assert.AreEqual(EventRepeat.Always, def.Repeat);
            Assert.IsFalse(def.AdvancesProgress);
        }

        [Test]
        public void Parse_RepeatAlways_WithNextProgress_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""shelf_check"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 6 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 7 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("nextProgress")));
        }

        [Test]
        public void Parse_RepeatOnce_ChapterLimited_NextProgressOptional()
        {
            // 進行度 6 の間だけ、1回だけ調べられる。nextProgress は書かないので進行度は進まない。
            const string json =
                @"{ ""events"": [ { ""id"": ""drawer_once"", ""repeat"": ""once"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 6 } ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var def = report.Events.Single();
            Assert.AreEqual(EventRepeat.Once, def.Repeat);
            Assert.IsFalse(def.AdvancesProgress);
        }

        [Test]
        public void Parse_RepeatOnce_WithNextProgress_AdvancesProgress()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""drawer_once"", ""repeat"": ""once"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 6 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 7 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.IsTrue(report.Events.Single().AdvancesProgress);
            Assert.AreEqual(7, report.Events.Single().NextProgress);
        }

        [Test]
        public void Parse_ActivationInteract_BuildsInteractEvent()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""drawer_once"", ""repeat"": ""once"", ""activation"": ""interact"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 6 } ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(EventActivation.Interact, report.Events.Single().Activation);
        }

        [Test]
        public void Parse_ActivationOmitted_IsAuto()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 1 } ] }";

            var report = EventImporter.Parse(json);

            Assert.AreEqual(EventActivation.Auto, report.Events.Single().Activation);
        }

        [Test]
        public void Parse_UnknownActivation_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""activation"": ""press"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 1 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("activation")));
        }

        [Test]
        public void Parse_ActivationInteract_WithBattle_IsOk()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""activation"": ""interact"", ""repeat"": ""once"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""b"" } ] } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors);
            Assert.AreEqual(StepKind.Battle, report.Events.Single().Steps[1].Kind);
        }

        [Test]
        public void Parse_PlayerMoveTo_WithSpawnPointId_IsOk()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""craft_room_exit"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""戻ろう。"" },
                        { ""kind"": ""command"", ""command"": ""player.moveTo"", ""arg"": ""craft_room_center"" } ] } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual("craft_room_center", report.Events.Single().Steps[1].Arg);
        }

        [Test]
        public void Parse_PlayerMoveTo_WithoutArg_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""command"", ""command"": ""player.moveTo"" } ] } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("は arg が必須")));
        }

        [Test]
        public void Parse_PlayerWalkTo_WithSpawnPointId_IsOk()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""craft_room_exit"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""戻ろう。"" },
                        { ""kind"": ""command"", ""command"": ""player.walkTo"", ""arg"": ""craft_room_center"" } ] } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual("craft_room_center", report.Events.Single().Steps[1].Arg);
        }

        [Test]
        public void Parse_PlayerWalkTo_WithoutArg_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 5 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""command"", ""command"": ""player.walkTo"" } ] } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("は arg が必須")));
        }

        [Test]
        public void Parse_UnknownRepeat_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""repeat"": ""twice"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 1 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("repeat")));
        }

        [Test]
        public void Parse_NegatedProgressAlone_DoesNotSatisfyProgressRequirement()
        {
            // repeat 無しのイベントに必要なのは「ちょうど一致」の progress。not 付きは1回きりの根拠にならない。
            const string json =
                @"{ ""events"": [ { ""id"": ""x"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 3, ""not"": true } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 4 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d =>
                    d.Message.Contains("progress 条件(value で指定したもの)が必須")
                )
            );
        }

        [Test]
        public void Parse_MinMaxProgress_WithRepeat_BuildsRangeCondition()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"", ""repeat"": ""always"",
                    ""conditions"": [ { ""type"": ""progress"", ""min"": 5, ""max"": 8 } ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors);
            var condition = report.Events[0].Conditions[0];
            Assert.IsTrue(condition.IsRange);
            Assert.AreEqual(5, condition.Min);
            Assert.AreEqual(8, condition.Max);
        }

        [Test]
        public void Parse_MinOnlyAndMaxOnly_LeaveTheOtherSideOpen()
        {
            const string json =
                @"{ ""events"": [
                    { ""id"": ""a"", ""repeat"": ""always"",
                      ""conditions"": [ { ""type"": ""progress"", ""min"": 5 } ], "
                + RepeatSteps
                + @" },
                    { ""id"": ""b"", ""repeat"": ""always"",
                      ""conditions"": [ { ""type"": ""progress"", ""max"": 5 } ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors);
            Assert.AreEqual(int.MaxValue, report.Events[0].Conditions[0].Max);
            Assert.AreEqual(int.MinValue, report.Events[1].Conditions[0].Min);
        }

        [Test]
        public void Parse_MinProgressAlone_DoesNotSatisfyProgressRequirement()
        {
            // repeat 無しのイベントは「ちょうど一致」の progress が必要。min だけだと進めても再発火するので不可。
            const string json =
                @"{ ""events"": [ { ""id"": ""x"",
                    ""conditions"": [ { ""type"": ""progress"", ""min"": 3 } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 4 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d =>
                    d.Message.Contains("progress 条件(value で指定したもの)が必須")
                )
            );
        }

        [TestCase(@"{ ""type"": ""progress"" }", "どちらかを指定してください")]
        [TestCase(
            @"{ ""type"": ""progress"", ""value"": 3, ""min"": 3 }",
            "どちらかを指定してください"
        )]
        [TestCase(
            @"{ ""type"": ""progress"", ""max"": 3, ""value"": 3 }",
            "どちらかを指定してください"
        )]
        [TestCase(@"{ ""type"": ""progress"", ""min"": ""3"" }", "は整数にしてください")]
        [TestCase(@"{ ""type"": ""progress"", ""min"": 6, ""max"": 3 }", "以下にしてください")]
        public void Parse_ProgressNeedsValueOrValidMinMax(string condition, string expected)
        {
            var json =
                @"{ ""events"": [ { ""id"": ""x"", ""repeat"": ""always"", ""conditions"": [ "
                + condition
                + @" ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d => d.Message.Contains(expected)),
                string.Join("\n", report.Diagnostics)
            );
        }

        [Test]
        public void Parse_NotCondition_BuildsNegatedCondition()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""craft_room_exit"", ""repeat"": ""always"",
                    ""conditions"": [
                        { ""type"": ""progress"", ""value"": 5 },
                        { ""type"": ""flag"", ""key"": ""crafted"", ""value"": ""1"", ""not"": true } ], "
                + RepeatSteps
                + @" } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var conditions = report.Events.Single().Conditions;
            Assert.IsFalse(conditions[0].Negated);
            Assert.IsTrue(conditions[1].Negated);
        }

        [Test]
        public void Parse_NotNotBoolean_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""x"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 },
                                      { ""type"": ""flag"", ""key"": ""a"", ""value"": ""1"", ""not"": ""yes"" } ], "
                + RepeatSteps
                + @",
                    ""nextProgress"": 1 } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("not")));
        }

        [Test]
        public void Parse_MissingProgressCondition_IsError()
        {
            // progress 条件を必ず1つ含む(flag だけは不可)。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""flag_only"",
                    ""conditions"": [ { ""type"": ""flag"", ""key"": ""k"", ""value"": ""v"" } ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("progress")));
        }

        [Test]
        public void Parse_BattleWithEnemyKey_IsError()
        {
            // 敵は JSON に書けない(EventTrigger に配線)。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""enemy_in_json"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""来い"" },
                        { ""kind"": ""battle"", ""enemyKey"": ""wolf_boss"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""終わり"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("enemyKey")));
        }

        [Test]
        public void Parse_BattleWithoutArena_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""no_arena"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""来い"" },
                        { ""kind"": ""battle"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""終わり"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("arena")));
        }

        [Test]
        public void Parse_MultipleBattles_IsError()
        {
            // battle は1イベントにつき最大1つ。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""two_battles"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""b"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""c"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("battle")));
        }

        [Test]
        public void Parse_UnknownPortrait_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""typo"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_smirk"", ""text"": ""!"" } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("aoi_smirk")));
        }

        [Test]
        public void Parse_BattleAtStartOrEnd_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_battle"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""終わり"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("先頭")));
        }

        [Test]
        public void Parse_BattleWithCommandsAroundTheLines_IsOk()
        {
            // 先頭・末尾の command(暗転など)は、line の外側なので許す。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""framed_battle"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""background.black.fill"", ""arg"": ""0.5"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""前"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""後"" },
                        { ""kind"": ""command"", ""command"": ""background.black.clear"", ""arg"": ""0.5"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors);
        }

        [Test]
        public void Parse_BattleRightAfterCommandsOnly_IsError()
        {
            // command を読み飛ばした先が battle なら、戦闘の前に会話が無いので弾く。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_framed_battle"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""background.black.fill"", ""arg"": ""0.5"" },
                        { ""kind"": ""battle"", ""arena"": ""boss_arena"" },
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""終わり"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("先頭")));
        }

        [Test]
        public void Parse_ArglessCommand_WithoutArg_IsOk()
        {
            // camera.release は arg を取らない。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""release_shot"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""command"", ""command"": ""camera.release"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors);
        }

        [Test]
        public void Parse_CommandThatNeedsArg_WithoutArg_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""fix_shot"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" },
                        { ""kind"": ""command"", ""command"": ""camera.fix"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("arg")));
        }

        [Test]
        public void Parse_DuplicateId_IsError()
        {
            const string json =
                @"{ ""events"": [
                    { ""id"": ""dup"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], ""steps"": [ { ""kind"": ""line"", ""text"": ""a"" } ], ""nextProgress"": 1 },
                    { ""id"": ""dup"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], ""steps"": [ { ""kind"": ""line"", ""text"": ""b"" } ], ""nextProgress"": 1 }
                ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("重複")));
        }

        [Test]
        public void Parse_Command_KnownName_BuildsStep()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""shaken"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""portrait.left.hide"" },
                        { ""kind"": ""command"", ""command"": ""wait"", ""arg"": ""0.5"" },
                        { ""kind"": ""line"", ""text"": ""揺れた。"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var steps = report.Events[0].Steps;
            Assert.AreEqual(StepKind.Command, steps[0].Kind);
            Assert.AreEqual("portrait.left.hide", steps[0].CommandName);
            Assert.AreEqual("0.5", steps[1].Arg);
        }

        [Test]
        public void Parse_Command_UnknownCameraCommand_IsError()
        {
            // どこも実行しないコマンドは、接頭辞が camera.* でも取り込み時に弾く。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""pan"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""camera.pan"", ""arg"": ""left"" },
                        { ""kind"": ""line"", ""text"": ""景色が流れる。"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("は未対応です")));
        }

        [Test]
        public void Parse_Command_StageCommands_AreAllowed()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""stage"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""background.black"" },
                        { ""kind"": ""command"", ""command"": ""background.image"", ""arg"": ""lab,0.5"" },
                        { ""kind"": ""command"", ""command"": ""portrait.left.obscure"" },
                        { ""kind"": ""command"", ""command"": ""ending.caption"", ""arg"": ""4,END1"" },
                        { ""kind"": ""command"", ""command"": ""game.title"" },
                        { ""kind"": ""line"", ""text"": ""……。"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
        }

        [Test]
        public void Parse_Command_KeyCommandWithoutArg_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""noarg"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": ""background.image"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("は arg が必須")));
        }

        [Test]
        public void Parse_Command_ItemShowWithoutArg_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""noitem"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": ""item.show"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("は arg が必須")));
        }

        [Test]
        public void Parse_Command_ItemShowAndHide_AreKnown()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""showitem"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""item.show"", ""arg"": ""card_key"" },
                        { ""kind"": ""command"", ""command"": ""item.hide"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
        }

        [Test]
        public void Parse_Command_UnknownName_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bogus"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": ""window.explode"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
        }

        [Test]
        public void Parse_Command_WaitWithoutArg_IsError()
        {
            // 秒数が無い wait は何も待たずに素通りするので取り込み時に弾く。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_wait"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": ""wait"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d => d.Message.Contains("は arg に秒数(数値)が必須"))
            );
        }

        [TestCase("Boss")]
        [TestCase("boss/1")]
        [TestCase("boss battle")]
        [TestCase("ボス戦")]
        public void Parse_IdNotSnakeCase_IsError(string id)
        {
            // id は .asset のファイル名になる。Mac は大文字小文字を区別しないので Boss と boss が同じファイルになり、
            // 片方が黙って上書きされる。/ などはファイル名として書き出せない。
            var json =
                @"{ ""events"": [ {
                    ""id"": """
                + id
                + @""",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""line"", ""text"": ""……。"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            CollectionAssert.IsEmpty(report.Events);
        }

        [Test]
        public void Parse_IdSnakeCaseWithDigits_IsOk()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""cave_encounter_2"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""line"", ""text"": ""……。"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
        }

        [TestCase("-0.5")]
        [TestCase("10.5")]
        [TestCase("30")]
        public void Parse_Command_WaitOutOfRange_IsError(string seconds)
        {
            // 会話UIは範囲外を黙って 0〜10 秒に丸めるので、書いた人が気づけるよう取り込み時に弾く。
            var json =
                @"{ ""events"": [ {
                    ""id"": ""long_wait"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": ""wait"", ""arg"": """
                + seconds
                + @""" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("の範囲にしてください")));
        }

        [TestCase("0")]
        [TestCase("10")]
        public void Parse_Command_WaitAtBoundary_IsOk(string seconds)
        {
            var json =
                @"{ ""events"": [ {
                    ""id"": ""edge_wait"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [
                        { ""kind"": ""command"", ""command"": ""wait"", ""arg"": """
                + seconds
                + @""" },
                        { ""kind"": ""line"", ""text"": ""……。"" }
                    ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
        }

        [Test]
        public void Parse_GiveItem_Message_IsCarried()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""supply"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""giveItem"", ""itemKey"": ""apple"", ""message"": ""赤いりんごを受け取った。"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.AreEqual("赤いりんごを受け取った。", report.Events[0].Steps[0].Message);
        }

        [Test]
        public void Parse_Portrait_NotRegisteredInAssets_IsWarningNotError()
        {
            // 絵の準備待ちでも書き進められるよう、カタログにあるが未登録の立ち絵は警告どまり。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""pending_art"",
                    ""conditions"": [ { ""type"": ""progress"", ""value"": 1 } ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_anger"", ""text"": ""…っ"" } ],
                    ""nextProgress"": 2
                } ] }";

            var catalog = new EventImporter.ImportCatalog(
                null,
                null,
                new HashSet<string> { "aoi_normal" }
            );

            var report = EventImporter.Parse(json, catalog);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(1, report.WarningCount);
        }

        [Test]
        public void Parse_UnknownStepKind_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""x"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""sing"", ""text"": ""la"" } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("sing")));
        }

        [Test]
        public void Parse_ItemKey_WithoutCatalog_ProducesWarningNotError()
        {
            // itemKey はカタログ未提供なら「未検証」警告どまり(エラーにしない)。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""warns"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""どうぞ"" },
                        { ""kind"": ""giveItem"", ""itemKey"": ""old_key"" }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(1, report.Events.Count);
            Assert.GreaterOrEqual(report.WarningCount, 1);
        }

        [Test]
        public void Parse_KnownItemKey_WithCatalog_Ok()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""ok_item"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""どうぞ"" },
                        { ""kind"": ""giveItem"", ""itemKey"": ""old_key"" }
                    ],
                    ""nextProgress"": 1
                } ] }";
            var catalog = new EventImporter.ImportCatalog(new HashSet<string> { "old_key" });

            var report = EventImporter.Parse(json, catalog);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(1, report.Events.Count);
        }

        [Test]
        public void Parse_UnknownItemKey_WithCatalog_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_item"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""どうぞ"" },
                        { ""kind"": ""giveItem"", ""itemKey"": ""nonexistent"" }
                    ],
                    ""nextProgress"": 1
                } ] }";
            var catalog = new EventImporter.ImportCatalog(new HashSet<string> { "old_key" });

            var report = EventImporter.Parse(json, catalog);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("nonexistent")));
        }

        // --- conditions: hasItem(大事なもの限定) ---

        private const string HasItemJsonTemplate =
            @"{ ""events"": [ {
                ""id"": ""locked_door"",
                ""conditions"": [
                    { ""type"": ""progress"", ""value"": 10 },
                    { ""type"": ""hasItem"", ""itemKey"": ""{KEY}"" }
                ],
                ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""開きそうだ。"" } ],
                ""nextProgress"": 11
            } ] }";

        private static string HasItemJson(string key) => HasItemJsonTemplate.Replace("{KEY}", key);

        private static EventImporter.ImportCatalog KeyItemCatalog(params string[] keyItemKeys) =>
            new EventImporter.ImportCatalog(
                new HashSet<string> { "apple", "umbrella", "mysterious_key" },
                new HashSet<string>(keyItemKeys)
            );

        [Test]
        public void Parse_HasItem_KnownKeyItem_BuildsCondition()
        {
            var report = EventImporter.Parse(
                HasItemJson("mysterious_key"),
                KeyItemCatalog("mysterious_key", "card_key")
            );

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var def = report.Events[0];
            Assert.AreEqual(2, def.Conditions.Count);
            Assert.AreEqual(ConditionType.HasItem, def.Conditions[1].Type);
            Assert.AreEqual("mysterious_key", def.Conditions[1].ItemKey);
        }

        [Test]
        public void Parse_HasItem_TypoKey_IsError()
        {
            // 打ち間違いを通すと実行時に常に false になりイベントが永久に発火しない。
            var report = EventImporter.Parse(
                HasItemJson("mysterious_ky"),
                KeyItemCatalog("mysterious_key")
            );

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("mysterious_ky")));
        }

        [Test]
        public void Parse_HasItem_NonKeyItemKey_IsError()
        {
            // 装備品/食材の key は hasItem に書けない(大事なもの限定)。
            // itemKey カタログ(giveItem 用)には存在するが、大事なものカタログには無いケース。
            var report = EventImporter.Parse(HasItemJson("umbrella"), KeyItemCatalog("card_key"));

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("umbrella")));
        }

        [Test]
        public void Parse_HasItem_WithoutKeyItemCatalog_ProducesWarningNotError()
        {
            // 大事なものアセット未作成の段階で全 hasItem を弾かない(giveItem と同じ方針)。
            var report = EventImporter.Parse(HasItemJson("mysterious_key"));

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(1, report.Events.Count);
            Assert.GreaterOrEqual(report.WarningCount, 1);
        }

        [Test]
        public void Parse_HasItem_MissingItemKey_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""no_item_key"",
                    ""conditions"": [
                        { ""type"": ""progress"", ""value"": 1 },
                        { ""type"": ""hasItem"" }
                    ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json, KeyItemCatalog("mysterious_key"));

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("itemKey")));
        }

        [Test]
        public void Parse_UnknownConditionType_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""bad_cond"",
                    ""conditions"": [
                        { ""type"": ""progress"", ""value"": 1 },
                        { ""type"": ""hasWeapon"", ""weaponKey"": ""sword"" }
                    ],
                    ""steps"": [ { ""kind"": ""line"", ""portrait"": ""aoi_normal"", ""text"": ""a"" } ],
                    ""nextProgress"": 2
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("hasWeapon")));
        }

        // --- steps: choice ---

        [Test]
        public void Parse_Choice_MissingFlag_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""choice_no_flag"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [
                        { ""kind"": ""choice"", ""options"": [ { ""text"": ""はい"", ""value"": ""yes"" } ] }
                    ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("flag")));
        }

        [Test]
        public void Parse_Choice_FourOptions_IsError()
        {
            // 選択肢UIは3択ぶんの高さで中央寄せするので4つ以上は会話ウィンドウに被る。
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""choice_too_many"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""choice"", ""flag"": ""dest"", ""options"": [
                        { ""text"": ""南の村"", ""value"": ""village"" },
                        { ""text"": ""旧遺跡"", ""value"": ""ruins"" },
                        { ""text"": ""北の森"", ""value"": ""forest"" },
                        { ""text"": ""ここに残る"", ""value"": ""stay"" }
                    ] } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("options")));
        }

        [Test]
        public void Parse_Choice_SingleOption_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""choice_single"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""choice"", ""flag"": ""ok"", ""options"": [
                        { ""text"": ""はい"", ""value"": ""yes"" }
                    ] } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("choice の options は")));
            Assert.AreEqual(0, report.Events.Count);
        }

        [Test]
        public void Parse_Choice_EmptyOptions_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""choice_no_options"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""choice"", ""flag"": ""girl_choice"", ""options"": [] } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("options")));
        }

        [Test]
        public void Parse_Choice_OptionMissingTextOrValue_IsError()
        {
            const string json =
                @"{ ""events"": [ {
                    ""id"": ""choice_bad_option"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""choice"", ""flag"": ""girl_choice"", ""options"": [
                        { ""text"": ""一緒に行く"", ""value"": ""together"" },
                        { ""text"": ""ひとりで行く"" }
                    ] } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("options[1]")));
        }

        [Test]
        public void Parse_BrokenJson_IsErrorWithNoEvents()
        {
            var report = EventImporter.Parse("{ not json ");

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
        }

        [Test]
        public void Parse_MissingRequiredFields_AreErrors()
        {
            const string json =
                @"{ ""events"": [
                    { ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], ""steps"": [ { ""kind"": ""line"", ""text"": ""a"" } ], ""nextProgress"": 1 },
                    { ""id"": ""no_steps"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ], ""nextProgress"": 1 }
                ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.AreEqual(0, report.Events.Count);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("id")));
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("steps")));
        }

        // --- useItem ---

        private static EventImporter.Report ParseUseItem(string useItemStep)
        {
            var json =
                @"{ ""events"": [ { ""id"": ""use_item"", ""activation"": ""interact"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ "
                + useItemStep
                + @", { ""kind"": ""line"", ""text"": ""開いた"" } ], ""nextProgress"": 1 } ] }";
            var catalog = new EventImporter.ImportCatalog(
                new HashSet<string> { "card_key", "apple" }
            );
            return EventImporter.Parse(json, catalog);
        }

        private const string ValidUseItem =
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 2 }, { ""itemKey"": ""apple"", ""count"": 1 } ],
                ""consume"": true, ""prompt"": ""何を使う?"", ""speaker"": ""係員"", ""wrong"": ""違うようだ。"", ""onWrong"": ""end"" }";

        [Test]
        public void Parse_UseItem_Valid_BuildsStep()
        {
            var report = ParseUseItem(ValidUseItem);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var step = report.Events[0].Steps[0];
            Assert.AreEqual(StepKind.UseItem, step.Kind);
            Assert.AreEqual(2, step.Accept.Count);
            Assert.AreEqual("card_key", step.Accept[0].ItemKey);
            Assert.AreEqual(2, step.Accept[0].Count);
            Assert.AreEqual("apple", step.Accept[1].ItemKey);
            Assert.IsTrue(step.Consume);
            Assert.AreEqual("何を使う?", step.Prompt);
            Assert.AreEqual("係員", step.Speaker);
            Assert.AreEqual("違うようだ。", step.Text);
            Assert.IsTrue(step.EndOnWrong);
        }

        [Test]
        public void Parse_UseItem_DefaultsOnWrongToRetry()
        {
            var report = ParseUseItem(
                @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": false, ""wrong"": ""違う"" }"
            );

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var step = report.Events[0].Steps[0];
            Assert.IsFalse(step.EndOnWrong);
            Assert.IsFalse(step.Consume);
        }

        [Test]
        public void Parse_UseItem_UsedAndOnCancel_AreReadAndOptional()
        {
            var report = ParseUseItem(
                @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": true, ""wrong"": ""違う"", ""used"": ""カードキーを使った。"", ""onCancel"": ""やめておこう。"" }"
            );

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            var step = report.Events[0].Steps[0];
            Assert.AreEqual("カードキーを使った。", step.UsedText);
            Assert.AreEqual("やめておこう。", step.CancelText);

            var plain = ParseUseItem(ValidUseItem).Events[0].Steps[0];
            Assert.IsNull(plain.UsedText, "省略したら出さない");
            Assert.IsNull(plain.CancelText);
        }

        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""wrong"": ""違う"" }",
            "consume"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [], ""consume"": true, ""wrong"": ""違う"" }",
            "accept"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""nonexistent"", ""count"": 1 } ], ""consume"": true, ""wrong"": ""違う"" }",
            "nonexistent"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 0 } ], ""consume"": true, ""wrong"": ""違う"" }",
            "count"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 }, { ""itemKey"": ""card_key"", ""count"": 2 } ], ""consume"": true, ""wrong"": ""違う"" }",
            "重複"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": true }",
            "wrong"
        )]
        [TestCase(
            @"{ ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": true, ""wrong"": ""違う"", ""onWrong"": ""loop"" }",
            "onWrong"
        )]
        public void Parse_UseItem_Invalid_IsErrorMentioning(string step, string expected)
        {
            var report = ParseUseItem(step);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d => d.Message.Contains(expected)),
                string.Join("\n", report.Diagnostics)
            );
        }

        [TestCase(@"""accept"": [ ""card_key"" ]")]
        [TestCase(@"""accept"": [ null ]")]
        [TestCase(@"""accept"": [ { ""itemKey"": ""card_key"", ""count"": 99999999999 } ]")]
        public void Parse_UseItem_MalformedAccept_IsErrorNotException(string accept)
        {
            var report = ParseUseItem(
                @"{ ""kind"": ""useItem"", "
                    + accept
                    + @", ""consume"": true, ""wrong"": ""違う"" }"
            );

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d => d.Message.Contains("accept")),
                string.Join("\n", report.Diagnostics)
            );
        }

        [TestCase("")]
        [TestCase(@"""activation"": ""auto"",")]
        public void Parse_UseItem_NotInteract_IsError(string activation)
        {
            // 自動発火だと、やめて打ち切ってもトリガーの中で同じイベントがすぐ再発火し、抜け出せなくなる。
            var json =
                @"{ ""events"": [ { ""id"": ""use_item_auto"", "
                + activation
                + @" ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": true, ""wrong"": ""違う"" },
                        { ""kind"": ""line"", ""text"": ""開いた"" } ], ""nextProgress"": 1 } ] }";
            var catalog = new EventImporter.ImportCatalog(new HashSet<string> { "card_key" });

            var report = EventImporter.Parse(json, catalog);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(
                report.Diagnostics.Any(d => d.Message.Contains("interact")),
                string.Join("\n", report.Diagnostics)
            );
        }

        [Test]
        public void Parse_UseItem_InsideBranch_IsError()
        {
            const string json =
                @"{ ""events"": [ { ""id"": ""use_item_branch"", ""activation"": ""interact"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""branch"", ""flag"": ""f"", ""cases"": { ""a"": [
                        { ""kind"": ""useItem"", ""accept"": [ { ""itemKey"": ""card_key"", ""count"": 1 } ], ""consume"": true, ""wrong"": ""違う"" } ] } },
                        { ""kind"": ""line"", ""text"": ""終わり"" } ], ""nextProgress"": 1 } ] }";
            var catalog = new EventImporter.ImportCatalog(new HashSet<string> { "card_key" });

            var report = EventImporter.Parse(json, catalog);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("useItem")));
        }

        [TestCase("door.close", "Door_A")]
        [TestCase("craft.checkMaterials", "apple,banana")]
        public void Parse_WorldCommand_WithArg_IsAccepted(string command, string arg)
        {
            var json =
                @"{ ""events"": [ {
                    ""id"": ""world_command"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": """
                + command
                + @""", ""arg"": """
                + arg
                + @""" } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsFalse(report.HasErrors, string.Join("\n", report.Diagnostics));
            Assert.AreEqual(command, report.Events[0].Steps[0].CommandName);
        }

        [TestCase("door.close")]
        [TestCase("craft.checkMaterials")]
        public void Parse_WorldCommand_WithoutArg_IsError(string command)
        {
            var json =
                @"{ ""events"": [ {
                    ""id"": ""world_command"", ""conditions"": [ { ""type"": ""progress"", ""value"": 0 } ],
                    ""steps"": [ { ""kind"": ""command"", ""command"": """
                + command
                + @""" } ],
                    ""nextProgress"": 1
                } ] }";

            var report = EventImporter.Parse(json);

            Assert.IsTrue(report.HasErrors);
            Assert.IsTrue(report.Diagnostics.Any(d => d.Message.Contains("arg")));
        }
    }
}
