using System.Collections.Generic;
using PokemonPCG.Core;
using UnityEngine;

namespace PokemonPCG.Algorithms
{
    public struct HeuristicEvaluation
    {
        public float connectivityScore;     // [0..1]
        public float grassBalanceScore;     // [0..1]
        public float tallGrassRatio;        // [0..1]
        public float combinedScore;         // [0..1]

        public override string ToString()
        {
            return $"Total: {combinedScore:F2} | Conectividad: {connectivityScore:F2} | Balance Hierba ({tallGrassRatio:P0}): {grassBalanceScore:F2}";
        }
    }

    public struct RefinementComparison
    {
        public HeuristicEvaluation before;
        public HeuristicEvaluation after;
        public float deltaCombined => after.combinedScore - before.combinedScore;
    }

    public class PokemonRouteEvaluator
    {
        private readonly float connectivityWeight;
        private readonly float grassBalanceWeight;
        private readonly float targetGrassRatio;
        private readonly float acceptableGrassTolerance;

        public PokemonRouteEvaluator(
            float connectivityWeight = 0.6f,
            float grassBalanceWeight = 0.4f,
            float targetGrassRatio = 0.30f,
            float acceptableGrassTolerance = 0.15f)
        {
            float sum = Mathf.Max(0.0001f, connectivityWeight + grassBalanceWeight);
            this.connectivityWeight = connectivityWeight / sum;
            this.grassBalanceWeight = grassBalanceWeight / sum;
            this.targetGrassRatio = Mathf.Clamp01(targetGrassRatio);
            this.acceptableGrassTolerance = Mathf.Max(0.05f, acceptableGrassTolerance);
        }

        public HeuristicEvaluation Evaluate(TileGridData grid, TilePaletteSO palette)
        {
            int w = grid.Width;
            int h = grid.Height;
            int totalCells = Mathf.Max(1, w * h);

            int grassCount = 0;
            int walkableCount = 0;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    TileType t = grid.GetTile(x, y);
                    if (t == TileType.TallGrass) grassCount++;
                    if (IsWalkable(t, palette)) walkableCount++;
                }
            }

            float grassRatio = (float)grassCount / totalCells;

            // Heurística 1: Conectividad del componente caminable más grande (BFS en 4 direcciones)
            float connectivity = ComputeLargestWalkableComponentRatio(grid, palette, walkableCount);

            // Heurística 2: Cercanía de la proporción de hierba alta al objetivo
            float diff = Mathf.Abs(grassRatio - targetGrassRatio);
            float grassBalance = Mathf.Clamp01(1f - (diff / acceptableGrassTolerance));

            float combined = (connectivity * connectivityWeight) + (grassBalance * grassBalanceWeight);

            return new HeuristicEvaluation
            {
                connectivityScore = connectivity,
                grassBalanceScore = grassBalance,
                tallGrassRatio = grassRatio,
                combinedScore = combined
            };
        }

        public RefinementComparison Compare(TileGridData beforeGrid, TileGridData afterGrid, TilePaletteSO palette)
        {
            return new RefinementComparison
            {
                before = Evaluate(beforeGrid, palette),
                after = Evaluate(afterGrid, palette)
            };
        }

        private static float ComputeLargestWalkableComponentRatio(TileGridData grid, TilePaletteSO palette, int walkableCount)
        {
            if (walkableCount <= 0) return 0f;

            int w = grid.Width;
            int h = grid.Height;
            bool[,] visited = new bool[w, h];
            int largestComponent = 0;

            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (visited[x, y]) continue;
                    if (!IsWalkable(grid.GetTile(x, y), palette)) continue;

                    int componentSize = 0;
                    Queue<(int cx, int cy)> q = new();
                    visited[x, y] = true;
                    q.Enqueue((x, y));

                    while (q.Count > 0)
                    {
                        var (cx, cy) = q.Dequeue();
                        componentSize++;

                        for (int d = 0; d < 4; d++)
                        {
                            int nx = cx + dx[d];
                            int ny = cy + dy[d];
                            if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                            if (visited[nx, ny]) continue;
                            if (!IsWalkable(grid.GetTile(nx, ny), palette)) continue;

                            visited[nx, ny] = true;
                            q.Enqueue((nx, ny));
                        }
                    }

                    if (componentSize > largestComponent)
                        largestComponent = componentSize;
                }
            }

            return Mathf.Clamp01((float)largestComponent / walkableCount);
        }

        private static bool IsWalkable(TileType type, TilePaletteSO palette)
        {
            if (palette != null)
                return palette.IsWalkable(type);

            return type == TileType.Path || type == TileType.TallGrass;
        }
    }
}