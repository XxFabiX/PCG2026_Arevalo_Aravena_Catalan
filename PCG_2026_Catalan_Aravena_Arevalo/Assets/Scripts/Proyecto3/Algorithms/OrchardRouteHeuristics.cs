using System.Collections.Generic;
using PokemonPCG.Core;
using UnityEngine;

namespace PokemonPCG.Algorithms
{
    //guarda los resultados individuales y el puntaje total de un mapa evaluado
    public struct HeuristicEvaluation
    {
        public float connectivityScore; // de 0 a 1: qué tan conectadas están las celdas caminables
        public float grassBalanceScore; // de 0 a 1: qué tan cerca está la hierba alta del porcentaje ideal
        public float cohesionScore; // de 0 a 1: qué tan agrupados están los tiles del mismo tipo (evita ruido)
        public float tallGrassRatio;    // de 0 a 1: proporción real de hierba alta en el mapa
        public float combinedScore; // de 0 a 1: promedio ponderado de las tres heurísticas

        public override string ToString()
        {
            return $"Total: {combinedScore:F2} | Conectividad: {connectivityScore:F2} | Balance Hierba ({tallGrassRatio:P0}): {grassBalanceScore:F2} | Cohesión: {cohesionScore:F2}";
        }
    }

    //guarda la evaluacion antes y despues de una propuesta para mostrar si el mapa mejoro o empeoro
    public struct RefinementComparison
    {
        public HeuristicEvaluation before;
        public HeuristicEvaluation after;
        public float deltaCombined => after.combinedScore - before.combinedScore; //dif neta
    }

    public class PokemonRouteEvaluator
    {
        private readonly float connectivityWeight;  // peso de la heurística de conectividad
        private readonly float grassBalanceWeight;  // peso de la heurística de hierba alta
        private readonly float cohesionWeight;  // peso de la heurística de cohesión espacial
        private readonly float targetGrassRatio;    // proporción ideal de hierba alta
        private readonly float acceptableGrassTolerance;    // margen de tolerancia antes de llegar a puntaje 0, ej +-15%

        //normaliza los pesos para que siempre sumen 1 y define los parámetros objetivo
        public PokemonRouteEvaluator(
            float connectivityWeight = 0.5f,
            float grassBalanceWeight = 0.3f,
            float cohesionWeight = 0.2f,
            float targetGrassRatio = 0.30f,
            float acceptableGrassTolerance = 0.15f)
        {
            float sum = Mathf.Max(0.0001f, connectivityWeight + grassBalanceWeight + cohesionWeight);
            this.connectivityWeight = connectivityWeight / sum;
            this.grassBalanceWeight = grassBalanceWeight / sum;
            this.cohesionWeight = cohesionWeight / sum;
            this.targetGrassRatio = Mathf.Clamp01(targetGrassRatio);
            this.acceptableGrassTolerance = Mathf.Max(0.05f, acceptableGrassTolerance);
        }

        //calcula las tres heurísticas sobre una grilla y entrega el puntaje combinado
        public HeuristicEvaluation Evaluate(TileGridData grid, TilePaletteSO palette)
        {
            int w = grid.Width;
            int h = grid.Height;
            int totalCells = Mathf.Max(1, w * h);

            int grassCount = 0;
            int walkableCount = 0;

            //recorre toda la grilla contando celdas de hierba alta y celdas caminables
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

            // Heur1: mide que porcentaje de las celdas caminables forman un solo camino continuo con BFS
            float connectivity = ComputeLargestWalkableComponentRatio(grid, palette, walkableCount);

            // Heur2: penaliza linealmente cuanto más se aleja la hierba alta del 30% objetivo
            float diff = Mathf.Abs(grassRatio - targetGrassRatio);
            float grassBalance = Mathf.Clamp01(1f - (diff / acceptableGrassTolerance));

            // Heur3: mide que porcentaje de celdas tienen al menos un vecino ortogonal idéntico
            float cohesion = ComputeSpatialCohesion(grid);

            //combinación lineal ponderada: 50% conectividad, 30% balance de hierba y 20% cohesión
            float combined = (connectivity * connectivityWeight)
                           + (grassBalance * grassBalanceWeight)
                           + (cohesion * cohesionWeight);

            return new HeuristicEvaluation
            {
                connectivityScore = connectivity,
                grassBalanceScore = grassBalance,
                cohesionScore = cohesion,
                tallGrassRatio = grassRatio,
                combinedScore = combined
            };
        }

        //evalua el mapa actual y la nueva propuesta para decidir si aceptarla
        public RefinementComparison Compare(TileGridData beforeGrid, TileGridData afterGrid, TilePaletteSO palette)
        {
            return new RefinementComparison
            {
                before = Evaluate(beforeGrid, palette),
                after = Evaluate(afterGrid, palette)
            };
        }

        //encuentra el grupo conexo más grande de celdas caminables en 4 direcciones y devuelve la proporción respecto al total de celdas caminables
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

                    //inicia BFS (busqueda en anchura) desde esta celda caminable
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

            //si todo el espacio caminable esta conectado sin islas aisladas devuelve 1
            return Mathf.Clamp01((float)largestComponent / walkableCount);
        }

        //mide que fraccian de las celdas tiene al menos un vecino ortogonal del mismo tipo, favorece parches limpios
        private static float ComputeSpatialCohesion(TileGridData grid)
        {
            int w = grid.Width;
            int h = grid.Height;
            int coherentCells = 0;

            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    TileType current = grid.GetTile(x, y);
                    bool hasSameNeighbor = false;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + dx[d];
                        int ny = y + dy[d];
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;

                        if (grid.GetTile(nx, ny) == current)
                        {
                            hasSameNeighbor = true;
                            break;
                        }
                    }

                    if (hasSameNeighbor)
                        coherentCells++;
                }
            }

            return Mathf.Clamp01((float)coherentCells / Mathf.Max(1, w * h));
        }

        //consulta la paleta visual o usa Path y TallGrass por defecto
        private static bool IsWalkable(TileType type, TilePaletteSO palette)
        {
            if (palette != null)
                return palette.IsWalkable(type);

            return type == TileType.Path || type == TileType.TallGrass;
        }
    }
}