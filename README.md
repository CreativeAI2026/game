# CreativeAI — Unity プロジェクト

Unity Editor **6000.4.5f1**（Unity 6）で開いてください。

## はじめに（開発に参加する人へ）

- 環境構築の手順 → [`docs/EnvironmentSetup.md`](docs/EnvironmentSetup.md)
- 開発フロー（ブランチ名・コミットメッセージ・整形・PR） → [`docs/DevelopmentWorkflow.md`](docs/DevelopmentWorkflow.md)

## ディレクトリ構成

```
game/                          ← リポジトリルート
├── Assets/
│   ├── _Project/              本プロジェクトのアセット（基本ここに置く）
│   │   ├── Features/          ゲーム機能。機能ごとに Scripts / Prefabs / Data（設定アセット・JSON）を置く
│   │   │   ├── GameState/     進行度・ゲームモード（Field / Menu / Dialogue / Battle）
│   │   │   ├── SceneFlow/     シーン遷移・到着位置・シーンの重ね読み
│   │   │   ├── UIBridge/      Gameplay 側に置く UI との境目（UI 一式の常駐とパネルの開け閉め＝UIManager・会話UIの契約・暗転・操作表示）
│   │   │   ├── Event/         会話イベントの定義・再生、他機能との窓口、目的地のマップピン。Data/events.json が台本
│   │   │   ├── Player/        プレイヤー・武器・能力値・焦り度の判定（Panic）
│   │   │   ├── Enemy/         敵・ボス（TutorialBoss / KurageBoss / HakanageBoss）と敵の能力値
│   │   │   ├── Combat/        当たり判定・ダメージ計算・敵に聞こえる物音・ヒット演出の使い回し
│   │   │   ├── Battle/        戦闘の始まりと終わり（シーンに置く戦闘エリア・会話イベントの戦闘）
│   │   │   ├── Items/         アイテムの定義・一覧（ItemCatalog）・能力値と抽選、所持品・装備・即時食材の枠・調合。Data/items.json が元データ
│   │   │   ├── Interaction/   近づいて E で操作するもの（扉・合成装置・調べる）と共通部分（ProximityInteractor）
│   │   │   ├── Field/         フィールドに置く拾えるアイテムと拾い済みの記録
│   │   │   ├── SaveSystem/    セーブ・ロード
│   │   │   ├── Camera/        カメラリグ・ズーム・揺れ
│   │   │   ├── Sound/         音を鳴らす部品（効果音・BGM・UI 音・音量設定）。使い方は Sound/README.md
│   │   │   ├── Session/       タイトル画面とゲームの開始、常駐一式の生成。独自のアセンブリ
│   │   │   ├── UI/            各機能の画面
│   │   │   │   ├── Root/          UIRoot Prefab・暗転の表示・EventSystem
│   │   │   │   ├── Slots/         アイテムを入れるスロットの部品
│   │   │   │   ├── Tabs/          タブの部品
│   │   │   │   ├── ItemDisplay/   アイテムの能力値・調べるアイコンの表示
│   │   │   │   ├── Motion/        スライド・拡大・文字送りなどの演出
│   │   │   │   ├── Common/        上に入らない共通の部品（パネル・テーマ・補助）
│   │   │   │   ├── HUD/           フィールド中の表示（HP・武器・操作表示・即時食材・暗転・ピンの矢印）
│   │   │   │   ├── Inventory/     インベントリ
│   │   │   │   ├── Crafting/      調合
│   │   │   │   ├── Character/     キャラクター（装備・武器・即時食材）
│   │   │   │   ├── Conversation/  会話
│   │   │   │   ├── Map/           ミニマップ・全画面マップ
│   │   │   │   └── SaveDialog/    セーブ確認
│   │   │   └── Playtest/      試遊会用の舞台（独自のアセンブリ）
│   │   ├── DevTools/          開発でだけ使うもの（フィールドを直接 Play したときの起動・Data/dev_state.json・UI 確認シーンの動かし役・デバッグ表示）。一番上の独自のアセンブリ
│   │   ├── Art/               素材を種類ごとに（Models / Textures / Materials / Animations / Shaders / VFX / UI）。VFX は見た目だけのエフェクト。当たり判定・取得などゲームのルールを持つ物は各機能の Prefabs/ へ
│   │   ├── Audio/             BGM / SE（音源）・SoundCue（鳴らし方の設定）・AudioMixer。SE と SoundCue は同じ分け方（Player/武器・Enemy/敵・NPC・Environment・UI）にする。複数の物で使い回す音源は SE/Common に置く。
│   │   │                      名前は「音を出す物_内容」。ランダムに鳴らす候補は _1・_2…、使っていない別案は _Alt を付ける（例: Sword_Swing_1・Bow_Draw_Alt）。音源とキューが 1 対 1 なら同じ名前にする
│   │   ├── Scenes/            シーン（Title / Field / Battle / UI プレビュー）
│   │   ├── Settings/          URP（Renderer・全体設定・既定の Volume）/ Input System の設定
│   │   ├── Resources/         実行時ロードするアセット（ItemCatalog・常駐生成の設定・共通の音（SoundSet）・マップピンの見た目）
│   │   ├── Editor/            Editor 拡張（Tools メニュー）。CiBuild.cs は CI のビルドの入口
│   │   │   ├── Event/         events.json の取り込み
│   │   │   ├── DevTools/      Dev State ウィンドウ（好きなイベントの直前から Play）
│   │   │   ├── Items/         アイテムの同期・アイコンの取り込み設定と透過チェック
│   │   │   ├── Map/           マップ生成・NavMesh / オクルージョン / ミニマップの焼き込み・小物シーン・アイテム配置
│   │   │   ├── Player/        弓の構えの調整・射程の編集・武器データの Inspector
│   │   │   ├── Panic/         焦り度ログの集計
│   │   │   ├── Sound/         音素材の音量そろえ・音声エディタ（ffmpeg）
│   │   │   ├── Art/           エフェクトの生成・アニメーションの書き出し・取り込み時の処理
│   │   │   ├── UI/            HUD の確認用 Inspector・プレビュー操作・フォントの掃除・会話スキップ
│   │   │   └── Playtest/      ボス体験用ビルド
│   │   └── Tests/             EditMode / PlayMode テストと共通ヘルパー（Shared）。EditMode は確かめるクラスと同じ構成のフォルダに置く（例: Features/UI/HUD のテストは EditMode/Features/UI/HUD。Editor/ のテストは Unity の特別なフォルダ名を避けて EditMode/EditorTools/）
│   ├── Plugins/               外部アセット（DOTween・Unity 用アナライザ）
│   ├── Resources/             DOTween の設定（DOTween がこの場所を前提にしているので動かさない）
│   ├── UI Toolkit/            TextMesh Pro の既定フォント等
│   └── csc.rsp / Default.ruleset  コンパイラ設定（警告をエラー扱い・アナライザのルール）
├── Packages/                  Unity Package Manager の管理
│   └── manifest.json          依存パッケージ一覧
├── ProjectSettings/           プロジェクト固有の設定（バージョン・物理設定等）
├── docs/                      開発ドキュメント（環境構築・mise・開発フロー）
├── .github/                   CI（workflows）と PR テンプレート・CI 用スクリプト
├── .config/                   dotnet ツール（CSharpier）のバージョン固定
├── .vscode/                   VS Code 設定（共有）
├── mise.toml                  .NET SDK のバージョン固定
├── .editorconfig              コードスタイル
├── .csharpierignore           CSharpier の整形対象外
├── .vsconfig                  Visual Studio の必要コンポーネント
├── .gitignore                 Git 除外ルール
├── .gitattributes             改行コード等の Git 設定
├── README.md                  ← このファイル
├── Library/                   ★ 自動生成（commit しない）
├── Temp/                      ★ 一時ファイル（commit しない）
├── Logs/                      ★ ログ（commit しない）
├── UserSettings/              ★ ユーザー個人設定（commit しない）
└── *.csproj / *.slnx          ★ Unity が自動生成（commit しない）
```

★ は `.gitignore` で除外されています。

アセンブリはフォルダで決まる: `Features/UI` の下は UI、`Session`・`Playtest`・`DevTools` はそれぞれ独自、それ以外の `Features` は Gameplay。
UI・Session・Playtest は Gameplay だけを参照し、DevTools はすべてを参照する（本番のコードは DevTools を使わない）。Gameplay から UI は見えないので、UI と受け渡すものは `UIBridge` に置く。
