using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CreativeAI.EditorTools;
using NUnit.Framework;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// 空中の歩道・壁の切れ目・エレベータの乗り場の柵と床が、図のとおりになることの検証。
    /// </summary>
    public sealed class MapWalkwayFenceTests
    {
        [Test]
        public void 幅1マスの歩道は両側と突き当たりの柵の床を張らない()
        {
            var floor = FloorAfterNarrowing("#.#", "-.-", "-.-", "-.-", "-.-", "---");

            Assert.That(floor, Is.EqualTo(new[] { "#.#", " . ", " . ", " . ", " . ", "   " }));
        }

        [Test]
        public void 両端が壁に突き当たる柵は床を張らず壁の開口と同じ幅になる()
        {
            var floor = FloorAfterNarrowing("#..#", "-..-", "-..-", "-..-", "#..#");

            Assert.That(floor, Is.EqualTo(new[] { "#..#", " .. ", " .. ", " .. ", "#..#" }));
        }

        [Test]
        public void 壁に挟まれた通路の突き当たりの柵は床を壁の角まで残す()
        {
            var map = new[] { "#    ", "#--##", "#..##", "#..##" };

            Assert.That(FloorAfterNarrowing(map), Is.EqualTo(map));
        }

        [Test]
        public void 階段の上り口で途切れた通路の柵も床を張らず壁の開口と同じ幅になる()
        {
            var withStairs = FloorAfterNarrowing(
                "#..###",
                "-..-  ",
                "-..qq=",
                "-..pp=",
                "-..-  ",
                "#..###"
            );
            var arrival = FloorAfterNarrowing("#..#", "-..-", "-.. ", "-..-", "#..#");

            Assert.That(
                withStairs,
                Is.EqualTo(new[] { "#..###", " ..   ", " ..qq=", " ..pp=", " ..   ", "#..###" })
            );
            Assert.That(arrival, Is.EqualTo(new[] { "#..#", " .. ", " .. ", " .. ", "#..#" }));
        }

        [Test]
        public void エレベータの乗り場は歩道と同じ幅になり縦穴の外側の柵には床を張らない()
        {
            var floor = FloorAfterNarrowing(
                "-.-   ",
                "-.-   ",
                "-.----",
                "-.-  -",
                "-.-  -",
                "-....-",
                "------"
            );

            Assert.That(
                floor,
                Is.EqualTo(
                    new[] { " .    ", " .    ", " .    ", " .    ", " .    ", " .... ", "      " }
                )
            );
        }

        [Test]
        public void 幅2マスのエレベータの乗り場を囲む柵にも床を張らない()
        {
            var floor = FloorAfterNarrowing(
                "-.-  ",
                "-.-  ",
                "-.---",
                "-.  -",
                "-.  -",
                "-...-",
                "-...-",
                "-----"
            );

            Assert.That(
                floor,
                Is.EqualTo(
                    new[] { " .   ", " .   ", " .   ", " .   ", " .   ", " ... ", " ... ", "     " }
                )
            );
        }

        [Test]
        public void 縦穴の柵と横の通路の柵を継ぐ1マスの柵にも床を張らない()
        {
            var floor = FloorAfterNarrowing(
                "#####..#",
                "    -..-",
                "  ---..-",
                "  -  ..-",
                "  -  ..-",
                "  ---..-",
                "    -..-",
                "#----..-",
                "#......-",
                "#####..#"
            );

            Assert.That(
                floor,
                Is.EqualTo(
                    new[]
                    {
                        "#####..#",
                        "     .. ",
                        "     .. ",
                        "     .. ",
                        "     .. ",
                        "     .. ",
                        "     .. ",
                        "#    .. ",
                        "#...... ",
                        "#####..#",
                    }
                )
            );
        }

        [Test]
        public void エレベータのマスは一番下の階だけ床になり上の階は縦穴になる()
        {
            var maps = new List<Dictionary<int, string>>
            {
                new() { [0] = "...", [1] = ".Z." },
                new() { [0] = "...", [1] = ".ZZ" },
                new() { [0] = "Z..", [1] = ".ZZ" },
            };

            TestReflection.InvokeStatic(typeof(MapLayoutBuilder), "OpenElevatorShafts", maps);

            Assert.That(maps.Select(m => m[1]), Is.EqualTo(new[] { "...", ". .", ".  " }));
            Assert.That(maps.Select(m => m[0]), Is.EqualTo(new[] { "...", "...", "..." }));
        }

        [Test]
        public void 広い床の縁の柵に直角に付く細い通路の柵は角のマスだけ床を残す()
        {
            // 5F の東の通路の入口(col 86〜99 / row 60〜50)と同じ形。縦の柵(col 10)は広い床の縁、
            // 横の `---` は1マス幅の通路の柵。角のマスの床まで抜くと、縁の柵の続きが途切れて穴が開く
            var floor = FloorAfterNarrowing(
                "##..#######  #",
                "..........-  $",
                "..........---$",
                "..............",
                "..........---$",
                "..........-  $",
                "..........-  $",
                "--.--------  $"
            );

            Assert.That(
                floor,
                Is.EqualTo(
                    new[]
                    {
                        "##..#######  #",
                        "..........-  $",
                        "..........-  $",
                        "..............",
                        "..........-  $",
                        "..........-  $",
                        "..........-  $",
                        "--.--------  $",
                    }
                )
            );
        }

        [Test]
        public void 部屋の縁の柵は床を残す()
        {
            var map = new[] { "#####", "#...-", "#...-", "#...-", "#----" };

            Assert.That(FloorAfterNarrowing(map), Is.EqualTo(map));
        }

        [Test]
        public void 横の柵どうしを継ぐ1マスの柵は縦向きになる()
        {
            var grid = Grid("....", "----", "-  -", "----");
            var layout = BuildLayout(grid, Floor(grid));
            var runOfCell = TestReflection.GetField<int[,]>(layout, "RunOfCell");
            var horizontals = TestReflection.GetField<bool[]>(layout, "Horizontals");

            Assert.That(horizontals[runOfCell[1, 0]], Is.False);
            Assert.That(horizontals[runOfCell[1, 3]], Is.False);
        }

        // 図は北(上)の行から書く。床の無くなったマスを空白にした図を返す
        private static string[] FloorAfterNarrowing(params string[] map)
        {
            var grid = Grid(map);
            var floor = Floor(grid);
            TestReflection.InvokeStatic(
                typeof(MapLayoutBuilder),
                "NarrowToWalkway",
                BuildLayout(grid, floor),
                grid,
                floor,
                "テスト"
            );

            return Enumerable
                .Range(0, map.Length)
                .Select(i => map.Length - 1 - i)
                .Select(r =>
                    string.Concat(
                        Enumerable
                            .Range(0, grid.GetLength(1))
                            .Select(c => floor[r, c] ? grid[r, c] : ' ')
                    )
                )
                .ToArray();
        }

        private static object BuildLayout(char[,] grid, bool[,] floor)
        {
            var type = typeof(MapLayoutBuilder).GetNestedType("LineLayout", BindingFlags.NonPublic);
            Assert.That(type, Is.Not.Null);
            Func<char, bool> isFence = ch => ch == '-';
            return TestReflection.InvokeStatic(
                type,
                "Build",
                grid,
                floor,
                grid.GetLength(0),
                grid.GetLength(1),
                isFence
            );
        }

        private static char[,] Grid(params string[] map)
        {
            var grid = new char[map.Length, map[0].Length];
            for (var r = 0; r < map.Length; r++)
            for (var c = 0; c < map[0].Length; c++)
                grid[r, c] = map[map.Length - 1 - r][c];
            return grid;
        }

        private static bool[,] Floor(char[,] grid)
        {
            var floor = new bool[grid.GetLength(0), grid.GetLength(1)];
            for (var r = 0; r < grid.GetLength(0); r++)
            for (var c = 0; c < grid.GetLength(1); c++)
                floor[r, c] = grid[r, c] != ' ';
            return floor;
        }
    }
}
