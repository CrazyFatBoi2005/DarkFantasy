using System.Collections.Generic;
using DarkFantasy.Net;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// The one property the maze must have: every cell reachable. A sealed pocket puts a player
    /// somewhere they cannot leave, and on a playtest that reads as "the movement is broken" rather
    /// than as a level bug — which is exactly why it is worth a test rather than a look.
    /// </summary>
    public class MazeTests
    {
        static int Reachable(Maze maze)
        {
            var seen = new bool[maze.Width, maze.Height];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(Vector2Int.zero);
            seen[0, 0] = true;
            int count = 0;

            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                count++;

                // A wall index of x separates (x-1) from (x); moving east crosses x+1.
                if (cell.x > 0 && !maze.VerticalWall(cell.x, cell.y)) Visit(cell.x - 1, cell.y);
                if (cell.x < maze.Width - 1 && !maze.VerticalWall(cell.x + 1, cell.y)) Visit(cell.x + 1, cell.y);
                if (cell.y > 0 && !maze.HorizontalWall(cell.x, cell.y)) Visit(cell.x, cell.y - 1);
                if (cell.y < maze.Height - 1 && !maze.HorizontalWall(cell.x, cell.y + 1)) Visit(cell.x, cell.y + 1);

                void Visit(int x, int y)
                {
                    if (seen[x, y]) return;
                    seen[x, y] = true;
                    queue.Enqueue(new Vector2Int(x, y));
                }
            }

            return count;
        }

        [Test]
        public void Carve_ReachesEveryCell([Values(2, 5, 9, 16)] int size)
        {
            var maze = Maze.Carve(size, size, seed: 20260801);
            Assert.AreEqual(size * size, Reachable(maze),
                "A carved maze must be perfect — every cell reachable from the corner.");
        }

        [Test]
        public void Carve_IsDeterministic()
        {
            var a = Maze.Carve(9, 9, seed: 7);
            var b = Maze.Carve(9, 9, seed: 7);

            for (int x = 0; x <= 9; x++)
            {
                for (int y = 0; y < 9; y++)
                {
                    Assert.AreEqual(a.VerticalWall(x, y), b.VerticalWall(x, y), $"vertical {x},{y}");
                }
            }
        }

        [Test]
        public void Carve_OpensTheExitOnTheOuterEdge()
        {
            var maze = Maze.Carve(9, 9, seed: 3);
            Assert.IsFalse(maze.HorizontalWall(maze.ExitCell.x, maze.Height),
                "The exit mouth must be open, or nobody can ever win a round.");
        }

        [Test]
        public void Segments_CoverEveryStandingWall()
        {
            var maze = Maze.Carve(6, 6, seed: 11);

            int standing = 0;
            for (int x = 0; x <= 6; x++)
            {
                for (int y = 0; y < 6; y++)
                {
                    if (maze.VerticalWall(x, y)) standing++;
                }
            }

            for (int x = 0; x < 6; x++)
            {
                for (int y = 0; y <= 6; y++)
                {
                    if (maze.HorizontalWall(x, y)) standing++;
                }
            }

            int emitted = 0;
            foreach (var _ in maze.Segments(4f, 0.5f, 12f)) emitted++;

            Assert.AreEqual(standing, emitted, "Every standing wall must become exactly one box.");
        }
    }
}
