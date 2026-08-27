using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>
    /// A perfect maze on a square grid, carved by randomised depth-first search.
    ///
    /// "Perfect" is the property that matters here and it is not decoration: the algorithm visits
    /// every cell exactly once, so every cell is reachable from every other one and there is
    /// exactly one route between any two. Nobody can be spawned into a sealed pocket, and the exit
    /// can never end up walled off — which is the one bug that would waste a whole playtest evening
    /// before anybody worked out it was the level and not the netcode.
    ///
    /// Pure data with no Unity scene dependency, so the shape can be unit-tested without opening a
    /// scene — see MazeTests.
    /// </summary>
    public sealed class Maze
    {
        /// <summary>One box the scene builder has to place: centre on the ground plane, footprint in
        /// X/Z. Height is the caller's business.</summary>
        public readonly struct Segment
        {
            public readonly Vector3 Center;
            public readonly Vector2 Size;

            public Segment(Vector3 center, Vector2 size)
            {
                Center = center;
                Size = size;
            }
        }

        public readonly int Width;
        public readonly int Height;

        /// <summary>Wall between cells (x-1, y) and (x, y). Indices 0 and Width are the outer edges.</summary>
        readonly bool[,] vertical;

        /// <summary>Wall between cells (x, y-1) and (x, y). Indices 0 and Height are the outer edges.</summary>
        readonly bool[,] horizontal;

        /// <summary>The cell whose north wall was knocked out.</summary>
        public Vector2Int ExitCell { get; private set; }

        Maze(int width, int height)
        {
            Width = width;
            Height = height;
            vertical = new bool[width + 1, height];
            horizontal = new bool[width, height + 1];

            for (int x = 0; x <= width; x++)
            {
                for (int y = 0; y < height; y++) vertical[x, y] = true;
            }

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y <= height; y++) horizontal[x, y] = true;
            }
        }

        public bool VerticalWall(int x, int y) => vertical[x, y];
        public bool HorizontalWall(int x, int y) => horizontal[x, y];

        /// <summary>
        /// Randomised DFS with an explicit stack. Explicit rather than recursive because a 30x30
        /// maze is 900 frames of recursion, and this runs inside the editor's main thread.
        /// </summary>
        public static Maze Carve(int width, int height, int seed)
        {
            width = Mathf.Max(2, width);
            height = Mathf.Max(2, height);

            var maze = new Maze(width, height);
            var random = new System.Random(seed);
            var visited = new bool[width, height];
            var stack = new Stack<Vector2Int>();
            var neighbours = new List<Vector2Int>(4);

            var current = new Vector2Int(0, 0);
            visited[0, 0] = true;
            stack.Push(current);

            while (stack.Count > 0)
            {
                current = stack.Peek();
                neighbours.Clear();

                if (current.x > 0 && !visited[current.x - 1, current.y]) neighbours.Add(new Vector2Int(-1, 0));
                if (current.x < width - 1 && !visited[current.x + 1, current.y]) neighbours.Add(new Vector2Int(1, 0));
                if (current.y > 0 && !visited[current.x, current.y - 1]) neighbours.Add(new Vector2Int(0, -1));
                if (current.y < height - 1 && !visited[current.x, current.y + 1]) neighbours.Add(new Vector2Int(0, 1));

                if (neighbours.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                Vector2Int step = neighbours[random.Next(neighbours.Count)];
                Vector2Int next = current + step;

                if (step.x == 1) maze.vertical[current.x + 1, current.y] = false;
                else if (step.x == -1) maze.vertical[current.x, current.y] = false;
                else if (step.y == 1) maze.horizontal[current.x, current.y + 1] = false;
                else maze.horizontal[current.x, current.y] = false;

                visited[next.x, next.y] = true;
                stack.Push(next);
            }

            // The way out, punched through the north edge of the far corner. Done after carving so
            // it cannot be re-sealed, and on the outer boundary so it is always visible from inside.
            maze.ExitCell = new Vector2Int(width - 1, height - 1);
            maze.horizontal[maze.ExitCell.x, height] = false;

            return maze;
        }

        // ---------------------------------------------------------------- world space

        /// <summary>Centre of a cell on the ground plane, for a maze centred on the origin.</summary>
        public Vector3 CellCenter(int x, int y, float cellSize, float half) =>
            new Vector3(-half + (x + 0.5f) * cellSize, 0f, -half + (y + 0.5f) * cellSize);

        /// <summary>Every wall still standing, as one box each.</summary>
        public IEnumerable<Segment> Segments(float cellSize, float thickness, float half)
        {
            for (int x = 0; x <= Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (!vertical[x, y]) continue;
                    yield return new Segment(
                        new Vector3(-half + x * cellSize, 0f, -half + (y + 0.5f) * cellSize),
                        // Overlapping by one thickness at every junction closes the pinholes at
                        // corners that a player's camera would otherwise see straight through.
                        new Vector2(thickness, cellSize + thickness));
                }
            }

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y <= Height; y++)
                {
                    if (!horizontal[x, y]) continue;
                    yield return new Segment(
                        new Vector3(-half + (x + 0.5f) * cellSize, 0f, -half + y * cellSize),
                        new Vector2(cellSize + thickness, thickness));
                }
            }
        }

        /// <summary>Centre of the gap in the outer wall.</summary>
        public Vector3 ExitMouth(float cellSize, float half) =>
            new Vector3(-half + (ExitCell.x + 0.5f) * cellSize, 0f, -half + Height * cellSize);

        /// <summary>Which way is out, from the mouth.</summary>
        public Vector3 ExitOutward => Vector3.forward;

        /// <summary>Rotation for a beam laid across the mouth.</summary>
        public Quaternion ExitRotation => Quaternion.identity;

        /// <summary>
        /// Survivor starts: the three corners away from the exit, plus the middle of the south edge.
        /// Spreading them is the whole request — three people who spawn together are one target.
        /// </summary>
        public IEnumerable<Vector2Int> FarCorners()
        {
            yield return new Vector2Int(0, 0);
            yield return new Vector2Int(Width - 1, 0);
            yield return new Vector2Int(0, Height - 1);
            yield return new Vector2Int(Width / 2, 0);
        }
    }
}
