using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreativeAI.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CreativeAI.EditorTools
{
    /// <summary>
    /// マップの文字図(<see cref="MapLayoutBuilder"/> と同じもの)から、ミニマップの距離フィールドのテクスチャを焼く。
    /// 建物の階ごとに、距離フィールドと線の種類の ID 画像を 1 枚ずつ PNG で書き出し、<see cref="MinimapLayout"/> にまとめる。
    /// Tools &gt; CreativeAI &gt; Map から実行。
    /// </summary>
    public static class MinimapBaker
    {
        /// <summary>書き出し先。</summary>
        public const string AssetPath = "Assets/_Project/UI/Map/Data/MinimapLayout.asset";

        /// <summary>テクスチャ(PNG)の書き出し先のフォルダ。</summary>
        public const string TextureFolder = "Assets/_Project/UI/Map/Data/Fields";

        /// <summary>テクスチャの合計の大きさの目安(バイト)。超えたら警告する。</summary>
        private const long TextureBudgetBytes = 15L * 1024 * 1024;

        private const float Cell = MapLayoutBuilder.Cell;

        // 建物の表示名(全画面マップの階の名前に添える)。載っていない建物(本棟)は名前を添えない
        private static readonly Dictionary<string, string> BuildingNames = new()
        {
            { "Lab", "研究棟" },
        };
        private const float DoorInset = 0.4f; // 扉の線を両隣の壁から離す量(u)。壁と見分けるため

        [MenuItem("Tools/CreativeAI/Map/Bake Minimap")]
        public static void Bake()
        {
            var plans = MapLayoutBuilder.LoadFloorPlans();
            if (plans == null)
                return;

            Directory.CreateDirectory(TextureFolder);
            // 図の読み込み順(建物ごとに低い階から)のまま並べる
            var levels = plans.Select(BuildLevel).Where(level => level != null).ToList();
            AssetDatabase.Refresh();
            DeleteStaleTextures(levels);

            long bytes = 0;
            foreach (var level in levels)
            {
                level.Field = ImportTexture(FieldPath(level, "field"), false);
                level.Ids = ImportTexture(FieldPath(level, "ids"), true);
                var size = TextureBytes(level.Field) + TextureBytes(level.Ids);
                bytes += size;
                Debug.Log(
                    $"[MinimapBaker] {level.Title}(高さ {level.Height:F1}): "
                        + $"{level.Field.width}x{level.Field.height} テクセル、階段 {level.Stairs.Count} 個、{size / 1024f / 1024f:F2}MB"
                );
            }

            var layout = AssetDatabase.LoadAssetAtPath<MinimapLayout>(AssetPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<MinimapLayout>();
                AssetDatabase.CreateAsset(layout, AssetPath);
            }
            layout.SetLevels(levels);
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();

            var total = $"テクスチャは合計 {bytes / 1024f / 1024f:F1}MB";
            if (bytes > TextureBudgetBytes)
                Debug.LogWarning($"[MinimapBaker] {total}で、目安の 15MB を超えています。");
            Debug.Log(
                $"[MinimapBaker] {AssetPath} に {levels.Count} 階ぶん書き出しました。{total}。"
            );
        }

        // 実行時に GPU に載る大きさ。Profiler.GetRuntimeMemorySizeLong は Editor では CPU 側の写しも数えて 2 倍になるので、
        // 画像の縦横と形式から計算する(ミップマップは無い)
        private static long TextureBytes(Texture2D texture) =>
            (long)
                GraphicsFormatUtility.ComputeMipmapSize(
                    texture.width,
                    texture.height,
                    texture.graphicsFormat
                );

        // 階の名前を変えたり階を消したりして、今回書き出さなかった古い PNG を消す
        private static void DeleteStaleTextures(List<MinimapLayout.Level> levels)
        {
            var current = new HashSet<string>(
                levels.SelectMany(level =>
                    new[] { FieldPath(level, "field"), FieldPath(level, "ids") }
                )
            );
            foreach (var file in Directory.GetFiles(TextureFolder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                if (current.Contains(path))
                    continue;
                AssetDatabase.DeleteAsset(path);
                Debug.Log($"[MinimapBaker] 使われなくなった {path} を消しました。");
            }
        }

        private static string FieldPath(MinimapLayout.Level level, string kind)
        {
            var building = string.IsNullOrEmpty(level.BuildingId) ? "Main" : level.BuildingId;
            return $"{TextureFolder}/{building}_{level.Label}_{kind}.png";
        }

        private static MinimapLayout.Level BuildLevel(MapLayoutBuilder.FloorPlan plan)
        {
            var level = new MinimapLayout.Level
            {
                BuildingId = plan.Building,
                Building = BuildingNames.TryGetValue(plan.Building, out var name)
                    ? name
                    : string.Empty,
                Label = plan.Floor,
                Height = plan.Origin.y,
            };

            var grid = plan.Grid;
            var rows = grid.GetLength(0);
            var cols = grid.GetLength(1);

            // 階段の本体は床とは別に持つ(下の階の図では床なしのマスにかかることがある)
            var stairMask = new bool[rows, cols];
            foreach (var (cells, up) in plan.Stairs)
            {
                for (var r = cells.yMin; r < cells.yMax; r++)
                for (var c = cells.xMin; c < cells.xMax; c++)
                    if (r >= 0 && c >= 0 && r < rows && c < cols)
                        stairMask[r, c] = true;
                level.Stairs.Add(
                    new MinimapLayout.Stair { Rect = CellsRect(plan, cells), Up = up }
                );
            }

            var groundMask = new bool[rows, cols];
            var wallMask = new bool[rows, cols];
            int minRow = rows,
                maxRow = -1,
                minCol = cols,
                maxCol = -1;
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                groundMask[r, c] = plan.HasFloor[r, c] || stairMask[r, c];
                wallMask[r, c] =
                    plan.HasFloor[r, c] && (grid[r, c] == '#' || plan.WallBackedGlass[r, c]);
                if (!groundMask[r, c])
                    continue;
                minRow = Mathf.Min(minRow, r);
                maxRow = Mathf.Max(maxRow, r);
                minCol = Mathf.Min(minCol, c);
                maxCol = Mathf.Max(maxCol, c);
            }

            if (maxRow < 0)
            {
                Debug.LogError(
                    $"[MinimapBaker] {level.Title}: 床も階段も無い階なので、ミニマップに入れません。マップの文字図を確かめてください。"
                );
                return null;
            }

            // 床と階段のある範囲(建物の図の余白は含めない)。全画面マップはこれが収まるように描く
            level.Bounds = CellsRect(
                plan,
                new RectInt(minCol, minRow, maxCol - minCol + 1, maxRow - minRow + 1)
            );

            var image = MinimapDistanceField.Build(
                level.FieldRect,
                new Vector2(plan.Origin.x, plan.Origin.z),
                Cell,
                groundMask,
                stairMask,
                wallMask,
                CollectLines(plan, wallMask)
            );
            WritePng(FieldPath(level, "field"), image.Width, image.Height, image.Field);
            WritePng(
                FieldPath(level, "ids"),
                image.Width,
                image.Height,
                image.Ids.Select(id => new Color32(id, id, id, 255)).ToArray()
            );
            return level;
        }

        /// <summary>その階の線(壁の縁・ガラス・柵・扉)を集める。</summary>
        private static List<MinimapDistanceField.Line> CollectLines(
            MapLayoutBuilder.FloorPlan plan,
            bool[,] wallMask
        )
        {
            var lines = new List<MinimapDistanceField.Line>();
            AddWallEdges(lines, plan, wallMask);
            foreach (var segment in plan.Glass)
                AddSegment(lines, plan, segment, MinimapField.LineKind.Glass);
            foreach (var segment in plan.Fences)
                AddSegment(lines, plan, segment, MinimapField.LineKind.Fence);
            foreach (var segment in plan.Doors)
                AddSegment(lines, plan, segment, MinimapField.LineKind.Door);
            return lines;
        }

        private static void WritePng(string assetPath, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(assetPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        /// <summary>
        /// 書き出した PNG を、データとして正しく読めるように取り込み直す
        /// (色を補正しない・縮小しない・圧縮しない・端を繰り返さない)。ID 画像は 1 チャンネルにして補間しない。
        /// </summary>
        private static Texture2D ImportTexture(string assetPath, bool ids)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = ids
                ? TextureImporterType.SingleChannel
                : TextureImporterType.Default;
            if (ids)
            {
                // 1 チャンネルにするときの読み元(R)は、TextureImporterSettings 経由でしか決められない
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
                importer.SetTextureSettings(settings);
            }
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = ids ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 8192;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        /// <summary>
        /// 壁のマスのうち、歩ける床(壁以外の床・階段)に面した辺に、壁の内側へ細い線を引く。
        /// 壁のかたまりは暗く塗り、部屋の形はこの線で見せる。
        /// 外周のガラスも壁と同じ1マスの厚みなので、建物の内側の面へガラスの線を引く(内側が吹き抜けでも引く)。
        /// </summary>
        private static void AddWallEdges(
            List<MinimapDistanceField.Line> lines,
            MapLayoutBuilder.FloorPlan plan,
            bool[,] wallMask
        )
        {
            var rows = wallMask.GetLength(0);
            var cols = wallMask.GetLength(1);
            var walkable = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                walkable[r, c] = plan.HasFloor[r, c] && !wallMask[r, c];
            foreach (var (cells, _) in plan.Stairs)
                for (var r = Mathf.Max(0, cells.yMin); r < Mathf.Min(rows, cells.yMax); r++)
                for (var c = Mathf.Max(0, cells.xMin); c < Mathf.Min(cols, cells.xMax); c++)
                    walkable[r, c] = true;

            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                // 裏が壁のガラスは、面の線を plan.Glass から引く
                if (!wallMask[r, c] || plan.WallBackedGlass[r, c])
                    continue;
                var isGlass = plan.PerimeterGlass[r, c];
                var kind = isGlass ? MinimapField.LineKind.Glass : MinimapField.LineKind.WallEdge;
                var width = MinimapField.LineWidth(kind);
                bool Open(int y, int x) =>
                    y >= 0
                    && x >= 0
                    && y < rows
                    && x < cols
                    && (isGlass ? !wallMask[y, x] : walkable[y, x]);

                var cell = CellsRect(plan, new RectInt(c, r, 1, 1));
                if (Open(r, c - 1))
                    Add(lines, kind, new Rect(cell.xMin, cell.yMin, width, cell.height));
                if (Open(r, c + 1))
                    Add(lines, kind, new Rect(cell.xMax - width, cell.yMin, width, cell.height));
                if (Open(r - 1, c))
                    Add(lines, kind, new Rect(cell.xMin, cell.yMin, cell.width, width));
                if (Open(r + 1, c))
                    Add(lines, kind, new Rect(cell.xMin, cell.yMax - width, cell.width, width));
            }
        }

        /// <summary>
        /// ガラス・柵・扉の線を、実際のマップと同じ位置に引く。ガラスと柵は角で欠けないよう両端を線の太さの半分だけ伸ばし、
        /// 扉は両隣の壁と見分けられるよう両端を縮める。
        /// </summary>
        private static void AddSegment(
            List<MinimapDistanceField.Line> lines,
            MapLayoutBuilder.FloorPlan plan,
            MapLayoutBuilder.LineSegment segment,
            MinimapField.LineKind kind
        )
        {
            var width = MinimapField.LineWidth(kind);
            var length =
                segment.Length + (kind == MinimapField.LineKind.Door ? -DoorInset * 2f : width);
            var size = segment.Horizontal ? new Vector2(length, width) : new Vector2(width, length);
            var center = new Vector2(plan.Origin.x, plan.Origin.z) + segment.Center;
            Add(lines, kind, new Rect(center - size * 0.5f, size));
        }

        /// <summary>図のマス範囲(x = col, y = row)をワールドの XZ の範囲にする。</summary>
        private static Rect CellsRect(MapLayoutBuilder.FloorPlan plan, RectInt cells) =>
            new(
                plan.Origin.x + (cells.x - 0.5f) * Cell,
                plan.Origin.z + (cells.y - 0.5f) * Cell,
                cells.width * Cell,
                cells.height * Cell
            );

        private static void Add(
            List<MinimapDistanceField.Line> lines,
            MinimapField.LineKind kind,
            Rect rect
        ) => lines.Add(new MinimapDistanceField.Line(kind, rect));
    }
}
