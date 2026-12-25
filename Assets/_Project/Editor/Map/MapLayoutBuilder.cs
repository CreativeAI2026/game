#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CreativeAI.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// documents/ の文字マップ(MapLayout.md ほか、建物ごとに1枚)から床・壁・柵・階段・天井を生成する(1マス = 4u)。
    /// 生成物は Map ルート配下だけで毎回作り直す(手置き小物は Map の外なら残る)。Tools &gt; CreativeAI &gt; Map から実行。
    /// </summary>
    public static class MapLayoutBuilder
    {
        public const char Void = ' '; // 床が無いマス
        public const float Cell = 4f; // 1マスの一辺(u)
        const char Landing = '='; // 折り返し階段の踊り場。上の階との中間の高さの台
        const char Slope = 'S'; // 講堂の坂。床は張らず、本文の「講堂（…）」の段々床で上の階へ繋ぐ

        const float FloorSlabThickness = 0.4f;
        const float FloorPatternSize = 6f; // 床の柄(絨毯のテクスチャ)1 枚が覆う実寸(u)。1 タイル 1u で 1 マスに 4×4 枚

        // 1F アトリエ東側のガラス仕切り(Props_1F/Atelier/GlassWall22)のワールド X。
        // 4u マス境界(-164)より 1.256u 西にあるため、アトリエのゴム床と廊下の境目をここへ揃える
        const float AtelierEastSeamWorldX = -165.256f;

        const string ScenePath = "Assets/_Project/Scenes/Field/Field_Area01.unity";
        const string EnvDir = "Assets/_Project/Art/Environment/Models";
        const string MaterialDir = "Assets/_Project/Art/Environment/Materials";
        const string MapRootName = "Map";
        const string CeilingName = "Ceiling";

        // 建物ごとに「どの図を・ワールドのどこに・どのパーツで」建てるか。
        // 図そのものは .md 側が正。ここは各階の原点(マス[row 0, col 0] の中心)と床の高さ、見た目の部品だけを持つ。
        static readonly Building[] Buildings =
        {
            new Building(
                "Area01",
                "MapLayout.md",
                new[]
                {
                    // 行番号は全階共通(同じ row = 同じ Z)なので、原点の X/Z はどの階も同じ。
                    // 図の最下行は階ごとに違い、読み込み時に原点の Z をそのぶん北へずらす
                    new FloorDef("1F", new Vector3(-238f, -44.8f, -30f)),
                    new FloorDef("2F", new Vector3(-238f, -36.8f, -30f)),
                    new FloorDef("3F", new Vector3(-238f, -28.8f, -30f)),
                    // 3F の 2倍の高さ(16u)上。既存のクラゲボス部屋(Y -12.8)と棚田の4Fを細い空中通路で地続きにつなぐ。
                    new FloorDef("4F", new Vector3(-238f, -12.8f, -30f)),
                    // 4F からさらに 16u 上(3F→4F の折り返し階段 1 セットと同じ高さ)。
                    new FloorDef("5F", new Vector3(-238f, 3.2f, -30f)),
                },
                8f,
                Kit.Standard,
                perimeter: true
            ),
            // 研究棟。図は列見出し付きの書き方(<see cref="LoadRulerMap"/>)で、全階が真上に重なる。
            // 地上(3F)の東端(列見出し 33 / 行 5〜6)が Area01 3F の西端 `X`(col 0 / row 69〜70)の西隣に
            // 来るよう、「列見出し 0・行 0」のマスの中心を (-110, 226) に置く(Area01 の row 69 は Z=246)。
            // 各階の原点の X/Z は図の範囲から読み込み時に決まるので、ここでは Y だけを使う。
            // 外周は図に壁を描いてあるので外周壁は作らない。
            // 階高は 16u(8u〜12u だと広い部屋に対して壁が低く見える)。3F を Area01 の 3F に揃え、下の階を下げている。
            // 天井は 2F・3F に張る(1F は 2F の吹き抜けから見下ろせるよう張らない)。
            new Building(
                "Lab",
                "MapLayout_Lab.md",
                new[]
                {
                    new FloorDef("1F", new Vector3(0f, -60.8f, 0f)),
                    new FloorDef("2F", new Vector3(0f, -44.8f, 0f)),
                    new FloorDef("3F", new Vector3(0f, -28.8f, 0f)),
                },
                16f,
                Kit.Lab,
                perimeter: false,
                rulerAnchor: new Vector2(-110f, 226f),
                ceilingFloors: new[] { "2F", "3F" }
            ),
        };

        // 外周壁を最上階の壁の上端からさらに伸ばす高さ。屋根(天井)はこの上端に張る。
        // 外周壁のある建物では、最上階の `#` も同じ高さまで伸ばす(内側の壁だけ低いと不揃いに見える)
        // Area01 は 5F(+3.2)の上に 8+16=24u(屋根 Y=+27.2)を確保し、5F から見上げた天井の圧迫感をなくしつつ 4F のクラゲボスも余裕で収める。
        // 外周ガラスの格子(8u 角)が各階の床の高さにそろうよう、8 の倍数にする
        const float PerimeterExtraHeight = 16f;

        // 外周に開ける出入口。隣の建物へつながる開口で、外周壁をこの階の床の高さから上だけ抜く。
        const char Exit = 'X';

        // エレベータ。階をまたぐ縦穴で、モデルは Field_Area01 の Elevators の下に手で置く
        const char Elevator = 'Z';

        // 外周に置く開かない自動ドア。`X` と同じく外周壁を開け、連続する `Y` ごとに1枚の自動ドアで塞ぐ。
        // モデルの実寸(枠・袖のガラス込みの幅と高さ)。横は連なりの長さに合わせ、縦は開口の高さに合わせて置く。
        // 3.6 × 3.7 は、2マス(8u)の扉が 1階(8u)ほぼいっぱいの高さになる縦横比で、縦の倍率がほぼ横と同じに収まる
        const char AutoDoor = 'Y';
        const string AutoDoorAsset = "Structure/AutomaticDoor.glb";
        const float AutoDoorWidth = 3.6f;
        const float AutoDoorHeight = 3.7f;
        const float AutoDoorHalfDepth = 0.075f; // 枠の奥行きの半分(検知センサーは枠より少し出る)

        // 手すりのモデルの実寸(glb をそのまま Scale 1 で置いたときの大きさ)。スケール計算に使う。
        const string HandrailAsset = "Structure/Handrail.glb";
        const float HandrailLength = 6.09f;
        const float HandrailHeight = 1.25f;

        // 柵の高さ(全建物共通)。プレイヤー(仮リグの背丈 4.5u)の胸くらい
        const float FenceHeight = 3.4f;

        // 階段の当たりは段形状ではなく斜面にする(段の蹴上げが CharacterController の
        // StepOffset を超えるため。歩ける面は斜面、見た目は段々のまま)。
        const float RampThickness = 1f; // 斜面コライダーの厚み(すり抜け防止)
        const float RampLift = 0.03f; // 段鼻の面取りに引っかからないよう斜面を少し持ち上げる
        const float RampRailThickness = 0.4f;
        const float UnderStairsGap = 0.1f; // 階段の下を埋める当たりの上面を、斜面からどれだけ下げるか

        // ガラス壁 `$`。モデルは 1マス幅(4.00u)なので横は等倍で1マス1枚置き、縦は壁の高さへ合わせる。
        // 当たりは薄い箱にする(`#` のように4u厚だとガラスの手前で止まって見える)。
        // `&` は格子の壁(研究棟)。`$` と同じ線状の壁として列にまとめ、モデルだけ記号ごとに替える
        const char Glass = '$';
        const char Lattice = '&';
        const char Fence = '-'; // 柵。ガラスと同じく列にまとめ、縁へ寄せ、角で継ぐ
        const float GlassColliderThickness = 0.4f;
        const float GlassPanelDepth = 0.14f; // モデルの厚み(袖壁を作る幅の計算に使う)
        const float GlassSlabClearance = 0.05f; // 床板へ埋めるガラスの上端を上の階の床面から下げる量(ちらつき防止)

        // 扉に近づいたと見なす球トリガー。壁が4u厚なので、扉の手前で気付ける大きさにする。
        const float DoorInteractRadius = 3.2f;
        const float DoorInteractHeight = 1.2f; // プレイヤー(身長1.8u)の胴の高さ
        const float DoorLeafColliderDepth = 0.4f; // 扉板の当たりの厚み(実寸0.17uだと薄すぎる)

        // 扉の拡大率。glb はプレイヤー(1.8u)基準の実寸だが、階高 8u の建物に対して小さすぎて
        // 「人が通る所」に見えない。2.5 倍で `R` は外形 3.10 × 5.68u(1マス4uに収まる) /
        // 開口 2.55 × 5.40u になる(壁の高さ 7.6u の 3/4 ほど)。
        const float DoorScale = 2.5f;

        // 扉の高さだけに掛ける倍率(幅は全体の拡大率のまま)。
        // 2.5 × 1.1 で `R` の外形の高さは 6.24u(壁の高さ 7.6u の 8 割ほど)になる
        const float DoorHeightScale = 1.1f;

        // 扉の周りは**壁ではなくガラス**で埋める(袖・垂れ壁)。厚みは `$` の当たりと同じにして
        // 隣のガラス板と面が揃うようにする。見た目は `$` のモデルを開口の外だけ切り出して重ねる。
        const float DoorGlassThickness = GlassColliderThickness;
        const string GlassMaterialPath = "Assets/_Project/Art/Environment/Materials/Glass.mat";

        // 扉 `R` `C` `L`。実寸は glb を Scale 1 で置いたときの枠の外形(原点は開口の中心・床面)。
        // 制御パネルは枠の外へ少しはみ出すが外形に含めない。含めると、パネルの無い高さで
        // 枠と周りのガラスの間に隙間が空く(パネルはガラスの面の手前に付くので重なっても見えない)。
        // モデルは元の *-V.glb の枠・扉板の左上の斜めの切り欠きを埋めて四角にしたもの。
        // `C` `L` は `R` のモデルの扉板の文字だけを差し替えたもの(図書館は制御パネルの画面もアンバー)なので、外形は3つとも同じ。
        static readonly DoorDef[] Doors =
        {
            new DoorDef('R', "Structure/LabDoor_Square_V.glb", -0.620f, 0.620f, 2.270f),
            new DoorDef('C', "Structure/ClassroomDoor_Square_V.glb", -0.620f, 0.620f, 2.270f),
            new DoorDef('L', "Structure/LibraryDoor_Square_V.glb", -0.620f, 0.620f, 2.270f),
        };

        readonly struct DoorDef
        {
            public readonly char Symbol;
            public readonly string Asset;
            public readonly float MinX,
                MaxX,
                Height;

            public DoorDef(char symbol, string asset, float minX, float maxX, float height)
            {
                Symbol = symbol;
                Asset = asset;
                MinX = minX;
                MaxX = maxX;
                Height = height;
            }
        }

        static bool IsDoor(char c) => Doors.Any(d => d.Symbol == c);

        /// <summary>
        /// 扉が乗っている板の壁の記号。壁の向きに沿った隣のマスから取り、無ければ `$`
        /// (扉の周りはこのモデルを開口の外だけ切り出して埋める)。
        /// </summary>
        static char PanelAlong(char[,] grid, int rows, int cols, int row, int col, bool horizontal)
        {
            foreach (var side in new[] { -1, 1 })
            {
                var r = row + (horizontal ? 0 : side);
                var c = col + (horizontal ? side : 0);
                if (r >= 0 && c >= 0 && r < rows && c < cols && IsPanel(grid[r, c]))
                    return grid[r, c];
            }
            return Glass;
        }

        /// <summary>線状の板の壁(`$` ガラス / `&` 格子)か。</summary>
        static bool IsPanel(char c) => c == Glass || c == Lattice;

        readonly struct FloorDef
        {
            public readonly string Name;
            public readonly Vector3 Origin;

            // 離れの階(Area01 の 4F)。階段でつながるだけで、外周壁・最上階の壁の高さ・吹き抜けの判定・
            // ガラスの寄せ揃えには入れない。足したことで既存の階の形が変わらない(小物の位置がずれない)ようにする
            public readonly bool Detached;

            public FloorDef(string name, Vector3 origin, bool detached = false)
            {
                Name = name;
                Origin = origin;
                Detached = detached;
            }
        }

        sealed class Building
        {
            public readonly string Name;
            public readonly string Doc; // documents/ からのファイル名
            public readonly FloorDef[] Floors;
            public readonly float StoreyHeight; // 階高
            public readonly Kit Kit;
            public readonly bool Perimeter; // 全階を貫く1枚の外周壁で縁を覆うか

            // 図を列見出し付きの書き方で読むときの、「列見出し 0・行 0」のマスの中心(ワールド X, Z)。
            // null なら ```text の書き方(行・列とも 0 始まり、原点は Floors の X/Z)
            public readonly Vector2? RulerAnchor;

            // 階ごとに天井を張る階(名前)。外周壁のある建物は屋根で覆うので使わない
            public readonly string[] CeilingFloors;

            public Building(
                string name,
                string doc,
                FloorDef[] floors,
                float storeyHeight,
                Kit kit,
                bool perimeter,
                Vector2? rulerAnchor = null,
                string[] ceilingFloors = null
            )
            {
                Name = name;
                Doc = doc;
                Floors = floors;
                StoreyHeight = storeyHeight;
                Kit = kit;
                Perimeter = perimeter;
                RulerAnchor = rulerAnchor;
                CeilingFloors = ceilingFloors ?? new string[0];
            }

            // 壁は上の階の床板の下面で止める。階高いっぱいだと壁の上面が上の階の床面と重なってちらつく
            public float WallHeight => StoreyHeight - FloorSlabThickness;
        }

        /// <summary>全階の原点が同じ(上下の階が真上に重なる)か。</summary>
        static bool IsStacked(FloorDef[] floors) =>
            floors.All(f =>
                Mathf.Approximately(f.Origin.x, floors[0].Origin.x)
                && Mathf.Approximately(f.Origin.z, floors[0].Origin.z)
            );

        /// <summary>建物の見た目の部品一式。形(図)とは独立に差し替えられる。</summary>
        sealed class Kit
        {
            public string WallMaterial;
            public Color WallColor;
            public string FloorMaterial;
            public Color FloorColor;

            // 床の色分け(```floor の図の記号 → マテリアル)。既にあるマテリアルは色を上書きしない
            public (char Symbol, string Material, Color Color)[] FloorColors = { };

            // `$` `&` のモデル(記号ごと)。複数あればマスごとに決まった順で使い分ける(同じ柄が並ぶのを避ける)。
            // ModelHeight はモデルの実寸の高さ(壁の高さへ伸縮する)
            public (char Symbol, string[] Assets, float ModelHeight)[] Panels;

            public float HandrailScale = 1f; // 手すりの太さの倍率(長さはマスに、高さは FenceHeight に合わせる)
            public StairsModel Stairs;

            // 折り返し階段(`=` を挟んだ下半分・上半分の組)を丸ごと置き換える1体のモデル。null なら半分ずつ Stairs を置く
            public FoldingStairsModel? FoldingStairs;

            // 透明なガラス `$`。高さ 9.6u で作ってある。格子は縦2・横2
            static readonly (char, string[], float) GlassPanel = (
                Glass,
                new[] { "Structure/GlassWall_Wide.glb" },
                9.6f
            );

            public static readonly Kit Standard = new Kit
            {
                // 壁は研究棟と同じマテリアルを共有する。床は既定が6色絨毯、部屋ごと ```floor で差し替える
                WallMaterial = "Lab_Wall",
                WallColor = new Color(0.906f, 0.906f, 0.906f),
                FloorMaterial = "Lab_Floor",
                FloorColor = new Color(0.24f, 0.24f, 0.24f),
                FloorColors = new[]
                {
                    ('R', "Map_FloorRubber", new Color(0.28f, 0.29f, 0.29f)),
                    ('C', "Map_FloorClassroom", new Color(0.26f, 0.27f, 0.29f)),
                    ('G', "Map_FloorGym", new Color(0.81f, 0.71f, 0.55f)),
                },
                Panels = new[] { GlassPanel },
                // 階段は「歩ける面」の寸法を使う。バウンディングボックス(高さ5.045 / 奥行6.736)は
                // 手すりの上端と踏面のはみ出しを含むので、それで割ると踏面が上階の床に届かない。
                Stairs = new StairsModel(
                    "Structure/Stairs.glb",
                    width: 2.12f, // X幅(手すり込み。吹き抜け2マス=8u に合わせる)
                    rise: 4.08f, // 最上段の踏面まで(0.17 × 24段)。上階の床面に一致させる
                    run: 6.72f, // 踏面の総奥行(0.28 × 24段)
                    steps: 24,
                    railTop: 0.95f
                ),
                FoldingStairs = new FoldingStairsModel("Structure/SteelStairs.glb"),
            };

            // 研究棟のモデルから切り出した部品。床は全階まとめて濃い黒の絨毯を使う。
            public static readonly Kit Lab = new Kit
            {
                WallMaterial = "Lab_Wall",
                WallColor = new Color(0.906f, 0.906f, 0.906f),
                FloorMaterial = "Lab_FloorDeepBlack",
                FloorColor = new Color(0.24f, 0.24f, 0.24f),
                Panels = new[]
                {
                    GlassPanel,
                    (
                        Lattice,
                        new[]
                        {
                            "Structure/LabLatticeWall_A.glb",
                            "Structure/LabLatticeWall_B.glb",
                            "Structure/LabLatticeWall_C.glb",
                        },
                        12f // 1u タイル 12段(壁の高さへ縦に伸ばす)
                    ),
                },
                HandrailScale = 2.26f, // 元のシーンが Handrail.glb を 2.26 倍で置いていた
                // 階段は Area01 と同じ白い Stairs.glb(元の研究棟の階段は暗い色で床に沈んで見える)
                Stairs = Standard.Stairs,
            };
        }

        /// <summary>階段モデルの「歩ける面」の寸法。原点は登り始めの端・下階の床、モデルは -Z へ登る。</summary>
        readonly struct StairsModel
        {
            public readonly string Asset;
            public readonly float Width,
                Rise,
                Run,
                RailTop;
            public readonly int Steps; // 斜面コライダーを段鼻に通すのに使う

            public StairsModel(
                string asset,
                float width,
                float rise,
                float run,
                int steps,
                float railTop
            )
            {
                Asset = asset;
                Width = width;
                Rise = rise;
                Run = run;
                Steps = steps;
                RailTop = railTop;
            }
        }

        /// <summary>
        /// 折り返し階段を1体で表すモデル(下の段・踊り場・上の段・手すり・骨組み)の寸法。
        /// 原点は足元の中央。+Z の端が下の段の上り口と上の段の上り切り、-Z の端が踊り場。
        /// 2つの段は同じ形で、どちらも1段目の蹴上げから <see cref="Steps"/> 段で踊り場(上の段は上の階)の高さに着く。
        /// 骨組みは四隅の柱と梁だけで、段と踊り場の下は吹き抜け(下の階から潜れる)。
        /// 下の段が左右どちらにあるかは、置くときに子の <see cref="LowerFlightNode"/> の位置で確かめる。
        /// </summary>
        readonly struct FoldingStairsModel
        {
            public const string LowerFlightNode = "Stairs_Lower";

            public readonly string Asset;
            public const float Width = 3.36f; // 骨組みを含む横幅(X)
            public const float Depth = 4.5f; // 奥行き(Z)
            public const float Rise = 4f; // 上の段の上り切りの床の高さ
            public const float LandingY = 2f; // 踊り場の床の高さ
            public const float FlightStart = 2.07f; // 下の段の1段目の蹴上げの Z
            public const float LandingEdge = -0.9f; // 踊り場の手前の縁の Z(上の段の1段目の蹴上げ)
            public const float Tread = 0.27f; // 踏面の奥行き
            public const int Steps = 12; // 1つの段の蹴上げの数(最後の1段は踊り場・上の階の床)
            public const float FlightInner = 0.1f; // 段の内側の縁の |X|
            public const float FlightOuter = 1.5f; // 段の外側の縁の |X|
            public const float RailTop = 1f; // 段鼻から手すりの上端まで
            public const float LandingThickness = 0.25f; // 踊り場の床板と、その下の梁までの厚み
            public const float ColumnInner = 1.5f; // 四隅の柱の内側の |X|
            public const float ColumnOuter = 1.68f; // 四隅の柱の外側の |X|(骨組みの横幅の半分)
            public const float ColumnDepth = 0.18f; // 四隅の柱の奥行き(Z の端から)

            public FoldingStairsModel(string asset) => Asset = asset;
        }

        /// <summary>折り返し階段の組(下半分・上半分)と、踊り場を含めた全体のマス(x = col, y = row)。</summary>
        readonly struct FoldingPair
        {
            public readonly StairCells Lower,
                Upper;
            public readonly RectInt Cells;

            public FoldingPair(StairCells lower, StairCells upper, RectInt cells)
            {
                Lower = lower;
                Upper = upper;
                Cells = cells;
            }
        }

        /// <summary>`$` `&` のモデル一式(記号ごとに柄違いの複数枚と、その実寸の高さ)。</summary>
        sealed class GlassParts
        {
            public readonly Dictionary<char, (GameObject[] Prefabs, float ModelHeight)> Kinds =
                new Dictionary<char, (GameObject[], float)>();

            // 1段の高さの目安(階高)。吹き抜けや最上階で高い壁は、1枚を伸ばさず階高ごとの段に積む
            public float StoreyHeight;

            /// <summary>壁の高さを階高ごとの段に分けたときの段数と1段の高さ。</summary>
            public (int Count, float Height) Tiers(float wallHeight)
            {
                var n = Mathf.Max(1, Mathf.RoundToInt(wallHeight / StoreyHeight));
                return (n, wallHeight / n);
            }

            public (GameObject Prefab, float ModelHeight) Pick(char symbol, int row, int col)
            {
                if (!Kinds.TryGetValue(symbol, out var k) || k.Prefabs.Length == 0)
                    return (null, 1f);
                return (k.Prefabs[Mathf.Abs(row * 7 + col * 3) % k.Prefabs.Length], k.ModelHeight);
            }
        }

        /// <summary>
        /// 床のあるマス。空白は床なし。上の階に着く階段のマスも床を抜く(階段の吹き抜け)。
        /// 抜くのは「上の階の図での」マスなので Hole を使う(下の階の row とずれることがある)
        /// </summary>
        static bool[,] FloorMask(char[,] grid, List<StairCells> stairCells, int floor)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var mask = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                mask[r, c] = grid[r, c] != Void;
            foreach (var s in stairCells.Where(s => s.UpperFloor == floor))
            foreach (var cell in s.Hole.Where(v => v.y >= 0 && v.y < rows && v.x < cols))
                mask[cell.y, cell.x] = false;
            // 宙に浮いた重ね折り返し階段(4F の j/k など)の踊り場 `=` には下に床板を張らない
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (grid[r, c] != Landing)
                    continue;
                var supported = false;
                foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nr = r + dr;
                    var nc = c + dc;
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols)
                        continue;
                    var n = grid[nr, nc];
                    if (n != Void && n != Landing && !IsStair(n))
                        supported = true;
                }
                if (!supported)
                    mask[r, c] = false;
            }
            // 下の階の折り返し階段の真上に重ねた階段(4F の j)は、下半分の段と踊り場の下にも張らない。
            // 段の脇が歩ける床に接していれば部屋の床なので残す。上り口は、段の斜面が手前の床から始まるので抜けない
            foreach (
                var s in stairCells.Where(s =>
                    s.LowerFloor == floor && s.BaseFraction == 0f && s.RiseFraction < 1f
                )
            )
            {
                var around = new RectInt(
                    s.Col0 - 1,
                    s.Row0 - 1,
                    s.Col1 - s.Col0 + 3,
                    s.Row1 - s.Row0 + 3
                );
                var stacked = stairCells.Any(below =>
                    below.UpperFloor == floor
                    && below.BaseFraction > 0f
                    && below.Hole.Any(around.Contains)
                );
                if (!stacked)
                    continue;
                var alongRows = s.Dir == StairDir.North || s.Dir == StairDir.South;
                bool IsWalkable(int r, int c) =>
                    r >= 0 && c >= 0 && r < rows && c < cols && grid[r, c] == '.';
                var besideFloor = alongRows
                    ? Enumerable
                        .Range(s.Row0, s.Row1 - s.Row0 + 1)
                        .Any(r => IsWalkable(r, s.Col0 - 1) || IsWalkable(r, s.Col1 + 1))
                    : Enumerable
                        .Range(s.Col0, s.Col1 - s.Col0 + 1)
                        .Any(c => IsWalkable(s.Row0 - 1, c) || IsWalkable(s.Row1 + 1, c));
                if (besideFloor)
                    continue;
                for (var r = around.yMin; r < around.yMax; r++)
                for (var c = around.xMin; c < around.xMax; c++)
                    if (
                        r >= 0
                        && c >= 0
                        && r < rows
                        && c < cols
                        && (grid[r, c] == s.Letter || grid[r, c] == Landing)
                    )
                        mask[r, c] = false;
            }
            return mask;
        }

        /// <summary>ガラス・柵・扉の、真上から見た線の1区間。位置は階の原点(マス[0, 0] の中心)からの XZ。</summary>
        public readonly struct LineSegment
        {
            /// <summary>区間の種類とマスの位置を表す名前。生成するオブジェクトの名前にも使う。</summary>
            public string Name { get; }

            /// <summary>区間のあるマスの行。</summary>
            public int Row { get; }

            /// <summary>区間のあるマスの列。</summary>
            public int Col { get; }

            /// <summary>東西に延びる線なら true、南北なら false。</summary>
            public bool Horizontal { get; }

            /// <summary>線の真ん中(x = 東西, y = 南北)。</summary>
            public Vector2 Center { get; }

            /// <summary>線の長さ。</summary>
            public float Length { get; }

            internal LineSegment(
                string kind,
                int row,
                int col,
                bool horizontal,
                Vector2 center,
                float length
            )
            {
                Name = $"{kind}_{row}_{col}";
                Row = row;
                Col = col;
                Horizontal = horizontal;
                Center = center;
                Length = length;
            }
        }

        /// <summary>図を別の形(ミニマップなど)で使う側に渡す、1つの階の図。</summary>
        public sealed class FloorPlan
        {
            /// <summary>建物の名前。</summary>
            public string Building { get; }

            /// <summary>階の名前(1F など)。</summary>
            public string Floor { get; }

            /// <summary>マス[row 0, col 0] の中心のワールド座標(Y は床面の高さ)。col は +X、row は +Z へ進む。</summary>
            public Vector3 Origin { get; }

            /// <summary>図の文字([row, col])。外周のガラスは壁と同じ `#` にしてある。</summary>
            public char[,] Grid { get; }

            /// <summary>外周のガラスのマス。壁と同じく1マスまるごとの厚みがある。</summary>
            public bool[,] PerimeterGlass { get; }

            /// <summary>裏がすぐ厚い壁のガラス・格子のマス。壁との間は埋まっていて、ガラスの面から奥は壁と同じ。</summary>
            public bool[,] WallBackedGlass { get; }

            /// <summary>床のあるマス。階段の吹き抜けと、床を張らない柵・吹き抜けに立つガラスのマスは false。</summary>
            public bool[,] HasFloor { get; }

            /// <summary>この階から上る階段(この階の図でのマス範囲と、上る向き)。</summary>
            public IReadOnlyList<(RectInt Cells, Vector2Int Up)> Stairs { get; }

            /// <summary>ガラスの線(外周のガラスは含まない)。</summary>
            public IReadOnlyList<LineSegment> Glass { get; }

            /// <summary>柵の線。</summary>
            public IReadOnlyList<LineSegment> Fences { get; }

            /// <summary>扉の線。</summary>
            public IReadOnlyList<LineSegment> Doors { get; }

            internal FloorPlan(
                string building,
                string floor,
                Vector3 origin,
                char[,] grid,
                bool[,] perimeterGlass,
                bool[,] wallBackedGlass,
                bool[,] hasFloor,
                IReadOnlyList<(RectInt, Vector2Int)> stairs,
                IReadOnlyList<LineSegment> glass,
                IReadOnlyList<LineSegment> fences,
                IReadOnlyList<LineSegment> doors
            )
            {
                Building = building;
                Floor = floor;
                Origin = origin;
                Grid = grid;
                PerimeterGlass = perimeterGlass;
                WallBackedGlass = wallBackedGlass;
                HasFloor = hasFloor;
                Stairs = stairs;
                Glass = glass;
                Fences = fences;
                Doors = doors;
            }
        }

        /// <summary>全建物・全階の図を読む。どれか1つでも読めなければ null。</summary>
        public static List<FloorPlan> LoadFloorPlans()
        {
            var maps = LoadAll();
            if (maps == null)
                return null;

            var plans = new List<FloorPlan>();
            foreach (var map in maps)
            {
                var stairCells = CollectStairs(
                    map.Grids,
                    map.Floors,
                    map.StairDirs,
                    map.Building.Name
                );
                var perimeter = PerimeterMasks(map.Building, map.Floors, map.Grids);
                var perimeterGlass = SealPerimeterGlass(map.Grids, perimeter);
                var floorMasks = map
                    .Grids.Select((grid, f) => FloorMask(grid, stairCells, f))
                    .ToArray();
                var glass = PlanGlass(map.Floors, map.Grids, floorMasks, map.FaceSides);
                var (fences, narrow) = PlanFences(map.Building, map.Floors, map.Grids, floorMasks);
                for (var f = 0; f < map.Floors.Length; f++)
                {
                    var stairs = stairCells
                        .Where(s => s.LowerFloor == f)
                        .Select(s =>
                            (
                                new RectInt(
                                    s.Col0,
                                    s.Row0,
                                    s.Col1 - s.Col0 + 1,
                                    s.Row1 - s.Row0 + 1
                                ),
                                s.Dir switch
                                {
                                    StairDir.North => Vector2Int.up,
                                    StairDir.East => Vector2Int.right,
                                    StairDir.South => Vector2Int.down,
                                    _ => Vector2Int.left,
                                }
                            )
                        )
                        .ToList();
                    plans.Add(
                        new FloorPlan(
                            map.Building.Name,
                            map.Floors[f].Name,
                            map.Floors[f].Origin,
                            map.Grids[f],
                            perimeterGlass[f],
                            WallBackedGlassMask(map.Grids[f], glass[f]),
                            WithoutFreestandingGlass(map.Grids[f], floorMasks[f], glass[f]),
                            stairs,
                            GlassSegments(map.Grids[f], glass[f], fences[f], map.FaceSides[f])
                                .ToList(),
                            FenceSegments(map.Grids[f], fences[f], narrow[f], floorMasks[f])
                                .ToList(),
                            DoorSegments(map.Grids[f], perimeter[f], glass[f], map.FaceSides[f])
                                .ToList()
                        )
                    );
                }
            }
            return plans;
        }

        /// <summary>1つの建物について .md から読んだ図。</summary>
        sealed class BuildingMap
        {
            public Building Building;
            public FloorDef[] Floors; // 原点は図の範囲で決まることがあるので Building.Floors ではなくこちらを使う
            public List<char[,]> Grids;
            public List<char[,]> FloorColors; // 階ごと。```floor が無い階は null
            public Dictionary<char, StairDir> StairDirs; // 本文で向きを指定した階段(上る向き)
            public List<Dictionary<(bool Horizontal, int Line), int>> FaceSides; // 階ごと。本文で揃える面を指定した壁の線(+1 / -1)
            public List<List<AuditoriumDef>> Auditoriums; // 階ごと。本文で指定した段々床(講堂)
        }

        /// <summary>本文で指定した段々床(講堂)。この階から直上の階まで等間隔の段で繋ぐ。</summary>
        readonly struct AuditoriumDef
        {
            public readonly int ColMin;
            public readonly int ColMax;
            public readonly int RowMin;
            public readonly int RowMax;
            public readonly StairDir Up;
            public readonly int Steps;
            public readonly char FloorColor;

            public AuditoriumDef(
                int colMin,
                int colMax,
                int rowMin,
                int rowMax,
                StairDir up,
                int steps,
                char floorColor
            )
            {
                ColMin = colMin;
                ColMax = colMax;
                RowMin = rowMin;
                RowMax = rowMax;
                Up = up;
                Steps = steps;
                FloorColor = floorColor;
            }
        }

        /// <summary>
        /// Field_Area01 を開いて Map ルートだけ作り直し、保存する(Map の外は触らない)。
        /// 続けて同じ図から作るもの(オクルージョン・NavMesh・ミニマップ)を焼き直し、手置きのもののずれを調べる。
        /// </summary>
        [MenuItem("Tools/CreativeAI/Map/Rebuild Field_Area01")]
        public static void RebuildArea01()
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[MapLayoutBuilder] {ScenePath} がありません。");
                return;
            }

            var maps = LoadAll();
            if (maps == null)
                return;

            // 既に開いていればその場で作り直す(Single で開き直すと、小物用シーンを
            // 開いて作業している最中に実行したときにそれを閉じてしまう)。
            var scene = FindOpenScene(ScenePath);
            if (!scene.IsValid())
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildInto(maps, scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.Refresh();
            Debug.Log($"[MapLayoutBuilder] {ScenePath} の Map ルートを作り直しました。");
            // 作り直すと古いオクルージョンデータが壁と食い違い、見えるはずの所が消えるので焼き直す
            AreaOcclusionBaker.Bake(scene);
            // NavMesh も同じく古い壁のままだと敵が壁に向かって歩くので焼き直す
            AreaNavMeshBaker.Bake(scene);
            // ミニマップも同じ図から作るので、作り直すたびに焼き直す(古い形のまま残らないように)
            MinimapBaker.Bake();
            // 手置きのもの(戦闘エリア・柱など)は動かさず、ずれていれば警告だけ出す
            AreaPlacementValidator.Validate(scene);
        }

        /// <summary>開いているシーンからパスで探す(見つからなければ IsValid() == false)。</summary>
        public static Scene FindOpenScene(string path)
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.path == path)
                    return s;
            }
            return default;
        }

        /// <summary>そのシーンの中の `Map` ルート(他のシーンの同名オブジェクトは触らない)。</summary>
        static GameObject FindMapRoot(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return GameObject.Find("/" + MapRootName);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == MapRootName)
                    return go;
            return null;
        }

        /// <summary>マップシーンのパス(小物シーンのツールから参照する)。</summary>
        public static string MapScenePath => ScenePath;

        /// <summary>マップのルート名(ピッキング無効化などに使う)。</summary>
        public static string MapRoot => MapRootName;

        /// <summary>天井のグループ名(小物を置くとき Scene ビューで隠す・NavMesh から外すのに使う)。</summary>
        public static string CeilingGroup => CeilingName;

        // ---------------------------------------------------------------- 読み込み

        static string DocPath(Building b) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../documents", b.Doc));

        /// <summary>全建物の図を読む。どれか1つでも読めなければ null(半端な状態で作り直さない)。</summary>
        static List<BuildingMap> LoadAll()
        {
            var maps = new List<BuildingMap>();
            foreach (var b in Buildings)
            {
                var map = LoadMap(b);
                if (map == null)
                    return null;
                maps.Add(map);
            }
            return maps;
        }

        /// <summary>
        /// 1つの建物の .md を読む。```text のブロックが階の図(下の階から順)、```floor のブロックが
        /// 床の色分け(同じく下の階から順、省略可)。どちらも「行番号|」で始まる行だけを拾う。
        /// </summary>
        static BuildingMap LoadMap(Building b)
        {
            var path = DocPath(b);
            if (!File.Exists(path))
            {
                Debug.LogError($"[MapLayoutBuilder] {b.Name}: マップ定義が見つかりません: {path}");
                return null;
            }
            if (b.RulerAnchor.HasValue)
                return LoadRulerMap(b, path, b.RulerAnchor.Value);

            var maps = new List<Dictionary<int, string>>();
            var colors = new Dictionary<int, Dictionary<int, string>>();
            var readingFloorColor = false;
            Dictionary<int, string> current = null;
            var rowPattern = new Regex(@"^\s*(-?\d+)\|(.*)$");
            // 本文の指定は、その後に続く図(```text)の階に効く(各階の見出しの下・図の前に書く)
            var faceSides = new List<Dictionary<(bool Horizontal, int Line), int>>();
            var auditoriums = new List<List<AuditoriumDef>>();

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.TrimEnd();
                var fence = line.Trim();
                if (current == null)
                {
                    while (faceSides.Count <= maps.Count)
                        faceSides.Add(new Dictionary<(bool Horizontal, int Line), int>());
                    while (auditoriums.Count <= maps.Count)
                        auditoriums.Add(new List<AuditoriumDef>());
                    ReadFaceSide(line, faceSides[maps.Count], b, path);
                    ReadAuditorium(line, auditoriums[maps.Count], b);
                }
                if (current == null && (fence == "```text" || fence == "```floor"))
                {
                    readingFloorColor = fence == "```floor";
                    current = new Dictionary<int, string>();
                    continue;
                }
                if (current == null)
                    continue;
                if (fence == "```")
                {
                    if (current.Count > 0)
                    {
                        if (!readingFloorColor)
                        {
                            maps.Add(current);
                        }
                        else
                        {
                            // 直前に読んだ階の図(maps.Count - 1)に紐付ける。
                            // すでに埋まっている場合(末尾にまとめて書いた図)は空いている最小の階へ入れる。
                            var idx = maps.Count - 1;
                            if (idx < 0 || colors.ContainsKey(idx))
                            {
                                idx = 0;
                                while (colors.ContainsKey(idx))
                                    idx++;
                            }
                            colors[idx] = current;
                        }
                    }
                    current = null;
                    continue;
                }

                // 空行は階どうしで行数を揃えるための余白。読み飛ばして、図の端(北面・南面)の判定に混ぜない
                // (途中の空行は ToGrid が「床なし」で埋める)
                var m = rowPattern.Match(line);
                if (m.Success && !string.IsNullOrWhiteSpace(m.Groups[2].Value))
                    current[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value.TrimEnd();
            }

            if (maps.Count < b.Floors.Length)
            {
                Debug.LogError(
                    $"[MapLayoutBuilder] {b.Name}: マップが {maps.Count} 個しか読めませんでした(必要: {b.Floors.Length})。"
                );
                return null;
            }

            OpenElevatorShafts(maps);

            var grids = new List<char[,]>();
            var floorColors = new List<char[,]>();
            var floors = (FloorDef[])b.Floors.Clone();
            for (var f = 0; f < b.Floors.Length; f++)
            {
                // 図の最下行が 0 でなければ row 0 に詰め直し、原点の Z をそのぶんずらす(同じ行は同じ場所のまま)
                var minRow = maps[f].Keys.Min();
                if (minRow != 0)
                {
                    maps[f] = maps[f].ToDictionary(kv => kv.Key - minRow, kv => kv.Value);
                    if (f < faceSides.Count)
                        faceSides[f] = faceSides[f]
                            .ToDictionary(
                                kv =>
                                    (
                                        kv.Key.Horizontal,
                                        kv.Key.Horizontal ? kv.Key.Line - minRow : kv.Key.Line
                                    ),
                                kv => kv.Value
                            );
                    if (colors.TryGetValue(f, out var sc))
                        colors[f] = sc.ToDictionary(kv => kv.Key - minRow, kv => kv.Value);
                    if (f < auditoriums.Count)
                        auditoriums[f] = auditoriums[f]
                            .Select(a => new AuditoriumDef(
                                a.ColMin,
                                a.ColMax,
                                a.RowMin - minRow,
                                a.RowMax - minRow,
                                a.Up,
                                a.Steps,
                                a.FloorColor
                            ))
                            .ToList();
                    var def = b.Floors[f];
                    floors[f] = new FloorDef(
                        def.Name,
                        def.Origin + new Vector3(0f, 0f, minRow * Cell),
                        def.Detached
                    );
                }
                var grid = ToGrid(maps[f], $"{b.Name} {b.Floors[f].Name}");
                ClearSlopeCells(
                    grid,
                    f < auditoriums.Count ? auditoriums[f] : new List<AuditoriumDef>(),
                    $"{b.Name} {b.Floors[f].Name}"
                );
                grids.Add(grid);
                floorColors.Add(colors.TryGetValue(f, out var fc) ? ToGrid(fc, null) : null);
                Debug.Log(
                    $"[MapLayoutBuilder] {b.Name} {b.Floors[f].Name}: "
                        + $"{grid.GetLength(1)} × {grid.GetLength(0)} マス を読みました。"
                );
            }

            return new BuildingMap
            {
                Building = b,
                Floors = floors,
                Grids = grids,
                FloorColors = floorColors,
                StairDirs = ReadStairDirs(b, path),
                FaceSides = Enumerable
                    .Range(0, b.Floors.Length)
                    .Select(f =>
                        f < faceSides.Count
                            ? faceSides[f]
                            : new Dictionary<(bool Horizontal, int Line), int>()
                    )
                    .ToList(),
                Auditoriums = Enumerable
                    .Range(0, b.Floors.Length)
                    .Select(f => f < auditoriums.Count ? auditoriums[f] : new List<AuditoriumDef>())
                    .ToList(),
            };
        }

        /// <summary>
        /// エレベータのマスを、一番下の階は歩ける床、それより上の階は床なし(縦穴)に置き換える。
        /// <paramref name="maps"/> は下の階から順。行番号は全階共通なので、同じ行・列が真上に重なる。
        /// </summary>
        static void OpenElevatorShafts(List<Dictionary<int, string>> maps)
        {
            var shafts = new HashSet<(int Row, int Col)>();
            foreach (var map in maps)
            foreach (var row in map.Keys.ToList())
                map[row] = string.Concat(
                    map[row]
                        .Select(
                            (ch, col) =>
                                ch != Elevator ? ch
                                : shafts.Add((row, col)) ? '.'
                                : Void
                        )
                );
        }

        /// <summary>
        /// 列見出し付きの書き方の .md を読む(研究棟)。```plain のブロックが階の図で、**上の階から順**。
        /// 行ラベルは北が大きい行番号(負もある)。列はブロック頭の3段の列見出しで決まり、X の絶対値を縦に3桁で書く
        /// (X は負で、東ほど 0 に近い)。列見出しの無いブロックは直前のブロックの列見出しを使う。
        /// どの階も同じ行・列 = 同じ場所(上下の階が真上に重なる)。床の色分けは無い(全部既定の床)。
        /// </summary>
        static BuildingMap LoadRulerMap(Building b, string path, Vector2 anchor)
        {
            var rowPattern = new Regex(@"^\s*(-?\d+)\|");
            var blocks = new List<Dictionary<(int Row, int X), char>>();
            List<string> lines = null;
            List<string> ruler = null;

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.TrimEnd();
                if (lines == null)
                {
                    if (line.Trim() == "```plain")
                        lines = new List<string>();
                    continue;
                }
                if (line.Trim() != "```")
                {
                    lines.Add(line);
                    continue;
                }

                // ブロックの終わり。行ラベルより前の空でない行が3つあれば、それが列見出し
                var heads = lines
                    .TakeWhile(l => !rowPattern.IsMatch(l))
                    .Where(l => l.Trim().Length > 0)
                    .ToList();
                if (heads.Count == 3)
                    ruler = heads;
                var cells = new Dictionary<(int, int), char>();
                foreach (var l in lines)
                {
                    var m = rowPattern.Match(l);
                    if (!m.Success)
                        continue;
                    var row = int.Parse(m.Groups[1].Value);
                    // 列見出しとは「テキスト上の同じ桁」で対応させる(行ラベルの幅に左右されない)
                    for (var t = m.Length; t < l.Length; t++)
                    {
                        if (l[t] == Void)
                            continue;
                        if (ruler == null || ruler.Any(h => t >= h.Length || !char.IsDigit(h[t])))
                        {
                            Debug.LogWarning(
                                $"[MapLayoutBuilder] {b.Name}: 行 {row} の {t - m.Length + 1} 字目 `{l[t]}` に"
                                    + "列見出しがありません。とばします。"
                            );
                            continue;
                        }
                        var x = -int.Parse($"{ruler[0][t]}{ruler[1][t]}{ruler[2][t]}");
                        cells[(row, x)] = l[t];
                    }
                }
                if (cells.Count > 0)
                    blocks.Add(cells);
                lines = null;
            }

            if (blocks.Count != b.Floors.Length)
            {
                Debug.LogError(
                    $"[MapLayoutBuilder] {b.Name}: 図が {blocks.Count} 枚読めました(必要: {b.Floors.Length})。"
                );
                return null;
            }
            blocks.Reverse(); // 図は上の階から、Floors は下の階から

            var all = blocks.SelectMany(d => d.Keys).ToList();
            var minRow = all.Min(k => k.Row);
            var minX = all.Min(k => k.X);
            var rows = all.Max(k => k.Row) - minRow + 1;
            var cols = all.Max(k => k.X) - minX + 1;
            var origin = new Vector2(anchor.x + Cell * minX, anchor.y + Cell * minRow);

            var floors = new FloorDef[b.Floors.Length];
            var grids = new List<char[,]>();
            for (var f = 0; f < floors.Length; f++)
            {
                var def = b.Floors[f];
                floors[f] = new FloorDef(def.Name, new Vector3(origin.x, def.Origin.y, origin.y));
                var grid = new char[rows, cols];
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                    grid[r, c] = blocks[f].TryGetValue((r + minRow, c + minX), out var ch)
                        ? ch
                        : Void;
                grids.Add(grid);
                Debug.Log(
                    $"[MapLayoutBuilder] {b.Name} {def.Name}: {blocks[f].Count} マスを読みました"
                        + $"(全階で 行 {minRow}〜{minRow + rows - 1} / X {minX}〜{minX + cols - 1})。"
                );
            }

            return new BuildingMap
            {
                Building = b,
                Floors = floors,
                Grids = grids,
                FloorColors = grids.Select(_ => (char[,])null).ToList(),
                StairDirs = ReadStairDirs(b, path),
                FaceSides = grids
                    .Select(_ => new Dictionary<(bool Horizontal, int Line), int>())
                    .ToList(),
                Auditoriums = grids.Select(_ => new List<AuditoriumDef>()).ToList(),
            };
        }

        static readonly Regex FaceSidePattern = new(
            @"面揃え\s*[（(]\s*(col|row)\s*(-?\d+)\s*[）)]\s*は\s*([←→↑↓])"
        );

        /// <summary>
        /// 本文の「面揃え（col 22）は ←」「面揃え（row 40）は ↑」を読む。その線に乗るガラス `$` と
        /// `#` に挟まれた扉を、矢印の向きの面へ揃える(自動の判定 <see cref="FlushToCorridor"/> /
        /// <see cref="FacesPositive"/> より優先)。col には ← →、row には ↑ ↓ を書く。
        /// </summary>
        static void ReadFaceSide(
            string line,
            Dictionary<(bool Horizontal, int Line), int> into,
            Building b,
            string path
        )
        {
            foreach (Match m in FaceSidePattern.Matches(line))
            {
                var horizontal = m.Groups[1].Value == "row";
                var arrow = m.Groups[3].Value;
                var valid = horizontal ? arrow is "↑" or "↓" : arrow is "←" or "→";
                if (!valid)
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {b.Name}: 「{m.Value}」の矢印が線の向きに合いません"
                            + "(col には ← →、row には ↑ ↓)。無視します。"
                    );
                    continue;
                }
                into[(horizontal, int.Parse(m.Groups[2].Value))] = arrow is "→" or "↑" ? 1 : -1;
            }
        }

        static readonly Regex AuditoriumPattern = new(
            @"講堂\s*[（(]\s*col\s*(\d+)\s*[〜～~-]\s*(\d+)\s*/"
                + @"\s*row\s*(-?\d+)\s*[〜～~-]\s*(-?\d+)\s*[）)]"
                + @"\s*は\s*([←→↑↓])\s*へ\s*(\d+)\s*段"
                + @"(?:\s*[（(]\s*床\s*[:：]\s*([A-Z])\s*[）)])?"
        );

        /// <summary>
        /// 本文の「講堂（col 94〜103 / row 9〜25）は ↑ へ 20 段（床: C）」を読む。
        /// 矢印は上る向き。床の記号は省略でき、省略時は既定の床材を使う。
        /// </summary>
        static void ReadAuditorium(string line, List<AuditoriumDef> into, Building b)
        {
            foreach (Match m in AuditoriumPattern.Matches(line))
            {
                var c0 = int.Parse(m.Groups[1].Value);
                var c1 = int.Parse(m.Groups[2].Value);
                var r0 = int.Parse(m.Groups[3].Value);
                var r1 = int.Parse(m.Groups[4].Value);
                var up = m.Groups[5].Value switch
                {
                    "↑" => StairDir.North,
                    "↓" => StairDir.South,
                    "→" => StairDir.East,
                    _ => StairDir.West,
                };
                var steps = int.Parse(m.Groups[6].Value);
                var color = m.Groups[7].Success ? m.Groups[7].Value[0] : '\0';
                if (steps <= 0)
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {b.Name}: 「{m.Value}」の段数が 0 以下です。無視します。"
                    );
                    continue;
                }
                into.Add(
                    new AuditoriumDef(
                        Mathf.Min(c0, c1),
                        Mathf.Max(c0, c1),
                        Mathf.Min(r0, r1),
                        Mathf.Max(r0, r1),
                        up,
                        steps,
                        color
                    )
                );
            }
        }

        /// <summary>
        /// 本文の「階段(e)は ← の方向」「階段(f, g)は ↓ の方向」から階段の向きを読む。矢印は**下る向き**なので、
        /// 上る向きはその逆。書いていない階段は図の描き方から向きを決める(<see cref="CollectStairs"/>)。
        /// </summary>
        static Dictionary<char, StairDir> ReadStairDirs(Building b, string path)
        {
            var pattern = new Regex(@"階段\s*[（(]([a-z ,、]+)[）)]\s*は\s*([←→↑↓])");
            var result = new Dictionary<char, StairDir>();
            foreach (Match m in pattern.Matches(File.ReadAllText(path)))
            {
                var up = m.Groups[2].Value switch
                {
                    "←" => StairDir.East,
                    "→" => StairDir.West,
                    "↑" => StairDir.South,
                    _ => StairDir.North,
                };
                foreach (var letter in m.Groups[1].Value.Where(char.IsLetter))
                {
                    result[letter] = up;
                    Debug.Log(
                        $"[MapLayoutBuilder] {b.Name}: 階段 '{letter}' は {up} へ上る(本文の指定)。"
                    );
                }
            }
            return result;
        }

        /// <summary>
        /// 図の `S`(講堂の坂)のマスを床の無いマスにする。坂そのものは本文の「講堂（…）は ↑ へ 20 段」で作るので、
        /// 平らな床を重ねない。`S` の範囲が本文の講堂の範囲と食い違うときは警告する。
        /// 講堂の脇(上る向きと直交する側)が一列まるごとガラス・格子のときは、段をその列まで広げる。
        /// ガラスはマスの端に立つので、広げないとガラスと段の間に床の無い 1 マスぶんの隙間が残り、下の階まで抜ける。
        /// </summary>
        static void ClearSlopeCells(char[,] grid, List<AuditoriumDef> auditoriums, string where)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var slopes = new List<Vector2Int>();
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                if (grid[r, c] == Slope)
                {
                    slopes.Add(new Vector2Int(c, r));
                    grid[r, c] = Void;
                }

            bool Inside(AuditoriumDef a, int c, int r) =>
                c >= a.ColMin && c <= a.ColMax && r >= a.RowMin && r <= a.RowMax;

            var outside = slopes.Count(p => !auditoriums.Any(a => Inside(a, p.x, p.y)));
            if (outside > 0)
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {where}: 坂 `S` のうち {outside} マスが本文の講堂の範囲の外です。"
                        + "坂は本文の範囲で作るので、図と本文を揃えてください。"
                );
            if (slopes.Count > 0)
                foreach (var a in auditoriums)
                {
                    var area = (a.ColMax - a.ColMin + 1) * (a.RowMax - a.RowMin + 1);
                    var covered = slopes.Count(p => Inside(a, p.x, p.y));
                    if (covered != area)
                        Debug.LogWarning(
                            $"[MapLayoutBuilder] {where}: 講堂（col {a.ColMin}〜{a.ColMax} / row {a.RowMin}〜{a.RowMax}）"
                                + $"の {area - covered} マスが図で `S` になっていません。"
                        );
                }

            bool AllPanels(int r0, int r1, int c0, int c1)
            {
                if (r0 < 0 || c0 < 0 || r1 >= rows || c1 >= cols)
                    return false;
                for (var r = r0; r <= r1; r++)
                for (var c = c0; c <= c1; c++)
                    if (!IsPanel(grid[r, c]))
                        return false;
                return true;
            }

            for (var i = 0; i < auditoriums.Count; i++)
            {
                var a = auditoriums[i];
                int c0 = a.ColMin,
                    c1 = a.ColMax,
                    r0 = a.RowMin,
                    r1 = a.RowMax;
                if (a.Up is StairDir.North or StairDir.South)
                {
                    if (AllPanels(r0, r1, c0 - 1, c0 - 1))
                        c0--;
                    if (AllPanels(r0, r1, c1 + 1, c1 + 1))
                        c1++;
                }
                else
                {
                    if (AllPanels(r0 - 1, r0 - 1, c0, c1))
                        r0--;
                    if (AllPanels(r1 + 1, r1 + 1, c0, c1))
                        r1++;
                }
                auditoriums[i] = new AuditoriumDef(c0, c1, r0, r1, a.Up, a.Steps, a.FloorColor);
            }
        }

        /// <summary>行番号 → 文字列 の表を、足りない所を「床なし」で埋めた矩形にする。</summary>
        static char[,] ToGrid(Dictionary<int, string> block, string logName)
        {
            var rows = block.Keys.Max() + 1;
            var cols = block.Values.Max(s => s.Length);
            // 上階を後退させる(1F の上を開ける)ときは行を空にするので、短い行は異常ではない。
            // 足りないぶんは「床なし」で埋まる ─ 意図せず短い行があると床が欠けるので Log で残す。
            var shortRows = Enumerable
                .Range(0, rows)
                .Where(r => (block.TryGetValue(r, out var s) ? s.Length : 0) != cols)
                .ToArray();
            if (logName != null && shortRows.Length > 0)
                Debug.Log(
                    $"[MapLayoutBuilder] {logName}: row [{string.Join(", ", shortRows)}] は "
                        + $"{cols} 字に足りないので、足りないぶんを「床なし」で埋めます。"
                );

            var grid = new char[rows, cols];
            for (var r = 0; r < rows; r++)
            {
                block.TryGetValue(r, out var s);
                s ??= string.Empty;
                // 短い行の余りは「床なし」で埋める(末尾の空白がエディタに落とされた場合の保険)
                for (var c = 0; c < cols; c++)
                    grid[r, c] = c < s.Length ? s[c] : Void;
            }
            return grid;
        }

        // ---------------------------------------------------------------- 生成

        /// <summary>
        /// マップ一式を <paramref name="target"/> シーンの中に作り直す。
        /// <b>生成先を明示するのが要点</b>: 小物用シーンをアクティブにして作業している最中に
        /// 実行すると、アクティブなシーン(= 小物側)にマップが生成されてしまうため。
        /// </summary>
        static void BuildInto(List<BuildingMap> maps, Scene target)
        {
            var old = FindMapRoot(target);
            if (old != null)
                Object.DestroyImmediate(old);

            // 扉の周りを埋めるガラス。枠(方立・無目)の無い1枚板にしたいので glb ではなく
            // 透過マテリアルを貼った箱で作る。見つからなければ壁で埋めて続行する。
            var doorGlassMat = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
            if (doorGlassMat == null)
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {GlassMaterialPath} が見つかりません。扉の周りは壁で埋めます。"
                );
            var handrail = LoadModel(HandrailAsset, "柵は生成しません。");

            var doorPrefabs = new Dictionary<char, GameObject>();
            foreach (var d in Doors)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnvDir}/{d.Asset}");
                if (prefab == null)
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {d.Asset} が見つかりません。`{d.Symbol}` は扉なしの開口にします。"
                    );
                else
                    doorPrefabs[d.Symbol] = prefab;
            }

            var root = new GameObject(MapRootName);
            if (target.IsValid())
                SceneManager.MoveGameObjectToScene(root, target);

            foreach (var map in maps)
                BuildBuilding(root.transform, map, handrail, doorPrefabs, doorGlassMat);

            ApplyStaticFlags(root);
            ApplyLayers(root);
            Selection.activeGameObject = root;
        }

        static GameObject LoadModel(string asset, string fallback)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnvDir}/{asset}");
            if (prefab == null)
                Debug.LogWarning($"[MapLayoutBuilder] {asset} が見つかりません。{fallback}");
            return prefab;
        }

        /// <summary>1つの建物を Map/建物名 の下に作る。</summary>
        static void BuildBuilding(
            Transform mapRoot,
            BuildingMap map,
            GameObject handrail,
            Dictionary<char, GameObject> doorPrefabs,
            Material doorGlassMat
        )
        {
            var b = map.Building;
            var kit = b.Kit;
            var floors = map.Floors;
            var grids = map.Grids;

            var wallMat = GetOrCreateMaterial(kit.WallMaterial, kit.WallColor);
            var floorMat = GetOrCreateMaterial(kit.FloorMaterial, kit.FloorColor);
            var floorColorMats = kit.FloorColors.ToDictionary(
                c => c.Symbol,
                c => GetOrCreateMaterial(c.Material, c.Color)
            );
            if (doorGlassMat == null)
                doorGlassMat = wallMat;

            var stairs = LoadModel(kit.Stairs.Asset, "階段は生成しません。");
            var glass = new GlassParts { StoreyHeight = b.StoreyHeight };
            foreach (var (symbol, assets, modelHeight) in kit.Panels)
            {
                var prefabs = assets
                    .Select(a => LoadModel(a, $"`{symbol}` のこの柄は使いません。"))
                    .Where(p => p != null)
                    .ToArray();
                if (prefabs.Length == 0)
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {b.Name}: `{symbol}` は当たりだけになります。"
                    );
                glass.Kinds[symbol] = (prefabs, modelHeight);
            }

            var buildingRoot = new GameObject(b.Name);
            buildingRoot.transform.SetParent(mapRoot, false);
            var floorRoots = new Transform[floors.Length];
            for (var f = 0; f < floors.Length; f++)
            {
                var go = new GameObject(floors[f].Name);
                go.transform.SetParent(buildingRoot.transform, false);
                go.transform.localPosition = floors[f].Origin;
                floorRoots[f] = go.transform;
            }

            var stairCells = CollectStairs(grids, floors, map.StairDirs, b.Name);

            // 外周壁・最上階・吹き抜け・寄せ揃えは本棟の階(離れ以外)だけで決める
            var main = Enumerable.Range(0, floors.Length).Where(f => !floors[f].Detached).ToArray();
            var mainFloors = main.Select(f => floors[f]).ToArray();
            var mainGrids = main.Select(f => grids[f]).ToList();
            var mainOffsets = WorldRowOffsets(mainFloors);
            var rowOffsets = new int[floors.Length]; // 離れの階は使わない(0 のまま)
            for (var i = 0; i < main.Length; i++)
                rowOffsets[main[i]] = mainOffsets[i];
            var mainTopY = mainFloors.Max(x => x.Origin.y);

            var worldRows = main.Max(f => rowOffsets[f] + grids[f].GetLength(0));
            var worldCols = mainGrids.Max(g => g.GetLength(1));
            var covered = BuildCoveredMask(mainGrids, mainOffsets, worldRows, worldCols);
            var perimeterMask = BuildPerimeterMask(covered, worldRows, worldCols);
            var perimeterMasks = PerimeterMasks(b, floors, grids);
            bool OnPerimeter(int f, int r, int c) => perimeterMasks[f][r, c];
            if (b.Perimeter)
            {
                // 外周のガラスは枠とガラス板を箱で組む。枠の色はほかの `$` とそろえるため `$` のモデルの材質を使い、
                // ガラス板は外が見えない黒い反射ガラスにする
                var (glassModel, _) = glass.Pick(Glass, 0, 0);
                var glassRenderer =
                    glassModel != null
                        ? glassModel.GetComponentInChildren<MeshRenderer>(true)
                        : null;
                var glassMats =
                    glassRenderer != null ? glassRenderer.sharedMaterials : new Material[0];
                bool Clear(Material m) =>
                    m.renderQueue > (int)UnityEngine.Rendering.RenderQueue.GeometryLast;
                var glassFrameMat = glassMats.FirstOrDefault(m => m != null && !Clear(m));
                if (glassFrameMat == null)
                    glassFrameMat = wallMat;
                var glassPaneMat = GetOrCreateDarkGlass();
                var perimeterGlass = CollectPerimeterGlass(
                    mainFloors,
                    mainGrids,
                    mainOffsets,
                    perimeterMask
                );
                CreatePerimeterWall(
                    buildingRoot.transform,
                    b,
                    mainFloors,
                    mainGrids,
                    mainOffsets,
                    perimeterMask,
                    covered,
                    perimeterGlass,
                    worldRows,
                    worldCols,
                    wallMat,
                    glassFrameMat,
                    glassPaneMat
                );
                // 外周のガラスは外周壁と一緒に作ったので、階ごとの薄いガラスの列からは外す
                // (外周壁の一部として `#` と同じ扱いにする。向き・寄せの判定でも壁として見える)
                SealPerimeterGlass(grids, perimeterMasks);
                CreateRoof(
                    buildingRoot.transform,
                    b,
                    mainFloors,
                    covered,
                    worldRows,
                    worldCols,
                    wallMat
                );
            }
            for (var f = 0; f < floors.Length; f++)
                if (b.CeilingFloors.Contains(floors[f].Name))
                    CreateFloorCeiling(floorRoots[f], b, floors, grids, stairCells, f, wallMat);

            var floorMasks = grids.Select((grid, f) => FloorMask(grid, stairCells, f)).ToArray();
            var glassLayouts = PlanGlass(floors, grids, floorMasks, map.FaceSides);
            // ガラスの寄せは柵のマスの床が残っている前提で決めるので、柵はその後に決める
            var (fenceLayouts, narrowFences) = PlanFences(b, floors, grids, floorMasks);

            for (var f = 0; f < floors.Length; f++)
            {
                var grid = grids[f];
                var rows = grid.GetLength(0);
                var cols = grid.GetLength(1);
                var parent = floorRoots[f];
                var floorMask = floorMasks[f];
                var where = $"{b.Name} {floors[f].Name}";

                // 外周壁(`OnPerimeter` の `#`)は全階を貫く1枚の壁なので、その中に床板を置くと壁面と重なってチラつく。
                // 両側に床が無い孤立したガラス壁(`$` など)も、吹き抜けに床板が浮くので除く
                var floorCells = WithoutFreestandingGlass(grid, floorMask, glassLayouts[f]);
                var floorBoxMask = new bool[rows, cols];
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                {
                    var perimeterWall = OnPerimeter(f, r, c) && grid[r, c] == '#';
                    floorBoxMask[r, c] = floorCells[r, c] && !perimeterWall;
                }

                var floorGroup = NewGroup("Floor", parent);
                var isArea01FirstFloor = b.Name == "Area01" && floors[f].Name == "1F";
                var atelierSeamLocalX = AtelierEastSeamWorldX - floors[f].Origin.x;
                foreach (
                    var (mask, mat) in FloorMasksByColor(
                        floorBoxMask,
                        map.FloorColors[f],
                        rows,
                        cols,
                        floorMat,
                        floorColorMats,
                        where
                    )
                )
                foreach (var rect in MergeRects(mask, rows, cols))
                {
                    var minX = Cell * (rect.x - 0.5f);
                    var maxX = Cell * (rect.x + rect.width - 0.5f);
                    if (
                        isArea01FirstFloor
                        && mat != floorMat
                        && minX < atelierSeamLocalX
                        && maxX > atelierSeamLocalX
                    )
                    {
                        var minZ = Cell * (rect.y - 0.5f);
                        var maxZ = Cell * (rect.y + rect.height - 0.5f);
                        CreateFloorBoxBounds(
                            floorGroup,
                            $"Floor_{rect.x}_{rect.y}",
                            minX,
                            atelierSeamLocalX,
                            minZ,
                            maxZ,
                            -FloorSlabThickness * 0.5f,
                            mat,
                            wallMat
                        );
                        CreateFloorBoxBounds(
                            floorGroup,
                            $"Floor_{rect.x}_{rect.y}_Seam",
                            atelierSeamLocalX,
                            maxX,
                            minZ,
                            maxZ,
                            -FloorSlabThickness * 0.5f,
                            floorMat,
                            wallMat
                        );
                        continue;
                    }
                    CreateFloorBox(
                        floorGroup,
                        "Floor",
                        rect,
                        -FloorSlabThickness * 0.5f,
                        mat,
                        wallMat
                    );
                }

                // 建物の外周にあたるマスは階ごとに作らない(全階を貫く1枚の外壁で置き換える)
                var wallMask = new bool[rows, cols];
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                    wallMask[r, c] = grid[r, c] == '#' && !OnPerimeter(f, r, c);

                // 直上の階(本棟の階)までの高さ。3F→4F のように 2 階分(16u)空く階は、教室を 1 階ぶん(8u)ではなく
                // 階高(16u)天井にしつつ、吹き抜けやホール周りの壁は屋根・上階床下まで繋げる
                var aboveY = main.Where(g => floors[g].Origin.y > floors[f].Origin.y + 0.01f)
                    .Select(g => floors[g].Origin.y)
                    .DefaultIfEmpty(floors[f].Origin.y + b.StoreyHeight)
                    .Min();
                var floorStorey = b.StoreyHeight;
                if (!floors[f].Detached)
                    floorStorey = aboveY - floors[f].Origin.y;
                var floorWallHeight = floorStorey - FloorSlabThickness;

                for (var i = 0; i < map.Auditoriums[f].Count; i++)
                {
                    var aud = map.Auditoriums[f][i];
                    var audMat = floorMat;
                    if (
                        aud.FloorColor != '\0'
                        && floorColorMats.TryGetValue(aud.FloorColor, out var colorMat)
                    )
                        audMat = colorMat;
                    CreateAuditorium(
                        floorGroup,
                        $"Auditorium_{i}",
                        aud,
                        floorStorey,
                        audMat,
                        wallMat
                    );
                }

                // 外周壁のある建物の最上階は、`#` とガラス・扉の周りを外周壁の上端まで伸ばす(上に床が無いので床板ぶんも縮めない)
                // 最上階は本棟の階で決める(離れの階は外周壁の外の話なので普通の高さ)
                var isTop =
                    !floors[f].Detached && Mathf.Approximately(floors[f].Origin.y, mainTopY);
                var hasTallClearance =
                    b.Perimeter
                    && !floors[f].Detached
                    && !isTop
                    && floorStorey > b.StoreyHeight + 0.01f;
                var wallHeight =
                    isTop && b.Perimeter ? b.StoreyHeight + PerimeterExtraHeight : floorWallHeight;

                // 外周壁のある建物では、上のどの階にも床が無いマス(吹き抜けに面した所)のガラス・扉も
                // 外周壁の上端まで伸ばす。階高で止めると、上の空間に対して囲いが低く見える
                var openHeight =
                    mainTopY + b.StoreyHeight + PerimeterExtraHeight - floors[f].Origin.y;
                bool OpenAbove(int r, int c) =>
                    b.Perimeter
                    && !floors[f].Detached
                    && main.Where(g => floors[g].Origin.y > floors[f].Origin.y + 0.01f)
                        .All(g =>
                        {
                            var ug = grids[g];
                            var ur = r + rowOffsets[f] - rowOffsets[g];
                            return ur < 0
                                || ur >= ug.GetLength(0)
                                || c >= ug.GetLength(1)
                                || ug[ur, c] == Void;
                        });

                // 真上に上の階の床板があるマス。ガラスは段を階高のまま積み、上端を床板の中へ埋める
                // (床板の下面で止めるよう縮めると、隣の吹き抜けのマスと方立・無目の位置が食い違う)
                bool SlabAbove(int r, int c) =>
                    !floors[f].Detached
                    && main.Any(g =>
                    {
                        if (Mathf.Abs(floors[g].Origin.y - aboveY) > 0.01f)
                            return false;
                        var um = floorMasks[g];
                        var ur = r + rowOffsets[f] - rowOffsets[g];
                        return ur >= 0 && ur < um.GetLength(0) && c < um.GetLength(1) && um[ur, c];
                    });

                var wallGroup = NewGroup("Walls", parent);
                var openWallRow = new bool[rows];
                var enclosedFront = new bool[rows, cols];
                if (hasTallClearance)
                {
                    var openWalls = new bool[rows, cols];
                    var slabWalls = new bool[rows, cols];
                    for (var r = 0; r < rows; r++)
                    for (var c = 0; c < cols; c++)
                    {
                        if (!wallMask[r, c])
                            continue;
                        if (OpenAbove(r, c) && !(r > 0 && SlabAbove(r - 1, c)))
                        {
                            openWalls[r, c] = true;
                            if (c > 0 && c < cols - 1)
                                openWallRow[r] = true;
                        }
                        else
                        {
                            slabWalls[r, c] = true;
                        }
                    }
                    foreach (var rect in MergeRects(openWalls, rows, cols))
                        CreateBox(wallGroup, "Wall", rect, openHeight, openHeight * 0.5f, wallMat);
                    foreach (var rect in MergeRects(slabWalls, rows, cols))
                        CreateBox(
                            wallGroup,
                            "Wall",
                            rect,
                            floorWallHeight,
                            floorWallHeight * 0.5f,
                            wallMat
                        );
                    enclosedFront = CreateTallFloorRoomCeilings(
                        parent,
                        wallGroup,
                        grid,
                        floorMask,
                        rows,
                        cols,
                        floorStorey,
                        floorWallHeight,
                        openHeight,
                        openWallRow,
                        OpenAbove,
                        wallMat
                    );
                }
                else
                {
                    foreach (var rect in MergeRects(wallMask, rows, cols))
                        CreateBox(wallGroup, "Wall", rect, wallHeight, wallHeight * 0.5f, wallMat);
                }

                // このマスの真上にある一番低い階の床までの高さ(2F が抜けていて 3F がある 1F 食堂ガラスなどでは 16u)。
                // 上のどの階にも床が無ければ 0
                float NextSlabHeight(int r, int c)
                {
                    if (floors[f].Detached)
                        return 0f;
                    var best = float.PositiveInfinity;
                    foreach (var g in main)
                    {
                        var dy = floors[g].Origin.y - floors[f].Origin.y;
                        if (dy <= 0.01f || dy >= best)
                            continue;
                        var um = floorMasks[g];
                        var ur = r + rowOffsets[f] - rowOffsets[g];
                        if (ur >= 0 && ur < um.GetLength(0) && c < um.GetLength(1) && um[ur, c])
                            best = dy;
                    }
                    return float.IsPositiveInfinity(best) ? 0f : best;
                }

                // 3F の北側教室(上に 4F が無いが壁に囲まれた教室)は南側教室と同じ 16u(floorWallHeight)に揃える。
                // 図書館や体育館(外周ガラスに面した大空間)は屋根までガラスを伸ばす(openHeight)。
                float OpeningWallHeightAt(int r, int c)
                {
                    if (hasTallClearance && enclosedFront[r, c])
                        return floorWallHeight;
                    if (OpenAbove(r, c))
                        return openHeight;
                    var span = NextSlabHeight(r, c);
                    if (span > floorStorey + 0.01f)
                        return span - FloorSlabThickness;
                    return wallHeight;
                }

                (int Count, float Height) TiersAt(int r, int c)
                {
                    if (hasTallClearance && enclosedFront[r, c])
                        return glass.Tiers(floorStorey - GlassSlabClearance);
                    if (OpenAbove(r, c))
                        return glass.Tiers(openHeight);
                    var span = NextSlabHeight(r, c);
                    if (span > 0.01f)
                        return glass.Tiers(span - GlassSlabClearance);
                    return glass.Tiers(wallHeight);
                }

                if (handrail != null)
                {
                    var fenceGroup = NewGroup("Fences", parent);
                    foreach (
                        var segment in FenceSegments(
                            grid,
                            fenceLayouts[f],
                            narrowFences[f],
                            floorMask
                        )
                    )
                        CreateHandrail(fenceGroup, handrail, kit.HandrailScale, segment);
                }

                // ガラス壁: 見た目は1マス1枚の等倍、当たりは run ごとの薄い箱
                var glassLayout = glassLayouts[f];
                if (glassLayout.Runs.Count > 0)
                {
                    var glassGroup = NewGroup("GlassWalls", parent);
                    for (var i = 0; i < glassLayout.Runs.Count; i++)
                        CreateGlassWall(
                            glassGroup,
                            glass,
                            grid,
                            rows,
                            cols,
                            glassLayout,
                            fenceLayouts[f],
                            map.FaceSides[f],
                            i,
                            wallMat,
                            OpeningWallHeightAt,
                            TiersAt
                        );
                }

                // 扉: 扉モデル + 開口からはみ出したぶんの袖壁・垂れ壁
                var doorGroup = (Transform)null;
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                {
                    if (!IsDoor(grid[r, c]))
                        continue;
                    if (OnPerimeter(f, r, c))
                    {
                        Debug.LogWarning(
                            $"[MapLayoutBuilder] {where} row {r} col {c}: "
                                + $"`{grid[r, c]}` が建物の外周にあります。外周は1枚の壁で覆われるので扉は埋まります。"
                        );
                        continue;
                    }
                    if (doorGroup == null)
                        doorGroup = NewGroup("Doors", parent);
                    var def = Doors.First(d => d.Symbol == grid[r, c]);
                    doorPrefabs.TryGetValue(def.Symbol, out var prefab);
                    var eastWest = IsEastWest(grid, rows, cols, r, c);
                    var facesPositive = FacesPositive(grid, rows, cols, r, c, eastWest);
                    CreateDoor(
                        doorGroup,
                        prefab,
                        def,
                        r,
                        c,
                        eastWest,
                        facesPositive,
                        doorGlassMat,
                        glass,
                        PanelAlong(grid, rows, cols, r, c, eastWest),
                        DoorOffset(grid, rows, cols, glassLayout, map.FaceSides[f], r, c, eastWest),
                        OpeningWallHeightAt(r, c),
                        TiersAt(r, c)
                    );
                }
            }

            // 折り返し階段を1体のモデルで置く建物では、組になった下半分・上半分と踊り場をまとめて置き換える
            var foldingPrefab = kit.FoldingStairs.HasValue
                ? LoadModel(
                    kit.FoldingStairs.Value.Asset,
                    "折り返し階段は半分ずつの階段で作ります。"
                )
                : null;
            var foldingPairs =
                foldingPrefab != null
                    ? FindFoldingPairs(stairCells, grids, b.Name)
                    : new List<FoldingPair>();
            foreach (var p in foldingPairs)
                CreateFoldingStairs(
                    NewGroup("Stairs", floorRoots[p.Lower.LowerFloor]),
                    foldingPrefab,
                    p,
                    floors[p.Lower.UpperFloor].Origin.y - floors[p.Lower.LowerFloor].Origin.y
                );
            bool Folded(StairCells s) =>
                foldingPairs.Any(p => p.Lower.Letter == s.Letter || p.Upper.Letter == s.Letter);

            if (stairs != null)
                foreach (var s in stairCells.Where(s => !Folded(s)))
                {
                    var storey = floors[s.UpperFloor].Origin.y - floors[s.LowerFloor].Origin.y;
                    var group = NewGroup("Stairs", floorRoots[s.LowerFloor]);
                    CreateStairs(
                        group,
                        stairs,
                        kit.Stairs,
                        s,
                        storey * s.RiseFraction,
                        storey * s.BaseFraction
                    );
                    // 踊り場から上る階段は宙に浮くので、下を台で埋める(下の階から潜り込めないように)
                    if (s.BaseFraction > 0f)
                        CreateBox(
                            group,
                            "StairsBase",
                            new RectInt(s.Col0, s.Row0, s.Col1 - s.Col0 + 1, s.Row1 - s.Row0 + 1),
                            storey * s.BaseFraction,
                            storey * s.BaseFraction * 0.5f,
                            wallMat
                        );
                }

            // 踊り場: 上の階との中間の高さの台。天面は床として歩ける(Floor の下に置く)
            for (var f = 0; f < floors.Length; f++)
            {
                var grid = grids[f];
                var rows = grid.GetLength(0);
                var cols = grid.GetLength(1);
                var mask = new bool[rows, cols];
                var any = false;
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                    any |= mask[r, c] =
                        grid[r, c] == Landing
                        // 1体のモデルで置いた折り返し階段の踊り場はモデルに含まれる
                        && !foldingPairs.Any(p =>
                            p.Lower.LowerFloor == f && p.Cells.Contains(new Vector2Int(c, r))
                        );
                if (!any)
                    continue;
                var above = floors
                    .Where(x => x.Origin.y > floors[f].Origin.y + 0.01f)
                    .OrderBy(x => x.Origin.y)
                    .FirstOrDefault();
                var storey =
                    above.Name != null ? above.Origin.y - floors[f].Origin.y : b.StoreyHeight;
                var height = storey * 0.5f;
                var landingRoot = NewGroup("Landings", floorRoots[f]);
                var landingFloor = NewGroup("Floor", landingRoot);
                foreach (var rect in MergeRects(mask, rows, cols))
                {
                    var baseHeight = height - FloorSlabThickness;
                    CreateBox(
                        landingRoot,
                        "LandingBase",
                        rect,
                        baseHeight,
                        baseHeight * 0.5f,
                        wallMat
                    );
                    CreateFloorBox(
                        landingFloor,
                        "Landing",
                        rect,
                        height - FloorSlabThickness * 0.5f,
                        floorMat,
                        wallMat
                    );
                }

                // 踊り場の縁の柵。階高の半分の高さの台なので、壁・階段・踊り場が隣に無い辺から落ちないよう
                // 天面の高さに柵を立てる(図の `-` は下の階の床の高さに立つので、ここでは使えない)
                if (handrail == null)
                    continue;
                Transform landingFences = null;
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                {
                    if (!mask[r, c])
                        continue;
                    foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var nr = r + dr;
                        var nc = c + dc;
                        var n = nr >= 0 && nc >= 0 && nr < rows && nc < cols ? grid[nr, nc] : Void;
                        if (n == Landing || n == '#' || IsPanel(n) || IsStair(n))
                            continue;
                        if (landingFences == null)
                            landingFences = NewGroup("Fences", landingRoot);
                        CreateHandrail(
                            landingFences,
                            handrail,
                            kit.HandrailScale,
                            $"LandingHandrail_{r}_{c}_{dr}_{dc}",
                            new Vector3(Cell * (c + dc * 0.5f), height, Cell * (r + dr * 0.5f)),
                            dr != 0,
                            Cell
                        );
                    }
                }
            }
        }

        /// <summary>
        /// 床を色ごとのマスクに分ける。```floor の図で記号が書かれたマスはその色、それ以外は既定の床。
        /// 知らない記号は既定の床にして警告する。
        /// </summary>
        static List<(bool[,] Mask, Material Mat)> FloorMasksByColor(
            bool[,] floorMask,
            char[,] colors,
            int rows,
            int cols,
            Material defaultMat,
            Dictionary<char, Material> colorMats,
            string where
        )
        {
            var masks = new Dictionary<Material, bool[,]>();
            var unknown = new HashSet<char>();
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (!floorMask[r, c])
                    continue;
                var mat = defaultMat;
                if (
                    colors != null
                    && r < colors.GetLength(0)
                    && c < colors.GetLength(1)
                    && colors[r, c] != Void
                    && colors[r, c] != '.'
                )
                {
                    if (!colorMats.TryGetValue(colors[r, c], out mat))
                    {
                        unknown.Add(colors[r, c]);
                        mat = defaultMat;
                    }
                }
                if (!masks.TryGetValue(mat, out var m))
                    masks[mat] = m = new bool[rows, cols];
                m[r, c] = true;
            }
            if (unknown.Count > 0)
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {where}: 床の色の記号 [{string.Join(", ", unknown)}] は"
                        + "定義に無いので既定の床にします。"
                );
            return masks.Select(kv => (kv.Value, kv.Key)).ToList();
        }

        // ---------------------------------------------------------------- Static

        // 固定物はライトマップに焼き、バッチングとオクルージョンカリングの対象にする
        const StaticEditorFlags SolidFlags =
            StaticEditorFlags.ContributeGI
            | StaticEditorFlags.BatchingStatic
            | StaticEditorFlags.OccluderStatic
            | StaticEditorFlags.OccludeeStatic
            | StaticEditorFlags.ReflectionProbeStatic;

        // 透ける物は奥を隠さず、ベイクで影も落とさない(ガラスの真っ黒な影になる)
        const StaticEditorFlags SeeThroughFlags =
            StaticEditorFlags.BatchingStatic
            | StaticEditorFlags.OccludeeStatic
            | StaticEditorFlags.ReflectionProbeStatic;

        // 柵は不透明でも隙間から奥が見えるので、遮蔽物にはしない(柵越しの物がカメラの位置で消えたり出たりする)
        const StaticEditorFlags FenceFlags = SolidFlags & ~StaticEditorFlags.OccluderStatic;

        /// <summary>
        /// Map 配下の見た目に Static を付ける。動く扉板は外す(Static だと開閉しても描画が動かない)。
        /// ライトマップ用 UV(UV2)の無いメッシュはライトマップに焼けないので、光はライトプローブから受ける。
        /// </summary>
        static void ApplyStaticFlags(GameObject root)
        {
            var moving = new HashSet<Transform>();
            foreach (var door in root.GetComponentsInChildren<SwingDoor>(true))
            {
                var leaf = door.Leaf != null ? door.Leaf : SwingDoor.FindLeaf(door.transform);
                if (leaf != null)
                    moving.Add(leaf);
            }

            int solid = 0,
                seeThrough = 0,
                probeLit = 0,
                skipped = 0;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = renderer.gameObject;
                if (moving.Any(leaf => go.transform.IsChildOf(leaf)))
                {
                    GameObjectUtility.SetStaticEditorFlags(go, 0);
                    skipped++;
                    continue;
                }

                if (IsSeeThrough(renderer))
                {
                    GameObjectUtility.SetStaticEditorFlags(go, SeeThroughFlags);
                    seeThrough++;
                    continue;
                }

                var isFence = go.GetComponentsInParent<Transform>(true)
                    .Any(t => t.name == "Fences");
                GameObjectUtility.SetStaticEditorFlags(go, isFence ? FenceFlags : SolidFlags);
                solid++;
                var hasLightmapUV =
                    go.TryGetComponent<MeshFilter>(out var filter)
                    && filter.sharedMesh != null
                    && filter.sharedMesh.HasVertexAttribute(
                        UnityEngine.Rendering.VertexAttribute.TexCoord1
                    );
                renderer.receiveGI = hasLightmapUV ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
                // Prefab インスタンスは記録しないとシーン保存時に上書きが残らない
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                if (!hasLightmapUV)
                    probeLit++;
            }

            Debug.Log(
                $"[MapLayoutBuilder] Static を付けました: 固定物 {solid}(うちUV2なしでプローブ受光 {probeLit})"
                    + $" / 透ける物 {seeThrough} / 動く扉板 {skipped}"
            );
        }

        // ---------------------------------------------------------------- Layer

        // 床と階段は Ground、それ以外の当たりは Obstacle。プレイヤーの接地判定・カメラの壁避け・
        // 敵の突進や弾の壁判定がこの2つで床と壁を見分ける
        const string GroundLayerName = "Ground";
        const string ObstacleLayerName = "Obstacle";

        /// <summary>
        /// Map 配下の当たりにレイヤーを付ける。トリガー(扉の反応範囲)は Default のまま残す
        /// (カメラや弾が見えない球に当たらないように)。
        /// </summary>
        static void ApplyLayers(GameObject root)
        {
            var ground = LayerMask.NameToLayer(GroundLayerName);
            var obstacle = LayerMask.NameToLayer(ObstacleLayerName);
            if (ground < 0 || obstacle < 0)
            {
                Debug.LogError(
                    $"[MapLayoutBuilder] レイヤー {GroundLayerName} / {ObstacleLayerName} が Tags and Layers にありません。"
                );
                return;
            }

            int groundCount = 0,
                obstacleCount = 0;
            var done = new HashSet<GameObject>();
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                var go = collider.gameObject;
                if (collider.isTrigger || !done.Add(go))
                    continue;

                var isGround = IsUnder(
                    go.transform,
                    t => t.name == "Floor" || t.name.StartsWith("StairsRamp_")
                );
                go.layer = isGround ? ground : obstacle;
                if (isGround)
                    groundCount++;
                else
                    obstacleCount++;
                // Prefab インスタンス(扉板・手すり)は記録しないとシーン保存時に上書きが残らない
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }

            Debug.Log(
                $"[MapLayoutBuilder] レイヤーを付けました: {GroundLayerName} {groundCount} / {ObstacleLayerName} {obstacleCount}"
            );
        }

        static bool IsUnder(Transform t, System.Func<Transform, bool> match)
        {
            for (; t != null; t = t.parent)
                if (match(t))
                    return true;
            return false;
        }

        static bool IsSeeThrough(Renderer renderer) =>
            renderer.sharedMaterials.Any(m =>
                m != null && m.renderQueue > (int)UnityEngine.Rendering.RenderQueue.GeometryLast
            );

        static Transform NewGroup(string name, Transform parent)
        {
            var existing = parent.Find(name);
            if (existing != null)
                return existing;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ---------------------------------------------------------------- 天井

        /// <summary>
        /// 外周壁のある建物の屋根。全階の図の範囲を、外周壁の上端に1枚で蓋をする
        /// (最上階の壁と吹き抜けのガラスもこの高さまで伸びているので、隙間なく閉じる)。
        /// </summary>
        static void CreateRoof(
            Transform root,
            Building b,
            FloorDef[] floors, // 本棟の階だけ
            bool[,] covered,
            int worldRows,
            int worldCols,
            Material mat
        )
        {
            var go = new GameObject(CeilingName);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(
                floors[0].Origin.x,
                floors.Max(f => f.Origin.y) + b.StoreyHeight + PerimeterExtraHeight,
                floors.Min(f => f.Origin.z)
            );
            foreach (var rect in MergeRects(covered, worldRows, worldCols))
                CreateBox(
                    go.transform,
                    CeilingName,
                    rect,
                    FloorSlabThickness,
                    FloorSlabThickness * 0.5f,
                    mat
                );
        }

        /// <summary>
        /// 1つの階の天井。床のあるマスと、壁に囲まれた吹き抜けの上へ全面に張る(上の階へ上る階段の、上り切る側の上だけ開ける)。
        /// 上の階の床板と重ならないよう床板1枚ぶん下げる(重ねると下から上の階の床の裏が見える・ちらつく)。
        /// </summary>
        static void CreateFloorCeiling(
            Transform parent,
            Building b,
            FloorDef[] floors,
            List<char[,]> grids,
            List<StairCells> stairCells,
            int f,
            Material mat
        )
        {
            var grid = grids[f];
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);

            var mask = new bool[rows, cols];
            var outside = OutsideVoid(grid, rows, cols);
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                mask[r, c] = !outside[r, c];

            // この階から上る階段は、上の階で床を抜くマス(上り切る側)の真上だけ開ける。
            // 下り始めの側まで開けると、上の階の床の裏が一段高い天井に見えたり、上の階に床が無い所が筒抜けになったりする
            foreach (var s in stairCells.Where(s => s.LowerFloor == f))
            {
                var dr = Mathf.RoundToInt(
                    (floors[s.UpperFloor].Origin.z - floors[f].Origin.z) / Cell
                );
                var dc = Mathf.RoundToInt(
                    (floors[s.UpperFloor].Origin.x - floors[f].Origin.x) / Cell
                );
                foreach (var h in s.Hole)
                {
                    var r = h.y + dr;
                    var c = h.x + dc;
                    if (r >= 0 && c >= 0 && r < rows && c < cols)
                        mask[r, c] = false;
                }
            }

            var group = NewGroup(CeilingName, parent);
            foreach (var rect in MergeRects(mask, rows, cols))
                CreateBox(
                    group,
                    CeilingName,
                    rect,
                    FloorSlabThickness,
                    b.StoreyHeight - FloorSlabThickness * 1.5f,
                    mat
                );
        }

        /// <summary>
        /// 上の階まで 2 階分空く階(Area01 の 3F)で、上に 4F が無い囲われた教室(北側教室群など)に
        /// 他の 3F 教室と同じ高さ(floorStorey = 16u)の天井板を張り、正面ガラス・扉の上から屋根までを壁で塞ぐ。
        /// 廊下・ホール・図書館・北面外周ガラスに接する体育館などは天井を張らず屋根まで開放する。
        /// 戻り値は「16u 高さで止める正面ガラス・扉」のマスク。
        /// </summary>
        static bool[,] CreateTallFloorRoomCeilings(
            Transform parent,
            Transform wallGroup,
            char[,] grid,
            bool[,] floorMask,
            int rows,
            int cols,
            float floorStorey,
            float floorWallHeight,
            float openHeight,
            bool[] openWallRow,
            System.Func<int, int, bool> openAbove,
            Material mat
        )
        {
            // 廊下・ホール(X/Y/- から繋がる空間)と、北面外周(rows - 2)に接する大空間(体育館など)は屋根まで開放する
            var tallSpace = new bool[rows, cols];
            var queue = new Queue<Vector2Int>();
            bool Passable(int r, int c)
            {
                if (!floorMask[r, c])
                    return false;
                var ch = grid[r, c];
                return ch != '#' && !IsPanel(ch) && !IsDoor(ch);
            }

            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (!Passable(r, c))
                    continue;
                var ch = grid[r, c];
                var isNorthEdge = r == rows - 2 && openWallRow[r];
                var seed = ch == Exit || ch == AutoDoor || ch == Fence || isNorthEdge;
                if (!seed)
                    continue;
                tallSpace[r, c] = true;
                queue.Enqueue(new Vector2Int(c, r));
            }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nr = p.y + dr;
                    var nc = p.x + dc;
                    if (
                        nr < 0
                        || nc < 0
                        || nr >= rows
                        || nc >= cols
                        || tallSpace[nr, nc]
                        || !Passable(nr, nc)
                    )
                        continue;
                    tallSpace[nr, nc] = true;
                    queue.Enqueue(new Vector2Int(nc, nr));
                }
            }

            var roomInterior = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            {
                if (!openWallRow[r])
                    continue;
                for (var c = 0; c < cols; c++)
                    if (Passable(r, c) && openAbove(r, c) && !tallSpace[r, c])
                        roomInterior[r, c] = true;
            }

            var ceilingMask = (bool[,])roomInterior.Clone();
            var enclosedFront = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            {
                if (!openWallRow[r])
                    continue;
                for (var c = 0; c < cols; c++)
                {
                    if (!floorMask[r, c] || !openAbove(r, c))
                        continue;
                    var ch = grid[r, c];
                    if (!IsPanel(ch) && !IsDoor(ch))
                        continue;
                    var facesRoom = false;
                    foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var nr = r + dr;
                        var nc = c + dc;
                        if (nr >= 0 && nc >= 0 && nr < rows && nc < cols && roomInterior[nr, nc])
                            facesRoom = true;
                    }
                    if (!facesRoom)
                        continue;
                    enclosedFront[r, c] = true;
                    ceilingMask[r, c] = true;
                }
            }

            var ceilingGroup = NewGroup(CeilingName, parent);
            foreach (var rect in MergeRects(ceilingMask, rows, cols))
                CreateBox(
                    ceilingGroup,
                    "RoomCeiling",
                    rect,
                    FloorSlabThickness,
                    floorStorey - FloorSlabThickness * 0.5f,
                    mat
                );

            var openHeaderH = openHeight - floorWallHeight;
            if (openHeaderH > 0.01f)
                foreach (var rect in MergeRects(enclosedFront, rows, cols))
                    CreateBox(
                        wallGroup,
                        "HeaderWall",
                        rect,
                        openHeaderH,
                        floorWallHeight + openHeaderH * 0.5f,
                        mat
                    );

            return enclosedFront;
        }

        /// <summary>図の端から床なしのマスだけを伝って行けるマス(建物の外)。壁に囲まれた床なしは吹き抜けとして含めない。</summary>
        static bool[,] OutsideVoid(char[,] grid, int rows, int cols)
        {
            var outside = new bool[rows, cols];
            var queue = new Queue<Vector2Int>();
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                if ((r == 0 || c == 0 || r == rows - 1 || c == cols - 1) && grid[r, c] == Void)
                {
                    outside[r, c] = true;
                    queue.Enqueue(new Vector2Int(c, r));
                }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var r = p.y + dr;
                    var c = p.x + dc;
                    if (
                        r < 0
                        || c < 0
                        || r >= rows
                        || c >= cols
                        || outside[r, c]
                        || grid[r, c] != Void
                    )
                        continue;
                    outside[r, c] = true;
                    queue.Enqueue(new Vector2Int(c, r));
                }
            }
            return outside;
        }

        // ---------------------------------------------------------------- 外周壁

        /// <summary>各階の図の row 0 が、全階を重ねた共通マス目の何行目に来るか。</summary>
        static int[] WorldRowOffsets(FloorDef[] floors)
        {
            var baseZ = floors.Min(f => f.Origin.z);
            var baseX = floors[0].Origin.x;
            if (floors.Any(f => !Mathf.Approximately(f.Origin.x, baseX)))
                Debug.LogWarning(
                    "[MapLayoutBuilder] 階ごとに原点Xが違います。外周壁の列がずれます。"
                );

            var offsets = new int[floors.Length];
            for (var f = 0; f < floors.Length; f++)
                offsets[f] = Mathf.RoundToInt((floors[f].Origin.z - baseZ) / Cell);
            return offsets;
        }

        /// <summary>全階の図をワールドの共通マス目に重ね、どれかの階の図の範囲に入るマスを求める。</summary>
        static bool[,] BuildCoveredMask(
            List<char[,]> grids,
            int[] rowOffsets,
            int worldRows,
            int worldCols
        )
        {
            var covered = new bool[worldRows, worldCols];
            for (var f = 0; f < grids.Count; f++)
            {
                var grid = grids[f];
                for (var r = 0; r < grid.GetLength(0); r++)
                for (var c = 0; c < grid.GetLength(1); c++)
                    covered[r + rowOffsets[f], c] = true;
            }
            return covered;
        }

        /// <summary>
        /// 建物の外気に触れる縁のマスを求める。
        /// 階ごとにZ原点がずれているので、ある階の図の縁が別の階の室内に来ることがある。
        /// そこは外周ではなく普通の壁(階高ぶん)のままにしないと、上階の床を貫いてしまう。
        /// </summary>
        static bool[,] BuildPerimeterMask(bool[,] covered, int worldRows, int worldCols)
        {
            var ring = new bool[worldRows, worldCols];
            for (var r = 0; r < worldRows; r++)
            for (var c = 0; c < worldCols; c++)
            {
                if (!covered[r, c])
                    continue;
                ring[r, c] =
                    r == 0
                    || r == worldRows - 1
                    || c == 0
                    || c == worldCols - 1
                    || !covered[r - 1, c]
                    || !covered[r + 1, c]
                    || !covered[r, c - 1]
                    || !covered[r, c + 1];
            }

            return ring;
        }

        /// <summary>
        /// 外周は最下階の床から最上階の壁の上端までを1枚で作る(上端・下端がフラットになる)。
        /// 出入口 `X` のマスだけは、その階の床から壁の高さ(1階ぶん)までを開ける(隣の建物へ抜ける開口)。
        /// 自動ドア `Y` のマスは、その階の床から扉の高さまでを開けて開かない自動ドアを置く(通れない)。
        /// </summary>
        static void CreatePerimeterWall(
            Transform root,
            Building b,
            FloorDef[] floors, // 本棟の階だけ(grids / rowOffsets と同じ並び)
            List<char[,]> grids,
            int[] rowOffsets,
            bool[,] perimeter,
            bool[,] covered, // どれかの階の図が覆うマス(外周の外側を見分ける)
            Dictionary<Vector2Int, PerimeterGlass> glassCells,
            int worldRows,
            int worldCols,
            Material mat,
            Material glassFrameMat,
            Material glassPaneMat
        )
        {
            var bottomY = floors.Min(f => f.Origin.y);
            var topY = floors.Max(f => f.Origin.y) + b.StoreyHeight + PerimeterExtraHeight;
            var height = topY - bottomY;

            var go = new GameObject("Perimeter");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(
                floors[0].Origin.x,
                bottomY,
                floors.Min(f => f.Origin.z)
            );

            // 出入口・自動ドアのマス → その階の床の高さ
            var exits = new Dictionary<Vector2Int, float>();
            var autoDoors = new Dictionary<int, bool[,]>(); // 階 → 自動ドアのマス(外周の座標)
            for (var f = 0; f < grids.Count; f++)
            for (var r = 0; r < grids[f].GetLength(0); r++)
            for (var c = 0; c < grids[f].GetLength(1); c++)
            {
                var ch = grids[f][r, c];
                if (ch != Exit && ch != AutoDoor)
                    continue;
                var cell = new Vector2Int(c, r + rowOffsets[f]);
                if (!perimeter[cell.y, cell.x])
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {floors[f].Name} row {r} col {c}: "
                            + $"`{ch}` が外周にありません(外周以外では普通の床として扱います)。"
                    );
                    continue;
                }
                exits[cell] = floors[f].Origin.y;
                if (ch == AutoDoor)
                {
                    if (!autoDoors.TryGetValue(f, out var mask))
                        autoDoors[f] = mask = new bool[worldRows, worldCols];
                    mask[cell.y, cell.x] = true;
                }
            }

            // 自動ドアは連続する `Y` ごとに1枚。扉の高さ(幅に合わせた倍率で決まる)を開口の上端にする。
            // 外周のガラス面の途中にある扉は、ガラス面の一部として扱う(扉の上も同じガラスの格子が続き、
            // 扉の両脇は方立、扉の上端は無目で受ける)。厚い外周壁の塊が扉の上に残ると、黒いガラス面の中で
            // そこだけ柱が立ったように浮くため
            glassCells = new Dictionary<Vector2Int, PerimeterGlass>(glassCells);
            // ガラス面の開口(自動ドア・出入口) → 上端(外周壁のローカル)と通行可否
            var glassDoorTops = new Dictionary<Vector2Int, (float Top, bool Passable)>();
            var autoDoorTops = new Dictionary<Vector2Int, float>();
            var autoDoorPrefab =
                autoDoors.Count > 0
                    ? LoadModel(AutoDoorAsset, "`Y` は当たりだけになります。")
                    : null;
            foreach (var (f, mask) in autoDoors)
            foreach (var rect in MergeRects(mask, worldRows, worldCols))
            {
                var floorY = floors[f].Origin.y;
                var glass = GlassBesideDoor(rect, glassCells, floorY);
                var doorBottom = floorY - bottomY;
                // 扉の高さ。ガラス面では1段目の無目の下端(扉の頭をガラスの格子にそろえる)、外周壁では1階ぶんの壁の高さ
                var doorHeight = glass.HasValue
                    ? GlassTierHeight(glass.Value, topY) - PerimeterFrameWidth * 0.5f
                    : b.WallHeight;
                CreateAutoDoor(
                    go.transform,
                    autoDoorPrefab,
                    rect,
                    perimeter,
                    covered,
                    doorBottom,
                    glass.HasValue ? PerimeterFrameWidth : 0f,
                    doorHeight
                );
                for (var r = rect.yMin; r < rect.yMax; r++)
                for (var c = rect.xMin; c < rect.xMax; c++)
                {
                    var cell = new Vector2Int(c, r);
                    autoDoorTops[cell] = doorHeight;
                    if (!glass.HasValue)
                        continue;
                    glassCells[cell] = glass.Value;
                    glassDoorTops[cell] = (doorBottom + doorHeight, false);
                    exits.Remove(cell); // 扉の上下はガラス面のほうで埋める
                }
            }

            // 出入口 `X` も、両脇に同じ階から始まる外周ガラスがあればガラス面の通行可能な開口として組み込む
            var exitByFloor = new Dictionary<float, bool[,]>();
            foreach (var (cell, floorY) in exits)
            {
                if (!exitByFloor.TryGetValue(floorY, out var mask))
                    exitByFloor[floorY] = mask = new bool[worldRows, worldCols];
                mask[cell.y, cell.x] = true;
            }
            foreach (var (floorY, mask) in exitByFloor)
            foreach (var rect in MergeRects(mask, worldRows, worldCols))
            {
                var glass = GlassBesideDoor(rect, glassCells, floorY);
                if (!glass.HasValue)
                    continue;
                var openBottom = floorY - bottomY;
                var openHeight = GlassTierHeight(glass.Value, topY) - PerimeterFrameWidth * 0.5f;
                for (var r = rect.yMin; r < rect.yMax; r++)
                for (var c = rect.xMin; c < rect.xMax; c++)
                {
                    var cell = new Vector2Int(c, r);
                    glassCells[cell] = glass.Value;
                    glassDoorTops[cell] = (openBottom + openHeight, true);
                    exits.Remove(cell);
                }
            }

            var full = (bool[,])perimeter.Clone();
            foreach (var cell in exits.Keys)
                full[cell.y, cell.x] = false;
            foreach (var cell in glassCells.Keys)
                full[cell.y, cell.x] = false;

            var rects = MergeRects(full, worldRows, worldCols);
            foreach (var rect in rects)
                CreateBox(go.transform, "Perimeter", rect, height, height * 0.5f, mat);

            foreach (var (cell, floorY) in exits)
            {
                var rect = new RectInt(cell.x, cell.y, 1, 1);
                var below = floorY - FloorSlabThickness - bottomY;
                if (below > 0.01f)
                    CreateBox(go.transform, "PerimeterBelowExit", rect, below, below * 0.5f, mat);

                // 開口は1階ぶんの壁の高さ(自動ドアは扉の高さ)まで。その上(外周壁を伸ばしたぶん)は塞ぐ
                var openTop =
                    floorY
                    + (autoDoorTops.TryGetValue(cell, out var doorTop) ? doorTop : b.WallHeight)
                    - bottomY;
                var above = height - openTop;
                if (above > 0.01f)
                    CreateBox(
                        go.transform,
                        "PerimeterAboveExit",
                        rect,
                        above,
                        openTop + above * 0.5f,
                        mat
                    );
            }

            CreatePerimeterGlass(
                go.transform,
                glassCells,
                glassDoorTops,
                perimeter,
                bottomY,
                topY,
                mat,
                glassFrameMat,
                glassPaneMat
            );

            Debug.Log(
                $"[MapLayoutBuilder] 外周壁: {worldCols} × {worldRows} マスの縁を高さ {height} "
                    + $"(Y {bottomY} 〜 {topY}) で {rects.Count} 個にまとめました"
                    + (exits.Count > 0 ? $"(出入口 {exits.Count} マス)" : "")
                    + (glassCells.Count > 0 ? $"(ガラス {glassCells.Count} マス)" : "")
                    + "。"
            );
        }

        /// <summary>外周の縁に置いたガラス `$` の1マスぶんの高さの範囲(ワールドY)。</summary>
        readonly struct PerimeterGlass
        {
            public readonly float Bottom; // その階の床面
            public readonly float Top; // 上の階に壁があればその階の床板の下面。無ければ無限大(外周壁の上端まで)

            public PerimeterGlass(float bottom, float top)
            {
                Bottom = bottom;
                Top = top;
            }
        }

        /// <summary>
        /// 自動ドア(<paramref name="door"/>、外周の座標)の連なりの両端の先に、同じ階の床から始まる外周のガラスがあれば
        /// その高さの範囲を返す(扉をそのガラス面に組み込む)。無ければ null(外周壁に開口を開ける)。
        /// </summary>
        static PerimeterGlass? GlassBesideDoor(
            RectInt door,
            Dictionary<Vector2Int, PerimeterGlass> glassCells,
            float floorY
        )
        {
            var ends =
                door.width >= door.height
                    ? new[]
                    {
                        new Vector2Int(door.xMin - 1, door.yMin),
                        new Vector2Int(door.xMax, door.yMin),
                    }
                    : new[]
                    {
                        new Vector2Int(door.xMin, door.yMin - 1),
                        new Vector2Int(door.xMin, door.yMax),
                    };
            foreach (var end in ends)
                if (glassCells.TryGetValue(end, out var g) && Mathf.Abs(g.Bottom - floorY) < 0.01f)
                    return g;
            return null;
        }

        /// <summary>外周のガラス面の1段の高さ(<see cref="CreateGlassFacade"/> と同じ割り方)。</summary>
        static float GlassTierHeight(PerimeterGlass g, float topY)
        {
            var height = Mathf.Min(g.Top, topY) - g.Bottom;
            return height / Mathf.Max(1, Mathf.RoundToInt(height / PerimeterPaneSize));
        }

        // 外周のガラスのマス目の目安。階高と同じにして、横の枠が各階の床の高さに来るようにする。
        // 面の長さ・高さをこの大きさに近い枚数で割り切るので、1枚はほぼ正方形になる
        const float PerimeterPaneSize = 8f;
        const float PerimeterFrameWidth = 0.4f; // 外周のガラスの枠(方立・無目)の太さ

        // 外周のガラス板を枠の面から奥へ下げる量(表裏それぞれ)。面がそろうと枠とガラスの境目に段差も影も
        // できず平らに見えるので、ほんの少しだけ引っ込めて枠を浮かせる
        const float PerimeterPaneInset = 0.25f;

        /// <summary>
        /// 外周の縁にある `$` を集める。外周は全階を貫く1枚の壁なので、ガラスはその階の床から
        /// 上の階がそのマスを覆うまで(覆わなければ外周壁の上端まで)を通しで置く。
        /// 同じマスを複数の階が `$` にしていれば、いちばん下の階から伸ばす。
        /// </summary>
        static Dictionary<Vector2Int, PerimeterGlass> CollectPerimeterGlass(
            FloorDef[] floors, // 本棟の階だけ(grids / rowOffsets と同じ並び)
            List<char[,]> grids,
            int[] rowOffsets,
            bool[,] perimeter
        )
        {
            var cells = new Dictionary<Vector2Int, PerimeterGlass>();
            var order = Enumerable
                .Range(0, floors.Length)
                .OrderBy(f => floors[f].Origin.y)
                .ToArray();
            foreach (var f in order)
            {
                var grid = grids[f];
                for (var r = 0; r < grid.GetLength(0); r++)
                for (var c = 0; c < grid.GetLength(1); c++)
                {
                    var cell = new Vector2Int(c, r + rowOffsets[f]);
                    if (
                        !IsPanel(grid[r, c])
                        || !perimeter[cell.y, cell.x]
                        || cells.ContainsKey(cell)
                    )
                        continue;

                    // 上の階でこのマスがガラスでなければ、そこから上は外周壁のまま
                    var top = float.PositiveInfinity;
                    foreach (var u in order.Where(u => floors[u].Origin.y > floors[f].Origin.y))
                    {
                        var ur = cell.y - rowOffsets[u];
                        var ug = grids[u];
                        if (ur < 0 || ur >= ug.GetLength(0) || c >= ug.GetLength(1))
                            continue;
                        if (IsPanel(ug[ur, c]))
                            continue;
                        top = floors[u].Origin.y - FloorSlabThickness;
                        break;
                    }
                    cells[cell] = new PerimeterGlass(floors[f].Origin.y, top);
                }
            }
            return cells;
        }

        /// <summary>
        /// 外周の縁のガラス。外周壁と同じく<b>1マスまるごとの厚み(4u)</b>で、枠もガラス板も
        /// その厚みの箱で組む(`$` のモデルを伸ばすと、モデルのガラス板は 0.03u しかないので枠の中で凹む)。
        /// 連続するマスを1枚の面にまとめ、面全体を <see cref="PerimeterPaneSize"/> 角ほどのマス目に割る。
        /// 当たりは面ごとの箱。ガラスの上下で外周壁が続くところ(下の階・上の階がガラスでない所)は外周壁の箱で埋める。
        /// </summary>
        static void CreatePerimeterGlass(
            Transform parent,
            Dictionary<Vector2Int, PerimeterGlass> cells,
            Dictionary<Vector2Int, (float Top, bool Passable)> doorTops, // ガラス面の開口 → 上端と通行可否
            bool[,] perimeter,
            float bottomY,
            float topY,
            Material wallMat,
            Material frameMat,
            Material paneMat
        )
        {
            if (cells.Count == 0)
                return;
            var rows = perimeter.GetLength(0);
            var cols = perimeter.GetLength(1);

            // 外周の縁は1マス幅の輪なので、東西の隣も縁なら東西に延びる壁
            bool OnRing(int r, int c) =>
                r >= 0 && c >= 0 && r < rows && c < cols && perimeter[r, c];
            bool EastWest(Vector2Int cell) =>
                OnRing(cell.y, cell.x - 1) || OnRing(cell.y, cell.x + 1);

            foreach (var (cell, g) in cells)
            {
                var rect = new RectInt(cell.x, cell.y, 1, 1);
                var below = g.Bottom - FloorSlabThickness - bottomY;
                if (below > 0.01f)
                    CreateBox(parent, "PerimeterBelowGlass", rect, below, below * 0.5f, wallMat);
                var top = Mathf.Min(g.Top, topY);
                var above = topY - top;
                if (above > 0.01f)
                    CreateBox(
                        parent,
                        "PerimeterAboveGlass",
                        rect,
                        above,
                        top - bottomY + above * 0.5f,
                        wallMat
                    );
            }

            // 同じ線上で高さの範囲が同じマスを、途切れずに続くところごとに1枚の面にする
            var lines = cells.GroupBy(kv =>
            {
                var eastWest = EastWest(kv.Key);
                return (
                    eastWest,
                    Line: eastWest ? kv.Key.y : kv.Key.x,
                    kv.Value.Bottom,
                    Top: Mathf.Min(kv.Value.Top, topY)
                );
            });
            foreach (var line in lines)
            {
                var along = line.Select(kv => line.Key.eastWest ? kv.Key.x : kv.Key.y)
                    .OrderBy(i => i)
                    .ToList();
                for (int s = 0, e = 1; e <= along.Count; e++)
                {
                    if (e < along.Count && along[e] == along[e - 1] + 1)
                        continue;

                    // この面に組み込む自動ドア・出入口。連続するマスごとに1つの開口
                    var openings = new List<(float From, float To, float Top, bool Passable)>();
                    for (var i = s; i < e; i++)
                    {
                        var cell = line.Key.eastWest
                            ? new Vector2Int(along[i], line.Key.Line)
                            : new Vector2Int(line.Key.Line, along[i]);
                        if (!doorTops.TryGetValue(cell, out var door))
                            continue;
                        var lo = Cell * along[i] - Cell * 0.5f;
                        var hi = Cell * along[i] + Cell * 0.5f;
                        if (
                            openings.Count > 0
                            && Mathf.Abs(openings[^1].To - lo) < 0.01f
                            && openings[^1].Passable == door.Passable
                        )
                            openings[^1] = (openings[^1].From, hi, openings[^1].Top, door.Passable);
                        else
                            openings.Add((lo, hi, door.Top, door.Passable));
                    }

                    CreateGlassFacade(
                        parent,
                        line.Key.eastWest,
                        Cell * line.Key.Line,
                        Cell * along[s] - Cell * 0.5f,
                        Cell * along[e - 1] + Cell * 0.5f,
                        line.Key.Bottom - bottomY,
                        line.Key.Top - bottomY,
                        openings,
                        frameMat,
                        paneMat
                    );
                    s = e;
                }
            }
        }

        /// <summary>
        /// 外周のガラスの面1枚。枠(方立・無目)は奥行き1マス、ガラス板は表裏を <see cref="PerimeterPaneInset"/> ずつ
        /// 引っ込めた箱で組む。
        /// 位置は親(外周壁)のローカル。from/to は面の延びる向きの両端、bottom/top は高さの両端。
        /// <paramref name="openings"/> は面に組み込む自動ドアの開口(延びる向きの範囲と扉の上端)。開口の両端に必ず
        /// 方立が来るよう、縦の割り付けは開口の端で区切ってから区間ごとに <see cref="PerimeterPaneSize"/> 前後で割る
        /// (面全体を等分すると方立が扉の枠と少しずれて二重線に見える)。開口は扉の上端に無目を渡し、その上は
        /// ほかの列と同じガラス、その下は枠もガラスも置かない(扉のモデルが入る)。
        /// </summary>
        static void CreateGlassFacade(
            Transform parent,
            bool eastWest,
            float line,
            float from,
            float to,
            float bottom,
            float top,
            List<(float From, float To, float Top, bool Passable)> openings,
            Material frameMat,
            Material paneMat
        )
        {
            var height = top - bottom;
            var name = eastWest
                ? $"PerimeterGlass_{from:0}_{line:0}"
                : $"PerimeterGlass_{line:0}_{from:0}";
            var facade = new GameObject(name).transform;
            facade.SetParent(parent, false);

            void Box(string part, float a0, float a1, float y0, float y1, float depth, Material mat)
            {
                if (a1 - a0 < 0.001f || y1 - y0 < 0.001f)
                    return;
                var center = new Vector3((a0 + a1) * 0.5f, (y0 + y1) * 0.5f, line);
                var size = new Vector3(a1 - a0, y1 - y0, depth);
                if (!eastWest)
                {
                    center = new Vector3(center.z, center.y, center.x);
                    size = new Vector3(size.z, size.y, size.x);
                }
                var go = CreateFiller(facade, part, center, size, mat);
                // 当たりは面ごとの箱1つにまとめる
                if (go != null)
                    Object.DestroyImmediate(go.GetComponent<Collider>());
            }

            var half = PerimeterFrameWidth * 0.5f;

            // 縦の割り付け(方立の芯の位置)。開口はそれ自体で1列、そのほかの区間は 8u 前後で等分する
            var edges = new List<float> { from };
            var doorColumn = new List<float>(); // 列ごとの扉の上端(扉の無い列は bottom)
            void Divide(float end)
            {
                var start = edges[^1];
                var n = Mathf.Max(1, Mathf.RoundToInt((end - start) / PerimeterPaneSize));
                for (var i = 1; i <= n; i++)
                {
                    edges.Add(i == n ? end : start + (end - start) * i / n);
                    doorColumn.Add(bottom);
                }
            }
            foreach (var o in openings.OrderBy(o => o.From))
            {
                if (o.From - edges[^1] > 0.01f)
                    Divide(o.From);
                edges.Add(o.To);
                doorColumn.Add(o.Top);
            }
            if (to - edges[^1] > 0.01f)
                Divide(to);
            var columns = doorColumn.Count;

            var tiers = Mathf.Max(1, Mathf.RoundToInt(height / PerimeterPaneSize));
            var paneHeight = height / tiers;

            // 枠の芯の位置。両端の枠は面の内側に収める(外へ出すと隣の外周壁・床にめり込む)
            float Mullion(int i) =>
                i == 0 ? from + half
                : i == columns ? to - half
                : edges[i];
            float Transom(int j) =>
                j == 0 ? bottom + half
                : j == tiers ? top - half
                : bottom + paneHeight * j;

            for (var i = 0; i <= columns; i++)
            {
                var x = Mullion(i);
                Box($"Mullion_{i}", x - half, x + half, bottom, top, Cell, frameMat);
            }

            // 横の枠。扉の高さより下は開口の列を飛ばす(床の高さの無目が扉の足元を横切らないように)
            for (var j = 0; j <= tiers; j++)
            {
                var y = Transom(j);
                for (int i = 0, run = 0; i <= columns; i++)
                {
                    if (i < columns && doorColumn[i] <= y - half + 0.01f)
                        continue;
                    if (i > run)
                        Box(
                            $"Transom_{j}_{run}",
                            Mullion(run) - (run == 0 ? half : 0f),
                            Mullion(i) + (i == columns ? half : 0f),
                            y - half,
                            y + half,
                            Cell,
                            frameMat
                        );
                    run = i + 1;
                }
            }

            // 開口の上端の無目。扉の頭に載せる(扉の枠と重ねない)。扉の頭が横の枠にそろっていればそれで受ける
            bool OnTransom(float y) =>
                Enumerable.Range(0, tiers + 1).Any(j => Mathf.Abs(Transom(j) - half - y) < 0.01f);
            for (var i = 0; i < columns; i++)
                if (doorColumn[i] > bottom && !OnTransom(doorColumn[i]))
                    Box(
                        $"DoorHead_{i}",
                        Mullion(i) + half,
                        Mullion(i + 1) - half,
                        doorColumn[i],
                        doorColumn[i] + PerimeterFrameWidth,
                        Cell,
                        frameMat
                    );

            for (var i = 0; i < columns; i++)
            for (var j = 0; j < tiers; j++)
            {
                var y0 = Transom(j) + half;
                var y1 = Transom(j + 1) - half;
                if (doorColumn[i] > bottom)
                    y0 = Mathf.Max(y0, doorColumn[i] + PerimeterFrameWidth);
                Box(
                    $"Pane_{i}_{j}",
                    Mullion(i) + half,
                    Mullion(i + 1) - half,
                    y0,
                    y1,
                    Cell - PerimeterPaneInset * 2f,
                    paneMat
                );
            }

            void AddColliderBox(string colName, float a0, float a1, float y0, float y1)
            {
                if (a1 - a0 < 0.01f || y1 - y0 < 0.01f)
                    return;
                var go = new GameObject(colName);
                go.transform.SetParent(facade, false);
                go.transform.localPosition = eastWest
                    ? new Vector3((a0 + a1) * 0.5f, (y0 + y1) * 0.5f, line)
                    : new Vector3(line, (y0 + y1) * 0.5f, (a0 + a1) * 0.5f);
                go.AddComponent<BoxCollider>().size = eastWest
                    ? new Vector3(a1 - a0, y1 - y0, Cell)
                    : new Vector3(Cell, y1 - y0, a1 - a0);
            }

            var passables = openings.Where(o => o.Passable).OrderBy(o => o.From).ToList();
            if (passables.Count == 0)
            {
                AddColliderBox("Collider", from, to, bottom, top);
                return;
            }
            var cursor = from;
            for (var i = 0; i < passables.Count; i++)
            {
                var o = passables[i];
                AddColliderBox($"Collider_{i}", cursor, o.From, bottom, top);
                AddColliderBox($"ColliderAbove_{i}", o.From, o.To, o.Top, top);
                cursor = o.To;
            }
            AddColliderBox($"Collider_{passables.Count}", cursor, to, bottom, top);
        }

        static GameObject CreateBox(
            Transform parent,
            string name,
            RectInt rect,
            float height,
            float centerY,
            Material mat
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"{name}_{rect.x}_{rect.y}";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(
                Cell * (rect.x + (rect.width - 1) * 0.5f),
                centerY,
                Cell * (rect.y + (rect.height - 1) * 0.5f)
            );
            go.transform.localScale = new Vector3(Cell * rect.width, height, Cell * rect.height);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>
        /// 床板。柄が板の大きさで伸び縮みせず隣の板とも途切れないよう、UV をワールド座標から付け直す。
        /// 下から見上げる裏面には床の柄を付けず、<paramref name="undersideMat"/>(天井と同じ壁の材質)にする。
        /// </summary>
        static void CreateFloorBox(
            Transform parent,
            string name,
            RectInt rect,
            float centerY,
            Material mat,
            Material undersideMat
        )
        {
            var minX = Cell * (rect.x - 0.5f);
            var maxX = Cell * (rect.x + rect.width - 0.5f);
            var minZ = Cell * (rect.y - 0.5f);
            var maxZ = Cell * (rect.y + rect.height - 0.5f);
            CreateFloorBoxBounds(
                parent,
                $"{name}_{rect.x}_{rect.y}",
                minX,
                maxX,
                minZ,
                maxZ,
                centerY,
                mat,
                undersideMat
            );
        }

        /// <summary>ローカル XZ 範囲を直接指定して床板を作る(マス境界より細かい仕切りに境目を合わせるときに使う)。</summary>
        static void CreateFloorBoxBounds(
            Transform parent,
            string name,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float centerY,
            Material mat,
            Material undersideMat
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(
                (minX + maxX) * 0.5f,
                centerY,
                (minZ + maxZ) * 0.5f
            );
            go.transform.localScale = new Vector3(maxX - minX, FloorSlabThickness, maxZ - minZ);
            var filter = go.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = go.name;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
                uv[i] = WorldUV(
                    go.transform.TransformPoint(vertices[i]),
                    normals[i],
                    FloorPatternSize
                );
            mesh.uv = uv;
            mesh.RecalculateTangents(); // 法線マップの向きを新しい UV に合わせる
            SplitUnderside(mesh);
            filter.sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat, undersideMat };
        }

        /// <summary>床のマスクから、吹き抜けに立つガラス(<see cref="FreestandingGlassMask"/>)のマスを除いた写しを返す。</summary>
        static bool[,] WithoutFreestandingGlass(char[,] grid, bool[,] floorMask, LineLayout layout)
        {
            var freestanding = FreestandingGlassMask(grid, floorMask, layout);
            var result = (bool[,])floorMask.Clone();
            for (var r = 0; r < result.GetLength(0); r++)
            for (var c = 0; c < result.GetLength(1); c++)
                result[r, c] &= !freestanding[r, c];
            return result;
        }

        /// <summary>
        /// 直交方向の両隣に床が無い孤立したガラス壁(`$` など)のマスを返す。
        /// 吹き抜けに面する縦ガラスの下に 4u 幅の床板が浮くのを防ぐため、床板の生成マスクから除く。
        /// </summary>
        static bool[,] FreestandingGlassMask(char[,] grid, bool[,] floorMask, LineLayout layout)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var mask = new bool[rows, cols];

            bool HasSideFloor(int r, int c, bool checkMask) =>
                r >= 0
                && c >= 0
                && r < rows
                && c < cols
                && floorMask[r, c]
                && (!checkMask || !mask[r, c]);

            // 1回目で両隣が床なしの孤立ガラスを拾い、2回目で外周ガラスが孤立ガラスだけに接する角も除く
            for (var pass = 0; pass < 2; pass++)
            {
                var checkMask = pass > 0;
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                {
                    if (!IsPanel(grid[r, c]) || !floorMask[r, c] || mask[r, c])
                        continue;
                    var idx = layout.RunOfCell[r, c];
                    if (idx < 0)
                        continue;
                    var dr = layout.Horizontals[idx] ? 1 : 0;
                    var dc = layout.Horizontals[idx] ? 0 : 1;
                    if (
                        !HasSideFloor(r - dr, c - dc, checkMask)
                        && !HasSideFloor(r + dr, c + dc, checkMask)
                    )
                        mask[r, c] = true;
                }
            }
            return mask;
        }

        /// <summary>
        /// 講堂の段々床(棚田状)と当たりを作る。各段は上面に床材、蹴上げと裏面に壁材を貼る。
        /// 各段の箱はこの階の床板の下面(-FloorSlabThickness)まで伸ばし、底の平らな1つの塊に見せる
        /// (段の厚みだけだと、横や下の階から見たとき段の裏がのこぎり状に宙に浮いて見えるため)。
        /// 段の上は平らな当たりのまま残し、各段の手前にだけ短いスロープ当たりを置いて
        /// StepOffset(0.25u) を超える蹴上げでも滑らかに昇降できるようにする。
        /// </summary>
        static void CreateAuditorium(
            Transform parent,
            string name,
            AuditoriumDef def,
            float rise,
            Material floorMat,
            Material undersideMat
        )
        {
            if (def.Steps <= 0 || rise <= 0.01f)
                return;

            var minX = Cell * (def.ColMin - 0.5f);
            var maxX = Cell * (def.ColMax + 0.5f);
            var minZ = Cell * (def.RowMin - 0.5f);
            var maxZ = Cell * (def.RowMax + 0.5f);
            var cx = (minX + maxX) * 0.5f;
            var cz = (minZ + maxZ) * 0.5f;
            var sx = maxX - minX;
            var sz = maxZ - minZ;

            var yaw = def.Up switch
            {
                StairDir.North => 0f,
                StairDir.East => 90f,
                StairDir.South => 180f,
                _ => 270f,
            };
            var eastWest = def.Up is StairDir.East or StairDir.West;
            var width = eastWest ? sz : sx;
            var run = eastWest ? sx : sz;
            var basePos = def.Up switch
            {
                StairDir.North => new Vector3(cx, 0f, minZ),
                StairDir.South => new Vector3(cx, 0f, maxZ),
                StairDir.East => new Vector3(minX, 0f, cz),
                _ => new Vector3(maxX, 0f, cz),
            };
            var heading = Quaternion.Euler(0f, yaw, 0f);

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(basePos, heading);

            var tread = run / def.Steps;
            var stepRise = rise / def.Steps;
            // CharacterController の SlopeLimit(45°)・NavMesh 上限より十分緩い約 35° の短いスロープ
            var rampRun = Mathf.Min(tread * 0.4f, stepRise * 1.4f);
            var rampLen = Mathf.Sqrt(rampRun * rampRun + stepRise * stepRise);
            var rampPitch = -Mathf.Atan2(stepRise, rampRun) * Mathf.Rad2Deg;

            for (var k = 0; k < def.Steps; k++)
            {
                var topY = (k + 1) * stepRise;
                var stepHeight = topY + FloorSlabThickness;
                CreateAuditoriumStep(
                    root.transform,
                    $"Step_{k:00}",
                    $"{name}_Step_{k:00}",
                    new Vector3(0f, topY - stepHeight * 0.5f, (k + 0.5f) * tread),
                    new Vector3(width, stepHeight, tread),
                    floorMat,
                    undersideMat
                );

                var rampGo = new GameObject($"Ramp_{k:00}");
                rampGo.transform.SetParent(root.transform, false);
                rampGo.transform.SetLocalPositionAndRotation(
                    new Vector3(0f, (k + 0.5f) * stepRise + RampLift, k * tread - rampRun * 0.5f),
                    Quaternion.Euler(rampPitch, 0f, 0f)
                );
                var ramp = rampGo.AddComponent<BoxCollider>();
                ramp.center = new Vector3(0f, -FloorSlabThickness * 0.5f, 0f);
                ramp.size = new Vector3(width, FloorSlabThickness, rampLen);
            }
        }

        /// <summary>講堂の1段ぶんの箱を作り、上面に床材・側面と裏面に壁材を貼る。</summary>
        static void CreateAuditoriumStep(
            Transform parent,
            string name,
            string meshName,
            Vector3 localPosition,
            Vector3 localScale,
            Material floorMat,
            Material undersideMat
        )
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            var filter = go.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.name = meshName;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
                uv[i] = WorldUV(
                    go.transform.TransformPoint(vertices[i]),
                    go.transform.TransformDirection(normals[i]),
                    FloorPatternSize
                );
            mesh.uv = uv;
            mesh.RecalculateTangents();
            SplitUnderside(mesh);
            filter.sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { floorMat, undersideMat };
        }

        /// <summary>
        /// 上面(床の柄を貼る面)以外の三角形(裏面と側面)を 2 つ目のサブメッシュへ分ける。
        /// </summary>
        static void SplitUnderside(Mesh mesh)
        {
            var normals = mesh.normals;
            var triangles = mesh.triangles;
            var faces = new List<int>();
            var underside = new List<int>();
            for (var i = 0; i < triangles.Length; i += 3)
                (normals[triangles[i]].y < 0.5f ? underside : faces).AddRange(
                    new[] { triangles[i], triangles[i + 1], triangles[i + 2] }
                );
            mesh.subMeshCount = 2;
            mesh.SetTriangles(faces, 0);
            mesh.SetTriangles(underside, 1);
        }

        /// <summary>
        /// 面の向きに合わせてワールド座標を投影した UV(柄 1 枚が patternSize 四方)。
        /// 上下の面は XZ、X 向きの面は ZY、Z 向きの面は XY を使う。
        /// </summary>
        public static Vector2 WorldUV(Vector3 position, Vector3 normal, float patternSize)
        {
            var x = Mathf.Abs(normal.x);
            var y = Mathf.Abs(normal.y);
            var z = Mathf.Abs(normal.z);
            var uv =
                y >= x && y >= z ? new Vector2(position.x, position.z)
                : x >= z ? new Vector2(position.z, position.y)
                : (Vector2)position;
            return uv / patternSize;
        }

        /// <summary>1つの階の柵の線。床を張らない列(<paramref name="narrow"/>)は歩ける床の縁に、ほかは列ごとに引く。</summary>
        static IEnumerable<LineSegment> FenceSegments(
            char[,] grid,
            LineLayout layout,
            HashSet<int> narrow,
            bool[,] hasFloor
        ) =>
            Enumerable
                .Range(0, layout.Runs.Count)
                .SelectMany(i =>
                    narrow.Contains(i)
                        ? FloorEdgeFenceSegments(grid, layout, i, hasFloor)
                        : FenceRunSegments(grid, layout, i, hasFloor)
                );

        /// <summary>
        /// 柵。ガラス壁と同じ扱いで、床の縁に接している列は<b>縁へ寄せ</b>、
        /// 直角に折れる角は<b>相手の列の面まで届く柵</b>で継ぐ(継がないと角が 2〜4u 空く)。
        /// </summary>
        static IEnumerable<LineSegment> FenceRunSegments(
            char[,] grid,
            LineLayout layout,
            int runIndex,
            bool[,] hasFloor
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var run = layout.Runs[runIndex];
            var horizontal = layout.Horizontals[runIndex];
            var offset = layout.Offsets[runIndex];

            for (var i = 0; i < run.Length; i++)
            {
                var row = run.Row + (horizontal ? 0 : i);
                var col = run.Col + (horizontal ? i : 0);
                var axis = horizontal ? Cell * row : Cell * col;

                // 列の端のマスが直交する列の角になっているときは、相手の列の面で止める。
                // マスの端まで置くと、相手が縁へ寄っているぶん角の外へはみ出す(最大1マス)
                var from = -Cell * 0.5f;
                var to = Cell * 0.5f;
                if (run.Length > 1 && (i == 0 || i == run.Length - 1))
                {
                    var perp = PerpendicularRun(layout, grid, rows, cols, row, col, horizontal);
                    if (perp >= 0)
                    {
                        if (i == 0)
                            from = layout.Offsets[perp];
                        else
                            to = layout.Offsets[perp];
                    }
                }

                // 1マス = 1本。列の長さいっぱいに1本を引き伸ばすと、区間ごとに桟の間隔が
                // まるで変わってしまう(南の縁 256u = 42倍 / 吹き抜け 52u = 8.5倍 …)。
                // マス単位に切って全部同じ縮尺(4 / 6.09)で置けば、どこも同じ見た目になる。
                var along = (from + to) * 0.5f;
                if (to - from > 0.01f)
                    yield return new LineSegment(
                        "Handrail",
                        row,
                        col,
                        horizontal,
                        new Vector2(
                            Cell * col + (horizontal ? along : offset),
                            Cell * row + (horizontal ? offset : along)
                        ),
                        to - from
                    );

                // 列の端の先に床が無ければ、端にも柵を立てる(1マスの柵は1辺にしか立たないので、
                // 角になった端から落ちられる)。先が柵・床なら不要
                foreach (var end in new[] { -1, 1 })
                {
                    if (end == -1 ? i != 0 : i != run.Length - 1)
                        continue;
                    var er = row + (horizontal ? 0 : end);
                    var ec = col + (horizontal ? end : 0);
                    var beyondFloor =
                        er >= 0 && ec >= 0 && er < rows && ec < cols && hasFloor[er, ec];
                    var beyondFence =
                        er >= 0 && ec >= 0 && er < rows && ec < cols && grid[er, ec] == Fence;
                    var beyondStair =
                        er >= 0 && ec >= 0 && er < rows && ec < cols && IsStair(grid[er, ec]);
                    // 先が階段(吹き抜けの縁で柵が切れている所)と、角の柵が既にある所は立てない
                    if (
                        beyondFloor
                        || beyondFence
                        || beyondStair
                        || PerpendicularRun(layout, grid, rows, cols, row, col, horizontal) >= 0
                    )
                        continue;
                    yield return new LineSegment(
                        "HandrailEnd",
                        row,
                        col,
                        !horizontal,
                        horizontal
                            ? new Vector2(Cell * (col + end * 0.5f), Cell * row)
                            : new Vector2(Cell * col, Cell * (row + end * 0.5f)),
                        Cell
                    );
                }

                foreach (var side in new[] { -1, 1 })
                {
                    var nr = row + (horizontal ? side : 0);
                    var nc = col + (horizontal ? 0 : side);
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols || grid[nr, nc] != Fence)
                        continue;
                    var other = layout.RunOfCell[nr, nc];
                    if (other < 0 || layout.Horizontals[other] == horizontal)
                        continue; // 同じ向きの列は端で既に繋がっている

                    var start = axis + offset;
                    var end = axis + side * Cell * 0.5f;
                    var span = Mathf.Abs(end - start);
                    if (span < 0.01f)
                        continue;
                    var mid = (start + end) * 0.5f;
                    var otherOffset = layout.Offsets[other];
                    yield return new LineSegment(
                        "HandrailCorner",
                        row,
                        col,
                        !horizontal,
                        horizontal
                            ? new Vector2(Cell * col + otherOffset, mid)
                            : new Vector2(mid, Cell * row + otherOffset),
                        span
                    );
                }
            }
        }

        /// <summary>マスの直交方向の隣(横の列なら南北)にある、向きの違う柵の列の番号(無ければ -1)。</summary>
        static int PerpendicularRun(
            LineLayout layout,
            char[,] grid,
            int rows,
            int cols,
            int row,
            int col,
            bool horizontal
        )
        {
            foreach (var side in new[] { -1, 1 })
            {
                var nr = row + (horizontal ? side : 0);
                var nc = col + (horizontal ? 0 : side);
                if (nr < 0 || nc < 0 || nr >= rows || nc >= cols || grid[nr, nc] != Fence)
                    continue;
                var other = layout.RunOfCell[nr, nc];
                if (other >= 0 && layout.Horizontals[other] != horizontal)
                    return other;
            }
            return -1;
        }

        static void CreateHandrail(
            Transform parent,
            GameObject prefab,
            float scale,
            LineSegment segment
        ) =>
            CreateHandrail(
                parent,
                prefab,
                scale,
                segment.Name,
                new Vector3(segment.Center.x, 0f, segment.Center.y),
                segment.Horizontal,
                segment.Length
            );

        static void CreateHandrail(
            Transform parent,
            GameObject prefab,
            float scale,
            string name,
            Vector3 center,
            bool horizontal,
            float length
        )
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            PlaceModel(go, prefab, center, Quaternion.Euler(0f, horizontal ? 0f : 90f, 0f));
            // 長さはマスに合わせて伸ばし、高さは全建物共通、太さは建物ごとの倍率。PlaceModel が入れたプレハブのスケールを上書きする。
            go.transform.localScale = new Vector3(
                length / HandrailLength,
                FenceHeight / HandrailHeight,
                scale
            );

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, HandrailHeight * 0.5f, 0f);
            box.size = new Vector3(HandrailLength, HandrailHeight, 0.6f);
        }

        /// <summary>
        /// glb のプレハブを置く。glTF のノード変換に配置オフセットが入っているので、Transform を潰さず
        /// 目標の位置・向きにオフセットを足して置く(0 にすると床に沈む・横にずれる)。
        /// </summary>
        static void PlaceModel(
            GameObject go,
            GameObject prefab,
            Vector3 pos,
            Quaternion rot,
            float scale = 1f
        )
        {
            var offset = prefab.transform.localPosition;
            go.transform.SetLocalPositionAndRotation(
                pos + rot * (offset * scale),
                rot * prefab.transform.localRotation
            );
            go.transform.localScale = prefab.transform.localScale * scale;
        }

        /// <summary>ガラス壁のモデルを、原点の床面を保ったまま1段の高さへ伸縮する。</summary>
        static void FitToHeight(GameObject go, float modelHeight, float height)
        {
            var s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x, s.y * (height / modelHeight), s.z);
        }

        /// <summary>
        /// ガラス壁のモデルを段ごとに1枚ずつ床から積む。壁の高さまで1枚を伸ばすと、
        /// 階ごとに伸ばし方が変わって方立・無目の位置と太さが揃わない。
        /// </summary>
        static void CreatePanelTiers(
            Transform parent,
            string name,
            GameObject prefab,
            float modelHeight,
            (int Count, float Height) tiers,
            Vector3 pos,
            Quaternion rot,
            float widthScale
        )
        {
            for (var k = 0; k < tiers.Count; k++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.name = tiers.Count == 1 ? name : $"{name}_{k}";
                PlaceModel(go, prefab, pos + Vector3.up * (tiers.Height * k), rot);
                FitToHeight(go, modelHeight, tiers.Height);
                var scale = go.transform.localScale;
                scale.x *= widthScale;
                go.transform.localScale = scale;
            }
        }

        /// <summary>
        /// 図の上でそのマスを通る壁の線が東西向きか。左右が壁なら東西、そうでなく上下が壁なら南北。
        /// 図の外は壁扱い(外周に接する扉・ガラスも向きが決まる)。
        /// </summary>
        static bool IsEastWest(char[,] grid, int rows, int cols, int r, int c)
        {
            bool WallLike(int y, int x)
            {
                if (y < 0 || x < 0 || y >= rows || x >= cols)
                    return true;
                var ch = grid[y, x];
                return ch == '#' || IsPanel(ch) || IsDoor(ch);
            }

            if (WallLike(r, c - 1) && WallLike(r, c + 1))
                return true;
            return !(WallLike(r - 1, c) && WallLike(r + 1, c));
        }

        /// <summary>
        /// 1マスだけのガラス・柵の向き(東西なら true)。上下だけが柵につながる 1 マスの柵は縦。
        /// 柵で左右の片側だけが吹き抜け(床なし)・上下は両方床ありなら、吹き抜けの縁に沿うよう縦にする。
        /// </summary>
        static bool SingleCellIsHorizontal(
            char[,] grid,
            bool[,] hasFloor,
            int rows,
            int cols,
            int r,
            int c
        )
        {
            if (JoinsFencesVertically(grid, rows, cols, r, c))
                return false;
            if (grid[r, c] == Fence)
            {
                bool FloorAt(int y, int x) =>
                    y >= 0 && x >= 0 && y < rows && x < cols && hasFloor[y, x];
                var verticalDrop =
                    FloorAt(r - 1, c)
                    && FloorAt(r + 1, c)
                    && FloorAt(r, c - 1) != FloorAt(r, c + 1);
                if (verticalDrop)
                    return false;
            }
            if (IsPanel(grid[r, c]))
            {
                bool WallLike(int y, int x)
                {
                    if (y < 0 || x < 0 || y >= rows || x >= cols)
                        return true;
                    var ch = grid[y, x];
                    return ch == '#' || IsPanel(ch) || IsDoor(ch);
                }

                if (
                    !WallLike(r, c - 1)
                    && !WallLike(r, c + 1)
                    && (WallLike(r - 1, c) || WallLike(r + 1, c))
                )
                    return false;
            }
            return IsEastWest(grid, rows, cols, r, c);
        }

        /// <summary>左右に柵が無く、上下の両方が柵につながっている柵のマスか。</summary>
        static bool JoinsFencesVertically(char[,] grid, int rows, int cols, int r, int c)
        {
            bool IsFenceAt(int y, int x) =>
                y >= 0 && x >= 0 && y < rows && x < cols && grid[y, x] == Fence;
            return IsFenceAt(r, c)
                && IsFenceAt(r - 1, c)
                && IsFenceAt(r + 1, c)
                && !IsFenceAt(r, c - 1)
                && !IsFenceAt(r, c + 1);
        }

        /// <summary>
        /// 線状に並ぶもの(ガラス壁 `$` / 柵 `-`)の列(run)の並びと、列ごとの
        /// 「マスの中心からのずらし量」。角で先端同士を突き合わせるには、隣の列がどの面に
        /// 立っているかを知る必要があるので、先に全部の列を求めてから置く。
        /// </summary>
        readonly struct LineLayout
        {
            public readonly List<FenceRun> Runs;
            public readonly float[] Offsets; // 列に直交する向きのずらし量(±Cell/2 か 0)
            public readonly bool[] Horizontals;
            public readonly int[,] RunOfCell; // マス -> 列の番号(無ければ -1)

            LineLayout(List<FenceRun> runs, float[] offsets, bool[] horizontals, int[,] runOfCell)
            {
                Runs = runs;
                Offsets = offsets;
                Horizontals = horizontals;
                RunOfCell = runOfCell;
            }

            public static LineLayout Build(
                char[,] grid,
                bool[,] hasFloor,
                int rows,
                int cols,
                System.Func<char, bool> match
            )
            {
                var runs = SymbolRuns(grid, rows, cols, match);
                var offsets = new float[runs.Count];
                var horizontals = new bool[runs.Count];
                var runOfCell = new int[rows, cols];
                for (var r = 0; r < rows; r++)
                for (var c = 0; c < cols; c++)
                    runOfCell[r, c] = -1;

                for (var i = 0; i < runs.Count; i++)
                {
                    var run = runs[i];
                    // 1マスだけの列は線の向きが決まらないので、周りの壁や吹き抜けから向きを取る
                    horizontals[i] =
                        run.Length > 1
                            ? run.Horizontal
                            : SingleCellIsHorizontal(grid, hasFloor, rows, cols, run.Row, run.Col);
                    offsets[i] = MapLayoutBuilder.EdgeOffset(
                        hasFloor,
                        rows,
                        cols,
                        run,
                        horizontals[i]
                    );
                    for (var k = 0; k < run.Length; k++)
                        runOfCell[
                            run.Row + (horizontals[i] ? 0 : k),
                            run.Col + (horizontals[i] ? k : 0)
                        ] = i;
                }
                return new LineLayout(runs, offsets, horizontals, runOfCell);
            }
        }

        /// <summary>
        /// ガラス・柵の寄せ量を、列番号をキーに階をまたいで揃える(真上から見て同じ線に乗せる)。
        /// 横の列は <paramref name="alignRows"/> のときだけ揃える(Area01 は階ごとに Z 原点が 10マスずれ、
        /// 同じ世界行でも別の壁のことが多い。上下の階が真上に重なる建物なら行番号がそのまま世界の行)。
        /// 扉は <see cref="DoorOffset"/> で壁の面に追従する。同じ列で逆向きの寄せが要求されたら揃えずに警告する。
        /// </summary>
        static void AlignAcrossFloors(LineLayout[] layouts, string what, bool alignRows)
        {
            var want = new Dictionary<(bool, int), float>();
            var conflict = new HashSet<(bool, int)>();
            (bool, int) Key(LineLayout l, int i) =>
                l.Horizontals[i] ? (true, l.Runs[i].Row) : (false, l.Runs[i].Col);

            for (var f = 0; f < layouts.Length; f++)
            for (var i = 0; i < layouts[f].Runs.Count; i++)
            {
                if (layouts[f].Horizontals[i] && !alignRows)
                    continue;
                var off = layouts[f].Offsets[i];
                if (Mathf.Approximately(off, 0f))
                    continue;
                var key = Key(layouts[f], i);
                if (want.TryGetValue(key, out var prev) && !Mathf.Approximately(prev, off))
                {
                    conflict.Add(key);
                    continue;
                }
                want[key] = off;
            }

            foreach (var k in conflict)
            {
                want.Remove(k);
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {what}: {(k.Item1 ? "行" : "列")} {k.Item2} で階ごとに逆向きの寄せが要求されました。"
                        + "この列は階ごとの判定に任せます。"
                );
            }

            var changed = 0;
            for (var f = 0; f < layouts.Length; f++)
            for (var i = 0; i < layouts[f].Runs.Count; i++)
            {
                if (layouts[f].Horizontals[i] && !alignRows)
                    continue;
                if (!want.TryGetValue(Key(layouts[f], i), out var off))
                    continue;
                if (Mathf.Approximately(layouts[f].Offsets[i], off))
                    continue;
                layouts[f].Offsets[i] = off;
                changed++;
            }
            if (changed > 0)
                Debug.Log($"[MapLayoutBuilder] {what}: {changed} 本の列を他の階の面に揃えました。");
        }

        /// <summary>
        /// 板・柵を床の縁へ寄せる量。直交方向の隣に床が無いマスがあれば、その側のマス境界(±2u)まで列単位で寄せる
        /// (中心のままだと柵の外に足場ができる)。判定は床生成のマスクを使うので、階段の吹き抜けに面した柵も寄る。
        /// </summary>
        static float EdgeOffset(bool[,] hasFloor, int rows, int cols, FenceRun run, bool horizontal)
        {
            var (voidMinus, voidPlus) = VoidSides(hasFloor, rows, cols, run, horizontal);
            if (voidMinus == voidPlus) // 両側とも床がある / 両側とも無い → 中心のまま
                return 0f;
            return voidMinus ? -Cell * 0.5f : Cell * 0.5f;
        }

        /// <summary>列の直交方向の両隣に、床が無いマスがあるか(-側, +側)。</summary>
        static (bool Minus, bool Plus) VoidSides(
            bool[,] hasFloor,
            int rows,
            int cols,
            FenceRun run,
            bool horizontal
        )
        {
            bool voidMinus = false;
            bool voidPlus = false;
            for (var k = 0; k < run.Length; k++)
            {
                var row = run.Row + (horizontal ? 0 : k);
                var col = run.Col + (horizontal ? k : 0);
                foreach (var side in new[] { -1, 1 })
                {
                    var nr = row + (horizontal ? side : 0);
                    var nc = col + (horizontal ? 0 : side);
                    bool empty = nr < 0 || nc < 0 || nr >= rows || nc >= cols || !hasFloor[nr, nc];
                    if (!empty)
                        continue;
                    if (side < 0)
                        voidMinus = true;
                    else
                        voidPlus = true;
                }
            }
            return (voidMinus, voidPlus);
        }

        /// <summary>階ごとに、建物の外周のマスを求める。外周壁の無い建物と離れの階は全部 false。</summary>
        static bool[][,] PerimeterMasks(Building building, FloorDef[] floors, List<char[,]> grids)
        {
            var masks = grids.Select(g => new bool[g.GetLength(0), g.GetLength(1)]).ToArray();
            if (!building.Perimeter)
                return masks;

            var main = Enumerable.Range(0, floors.Length).Where(f => !floors[f].Detached).ToArray();
            var mainGrids = main.Select(f => grids[f]).ToList();
            var offsets = WorldRowOffsets(main.Select(f => floors[f]).ToArray());
            var worldRows = mainGrids.Select((g, i) => offsets[i] + g.GetLength(0)).Max();
            var worldCols = mainGrids.Max(g => g.GetLength(1));
            var ring = BuildPerimeterMask(
                BuildCoveredMask(mainGrids, offsets, worldRows, worldCols),
                worldRows,
                worldCols
            );
            for (var i = 0; i < main.Length; i++)
            {
                var mask = masks[main[i]];
                for (var r = 0; r < mask.GetLength(0); r++)
                for (var c = 0; c < mask.GetLength(1); c++)
                    mask[r, c] = ring[r + offsets[i], c];
            }
            return masks;
        }

        /// <summary>
        /// 外周のガラスのマスを図の上で `#` に置き換え、置き換えたマスを階ごとに返す。
        /// 外周のガラスは壁と同じ1マスの厚みなので、薄いガラスの列に入れず、向き・寄せの判定でも壁として扱う。
        /// </summary>
        static bool[][,] SealPerimeterGlass(List<char[,]> grids, bool[][,] perimeter)
        {
            var replaced = new bool[grids.Count][,];
            for (var f = 0; f < grids.Count; f++)
            {
                var grid = grids[f];
                replaced[f] = new bool[grid.GetLength(0), grid.GetLength(1)];
                for (var r = 0; r < grid.GetLength(0); r++)
                for (var c = 0; c < grid.GetLength(1); c++)
                {
                    if (!IsPanel(grid[r, c]) || !perimeter[f][r, c])
                        continue;
                    replaced[f][r, c] = true;
                    grid[r, c] = '#';
                }
            }
            return replaced;
        }

        /// <summary>
        /// 全階のガラスの列と寄せ量を決める。寄せ量は**全階ぶんまとめて**決める ── 同じ列のガラスが階によって
        /// 2u ずれると、建物としては1枚の面のはずのものが食い違って見える。
        /// </summary>
        static LineLayout[] PlanGlass(
            FloorDef[] floors,
            List<char[,]> grids,
            bool[][,] floorMasks,
            List<Dictionary<(bool Horizontal, int Line), int>> faceSides
        )
        {
            var layouts = BuildAlignedLayouts(floors, grids, floorMasks, IsPanel, "ガラス");
            for (var f = 0; f < floors.Length; f++)
            {
                FlushToCorridor(layouts[f], grids[f], floorMasks[f]);
                ApplyFaceSides(layouts[f], faceSides[f]);
            }
            return layouts;
        }

        /// <summary>
        /// 全階の列を求め、寄せ量を階をまたいで揃える。上下の階が真上に重なる建物は横の列も同じ世界行なので揃える
        /// (離れの階は揃えに加えない。加えると本棟の列の寄せ量が変わりうる)。
        /// </summary>
        static LineLayout[] BuildAlignedLayouts(
            FloorDef[] floors,
            List<char[,]> grids,
            bool[][,] floorMasks,
            System.Func<char, bool> match,
            string what
        )
        {
            var layouts = grids
                .Select(
                    (g, f) =>
                        LineLayout.Build(g, floorMasks[f], g.GetLength(0), g.GetLength(1), match)
                )
                .ToArray();
            var main = Enumerable.Range(0, floors.Length).Where(f => !floors[f].Detached).ToArray();
            AlignAcrossFloors(
                main.Select(f => layouts[f]).ToArray(),
                what,
                IsStacked(main.Select(f => floors[f]).ToArray())
            );
            return layouts;
        }

        /// <summary>
        /// 全階の柵の列と、そのうち床を張らず歩ける床の縁に沿って立てる列(階ごと)を決める。
        /// <paramref name="floorMasks"/> からは、床を張らない柵のマスの床を消す。マップの生成とミニマップの両方で使う。
        /// </summary>
        static (LineLayout[] Layouts, HashSet<int>[] Narrow) PlanFences(
            Building building,
            FloorDef[] floors,
            List<char[,]> grids,
            bool[][,] floorMasks
        )
        {
            var layouts = BuildAlignedLayouts(floors, grids, floorMasks, ch => ch == Fence, "柵");
            var narrow = new HashSet<int>[floors.Length];
            for (var f = 0; f < floors.Length; f++)
                narrow[f] = building.Perimeter
                    ? NarrowToWalkway(
                        layouts[f],
                        grids[f],
                        floorMasks[f],
                        $"{building.Name} {floors[f].Name}"
                    )
                    : new HashSet<int>();
            return (layouts, narrow);
        }

        /// <summary>
        /// 床を張らない柵のマスで、柵を立てる辺の向き(歩ける床に接する辺)。
        /// 壁・ガラスとの境目には要らない。床のある柵は、その柵が自分で縁に立つので除く。
        /// </summary>
        static IEnumerable<(int Row, int Col)> FenceEdges(
            char[,] grid,
            bool[,] hasFloor,
            int row,
            int col
        )
        {
            foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var r = row + dr;
                var c = col + dc;
                if (r < 0 || c < 0 || r >= grid.GetLength(0) || c >= grid.GetLength(1))
                    continue;
                var ch = grid[r, c];
                if (hasFloor[r, c] && ch != '#' && ch != Fence && !IsPanel(ch))
                    yield return (dr, dc);
            }
        }

        /// <summary>
        /// 次の柵は、柵のマスに床を張らず、歩ける床との境目に立てる。外側の縁に立てると、柵のマスのぶん(片側 4u)だけ
        /// 通路が図の `.` より広くなるため。対象の列の番号を返し、<paramref name="hasFloor"/> から柵のマスの床を消す。
        /// ・両端が `#` に突き当たる柵(壁の開口から続く空中通路・壁の切れ目をふさぐ柵)。途中が階段の上り口で途切れていてもよい
        /// ・幅1マスの空中の歩道(`-.-`)の両側の柵と、その突き当たりの柵(`---`)。向かいが柵でなく縦穴のときも同じ
        /// ・エレベータの乗り場を囲む柵(縦穴の横と、縦穴の向かい)。乗り場が2マス以上の幅でもよい
        /// ・どちらの側にも歩ける床が無い柵(エレベータの縦穴の外側)。床だけが宙に残るので、柵も床も作らない
        /// ただし両脇を壁に挟まれた通路の突き当たりの柵は、床を残して壁の角に立てる(手前に立てると壁だけが先へ出っ張る)。
        /// 階をまたいだ揃えの後に行う(他の階の同じ列の柵まで動かさないように)。
        /// </summary>
        static HashSet<int> NarrowToWalkway(
            LineLayout layout,
            char[,] grid,
            bool[,] hasFloor,
            string where
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            char At(int r, int c) => r >= 0 && c >= 0 && r < rows && c < cols ? grid[r, c] : Void;

            // 柵の端が壁に突き当たるか。階段の上り口で途切れていても、その先に同じ列の柵が続いて壁に届けばよい
            bool ReachesWall(int r, int c, int stepR, int stepC)
            {
                const int StairGap = 2; // 折り返し階段の幅
                var gap = 0;
                while (gap < StairGap && (IsStair(At(r, c)) || At(r, c) == Void))
                {
                    gap++;
                    r += stepR;
                    c += stepC;
                }
                if (gap > 0 && At(r, c) != Fence)
                    return false;
                while (gap > 0 && At(r, c) == Fence)
                {
                    r += stepR;
                    c += stepC;
                }
                return At(r, c) == '#' || IsPanel(At(r, c));
            }

            // 歩ける床を何マスか挟んで(挟まなくてもよい)、柵の無い縦穴に面しているか
            bool FacesShaft(int r, int c, int stepR, int stepC)
            {
                const int LandingDepth = 3; // エレベータの乗り場の奥行きの上限(マス)
                for (var k = 0; k < LandingDepth && At(r, c) == '.'; k++)
                {
                    r += stepR;
                    c += stepC;
                }
                return At(r, c) == Void;
            }

            var narrow = new HashSet<int>();
            for (var i = 0; i < layout.Runs.Count; i++)
            {
                var run = layout.Runs[i];
                var horizontal = layout.Horizontals[i];
                var dr = horizontal ? 0 : 1;
                var dc = horizontal ? 1 : 0;
                var (voidMinus, voidPlus) = VoidSides(hasFloor, rows, cols, run, horizontal);

                var betweenWalls =
                    voidMinus != voidPlus
                    && ReachesWall(run.Row - dr, run.Col - dc, -dr, -dc)
                    && ReachesWall(run.Row + dr * run.Length, run.Col + dc * run.Length, dr, dc);

                var walkway = false;
                var besideFloor = false;
                foreach (var side in new[] { -1, 1 })
                {
                    int inner = 0, // 内側が歩ける床のマス
                        oneWide = 0, // そのうち、向かいが歩けない(= 幅1マスの歩道)マス
                        blocked = 0, // 内側が柵か縦穴のマス
                        shaft = 0, // 内側の先に縦穴があるマス
                        outer = 0; // 外側が歩ける床のマス
                    for (var k = 0; k < run.Length; k++)
                    {
                        var r = run.Row + dr * k;
                        var c = run.Col + dc * k;
                        if (At(r - dc * side, c - dr * side) == '.')
                            outer++;
                        if (FacesShaft(r + dc * side, c + dr * side, dc * side, dr * side))
                            shaft++;
                        var next = At(r + dc * side, c + dr * side);
                        if (next is Fence or Void)
                            blocked++;
                        if (next != '.')
                            continue;
                        inner++;
                        if (At(r + dc * side * 2, c + dr * side * 2) is Fence or Void or '#')
                            oneWide++;
                    }
                    besideFloor |= inner > 0;
                    if (outer > 0 || inner == 0)
                        continue;
                    // 歩道の途中で別の歩道や階段につながるマスは向かいが柵でないので、過半数で見る
                    var along = oneWide == run.Length || (run.Length > 2 && oneWide * 2 > inner);
                    var deadEnd =
                        run.Length > 2 && inner == 1 && oneWide == 0 && blocked == run.Length - 1;
                    var landing = run.Length > 2 && shaft > 0 && inner + blocked == run.Length;
                    if (!along && !deadEnd && !landing)
                        continue;
                    walkway = true;
                    layout.Offsets[i] = side * Cell * 0.5f;
                }
                if (!walkway && !betweenWalls && besideFloor)
                    continue;
                if (!walkway && betweenWalls)
                {
                    var inside = voidMinus ? 1 : -1; // 床のある側
                    // 両脇を壁に挟まれた通路の突き当たり。床を壁の角まで張り、柵もその角に立てる
                    if (
                        At(run.Row - dr + dc * inside, run.Col - dc + dr * inside) == '#'
                        && At(
                            run.Row + dr * run.Length + dc * inside,
                            run.Col + dc * run.Length + dr * inside
                        ) == '#'
                    )
                    {
                        layout.Offsets[i] = -inside * Cell * 0.5f;
                        continue;
                    }
                    layout.Offsets[i] = inside * Cell * 0.5f;
                }
                narrow.Add(i);
            }

            bool IsNarrowFence(int r, int c) =>
                At(r, c) == Fence
                && layout.RunOfCell[r, c] >= 0
                && narrow.Contains(layout.RunOfCell[r, c]);

            // 片端が壁 `#`、もう片端が幅1マス歩道の柵(`narrow`)と角でつながる幅2マスの歩道
            // (壁沿い・`-..-` 空中通路)も柵マスの床を消して角を揃える(階段の途切れも跨ぐ)
            bool JoinsNarrowFence(int r, int c)
            {
                foreach (var (ar, ac) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nr = r + ar;
                    var nc = c + ac;
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols)
                        continue;
                    var other = layout.RunOfCell[nr, nc];
                    if (other >= 0 && narrow.Contains(other))
                        return true;
                }
                return false;
            }

            bool ReachesNarrow(int r, int c, int stepR, int stepC)
            {
                const int StairGap = 2;
                var gap = 0;
                while (gap < StairGap && (IsStair(At(r, c)) || At(r, c) == Void))
                {
                    gap++;
                    r += stepR;
                    c += stepC;
                }
                while (At(r, c) == Fence)
                {
                    var other = layout.RunOfCell[r, c];
                    if (other >= 0 && narrow.Contains(other))
                        return true;
                    r += stepR;
                    c += stepC;
                }
                return false;
            }

            var addedNarrow = true;
            while (addedNarrow)
            {
                addedNarrow = false;
                for (var i = 0; i < layout.Runs.Count; i++)
                {
                    if (narrow.Contains(i))
                        continue;
                    var run = layout.Runs[i];
                    var horizontal = layout.Horizontals[i];
                    var dr = horizontal ? 0 : 1;
                    var dc = horizontal ? 1 : 0;
                    var (voidMinus, voidPlus) = VoidSides(hasFloor, rows, cols, run, horizontal);
                    if (voidMinus == voidPlus)
                        continue;
                    var wallStart = ReachesWall(run.Row - dr, run.Col - dc, -dr, -dc);
                    var wallEnd = ReachesWall(
                        run.Row + dr * run.Length,
                        run.Col + dc * run.Length,
                        dr,
                        dc
                    );
                    var narrowStart =
                        JoinsNarrowFence(run.Row, run.Col)
                        || ReachesNarrow(run.Row - dr, run.Col - dc, -dr, -dc);
                    var narrowEnd =
                        JoinsNarrowFence(
                            run.Row + dr * (run.Length - 1),
                            run.Col + dc * (run.Length - 1)
                        )
                        || ReachesNarrow(
                            run.Row + dr * run.Length,
                            run.Col + dc * run.Length,
                            dr,
                            dc
                        );
                    // 両端とも通路の縁の柵に突き当たる(エレベータの縦穴の柵と、横の通路の柵を継ぐ所)
                    var betweenNarrow =
                        IsNarrowFence(run.Row - dr, run.Col - dc)
                        && IsNarrowFence(run.Row + dr * run.Length, run.Col + dc * run.Length);
                    if (!betweenNarrow && !(wallStart && narrowEnd) && !(wallEnd && narrowStart))
                        continue;
                    var side = voidMinus ? 1 : -1;
                    var narrowCells = 0;
                    for (var k = 0; k < run.Length; k++)
                    {
                        var r = run.Row + dr * k;
                        var c = run.Col + dc * k;
                        var first = At(r + dc * side, c + dr * side);
                        if (first is Fence or Void)
                        {
                            narrowCells++;
                            continue;
                        }
                        if (first != '.' || At(r + dc * side * 2, c + dr * side * 2) != '.')
                            continue;
                        var d3 = At(r + dc * side * 3, c + dr * side * 3);
                        var d4 = At(r + dc * side * 4, c + dr * side * 4);
                        var blocked3 = d3 is '#' or Fence or Void;
                        var blocked4 = d3 == '.' && d4 is '#' or Fence or Void;
                        if (blocked3 || blocked4)
                            narrowCells++;
                    }
                    if (narrowCells * 2 <= run.Length)
                        continue;
                    layout.Offsets[i] = side * Cell * 0.5f;
                    narrow.Add(i);
                    addedNarrow = true;
                }
            }

            // 通路の縁の柵の端のマスが、床を張る柵(広い床の縁の柵)の列と直角に接し、その列が通路の続く側の縁へ
            // 寄っているときは、端のマスを広い床の縁の柵の続きとして床を残す。床を消すと、角のマスだけ床が抜けて
            // 柵が広い床の側へ折れ込み、広い床から穴へ落ちられる(5F の広間から東の建物へ渡る通路の入口など)
            var keepFloor = new HashSet<Vector2Int>();
            foreach (var i in narrow)
            {
                var run = layout.Runs[i];
                if (run.Length < 2)
                    continue;
                var horizontal = layout.Horizontals[i];
                var dr = horizontal ? 0 : 1;
                var dc = horizontal ? 1 : 0;
                foreach (var k in new[] { 0, run.Length - 1 })
                {
                    var r = run.Row + dr * k;
                    var c = run.Col + dc * k;
                    var inward = k == 0 ? 1 : -1; // 端から列の内側(通路が続く側)への向き
                    var wide = WideCornerRun(layout, grid, narrow, r, c, horizontal);
                    if (wide < 0)
                        continue;
                    var offset = layout.Offsets[wide];
                    if (Mathf.Abs(offset) < 0.01f || (int)Mathf.Sign(offset) != inward)
                        continue;
                    keepFloor.Add(new Vector2Int(c, r));
                    Debug.Log(
                        $"[MapLayoutBuilder] {where}: row {r} col {c} の柵は、広い床の縁の柵の続きとして床を残します。"
                    );
                }
            }

            // 判定は元の床で済ませてから、まとめて床を消す
            foreach (var i in narrow)
            {
                var run = layout.Runs[i];
                var horizontal = layout.Horizontals[i];
                for (var k = 0; k < run.Length; k++)
                {
                    var r = run.Row + (horizontal ? 0 : k);
                    var c = run.Col + (horizontal ? k : 0);
                    if (!keepFloor.Contains(new Vector2Int(c, r)))
                        hasFloor[r, c] = false;
                }
                Debug.Log(
                    $"[MapLayoutBuilder] {where}: row {run.Row} col {run.Col} からの柵({run.Length} マス)を通路の縁に揃えました。"
                );
            }
            return narrow;
        }

        /// <summary>
        /// 通路の縁の柵のマスと直角に接する、床を張る柵(<paramref name="narrow"/> に入っていない列)の列の番号(無ければ -1)。
        /// </summary>
        static int WideCornerRun(
            LineLayout layout,
            char[,] grid,
            HashSet<int> narrow,
            int row,
            int col,
            bool horizontal
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var other = PerpendicularRun(layout, grid, rows, cols, row, col, horizontal);
            return other >= 0 && !narrow.Contains(other) ? other : -1;
        }

        /// <summary>
        /// 床を張らない柵のマス(<see cref="NarrowToWalkway"/>)の柵。マスの四辺のうち、歩ける床に接する辺に1本ずつ立てる
        /// (曲がり角は2辺に立つので、継ぎ足しは要らない)。床を残した角のマスは、接する広い床の縁の柵の続きを1本立てる。
        /// </summary>
        static IEnumerable<LineSegment> FloorEdgeFenceSegments(
            char[,] grid,
            LineLayout layout,
            int runIndex,
            bool[,] hasFloor
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var run = layout.Runs[runIndex];
            for (var i = 0; i < run.Length; i++)
            {
                var row = run.Row + (layout.Horizontals[runIndex] ? 0 : i);
                var col = run.Col + (layout.Horizontals[runIndex] ? i : 0);
                if (hasFloor[row, col])
                {
                    // 床を残した角のマス(NarrowToWalkway の keepFloor)。接する広い床の縁の柵と同じ線に立てる
                    var wide = PerpendicularRun(
                        layout,
                        grid,
                        rows,
                        cols,
                        row,
                        col,
                        layout.Horizontals[runIndex]
                    );
                    if (wide < 0)
                        continue;
                    var wideHorizontal = layout.Horizontals[wide];
                    var offset = layout.Offsets[wide];
                    yield return new LineSegment(
                        "Handrail",
                        row,
                        col,
                        wideHorizontal,
                        wideHorizontal
                            ? new Vector2(Cell * col, Cell * row + offset)
                            : new Vector2(Cell * col + offset, Cell * row),
                        Cell
                    );
                    continue;
                }
                foreach (var (dr, dc) in FenceEdges(grid, hasFloor, row, col))
                    yield return new LineSegment(
                        "Handrail",
                        row,
                        col,
                        dr != 0,
                        new Vector2(Cell * (col + dc * 0.5f), Cell * (row + dr * 0.5f)),
                        Cell
                    );
            }
        }

        /// <summary>
        /// 両側に床があって中心に立つガラスを、廊下側(歩ける床が広い側)の `#` の面へ寄せる。
        /// 中心のままだと 4u 厚の `#` に対して薄い板が 2u 引っ込み、壁の面がそろわない。
        /// 階をまたいだ揃えの後に行う(揃えは縁への寄せだけを対象にしたいので)。扉は <see cref="DoorOffset"/> で追従する。
        /// </summary>
        static void FlushToCorridor(LineLayout layout, char[,] grid, bool[,] hasFloor)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            for (var i = 0; i < layout.Runs.Count; i++)
            {
                if (!Mathf.Approximately(layout.Offsets[i], 0f))
                    continue;
                var run = layout.Runs[i];
                var horizontal = layout.Horizontals[i];
                var (voidMinus, voidPlus) = VoidSides(hasFloor, rows, cols, run, horizontal);
                if (voidMinus || voidPlus)
                    continue;

                int plus = 0,
                    minus = 0;
                for (var k = 0; k < run.Length; k++)
                {
                    var row = run.Row + (horizontal ? 0 : k);
                    var col = run.Col + (horizontal ? k : 0);
                    var dr = horizontal ? 1 : 0;
                    var dc = horizontal ? 0 : 1;
                    plus += ReachableFloor(grid, rows, cols, row + dr, col + dc);
                    minus += ReachableFloor(grid, rows, cols, row - dr, col - dc);
                }
                if (plus == minus) // どちらが廊下か決められない → 中心のまま
                    continue;
                var face = Cell * 0.5f - GlassPanelDepth * 0.5f;
                layout.Offsets[i] = plus > minus ? face : -face;
            }
        }

        /// <summary>片側の面へ寄せたガラスの列のうち、反対側の隣が `#` のマス(壁との間は袖壁で埋まる)を返す。</summary>
        static bool[,] WallBackedGlassMask(char[,] grid, LineLayout layout)
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var mask = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                var run = layout.RunOfCell[r, c];
                if (run < 0 || Mathf.Approximately(layout.Offsets[run], 0f))
                    continue;
                var back = layout.Offsets[run] > 0f ? -1 : 1;
                var br = r + (layout.Horizontals[run] ? back : 0);
                var bc = c + (layout.Horizontals[run] ? 0 : back);
                mask[r, c] = br >= 0 && bc >= 0 && br < rows && bc < cols && grid[br, bc] == '#';
            }
            return mask;
        }

        /// <summary>1つの階のガラスの線(1マス1枚の板と、角の継ぎ)。</summary>
        static IEnumerable<LineSegment> GlassSegments(
            char[,] grid,
            LineLayout layout,
            LineLayout fences,
            Dictionary<(bool Horizontal, int Line), int> faceSides
        )
        {
            for (var i = 0; i < layout.Runs.Count; i++)
            {
                var (first, last) = GlassRunEnds(grid, layout, fences, i);
                foreach (var segment in GlassPanelSegments(layout, i, first, last))
                    yield return segment;
                foreach (var segment in GlassCornerSegments(grid, layout, faceSides, i))
                    yield return segment;
            }
        }

        /// <summary>
        /// ガラスの列の両端の位置(端のマスの中心から、列に沿った向き)。端のマスが直交するガラス・柵の角になって
        /// いるときは、相手の面で止める。マスの端まで置くと、相手が縁へ寄っているぶん角の外へはみ出す(最大1マス)。
        /// </summary>
        static (float First, float Last) GlassRunEnds(
            char[,] grid,
            LineLayout layout,
            LineLayout fences,
            int runIndex
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var run = layout.Runs[runIndex];
            var horizontal = layout.Horizontals[runIndex];

            float EndLine(int row, int col, float whenFree)
            {
                foreach (var side in new[] { -1, 1 })
                {
                    var nr = row + (horizontal ? side : 0);
                    var nc = col + (horizontal ? 0 : side);
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols)
                        continue;
                    var other =
                        IsPanel(grid[nr, nc]) ? layout
                        : grid[nr, nc] == Fence ? fences
                        : (LineLayout?)null;
                    if (other == null)
                        continue;
                    var idx = other.Value.RunOfCell[nr, nc];
                    if (idx >= 0 && other.Value.Horizontals[idx] != horizontal)
                        return other.Value.Offsets[idx];
                }
                return whenFree;
            }

            if (run.Length == 1)
                return (-Cell * 0.5f, Cell * 0.5f);
            var lastRow = run.Row + (horizontal ? 0 : run.Length - 1);
            var lastCol = run.Col + (horizontal ? run.Length - 1 : 0);
            return (
                EndLine(run.Row, run.Col, -Cell * 0.5f),
                EndLine(lastRow, lastCol, Cell * 0.5f)
            );
        }

        /// <summary>ガラスの列の、1マス1枚の板の線。</summary>
        static IEnumerable<LineSegment> GlassPanelSegments(
            LineLayout layout,
            int runIndex,
            float first,
            float last
        )
        {
            var run = layout.Runs[runIndex];
            var horizontal = layout.Horizontals[runIndex];
            var offset = layout.Offsets[runIndex];
            for (var i = 0; i < run.Length; i++)
            {
                var row = run.Row + (horizontal ? 0 : i);
                var col = run.Col + (horizontal ? i : 0);
                var from = i == 0 ? first : -Cell * 0.5f;
                var to = i == run.Length - 1 ? last : Cell * 0.5f;
                if (to - from < 0.01f)
                    continue;
                var along = (from + to) * 0.5f;
                yield return new LineSegment(
                    "GlassWall",
                    row,
                    col,
                    horizontal,
                    new Vector2(
                        Cell * col + (horizontal ? along : offset),
                        Cell * row + (horizontal ? offset : along)
                    ),
                    to - from
                );
            }
        }

        /// <summary>
        /// ガラスが直角に折れる角を継ぐ線。相手の列の面まで届くガラスを1枚足して、縦の面と横の面の先端を突き合わせる
        /// (塞ぐと角だけ不透明になる)。直角に並ぶ扉の脇も、扉の周りはガラスで埋めるので扉の面まで継ぐ。
        /// </summary>
        static IEnumerable<LineSegment> GlassCornerSegments(
            char[,] grid,
            LineLayout layout,
            Dictionary<(bool Horizontal, int Line), int> faceSides,
            int runIndex
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            var run = layout.Runs[runIndex];
            var horizontal = layout.Horizontals[runIndex];
            for (var i = 0; i < run.Length; i++)
            {
                var row = run.Row + (horizontal ? 0 : i);
                var col = run.Col + (horizontal ? i : 0);
                foreach (var side in new[] { -1, 1 })
                {
                    var nr = row + (horizontal ? side : 0);
                    var nc = col + (horizontal ? 0 : side);
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols)
                        continue;

                    // この板の面から、隣のマスとの境界まで
                    var start = (horizontal ? Cell * row : Cell * col) + layout.Offsets[runIndex];
                    var end = (horizontal ? Cell * row : Cell * col) + side * Cell * 0.5f;
                    var span = Mathf.Abs(end - start);
                    if (span < 0.01f)
                        continue;

                    float otherOffset;
                    if (IsPanel(grid[nr, nc]))
                    {
                        var other = layout.RunOfCell[nr, nc];
                        if (other < 0 || layout.Horizontals[other] == horizontal)
                            continue;
                        otherOffset = layout.Offsets[other];
                    }
                    else if (IsDoor(grid[nr, nc]))
                    {
                        var doorHorizontal = IsEastWest(grid, rows, cols, nr, nc);
                        if (doorHorizontal == horizontal)
                            continue;
                        otherOffset = DoorOffset(
                            grid,
                            rows,
                            cols,
                            layout,
                            faceSides,
                            nr,
                            nc,
                            doorHorizontal
                        );
                    }
                    else
                        continue;

                    var mid = (start + end) * 0.5f;
                    yield return new LineSegment(
                        "GlassCorner",
                        row,
                        col,
                        !horizontal,
                        horizontal
                            ? new Vector2(Cell * col + otherOffset, mid)
                            : new Vector2(mid, Cell * row + otherOffset),
                        span
                    );
                }
            }
        }

        /// <summary>1つの階の扉の線(1マスの長さ)。外周の扉は壁に埋まって見えないので除く。</summary>
        static IEnumerable<LineSegment> DoorSegments(
            char[,] grid,
            bool[,] perimeter,
            LineLayout glass,
            Dictionary<(bool Horizontal, int Line), int> faceSides
        )
        {
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (!IsDoor(grid[r, c]) || perimeter[r, c])
                    continue;
                var horizontal = IsEastWest(grid, rows, cols, r, c);
                var offset = DoorOffset(grid, rows, cols, glass, faceSides, r, c, horizontal);
                yield return new LineSegment(
                    "Door",
                    r,
                    c,
                    horizontal,
                    new Vector2(
                        Cell * c + (horizontal ? 0f : offset),
                        Cell * r + (horizontal ? offset : 0f)
                    ),
                    Cell
                );
            }
        }

        /// <summary>
        /// ガラス壁。1マス × 階高のモデルを等倍で1枚ずつ置き(引き伸ばすと歪む)、床の縁に接していれば縁へ寄せる。
        /// 当たりは列全体で1つの薄い箱(4u厚だとガラスの2u手前で止まる)。
        /// 高さはマスごとに決める(上に床があるマスと吹き抜けのマスが1列に混ざることがある)。
        /// </summary>
        static void CreateGlassWall(
            Transform parent,
            GlassParts glass,
            char[,] grid,
            int rows,
            int cols,
            LineLayout layout,
            LineLayout fences,
            Dictionary<(bool Horizontal, int Line), int> faceSides,
            int runIndex,
            Material wallMat,
            System.Func<int, int, float> heightAt,
            System.Func<int, int, (int Count, float Height)> tiersAt
        )
        {
            var run = layout.Runs[runIndex];
            var horizontal = layout.Horizontals[runIndex];
            var offset = layout.Offsets[runIndex];

            var (first, last) = GlassRunEnds(grid, layout, fences, runIndex);

            Vector3 Place(int row, int col, float along) =>
                new Vector3(
                    Cell * col + (horizontal ? 0f : offset),
                    0f,
                    Cell * row + (horizontal ? offset : 0f)
                ) + (horizontal ? new Vector3(along, 0f, 0f) : new Vector3(0f, 0f, along));

            foreach (var segment in GlassPanelSegments(layout, runIndex, first, last))
                CreateGlassPanel(
                    parent,
                    glass,
                    grid[segment.Row, segment.Col],
                    segment,
                    tiersAt(segment.Row, segment.Col)
                );
            foreach (var segment in GlassCornerSegments(grid, layout, faceSides, runIndex))
                CreateGlassCorner(
                    parent,
                    glass,
                    grid[segment.Row, segment.Col],
                    segment,
                    heightAt(segment.Row, segment.Col),
                    tiersAt(segment.Row, segment.Col)
                );

            for (var i = 0; i < run.Length; i++)
            {
                var row = run.Row + (horizontal ? 0 : i);
                var col = run.Col + (horizontal ? i : 0);
                var axis = horizontal ? Cell * row : Cell * col; // 直交方向のマス中心
                var wallHeight = heightAt(row, col);
                foreach (var side in new[] { -1, 1 })
                {
                    var nr = row + (horizontal ? side : 0);
                    var nc = col + (horizontal ? 0 : side);
                    if (nr < 0 || nc < 0 || nr >= rows || nc >= cols)
                        continue;

                    // この板の面から、隣のマスとの境界まで
                    var start = axis + offset;
                    var end = axis + side * Cell * 0.5f;
                    var span = Mathf.Abs(end - start);
                    if (span < 0.01f)
                        continue;

                    var neighbour = grid[nr, nc];
                    var wallOrDoor =
                        neighbour == '#'
                        || IsDoor(neighbour) && IsEastWest(grid, rows, cols, nr, nc) == horizontal;
                    if (!wallOrDoor) // ガラスと、直角に並ぶ扉へはガラスで継ぐ(GlassCornerSegments)
                        continue;

                    // 厚い壁・扉に突き当たる側は見通す必要がないので袖壁で塞ぐ。
                    var gapStart = start + side * GlassPanelDepth * 0.5f;
                    var gap = Mathf.Abs(end - gapStart);
                    if (gap < 0.01f)
                        continue;
                    var gapMid = (gapStart + end) * 0.5f;
                    CreateFiller(
                        parent,
                        $"GlassJamb_{row}_{col}",
                        new Vector3(
                            horizontal ? Cell * col : gapMid,
                            wallHeight * 0.5f,
                            horizontal ? gapMid : Cell * row
                        ),
                        horizontal
                            ? new Vector3(Cell, wallHeight, gap)
                            : new Vector3(gap, wallHeight, Cell),
                        wallMat
                    );
                }
            }

            // 当たりは同じ高さが続く区間ごとに1つの箱にする
            float HeightOf(int k) =>
                heightAt(run.Row + (horizontal ? 0 : k), run.Col + (horizontal ? k : 0));
            for (int from = 0, to = 1; to <= run.Length; to++)
            {
                if (to < run.Length && Mathf.Approximately(HeightOf(to), HeightOf(from)))
                    continue;
                var startAlong = Cell * from + (from == 0 ? first : -Cell * 0.5f);
                var endAlong = Cell * (to - 1) + (to == run.Length ? last : Cell * 0.5f);
                var length = endAlong - startAlong;
                var colliderHeight = HeightOf(from) + FloorSlabThickness;
                var row = run.Row + (horizontal ? 0 : from);
                var col = run.Col + (horizontal ? from : 0);
                var collider = new GameObject($"GlassWallCollider_{row}_{col}");
                collider.transform.SetParent(parent, false);
                collider.transform.localPosition =
                    Place(run.Row, run.Col, (startAlong + endAlong) * 0.5f)
                    + new Vector3(0f, colliderHeight * 0.5f, 0f);
                var box = collider.AddComponent<BoxCollider>();
                box.size = horizontal
                    ? new Vector3(length, colliderHeight, GlassColliderThickness)
                    : new Vector3(GlassColliderThickness, colliderHeight, length);
                from = to;
            }
        }

        /// <summary>
        /// 扉のマス。扉モデルは等倍で置き、左右の袖壁と上の垂れ壁で開口を埋める。当たりは埋めた壁だけで扉は通れる。
        /// 扉の表(サイン面)は廊下側(<see cref="FacesPositive"/>)を向く。
        /// </summary>
        /// <summary>
        /// 扉のマスが乗る壁(ガラス/柵の列)の寄せ量。扉も壁と同じ面へずらさないと 2u 食い違って隙間が空く。
        /// 壁の向きに沿った隣のマスから列の寄せ量をもらう。
        /// </summary>
        static bool TryWallOffsetAt(
            LineLayout layout,
            int rows,
            int cols,
            int row,
            int col,
            bool horizontal,
            out float offset
        )
        {
            foreach (var side in new[] { -1, 1 })
            {
                var r = row + (horizontal ? 0 : side);
                var c = col + (horizontal ? side : 0);
                if (r < 0 || c < 0 || r >= rows || c >= cols)
                    continue;
                var idx = layout.RunOfCell[r, c];
                if (idx < 0 || layout.Horizontals[idx] != horizontal)
                    continue;
                offset = layout.Offsets[idx];
                return true;
            }
            offset = 0f;
            return false;
        }

        /// <summary>
        /// 扉の板を置く位置(マス中心から壁と直交する向きへの寄せ量)。
        /// `#` に挟まれた扉は本文の面揃えか廊下側の面、ガラスの列に乗る扉はその列と同じ面に置く。
        /// どちらでもなく片側だけ `#` の扉(直角に折れたガラスの角と `#` の間など)は、
        /// 本文の面揃えがあればその面、無ければ `#` に挟まれた扉と同じく廊下側の面に揃える
        /// (中心のままだと隣の `#` の面より 2u 引っ込んで見える)。
        /// </summary>
        static float DoorOffset(
            char[,] grid,
            int rows,
            int cols,
            LineLayout glassLayout,
            Dictionary<(bool Horizontal, int Line), int> faceSides,
            int row,
            int col,
            bool horizontal
        )
        {
            var hasFace = faceSides.TryGetValue((horizontal, horizontal ? row : col), out var face);
            if (BetweenSolidWalls(grid, rows, cols, row, col, horizontal))
                return SolidWallDoorOffset(
                    hasFace ? face > 0 : FacesPositive(grid, rows, cols, row, col, horizontal)
                );
            if (TryWallOffsetAt(glassLayout, rows, cols, row, col, horizontal, out var offset))
                return offset;
            if (hasFace)
                return SolidWallDoorOffset(face > 0);
            bool IsWallAt(int r, int c) =>
                r >= 0 && c >= 0 && r < rows && c < cols && grid[r, c] == '#';
            var nextToWall = horizontal
                ? IsWallAt(row, col - 1) || IsWallAt(row, col + 1)
                : IsWallAt(row - 1, col) || IsWallAt(row + 1, col);
            return nextToWall
                ? SolidWallDoorOffset(FacesPositive(grid, rows, cols, row, col, horizontal))
                : 0f;
        }

        /// <summary>
        /// 扉のマスの両隣(壁の向きに沿った2マス)がどちらも `#` か。`#` は1マスまるごとの箱なので、
        /// 中央に置いた扉は両面から 2u 奥まって見える(ガラスの列と違って寄せ量が無い)。
        /// </summary>
        static bool BetweenSolidWalls(
            char[,] grid,
            int rows,
            int cols,
            int row,
            int col,
            bool horizontal
        )
        {
            bool IsWallAt(int r, int c) =>
                r >= 0 && c >= 0 && r < rows && c < cols && grid[r, c] == '#';
            return horizontal
                ? IsWallAt(row, col - 1) && IsWallAt(row, col + 1)
                : IsWallAt(row - 1, col) && IsWallAt(row + 1, col);
        }

        /// <summary>
        /// 本文で面を指定した線(<see cref="ReadFaceSide"/>)に乗るガラスの列を、その面へ揃える。
        /// </summary>
        static void ApplyFaceSides(
            LineLayout layout,
            Dictionary<(bool Horizontal, int Line), int> sides
        )
        {
            for (var i = 0; i < layout.Runs.Count; i++)
            {
                var horizontal = layout.Horizontals[i];
                var key = (horizontal, horizontal ? layout.Runs[i].Row : layout.Runs[i].Col);
                if (sides.TryGetValue(key, out var side))
                    layout.Offsets[i] = side * (Cell * 0.5f - GlassPanelDepth * 0.5f);
            }
        }

        /// <summary>
        /// `#` に挟まれた扉の寄せ量。表(サイン面)=廊下側の壁の面に、袖・垂れの板(厚み <see cref="DoorGlassThickness"/>)を揃える
        /// (廊下から見て引っ込まないように。部屋側は壁の厚みぶんのくぼみになる)。
        /// </summary>
        static float SolidWallDoorOffset(bool facesPositive) =>
            (facesPositive ? 1f : -1f) * (Cell * 0.5f - DoorGlassThickness * 0.5f);

        static void CreateDoor(
            Transform parent,
            GameObject prefab,
            DoorDef def,
            int row,
            int col,
            bool horizontal,
            bool facesPositive,
            Material glassMat,
            GlassParts glass,
            char panel,
            float wallOffset,
            float wallHeight,
            (int Count, float Height) tiers
        )
        {
            var root = new GameObject($"Door_{def.Symbol}_{row}_{col}");
            root.transform.SetParent(parent, false);
            // 壁の面に合わせて、壁と直交する向きへずらす
            root.transform.localPosition = new Vector3(
                Cell * col + (horizontal ? 0f : wallOffset),
                0f,
                Cell * row + (horizontal ? wallOffset : 0f)
            );
            // 表(サイン面)は広い方=廊下側へ。裏返すときは 180° 回す(袖壁も一緒に回る)。
            var yaw = (horizontal ? 0f : 90f) + (facesPositive ? 0f : 180f);
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            if (prefab != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                go.name = $"{def.Symbol}_Door";
                PlaceModel(go, prefab, Vector3.zero, Quaternion.identity, DoorScale);
                go.transform.localPosition = Vector3.Scale(
                    go.transform.localPosition,
                    new Vector3(1f, DoorHeightScale, 1f)
                );
                go.transform.localScale = Vector3.Scale(
                    go.transform.localScale,
                    new Vector3(1f, DoorHeightScale, 1f)
                );
                AddDoorInteraction(root, go, DoorScale);
            }

            // 外形は拡大後の寸法で埋める(埋め残し / はみ出しを防ぐ)
            var minX = def.MinX * DoorScale;
            var maxX = def.MaxX * DoorScale;
            var height = def.Height * DoorScale * DoorHeightScale;

            var half = Cell * 0.5f;

            // 見た目は隣の `$` `&` と同じモデルを開口の外だけ残して置く(方立・無目の線が隣と揃う)。
            // モデルが無ければ下の袖・垂れ壁の箱をガラスの板として見せる
            var (glassPrefab, glassModelHeight) = glass.Pick(panel, row, col);
            if (glassPrefab != null)
            {
                void Clip(string name, Vector2 min, Vector2 max) =>
                    CreateClippedGlass(
                        root.transform,
                        name,
                        glassPrefab,
                        glassModelHeight,
                        tiers,
                        min,
                        max
                    );
                // 垂れ壁のガラス上端は隣のガラス壁の段積み上端(tiers)に揃え、上階に床板が無い箇所の隙間を防ぐ
                var glassTop = tiers.Count * tiers.Height;
                Clip("GlassL", new Vector2(-half, 0f), new Vector2(minX, height));
                Clip("GlassR", new Vector2(maxX, 0f), new Vector2(half, height));
                Clip("GlassTop", new Vector2(-half, height), new Vector2(half, glassTop));
            }

            void Fill(string name, Vector3 center, Vector3 size)
            {
                var box = CreateFiller(root.transform, name, center, size, glassMat);
                if (box == null || glassPrefab == null)
                    return;
                // 当たりだけ残す
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            }

            // 袖は左右で幅が違う(扉の原点は開口の中心で、外形の中心ではない)
            Fill(
                "SideL",
                new Vector3((-half + minX) * 0.5f, wallHeight * 0.5f, 0f),
                new Vector3(minX + half, wallHeight, DoorGlassThickness)
            );
            Fill(
                "SideR",
                new Vector3((maxX + half) * 0.5f, wallHeight * 0.5f, 0f),
                new Vector3(half - maxX, wallHeight, DoorGlassThickness)
            );
            Fill(
                "Lintel",
                new Vector3((minX + maxX) * 0.5f, (height + wallHeight) * 0.5f, 0f),
                new Vector3(maxX - minX, wallHeight - height, DoorGlassThickness)
            );
        }

        // 切り出したメッシュはシーンに埋め込まれるので、同じ形(扉の種類 × 段の位置と高さ)は使い回す
        static readonly Dictionary<(Mesh, Vector2, Vector2, Vector2), Mesh> ClippedMeshes = new();

        /// <summary>
        /// `$` のモデルを隣と同じ段の積み方で置き、親のローカルで X・Y が min〜max の範囲だけ残す。
        /// 枠もガラスも箱なので、頂点を範囲へ寄せれば範囲との交わりになる(外の箱は潰れて見えなくなる)。
        /// </summary>
        static void CreateClippedGlass(
            Transform parent,
            string name,
            GameObject prefab,
            float modelHeight,
            (int Count, float Height) tiers,
            Vector2 min,
            Vector2 max
        )
        {
            if (max.x - min.x < 0.01f || max.y - min.y < 0.01f)
                return;
            var vertices = new List<Vector3>();
            for (var k = 0; k < tiers.Count; k++)
            {
                var bottom = tiers.Height * k;
                if (bottom + tiers.Height <= min.y + 0.01f || bottom >= max.y - 0.01f)
                    continue; // この段は範囲にかからない
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                // 差し替えたメッシュをシーンに持たせるため、プレハブとのつながりを切る
                PrefabUtility.UnpackPrefabInstance(
                    go,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                go.name = tiers.Count == 1 ? name : $"{name}_{k}";
                PlaceModel(go, prefab, Vector3.up * bottom, Quaternion.identity);
                FitToHeight(go, modelHeight, tiers.Height);

                foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var key = (filter.sharedMesh, min, max, new Vector2(bottom, tiers.Height));
                    if (ClippedMeshes.TryGetValue(key, out var cached) && cached != null)
                    {
                        filter.sharedMesh = cached;
                        continue;
                    }

                    // 扉ルートに対するモデルの置き方はどの扉でも同じなので、範囲と段で形が決まる
                    var toParent = parent.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    var fromParent = toParent.inverse;
                    var mesh = Object.Instantiate(filter.sharedMesh);
                    mesh.name = $"{filter.sharedMesh.name}_{go.name}";
                    mesh.GetVertices(vertices);
                    for (var i = 0; i < vertices.Count; i++)
                    {
                        var p = toParent.MultiplyPoint3x4(vertices[i]);
                        p.x = Mathf.Clamp(p.x, min.x, max.x);
                        p.y = Mathf.Clamp(p.y, min.y, max.y);
                        vertices[i] = fromParent.MultiplyPoint3x4(p);
                    }
                    mesh.SetVertices(vertices);
                    mesh.RecalculateBounds();
                    ClippedMeshes[key] = mesh;
                    filter.sharedMesh = mesh;
                }
            }
        }

        /// <summary>
        /// 扉の表(サイン面)を廊下側に向ける。奥行きでは部屋の方が深いことがあるので、両側の歩ける床の面積で判定する。
        /// true なら +Z(図の行番号が大きい側)を向ける。
        /// </summary>
        static bool FacesPositive(
            char[,] grid,
            int rows,
            int cols,
            int row,
            int col,
            bool horizontal
        )
        {
            var plus = ReachableFloor(
                grid,
                rows,
                cols,
                row + (horizontal ? 1 : 0),
                col + (horizontal ? 0 : 1)
            );
            var minus = ReachableFloor(
                grid,
                rows,
                cols,
                row - (horizontal ? 1 : 0),
                col - (horizontal ? 0 : 1)
            );
            return plus >= minus; // 引き分け(両側とも塞がり/同じ広さ)は既定の +Z
        }

        /// <summary>
        /// そのマスから歩いて行ける床の数。広さの比較にしか使わないので上限で打ち切る。
        /// <b>出入口(`+` と扉)は通らない</b>: 通してしまうと部屋と廊下が繋がって同じ広さになり、
        /// どちらが廊下か判定できなくなる(部屋は「出入口でしか出られない狭い所」で見分ける)。
        /// </summary>
        static int ReachableFloor(char[,] grid, int rows, int cols, int startRow, int startCol)
        {
            const int Cap = 600;
            bool Walkable(int r, int c) =>
                r >= 0
                && c >= 0
                && r < rows
                && c < cols
                && (grid[r, c] == '.' || IsStair(grid[r, c]));

            if (!Walkable(startRow, startCol))
                return 0;

            var seen = new HashSet<(int, int)> { (startRow, startCol) };
            var queue = new Queue<(int, int)>();
            queue.Enqueue((startRow, startCol));
            var count = 0;
            while (queue.Count > 0 && count < Cap)
            {
                var (r, c) = queue.Dequeue();
                count++;
                foreach (var (dr, dc) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nr = r + dr;
                    var nc = c + dc;
                    if (!Walkable(nr, nc) || !seen.Add((nr, nc)))
                        continue;
                    queue.Enqueue((nr, nc));
                }
            }
            return count;
        }

        static bool IsStair(char c) => c >= 'a' && c <= 'z';

        /// <summary>
        /// ガラスが直角に折れる角を、幅 0.5 倍のガラスの半コマで隣の列の面まで継ぐ(板はマス中心に立つので角で 2u 足りない)。
        /// 当たりも同じ長さで足す(run のコライダーは半コマを覆わないため)。
        /// </summary>
        static void CreateGlassCorner(
            Transform parent,
            GlassParts glass,
            char symbol,
            LineSegment segment,
            float wallHeight,
            (int Count, float Height) tiers
        )
        {
            CreateGlassPanel(parent, glass, symbol, segment, tiers);

            var collider = new GameObject($"GlassCornerCollider_{segment.Row}_{segment.Col}");
            collider.transform.SetParent(parent, false);
            var colliderHeight = wallHeight + FloorSlabThickness;
            collider.transform.localPosition = new Vector3(
                segment.Center.x,
                colliderHeight * 0.5f,
                segment.Center.y
            );
            var box = collider.AddComponent<BoxCollider>();
            box.size = segment.Horizontal
                ? new Vector3(segment.Length, colliderHeight, GlassColliderThickness)
                : new Vector3(GlassColliderThickness, colliderHeight, segment.Length);
        }

        /// <summary>ガラスの線の1区間に板を置く。板の幅(モデルのローカル X)は区間の長さに合わせる。</summary>
        static void CreateGlassPanel(
            Transform parent,
            GlassParts glass,
            char symbol,
            LineSegment segment,
            (int Count, float Height) tiers
        )
        {
            var (prefab, modelHeight) = glass.Pick(symbol, segment.Row, segment.Col);
            if (prefab == null)
                return;
            CreatePanelTiers(
                parent,
                segment.Name,
                prefab,
                modelHeight,
                tiers,
                new Vector3(segment.Center.x, 0f, segment.Center.y),
                Quaternion.Euler(0f, segment.Horizontal ? 0f : 90f, 0f),
                segment.Length / Cell
            );
        }

        /// <summary>
        /// 外周の開かない自動ドア。連続する `Y`(<paramref name="cells"/>、外周の座標)の中心・外周壁の厚みの真ん中に、
        /// 幅を連なりの長さに、高さを <paramref name="height"/> に合わせて置き、扉の面全体を当たりで塞ぐ。
        /// <paramref name="inset"/> は両脇の方立のぶん幅から引く量(ガラス面に組み込むとき。方立は開口の端に芯が来るので、
        /// 扉は方立の内側に収める)。
        /// 奥行きは外周壁の厚み(1マス)の<b>外側の面</b>に枠の面をそろえる(厚みの真ん中だと、外から見て扉だけ
        /// 2u 奥まって見える)。
        /// </summary>
        static void CreateAutoDoor(
            Transform parent,
            GameObject prefab,
            RectInt cells,
            bool[,] perimeter,
            bool[,] covered,
            float floorY,
            float inset,
            float height
        )
        {
            // 連なりの向き。1マスだけのときは、外周が続く向き(上下に外周のマスがあれば南北)で決める
            bool Ring(int r, int c) =>
                r >= 0
                && c >= 0
                && r < perimeter.GetLength(0)
                && c < perimeter.GetLength(1)
                && perimeter[r, c];
            var alongZ =
                cells.height > cells.width
                || (
                    cells.height == cells.width
                    && (Ring(cells.yMin - 1, cells.xMin) || Ring(cells.yMax, cells.xMin))
                );
            var length = Cell * Mathf.Max(cells.width, cells.height) - inset;
            var scale = length / AutoDoorWidth;

            // 外側の向き。連なりと直交する隣のうち、図の外・どの階も覆わないマスの側
            bool Outside(int r, int c) =>
                r < 0
                || c < 0
                || r >= covered.GetLength(0)
                || c >= covered.GetLength(1)
                || !covered[r, c];
            var outward = alongZ
                ? (
                    Outside(cells.yMin, cells.xMax) ? Vector3.right
                    : Outside(cells.yMin, cells.xMin - 1) ? Vector3.left
                    : Vector3.zero
                )
                : (
                    Outside(cells.yMax, cells.xMin) ? Vector3.forward
                    : Outside(cells.yMin - 1, cells.xMin) ? Vector3.back
                    : Vector3.zero
                );
            if (outward == Vector3.zero)
                Debug.LogWarning(
                    $"[MapLayoutBuilder] 自動ドア row {cells.yMin} col {cells.xMin}: 外側の向きが分からないので壁の厚みの真ん中に置きます。"
                );

            var root = new GameObject($"AutoDoor_{cells.yMin}_{cells.xMin}");
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(
                new Vector3(
                    Cell * (cells.x + (cells.width - 1) * 0.5f),
                    floorY,
                    Cell * (cells.y + (cells.height - 1) * 0.5f)
                )
                    + outward * (Cell * 0.5f - AutoDoorHalfDepth * scale),
                Quaternion.Euler(0f, alongZ ? 90f : 0f, 0f)
            );
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                model.transform.localScale = new Vector3(scale, height / AutoDoorHeight, scale);
                foreach (var col in model.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(col);
            }

            // 開かないので、扉と袖のガラスをまとめて1枚の板で塞ぐ
            var block = root.AddComponent<BoxCollider>();
            block.center = new Vector3(0f, height * 0.5f, 0f);
            block.size = new Vector3(length, height, DoorLeafColliderDepth);
        }

        /// <summary>
        /// 扉ルートに <see cref="DoorInteractor"/> と <see cref="SwingDoor"/> を付け、glb 内の扉板("Leaf")を割り当てる。
        /// 扉板が見つからない(結合された古い glb)場合は警告だけ出してそのままにする。
        /// </summary>
        static void AddDoorInteraction(GameObject root, GameObject model, float modelScale = 1f)
        {
            var leaf = SwingDoor.FindLeaf(model.transform);
            if (leaf == null)
            {
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {root.name}: 扉板 \"{SwingDoor.DefaultLeafName}\" が "
                        + "モデルにありません(結合された古い glb?)。開閉は付けません。"
                );
                return;
            }

            var door = root.AddComponent<SwingDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("_leaf").objectReferenceValue = leaf;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 扉板そのものに当たりを付ける。開くと扉板ごと室内側へ回って開口の脇に寄るので、
            // 「閉まっていれば通れない / 開ければ通れる」が当たりの付け外し無しで成立する。
            // 厚みは板の実寸ではなく 0.4u にする(薄すぎるとすり抜ける)。
            // size はモデルのローカル空間なので、拡大して置いた扉では拡大率で割って
            // ワールドでの厚みを 0.4u に保つ(割らないと 2.5 倍で 1.0u になりガラス面から飛び出す)。
            var mesh = leaf.GetComponentInChildren<Renderer>();
            if (mesh != null)
            {
                var local = mesh.localBounds;
                var block = mesh.gameObject.AddComponent<BoxCollider>();
                block.center = local.center;
                block.size = new Vector3(
                    local.size.x,
                    local.size.y,
                    DoorLeafColliderDepth / Mathf.Max(modelScale, 0.0001f)
                );
            }

            // 近づいたことの判定。壁の厚み(4u)を通り抜ける前に出したいので、扉の前後に届く半径にする。
            var zone = root.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.radius = DoorInteractRadius;
            zone.center = new Vector3(0f, DoorInteractHeight, 0f);

            var interactor = root.AddComponent<DoorInteractor>();
            var iso = new SerializedObject(interactor);
            iso.FindProperty("_door").objectReferenceValue = door;
            iso.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>扉の周りを埋める壁片。`#` の壁と同じ4u厚なので隣の壁と面が揃う。</summary>
        static GameObject CreateFiller(
            Transform parent,
            string name,
            Vector3 center,
            Vector3 size,
            Material mat
        )
        {
            if (size.x <= 0f || size.y <= 0f)
                return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void CreateStairs(
            Transform parent,
            GameObject prefab,
            StairsModel model,
            StairCells s,
            float rise,
            float baseY = 0f
        )
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = $"Stairs_{s.Letter}";
            var alongRows = s.Dir == StairDir.North || s.Dir == StairDir.South;
            var rowCells = s.Row1 - s.Row0 + 1;
            var colCells = s.Col1 - s.Col0 + 1;
            var width = Cell * (alongRows ? colCells : rowCells);
            var run = Cell * (alongRows ? rowCells : colCells);

            // 上り始めの端(下側)の床にピボットを置き、上る向きへ回す。モデルは -Z へ登るので、さらに Y180
            var cx = Cell * (s.Col0 + s.Col1) * 0.5f;
            var cz = Cell * (s.Row0 + s.Row1) * 0.5f;
            var basePos = s.Dir switch
            {
                StairDir.North => new Vector3(cx, baseY, Cell * s.Row0 - Cell * 0.5f),
                StairDir.South => new Vector3(cx, baseY, Cell * s.Row1 + Cell * 0.5f),
                StairDir.East => new Vector3(Cell * s.Col0 - Cell * 0.5f, baseY, cz),
                _ => new Vector3(Cell * s.Col1 + Cell * 0.5f, baseY, cz),
            };
            var heading = Quaternion.Euler(0f, 90f * (int)s.Dir, 0f);
            var yScale = rise / model.Rise;
            go.transform.SetLocalPositionAndRotation(
                basePos,
                heading * Quaternion.Euler(0f, 180f, 0f)
            );
            go.transform.localScale = new Vector3(width / model.Width, yScale, run / model.Run);

            // モデルは見た目だけ。当たりは斜面の箱で別に作る
            foreach (var col in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(col);
            CreateStairsRamp(
                parent,
                $"{s.Letter}",
                model.Steps,
                model.RailTop * yScale,
                basePos,
                heading,
                width,
                run,
                rise
            );
        }

        /// <summary>
        /// 折り返し階段の組を探す。踊り場 `=` へ上る下半分と、そこから逆向きに上る上半分が横に並び、
        /// 2本と踊り場でちょうど長方形を埋めているものだけを組にする(それ以外は半分ずつの階段のまま)。
        /// </summary>
        static List<FoldingPair> FindFoldingPairs(
            List<StairCells> stairCells,
            List<char[,]> grids,
            string where
        )
        {
            var pairs = new List<FoldingPair>();
            foreach (
                var lower in stairCells.Where(s => s.BaseFraction == 0f && s.RiseFraction < 1f)
            )
            {
                // 同じ階に折り返し階段が何組あってもよいよう、一番近い上半分と組にする
                var upper = stairCells
                    .Where(u =>
                        u.Letter != lower.Letter
                        && u.LowerFloor == lower.LowerFloor
                        && u.BaseFraction > 0f
                        && (int)u.Dir == ((int)lower.Dir + 2) % 4
                    )
                    .OrderBy(u => (Cells(u).center - Cells(lower).center).sqrMagnitude)
                    .FirstOrDefault();
                if (upper.Letter == default)
                    continue;

                var grid = grids[lower.LowerFloor];
                bool Inside(int r, int c) =>
                    r >= 0 && c >= 0 && r < grid.GetLength(0) && c < grid.GetLength(1);
                bool All(RectInt rect, System.Func<char, bool> ok)
                {
                    for (var r = rect.yMin; r < rect.yMax; r++)
                    for (var c = rect.xMin; c < rect.xMax; c++)
                        if (!Inside(r, c) || !ok(grid[r, c]))
                            return false;
                    return true;
                }

                // 2本を囲む長方形を、下半分の上る先へ踊り場の列(行)が続くかぎり伸ばす
                var stairs = Union(Cells(lower), Cells(upper));
                var cells = stairs;
                while (true)
                {
                    var edge = lower.Dir switch
                    {
                        StairDir.North => new RectInt(cells.xMin, cells.yMax, cells.width, 1),
                        StairDir.South => new RectInt(cells.xMin, cells.yMin - 1, cells.width, 1),
                        StairDir.East => new RectInt(cells.xMax, cells.yMin, 1, cells.height),
                        _ => new RectInt(cells.xMin - 1, cells.yMin, 1, cells.height),
                    };
                    if (!All(edge, ch => ch == Landing))
                        break;
                    cells = Union(cells, edge);
                }

                if (
                    cells.Equals(stairs)
                    || !All(cells, ch => ch == lower.Letter || ch == upper.Letter || ch == Landing)
                )
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {where}: 折り返し階段 '{lower.Letter}' / '{upper.Letter}' は"
                            + "踊り場と合わせて長方形にならないので、半分ずつの階段で作ります。"
                    );
                    continue;
                }
                pairs.Add(new FoldingPair(lower, upper, cells));
                Debug.Log(
                    $"[MapLayoutBuilder] {where}: 折り返し階段 '{lower.Letter}' / '{upper.Letter}' を1体のモデルで置きます"
                        + $"(col {cells.xMin}〜{cells.xMax - 1} / row {cells.yMin}〜{cells.yMax - 1})。"
                );
            }
            return pairs;

            static RectInt Cells(StairCells s) =>
                new RectInt(s.Col0, s.Row0, s.Col1 - s.Col0 + 1, s.Row1 - s.Row0 + 1);
            static RectInt Union(RectInt a, RectInt b)
            {
                var xMin = Mathf.Min(a.xMin, b.xMin);
                var yMin = Mathf.Min(a.yMin, b.yMin);
                return new RectInt(
                    xMin,
                    yMin,
                    Mathf.Max(a.xMax, b.xMax) - xMin,
                    Mathf.Max(a.yMax, b.yMax) - yMin
                );
            }
        }

        /// <summary>
        /// 折り返し階段を1体のモデルで置き、当たりをモデルの段に合わせて作る。
        /// モデルは踊り場を含めたマス全体へ伸縮し(高さは階高)、下の段が図の下半分の側に来なければ左右を反転する。
        /// 当たりはモデルの形に合わせ、段ごとの斜面と手すりの壁(<see cref="CreateStairsRamp"/>。下は埋めない)・
        /// 踊り場の床板と縁の壁・四隅の柱だけにする。段と踊り場の下は見た目どおり下の階から潜れる。
        /// </summary>
        static void CreateFoldingStairs(
            Transform parent,
            GameObject prefab,
            FoldingPair p,
            float storey
        )
        {
            var lower = p.Lower;
            var alongRows = lower.Dir == StairDir.North || lower.Dir == StairDir.South;
            var runLength = Cell * (alongRows ? p.Cells.height : p.Cells.width);
            var widthLength = Cell * (alongRows ? p.Cells.width : p.Cells.height);
            var center = CellCenter(p.Cells);
            var sx = widthLength / FoldingStairsModel.Width;
            var sy = storey / FoldingStairsModel.Rise;
            var sz = runLength / FoldingStairsModel.Depth;

            // 以下は下の段を上る向きを +Z、それに直交する向きを +X とした向きで組む。
            // モデルは +Z の端が上り口なので、さらに Y180 回す
            var climb = Quaternion.Euler(0f, 90f * (int)lower.Dir, 0f);
            var side = climb * Vector3.right;
            var lowerSide = Mathf.Sign(
                Vector3.Dot(
                    CellCenter(
                        new RectInt(
                            lower.Col0,
                            lower.Row0,
                            lower.Col1 - lower.Col0 + 1,
                            lower.Row1 - lower.Row0 + 1
                        )
                    ) - center,
                    side
                )
            );

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = $"Stairs_{lower.Letter}{p.Upper.Letter}";
            go.transform.SetLocalPositionAndRotation(
                center,
                climb * Quaternion.Euler(0f, 180f, 0f)
            );
            go.transform.localScale = new Vector3(sx, sy, sz);
            var lowerNode = go.GetComponentsInChildren<MeshFilter>(true)
                .FirstOrDefault(m =>
                    IsUnder(m.transform, t => t.name == FoldingStairsModel.LowerFlightNode)
                );
            if (lowerNode == null)
                Debug.LogWarning(
                    $"[MapLayoutBuilder] {prefab.name} に {FoldingStairsModel.LowerFlightNode} がありません。左右の向きを確かめずに置きます。"
                );
            else
            {
                var at = parent.InverseTransformPoint(
                    lowerNode.transform.TransformPoint(lowerNode.sharedMesh.bounds.center)
                );
                if (Mathf.Sign(Vector3.Dot(at - center, side)) != lowerSide)
                    go.transform.localScale = new Vector3(-sx, sy, sz);
            }
            // モデルは見た目だけ
            foreach (var col in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(col);

            // モデルの Z(+Z が上り口)を、下の段を上る向きの距離に直す
            float Along(float z) => -z * sz;
            var tread = FoldingStairsModel.Tread * sz;
            var run = tread * FoldingStairsModel.Steps;
            var landingY = FoldingStairsModel.LandingY * sy;
            var railHeight = FoldingStairsModel.RailTop * sy;
            var flightWidth =
                (FoldingStairsModel.FlightOuter - FoldingStairsModel.FlightInner) * sx;
            var flightOffset =
                (FoldingStairsModel.FlightOuter + FoldingStairsModel.FlightInner) * 0.5f * sx;
            var forward = climb * Vector3.forward;

            CreateStairsRamp(
                parent,
                $"{lower.Letter}",
                FoldingStairsModel.Steps,
                railHeight,
                center
                    + forward * Along(FoldingStairsModel.FlightStart)
                    + side * (lowerSide * flightOffset),
                climb,
                flightWidth,
                run,
                landingY,
                fillUnder: false
            );
            CreateStairsRamp(
                parent,
                $"{p.Upper.Letter}",
                FoldingStairsModel.Steps,
                railHeight,
                center
                    + forward * Along(FoldingStairsModel.LandingEdge)
                    - side * (lowerSide * flightOffset)
                    + Vector3.up * landingY,
                Quaternion.Euler(0f, 90f * (int)p.Upper.Dir, 0f),
                flightWidth,
                run,
                storey - landingY,
                fillUnder: false
            );

            // 踊り場の床板と、縁の壁(手すりを擦り抜けないように)
            var root = new GameObject($"StairsRamp_{lower.Letter}{p.Upper.Letter}_Landing");
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(center, climb);
            var landingNear = Along(FoldingStairsModel.LandingEdge);
            var landingFar = Along(-FoldingStairsModel.Depth * 0.5f);
            var landingLength = landingFar - landingNear;
            var landingMid = (landingNear + landingFar) * 0.5f;
            var outer = FoldingStairsModel.FlightOuter * sx;
            void Box(Transform parent, string name, Vector3 c, Vector3 size)
            {
                var box = new GameObject(name);
                box.transform.SetParent(parent, false);
                var collider = box.AddComponent<BoxCollider>();
                collider.center = c;
                collider.size = size;
            }
            var landingThickness = FoldingStairsModel.LandingThickness * sy;
            Box(
                root.transform,
                "Landing",
                new Vector3(0f, landingY - landingThickness * 0.5f, landingMid),
                new Vector3(outer * 2f, landingThickness, landingLength)
            );
            var railY = landingY + railHeight * 0.5f;
            Box(
                root.transform,
                "RailEnd",
                new Vector3(0f, railY, landingFar),
                new Vector3(outer * 2f, railHeight, RampRailThickness)
            );
            foreach (var s in new[] { -1f, 1f })
                Box(
                    root.transform,
                    s < 0f ? "RailL" : "RailR",
                    new Vector3(s * outer, railY, landingMid),
                    new Vector3(RampRailThickness, railHeight, landingLength)
                );

            // 四隅の柱(床ではないので StairsRamp_ の外に置き、Obstacle にする)
            var frame = new GameObject($"StairsFrame_{lower.Letter}{p.Upper.Letter}");
            frame.transform.SetParent(parent, false);
            frame.transform.SetLocalPositionAndRotation(center, climb);
            var columnWidth =
                (FoldingStairsModel.ColumnOuter - FoldingStairsModel.ColumnInner) * sx;
            var columnX =
                (FoldingStairsModel.ColumnOuter + FoldingStairsModel.ColumnInner) * 0.5f * sx;
            var columnDepth = FoldingStairsModel.ColumnDepth * sz;
            var columnZ = runLength * 0.5f - columnDepth * 0.5f;
            foreach (var x in new[] { -1f, 1f })
            foreach (var z in new[] { -1f, 1f })
                Box(
                    frame.transform,
                    "Column",
                    new Vector3(x * columnX, storey * 0.5f, z * columnZ),
                    new Vector3(columnWidth, storey, columnDepth)
                );
        }

        /// <summary>マスの範囲(x = col, y = row)の中心(床の高さ)。</summary>
        static Vector3 CellCenter(RectInt cells) =>
            new Vector3(
                Cell * (cells.xMin + (cells.width - 1) * 0.5f),
                0f,
                Cell * (cells.yMin + (cells.height - 1) * 0.5f)
            );

        /// <summary>
        /// 階段の当たり。段形状だと蹴上げ(階高/段数)が CharacterController の StepOffset を超えて登れないので、
        /// 段鼻を通る斜面の箱にする。斜面は1踏面ぶん手前から始めて下階の床面と、上端で上階の床面と面一になる。
        /// 左右には手すりぶんの壁を立てて、モデルの手すりを擦り抜けないようにする。斜面の下も埋める。
        /// </summary>
        static void CreateStairsRamp(
            Transform parent,
            string name,
            int steps,
            float railHeight,
            Vector3 basePos,
            Quaternion heading,
            float width,
            float run,
            float rise,
            bool fillUnder = true
        )
        {
            // 以下はローカルの +Z を上る向きとして組む
            var root = new GameObject($"StairsRamp_{name}");
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(basePos, heading);

            var tread = run / steps;

            // 段鼻は「1踏面ぶん手前で床面(Y=0)に届く直線」の上に並ぶ。その直線をそのまま斜面にする。
            // 上端は最上段の1つ手前の段鼻(= 上階の床面)で終わるので、最上段の踏面は下の Top で埋める
            var slope = new GameObject("Slope");
            slope.transform.SetParent(root.transform, false);
            slope.transform.SetLocalPositionAndRotation(
                new Vector3(0f, rise * 0.5f + RampLift, run * 0.5f - tread),
                Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f)
            );

            var length = Mathf.Sqrt(run * run + rise * rise);
            var ramp = slope.AddComponent<BoxCollider>();
            ramp.center = new Vector3(0f, -RampThickness * 0.5f, 0f);
            ramp.size = new Vector3(width, RampThickness, length);

            // モデルの手すりを擦り抜けないように左右に壁を立てる。斜面に沿って傾けた箱だと端も傾き、
            // 手すりが高いほど上り口や踊り場へ斜めにはみ出すので、端が垂直な平行四辺形の柱にする。
            // 範囲はモデルの手すりの支柱と同じく、1段目の蹴上げから最上段の手前の段鼻まで
            float SlopeY(float z) => (z + tread) * rise / run + RampLift;
            var railEnd = run - tread;
            var railOutline = new[]
            {
                new Vector2(0f, SlopeY(0f)),
                new Vector2(railEnd, SlopeY(railEnd)),
                new Vector2(railEnd, SlopeY(railEnd) + railHeight),
                new Vector2(0f, SlopeY(0f) + railHeight),
            };
            foreach (var side in new[] { -1f, 1f })
            {
                var rail = new GameObject(side < 0f ? "RailL" : "RailR");
                rail.transform.SetParent(root.transform, false);
                var x = side * width * 0.5f;
                var collider = rail.AddComponent<MeshCollider>();
                collider.sharedMesh = CreatePrismMesh(
                    $"StairsRail_{name}_{rail.name}",
                    railOutline,
                    x - RampRailThickness * 0.5f,
                    x + RampRailThickness * 0.5f
                );
                collider.convex = true;
            }

            // 最上段の踏面。上階の床は吹き抜けで抜いてあるので、ここが無いと登りきった所で落ちる
            var top = new GameObject("Top");
            top.transform.SetParent(root.transform, false);
            top.transform.localPosition = new Vector3(0f, rise, run - tread * 0.5f);
            var landing = top.AddComponent<BoxCollider>();
            landing.center = new Vector3(0f, -RampThickness * 0.5f, 0f);
            landing.size = new Vector3(width, RampThickness, tread);

            // 斜面の下。モデルの側面は三角の板で塞がっているのに当たりが無いと、横から階段の下へ潜り込めるので埋める。
            // 上面は斜面より少し下げて、歩く面は斜面の箱のままにする(下が吹き抜けのモデルでは埋めない)
            if (!fillUnder)
                return;
            var under = new GameObject("Under");
            under.transform.SetParent(root.transform, false);
            var fill = under.AddComponent<MeshCollider>();
            fill.sharedMesh = CreateUnderStairsMesh(
                $"StairsUnder_{name}",
                width,
                run,
                tread * rise / run + RampLift - UnderStairsGap,
                rise - UnderStairsGap,
                run - tread
            );
            fill.convex = true;
        }

        /// <summary>
        /// 階段の下を埋める柱状の当たり(横から見て、床・奥の端・上面の斜線で囲んだ形)。
        /// 上面は上り口で <paramref name="startTop"/>、<paramref name="slopeEnd"/> で <paramref name="endTop"/> に達し、奥の端まで平ら。
        /// </summary>
        static Mesh CreateUnderStairsMesh(
            string name,
            float width,
            float run,
            float startTop,
            float endTop,
            float slopeEnd
        )
        {
            // 横から見た輪郭(Z, Y)。左右(±X)に押し出す
            var outline = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(run, 0f),
                new Vector2(run, endTop),
                new Vector2(slopeEnd, endTop),
                new Vector2(0f, Mathf.Max(startTop, 0f)),
            };
            return CreatePrismMesh(name, outline, -width * 0.5f, width * 0.5f);
        }

        /// <summary>
        /// 横から見た輪郭(Z, Y。凸で順に並んだ頂点)を X の <paramref name="x0"/>〜<paramref name="x1"/> へ押し出した、
        /// convex の MeshCollider 用の柱。
        /// </summary>
        static Mesh CreatePrismMesh(string name, Vector2[] outline, float x0, float x1)
        {
            var vertices = new List<Vector3>();
            foreach (var x in new[] { x0, x1 })
            foreach (var p in outline)
                vertices.Add(new Vector3(x, p.y, p.x));
            // convex の MeshCollider は頂点から凸包を作るので、面は頂点を使い切る最低限でよい
            var n = outline.Length;
            var triangles = new List<int>();
            for (var i = 1; i < n - 1; i++)
            {
                triangles.AddRange(new[] { 0, i, i + 1 });
                triangles.AddRange(new[] { n, n + i + 1, n + i });
            }
            return new Mesh
            {
                name = name,
                vertices = vertices.ToArray(),
                triangles = triangles.ToArray(),
            };
        }

        // 外周のガラス板の材質。外が見えないよう不透明にし、黒くつやを強くして、周りの映り込みとハイライトで
        // ガラスの反射の質感を出す。既にあれば Editor で調整した値を上書きしない
        const string DarkGlassMaterial = "Glass_Dark";

        static Material GetOrCreateDarkGlass()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(
                $"{MaterialDir}/{DarkGlassMaterial}.mat"
            );
            if (existing != null)
                return existing;

            var mat = GetOrCreateMaterial(DarkGlassMaterial, new Color(0.02f, 0.025f, 0.03f));
            mat.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        static Material GetOrCreateMaterial(string name, Color color)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
                return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------------------------------------------------------------- マス→矩形

        /// <summary>true のマスを、なるべく大きい矩形にまとめる(オブジェクト数を減らすため)。</summary>
        internal static List<RectInt> MergeRects(bool[,] mask, int rows, int cols)
        {
            var used = new bool[rows, cols];
            var result = new List<RectInt>();

            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (!mask[r, c] || used[r, c])
                    continue;

                var c1 = c;
                while (c1 + 1 < cols && mask[r, c1 + 1] && !used[r, c1 + 1])
                    c1++;

                var r1 = r;
                while (
                    r1 + 1 < rows
                    && Enumerable.Range(c, c1 - c + 1).All(x => mask[r1 + 1, x] && !used[r1 + 1, x])
                )
                    r1++;

                for (var y = r; y <= r1; y++)
                for (var x = c; x <= c1; x++)
                    used[y, x] = true;

                result.Add(new RectInt(c, r, c1 - c + 1, r1 - r + 1));
            }

            return result;
        }

        readonly struct FenceRun
        {
            public readonly int Row,
                Col,
                Length;
            public readonly bool Horizontal;

            public FenceRun(int row, int col, int length, bool horizontal)
            {
                Row = row;
                Col = col;
                Length = length;
                Horizontal = horizontal;
            }
        }

        /// <summary>同じ記号のマスを矩形ではなく線分にまとめる。まず東西、残りを南北、最後に1マスずつ。</summary>
        static List<FenceRun> SymbolRuns(
            char[,] grid,
            int rows,
            int cols,
            System.Func<char, bool> match
        )
        {
            var used = new bool[rows, cols];
            var runs = new List<FenceRun>();
            bool IsFence(int r, int c) => match(grid[r, c]) && !used[r, c];

            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                if (!IsFence(r, c))
                    continue;
                var len = 0;
                while (c + len < cols && IsFence(r, c + len))
                    len++;
                if (len < 2)
                    continue;
                for (var i = 0; i < len; i++)
                    used[r, c + i] = true;
                runs.Add(new FenceRun(r, c, len, true));
            }

            for (var c = 0; c < cols; c++)
            for (var r = 0; r < rows; r++)
            {
                if (!IsFence(r, c))
                    continue;
                var len = 0;
                while (r + len < rows && IsFence(r + len, c))
                    len++;
                for (var i = 0; i < len; i++)
                    used[r + i, c] = true;
                runs.Add(new FenceRun(r, c, len, false));
            }

            return runs;
        }

        /// <summary>階段を上る向き。値 × 90° がその向きのヨー(北 = +Z = 0°)。</summary>
        enum StairDir
        {
            North = 0,
            East = 1,
            South = 2,
            West = 3,
        }

        /// <summary>
        /// 1本の階段。本体を置く範囲(下の階の図の座標)と上る向き、上の階で床を抜くマス(上の階の図の座標。
        /// 階ごとにZ原点がずれている建物では row が下の階とずれる)を持つ。
        /// </summary>
        readonly struct StairCells
        {
            public readonly char Letter;
            public readonly int LowerFloor,
                UpperFloor;
            public readonly int Row0,
                Row1,
                Col0,
                Col1;
            public readonly StairDir Dir;
            public readonly List<Vector2Int> Hole; // x = col, y = row

            // 折り返し階段(踊り場 `=` に面した階段)は階高の半分ずつ: 下半分は 0〜0.5、上半分は 0.5〜1
            public readonly float BaseFraction,
                RiseFraction;

            public StairCells(
                char letter,
                int lower,
                int upper,
                RectInt cells,
                StairDir dir,
                List<Vector2Int> hole,
                float baseFraction = 0f,
                float riseFraction = 1f
            )
            {
                BaseFraction = baseFraction;
                RiseFraction = riseFraction;
                Letter = letter;
                LowerFloor = lower;
                UpperFloor = upper;
                Row0 = cells.yMin;
                Row1 = cells.yMax - 1;
                Col0 = cells.xMin;
                Col1 = cells.xMax - 1;
                Dir = dir;
                Hole = hole;
            }
        }

        /// <summary>
        /// 同じ文字が1本の階段。書き方は3通り:
        /// <list type="bullet">
        /// <item>2つの階の同じ場所 — 本文の向き(無ければ北)へ上る。下の階が本体、上の階は床を抜く。</item>
        /// <item>2つの階で並んだ場所 — 2つを合わせた長さの1本。向きは本文の指定(<see cref="ReadStairDirs"/>)、
        /// 無ければ下の階のぶんから上の階のぶんへ上る。上り切る側の半分の真上の床を抜く。</item>
        /// <item>1つの階だけ — その階から1つ上の階へ。長い向きに上り、向きは本文の指定、
        /// 無ければ上り切った先が上の階で歩ける端を上端にする。
        /// 真上のマスは全部床を抜く。</item>
        /// </list>
        /// </summary>
        static List<StairCells> CollectStairs(
            List<char[,]> grids,
            FloorDef[] floors,
            Dictionary<char, StairDir> dirs,
            string where
        )
        {
            var result = new List<StairCells>();

            // 図の座標 → 別の階の図の座標(row だけずれる)
            int RowShift(int from, int to) =>
                Mathf.RoundToInt((floors[from].Origin.z - floors[to].Origin.z) / Cell);

            for (var letter = 'a'; letter <= 'z'; letter++)
            {
                var found = new List<(int Floor, RectInt Rect, List<Vector2Int> Cells)>();
                for (var f = 0; f < grids.Count; f++)
                {
                    var grid = grids[f];
                    var cells = new List<Vector2Int>();
                    for (var r = 0; r < grid.GetLength(0); r++)
                    for (var c = 0; c < grid.GetLength(1); c++)
                        if (grid[r, c] == letter)
                            cells.Add(new Vector2Int(c, r));
                    if (cells.Count > 0)
                        found.Add((f, Bounds(cells), cells));
                }

                if (found.Count == 0)
                    continue;
                if (found.Count > 2)
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {where}: 階段 '{letter}' が {found.Count} 階に出ています(1〜2階ぶん)。とばします。"
                    );
                    continue;
                }

                var lower = found[0];
                if (found.Count == 2)
                {
                    var upper = found[1];
                    var shift = RowShift(upper.Floor, lower.Floor);
                    var upperRect = new RectInt(
                        upper.Rect.x,
                        upper.Rect.y + shift,
                        upper.Rect.width,
                        upper.Rect.height
                    );
                    if (upperRect.Equals(lower.Rect))
                    {
                        // 向きは本文の指定、無ければ北(Area01)
                        result.Add(
                            new StairCells(
                                letter,
                                lower.Floor,
                                upper.Floor,
                                lower.Rect,
                                dirs.TryGetValue(letter, out var sameDir)
                                    ? sameDir
                                    : StairDir.North,
                                upper.Cells
                            )
                        );
                        continue;
                    }

                    var eastWest =
                        upperRect.y == lower.Rect.y
                        && upperRect.height == lower.Rect.height
                        && (upperRect.xMax == lower.Rect.xMin || lower.Rect.xMax == upperRect.xMin);
                    var northSouth =
                        upperRect.x == lower.Rect.x
                        && upperRect.width == lower.Rect.width
                        && (upperRect.yMax == lower.Rect.yMin || lower.Rect.yMax == upperRect.yMin);
                    if (!eastWest && !northSouth)
                    {
                        Debug.LogWarning(
                            $"[MapLayoutBuilder] {where}: 階段 '{letter}': 上下の階のマスが同じ場所でも、"
                                + "同じ幅で隣り合ってもいません。とばします。"
                        );
                        continue;
                    }

                    // 向きは本文の指定、無ければ下の階のぶんから上の階のぶんへ
                    var dir = eastWest
                        ? (upperRect.x < lower.Rect.x ? StairDir.West : StairDir.East)
                        : (upperRect.y < lower.Rect.y ? StairDir.South : StairDir.North);
                    if (dirs.TryGetValue(letter, out var given))
                    {
                        var alongX = given == StairDir.East || given == StairDir.West;
                        if (alongX == eastWest)
                            dir = given;
                        else
                            Debug.LogWarning(
                                $"[MapLayoutBuilder] {where}: 階段 '{letter}': 本文の向き({given})が図の並びと直交しています。"
                                    + $"{dir} へ上る向きにします。"
                            );
                    }

                    var body = eastWest
                        ? new RectInt(
                            Mathf.Min(upperRect.x, lower.Rect.x),
                            lower.Rect.y,
                            upperRect.width + lower.Rect.width,
                            lower.Rect.height
                        )
                        : new RectInt(
                            lower.Rect.x,
                            Mathf.Min(upperRect.y, lower.Rect.y),
                            lower.Rect.width,
                            upperRect.height + lower.Rect.height
                        );

                    // 床を抜くのは上り切る側の半分の真上(上の階の図でどちらに描いてあっても)。
                    // 下り始めの側は上の階の床が天井になる(階高の半分以上の頭上が空く)
                    var topIsUpper = dir switch
                    {
                        StairDir.East => upperRect.x > lower.Rect.x,
                        StairDir.West => upperRect.x < lower.Rect.x,
                        StairDir.North => upperRect.y > lower.Rect.y,
                        _ => upperRect.y < lower.Rect.y,
                    };
                    var topCells = topIsUpper
                        ? upper.Cells
                        : lower.Cells.Select(v => new Vector2Int(v.x, v.y - shift)).ToList();
                    result.Add(
                        new StairCells(letter, lower.Floor, upper.Floor, body, dir, topCells)
                    );
                    continue;
                }

                // 1つの階だけ: 1つ上の階(Y が次に高い階)へ
                var above = Enumerable
                    .Range(0, floors.Length)
                    .Where(g => floors[g].Origin.y > floors[lower.Floor].Origin.y + 0.01f)
                    .OrderBy(g => floors[g].Origin.y)
                    .DefaultIfEmpty(-1)
                    .First();
                if (above < 0)
                {
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {where}: 階段 '{letter}' の上の階がありません。とばします。"
                    );
                    continue;
                }

                var up = grids[above];
                var rowShift = RowShift(lower.Floor, above);
                bool Walkable(int r, int c)
                {
                    var ur = r + rowShift;
                    if (ur < 0 || c < 0 || ur >= up.GetLength(0) || c >= up.GetLength(1))
                        return false;
                    var ch = up[ur, c];
                    return ch != Void && ch != '#' && !IsPanel(ch) && ch != Fence;
                }
                bool EdgeWalkable(int r0, int r1, int c0, int c1)
                {
                    for (var r = r0; r <= r1; r++)
                    for (var c = c0; c <= c1; c++)
                        if (!Walkable(r, c))
                            return false;
                    return true;
                }

                var rect = lower.Rect;
                var (r0, r1, c0, c1) = (rect.yMin, rect.yMax - 1, rect.xMin, rect.xMax - 1);
                var hole = lower.Cells.Select(v => new Vector2Int(v.x, v.y + rowShift)).ToList();

                // 折り返し: 端が踊り場 `=` に面した階段は階高の半分。上る先が踊り場なら下半分、
                // 上り始めが踊り場なら上半分(踊り場から上の階へ)。向きは本文の指定が要る
                var grid0 = grids[lower.Floor];
                bool LandingEdge(int ra, int rb, int ca, int cb)
                {
                    for (var r = ra; r <= rb; r++)
                    for (var c = ca; c <= cb; c++)
                        if (
                            r >= 0
                            && c >= 0
                            && r < grid0.GetLength(0)
                            && c < grid0.GetLength(1)
                            && grid0[r, c] == Landing
                        )
                            return true;
                    return false;
                }
                var landingNorth = LandingEdge(r1 + 1, r1 + 1, c0, c1);
                var landingSouth = LandingEdge(r0 - 1, r0 - 1, c0, c1);
                var landingEast = LandingEdge(r0, r1, c1 + 1, c1 + 1);
                var landingWest = LandingEdge(r0, r1, c0 - 1, c0 - 1);
                if (landingNorth || landingSouth || landingEast || landingWest)
                {
                    if (!dirs.TryGetValue(letter, out var halfDir))
                    {
                        halfDir =
                            landingNorth ? StairDir.North
                            : landingSouth ? StairDir.South
                            : landingEast ? StairDir.East
                            : StairDir.West;
                        Debug.LogWarning(
                            $"[MapLayoutBuilder] {where}: 階段 '{letter}' は踊り場に面していますが向きの指定がありません。"
                                + $"踊り場へ上る({halfDir})向きにします。"
                        );
                    }
                    var towardLanding = halfDir switch
                    {
                        StairDir.North => landingNorth,
                        StairDir.South => landingSouth,
                        StairDir.East => landingEast,
                        _ => landingWest,
                    };
                    Debug.Log(
                        $"[MapLayoutBuilder] {where}: 階段 '{letter}' は折り返しの"
                            + (towardLanding ? "下半分(踊り場へ)" : "上半分(踊り場から)")
                            + $"。{halfDir} へ上る。"
                    );
                    result.Add(
                        new StairCells(
                            letter,
                            lower.Floor,
                            above,
                            rect,
                            halfDir,
                            // 下半分(踊り場まで)は上の階に届かないので、上の階の床は抜かない
                            towardLanding ? new List<Vector2Int>() : hole,
                            towardLanding ? 0f : 0.5f,
                            0.5f
                        )
                    );
                    continue;
                }

                StairDir single;
                bool fwd,
                    back;
                if (rect.height >= rect.width)
                {
                    fwd = EdgeWalkable(r1 + 1, r1 + 1, c0, c1); // 北の先
                    back = EdgeWalkable(r0 - 1, r0 - 1, c0, c1); // 南の先
                    single = fwd || !back ? StairDir.North : StairDir.South;
                }
                else
                {
                    fwd = EdgeWalkable(r0, r1, c1 + 1, c1 + 1); // 東の先
                    back = EdgeWalkable(r0, r1, c0 - 1, c0 - 1); // 西の先
                    single = fwd || !back ? StairDir.East : StairDir.West;
                }
                if (dirs.TryGetValue(letter, out var givenSingle))
                {
                    var alongRows = givenSingle == StairDir.North || givenSingle == StairDir.South;
                    if (alongRows == rect.height >= rect.width)
                    {
                        var ok =
                            givenSingle == StairDir.North || givenSingle == StairDir.East
                                ? fwd
                                : back;
                        if (!ok)
                            Debug.LogWarning(
                                $"[MapLayoutBuilder] {where}: 階段 '{letter}': 本文の向き({givenSingle})だと"
                                    + "上り切った先が上の階で歩けません。"
                            );
                        single = givenSingle;
                    }
                    else
                        Debug.LogWarning(
                            $"[MapLayoutBuilder] {where}: 階段 '{letter}': 本文の向き({givenSingle})が図の長い向きと直交しています。"
                                + $"{single} へ上る向きにします。"
                        );
                }
                else if (!fwd && !back)
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {where}: 階段 '{letter}': 上り切った先が上の階のどちらの端でも歩けません。"
                            + $"{single} へ上る向きにします。"
                    );
                else if (fwd && back)
                    Debug.LogWarning(
                        $"[MapLayoutBuilder] {where}: 階段 '{letter}': 上の階で両端とも歩けるので向きが決まりません。"
                            + $"{single} へ上る向きにします。"
                    );

                result.Add(new StairCells(letter, lower.Floor, above, rect, single, hole));
            }

            return result;
        }

        static RectInt Bounds(List<Vector2Int> cells)
        {
            var xMin = cells.Min(v => v.x);
            var yMin = cells.Min(v => v.y);
            return new RectInt(
                xMin,
                yMin,
                cells.Max(v => v.x) - xMin + 1,
                cells.Max(v => v.y) - yMin + 1
            );
        }
    }
}
#endif
