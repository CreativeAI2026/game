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
│   │   ├── Features/          ゲーム機能（Gameplay アセンブリ）
│   │   │   ├── GameFlow/      ゲームの流れ・常駐の生成・シーン切り替え・UIRoot
│   │   │   ├── Event/         会話イベント・マップピン。Data/events.json が台本
│   │   │   ├── Player/        プレイヤー・武器・焦り度
│   │   │   ├── Enemy/         敵・ボス
│   │   │   ├── Combat/        当たり判定・ダメージ・物音・戦闘の始まりと終わり
│   │   │   ├── Items/         アイテム・所持品・装備・調合。Data/items.json が元データ
│   │   │   ├── Interaction/   近づいて操作するもの（扉・合成装置・調べる）
│   │   │   ├── SaveSystem/    セーブ・ロード
│   │   │   ├── Camera/        カメラ
│   │   │   └── Sound/         BGM・効果音の再生と定義
│   │   ├── UI/                画面（UI アセンブリ）
│   │   │   ├── Root/          UIRoot Prefab・暗転
│   │   │   ├── Title/         タイトル
│   │   │   ├── GameOver/      ゲームオーバー
│   │   │   ├── Common/        2 画面以上で使う部品
│   │   │   ├── HUD/           フィールド中の表示
│   │   │   ├── Inventory/     インベントリ
│   │   │   ├── Crafting/      調合
│   │   │   ├── Character/     キャラクター
│   │   │   ├── Conversation/  会話
│   │   │   ├── Map/           ミニマップ・全画面マップ
│   │   │   └── SaveDialog/    セーブ確認
│   │   ├── DevTools/          開発でだけ使うもの（DevTools アセンブリ）
│   │   ├── Art/               素材（Models / Textures / Materials / Animations / Shaders / VFX / UI）
│   │   ├── Audio/             BGM・SE・SoundCue・AudioMixer
│   │   ├── Scenes/            シーン
│   │   ├── Settings/          URP・Input System の設定
│   │   ├── Resources/         実行時ロードするアセット
│   │   ├── Editor/            Editor 拡張。機能ごとのフォルダに分ける
│   │   └── Tests/             EditMode / PlayMode テストと共通ヘルパー（Shared）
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

アセンブリはフォルダで決まる: `UI` の下は UI、`DevTools` は独自、それ以外の `Features` は Gameplay。
UI は Gameplay だけを参照し、DevTools はすべてを参照する（本番のコードは DevTools を使わない）。Gameplay から UI は見えないので、UI に渡す契約（インターフェースなど）はそれを使う Gameplay 側の機能フォルダに置き、UI 側で実装する。

## 置き方のルール

- 各機能・各画面のフォルダの中は Scripts / Prefabs / Data（設定アセット・JSON）に分ける。
- UI/Common には 2 画面以上で使う部品だけを置く。1 画面だけで使う部品はその画面のフォルダに置く。
- ボスは Enemy/ の下にボスごとのフォルダを作り、Controller・States/・AnimatorParams・AnimationEventRelay・Settings を置く。クラス名はボスのフォルダ名で始める。
- Art/VFX は見た目だけのエフェクト。当たり判定・取得などゲームのルールを持つ物は各機能の Prefabs/ に置く。
- Audio の SE と SoundCue は同じ分け方（Player・Enemy・NPC・Environment・UI）にし、使い回す音源は SE/Common に置く。名前は「音を出す物_内容」。ランダムの候補は _1・_2…、使っていない別案は _Alt を付ける（例: Sword_Swing_1・Bow_Draw_Alt）。音源とキューが 1 対 1 なら同じ名前にする。
- テストは確かめるクラスと同じ構成のフォルダに置く（例: UI/HUD のテストは EditMode/UI/HUD）。Editor/ のテストは EditMode/EditorTools/ に置く。

