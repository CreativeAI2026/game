using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CreativeAI.EditorTools;
using CreativeAI.UI;
using NUnit.Framework;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// ミニマップの柵・ガラス・扉の線が、実際のマップと同じ位置に引かれることの検証。
    /// </summary>
    public sealed class MinimapBakerTests
    {
        private const float Cell = MapLayoutBuilder.Cell;

        // 図の位置はマス単位(マスの中心が整数、北の行ほど row が大きい)
        [Test]
        public void 橋の柵の線は歩ける床の両縁に引く()
        {
            var fences = Lines(MinimapField.LineKind.Fence, "#.#", "-.-", "-.-", "-.-", "#.#");

            Assert.That(Covers(fences, 0.5f, 2f), Is.True, "西の縁");
            Assert.That(Covers(fences, 1.5f, 2f), Is.True, "東の縁");
            Assert.That(Covers(fences, 0f, 2f), Is.False, "柵のマスの中心には引かない");
            Assert.That(Covers(fences, 2f, 2f), Is.False, "柵のマスの中心には引かない");
        }

        [Test]
        public void 広い床の柵の線は床の端に引き橋の柵の線とつながる()
        {
            var fences = Lines(
                MinimapField.LineKind.Fence,
                ".........",
                ".........",
                ".........",
                ".........",
                "----.----",
                "   -.-   ",
                "   -.-   ",
                "   -.-   ",
                "   #.#   "
            );

            foreach (var x in new[] { 0f, 1f, 2f, 3f, 3.5f })
                Assert.That(Covers(fences, x, 3.5f), Is.True, $"広い床の端 x={x}");
            foreach (var y in new[] { 3.5f, 3f, 2f, 1f })
                Assert.That(Covers(fences, 3.5f, y), Is.True, $"橋の縁 y={y}");
            Assert.That(Covers(fences, 1f, 4f), Is.False, "柵のマスの中心には引かない");
            Assert.That(Covers(fences, 4f, 3.5f), Is.False, "橋の入口はふさがない");
        }

        [Test]
        public void ガラスと扉の線は隣の壁の廊下側の面にそろえる()
        {
            // 北が広い廊下、南が狭い部屋。間の壁にガラスと扉(`R`)がある
            var map = new[]
            {
                "########",
                "........",
                "........",
                "##$$R$##",
                " #....# ",
                " ###### ",
            };
            var glass = Lines(MinimapField.LineKind.Glass, map);
            var doors = Lines(MinimapField.LineKind.Door, map);

            Assert.That(Covers(glass, 2f, 2.48f), Is.True, "ガラスは廊下側の壁の面");
            Assert.That(Covers(glass, 2f, 2f), Is.False, "ガラスはマスの中心ではない");
            Assert.That(Covers(doors, 4f, 2.48f), Is.True, "扉はガラスと同じ面");
            Assert.That(Covers(doors, 4f, 2f), Is.False, "扉はマスの中心ではない");
        }

        [Test]
        public void 裏が壁のガラスはガラスの面だけに線を引く()
        {
            var map = new[] { "#####", "#$$$#", "#...#", "#...#", "#####" };
            var glass = Lines(MinimapField.LineKind.Glass, map);
            var walls = Lines(MinimapField.LineKind.WallEdge, map);

            Assert.That(Covers(glass, 2f, 2.52f), Is.True, "部屋側の面");
            Assert.That(Covers(walls, 2f, 3.55f), Is.False, "裏の壁の縁には引かない");
        }

        [Test]
        public void 外周のガラスの線は建物の内側の面に引く()
        {
            var perimeterGlass = new bool[3, 3];
            perimeterGlass[1, 0] = true;
            var glass = Lines(
                MinimapField.LineKind.Glass,
                new[] { "###", "#.#", "###" },
                perimeterGlass
            );

            Assert.That(Covers(glass, 0.45f, 1f), Is.True, "内側の面");
            Assert.That(Covers(glass, 0f, 1f), Is.False, "厚みの中心ではない");
        }

        private static bool Covers(IEnumerable<Rect> lines, float col, float row) =>
            lines.Any(rect => rect.Contains(new Vector2(col, row) * Cell));

        private static List<Rect> Lines(MinimapField.LineKind kind, params string[] map) =>
            Lines(kind, map, new bool[map.Length, map[0].Length]);

        // 図は北(上)の行から書く
        private static List<Rect> Lines(
            MinimapField.LineKind kind,
            string[] map,
            bool[,] perimeterGlass
        )
        {
            var rows = map.Length;
            var cols = map[0].Length;
            var grid = new char[rows, cols];
            var hasFloor = new bool[rows, cols];
            var wallMask = new bool[rows, cols];
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                grid[r, c] = map[rows - 1 - r][c];
                hasFloor[r, c] = grid[r, c] != ' ';
                wallMask[r, c] = grid[r, c] == '#';
            }

            var faceSides = new Dictionary<(bool Horizontal, int Line), int>();
            var glass = Layout(grid, hasFloor, ch => ch == '$');
            Call("FlushToCorridor", glass, grid, hasFloor);
            var wallBackedGlass = (bool[,])Call("WallBackedGlassMask", grid, glass);
            for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
                wallMask[r, c] |= wallBackedGlass[r, c];
            var fences = Layout(grid, hasFloor, ch => ch == '-');
            var narrow = Call("NarrowToWalkway", fences, grid, hasFloor, "テスト");
            var plan = Activator.CreateInstance(
                typeof(MapLayoutBuilder.FloorPlan),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new object[]
                {
                    "テスト",
                    "1F",
                    Vector3.zero,
                    grid,
                    perimeterGlass,
                    wallBackedGlass,
                    hasFloor,
                    new List<(RectInt, Vector2Int)>(),
                    Segments(Call("GlassSegments", grid, glass, fences, faceSides)),
                    Segments(Call("FenceSegments", grid, fences, narrow, hasFloor)),
                    Segments(Call("DoorSegments", grid, new bool[rows, cols], glass, faceSides)),
                },
                null
            );
            var lines =
                (List<MinimapDistanceField.Line>)
                    TestReflection.InvokeStatic(
                        typeof(MinimapBaker),
                        "CollectLines",
                        plan,
                        wallMask
                    );
            return lines.Where(line => line.Kind == kind).Select(line => line.Rect).ToList();
        }

        private static object Call(string method, params object[] args) =>
            TestReflection.InvokeStatic(typeof(MapLayoutBuilder), method, args);

        private static List<MapLayoutBuilder.LineSegment> Segments(object segments) =>
            ((IEnumerable)segments).Cast<MapLayoutBuilder.LineSegment>().ToList();

        private static object Layout(char[,] grid, bool[,] hasFloor, Func<char, bool> match) =>
            TestReflection.InvokeStatic(
                typeof(MapLayoutBuilder).GetNestedType("LineLayout", BindingFlags.NonPublic),
                "Build",
                grid,
                hasFloor,
                grid.GetLength(0),
                grid.GetLength(1),
                match
            );
    }
}
