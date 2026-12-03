using System;
using System.Collections.Generic;
using PokemonPCG.Core;
using UnityEngine;

namespace PokemonPCG.Algorithms
{
    public enum MarkovContextDirection
    {
        LeftNeighbor,
        TopNeighbor,
        CombinedLeftAndTop
    }

    public class MarkovChainGenerator
    {
        // transitionCounts[prevTile][nextTile]
        private readonly Dictionary<TileType, Dictionary<TileType, int>> leftTransitions = new();
        private readonly Dictionary<TileType, Dictionary<TileType, int>> topTransitions = new();
        private readonly Dictionary<TileType, int> globalCounts = new();

        public MarkovContextDirection ContextMode { get; set; } = MarkovContextDirection.CombinedLeftAndTop;

        public void Train(IList<TileGridData> trainingGrids)
        {
            leftTransitions.Clear();
            topTransitions.Clear();
            globalCounts.Clear();

            foreach (TileType t in Enum.GetValues(typeof(TileType)))
            {
                globalCounts[t] = 1; // Laplace smoothing suave
                leftTransitions[t] = InitTargetDict();
                topTransitions[t] = InitTargetDict();
            }

            if (trainingGrids == null || trainingGrids.Count == 0)
                return;

            foreach (var sample in trainingGrids)
            {
                if (sample == null) continue;

                for (int y = 0; y < sample.Height; y++)
                {
                    for (int x = 0; x < sample.Width; x++)
                    {
                        TileType curr = sample.GetTile(x, y);
                        globalCounts[curr] = globalCounts[curr] + 1;

                        // Transición desde el vecino izquierdo: (x-1, y) -> (x, y)
                        if (x - 1 >= 0)
                        {
                            TileType left = sample.GetTile(x - 1, y);
                            leftTransitions[left][curr] = leftTransitions[left][curr] + 1;
                        }

                        // Transición desde el vecino superior: (x, y-1) -> (x, y)
                        if (y - 1 >= 0)
                        {
                            TileType top = sample.GetTile(x, y - 1);
                            topTransitions[top][curr] = topTransitions[top][curr] + 1;
                        }
                    }
                }
            }
        }

        public GenerationResult GenerateOrRegenerate(
            TileGridData baseGrid,
            bool useRegion = false,
            GridRegion region = default,
            int? seed = null)
        {
            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            var resultGrid = baseGrid.Clone();

            int modifiedCount = 0;
            int skippedProtectedCount = 0;

            // Recorrido scanline: fila por fila, izquierda a derecha
            for (int y = 0; y < resultGrid.Height; y++)
            {
                for (int x = 0; x < resultGrid.Width; x++)
                {
                    bool inTargetArea = !useRegion || region.Contains(x, y);
                    if (!inTargetArea) continue;

                    if (resultGrid.IsProtected(x, y))
                    {
                        skippedProtectedCount++;
                        continue;
                    }

                    TileType nextTile = SampleNextTile(resultGrid, x, y, rng);
                    resultGrid.SetTile(x, y, nextTile, markProtected: false);
                    modifiedCount++;
                }
            }

            int isolatedWaterRemoved = resultGrid.RemoveIsolatedWaterTiles((x, y) =>
                !resultGrid.IsProtected(x, y) && (!useRegion || region.Contains(x, y)));

            return new GenerationResult
            {
                Grid = resultGrid,
                Success = true,
                ContradictionsEncountered = 0,
                StatusMessage = $"Markov ({ContextMode}) aplicado: {modifiedCount} celdas actualizadas, {skippedProtectedCount} protegidas conservadas, {isolatedWaterRemoved} tiles de agua aislados corregidos."
            };
        }

        private TileType SampleNextTile(TileGridData grid, int x, int y, System.Random rng)
        {
            bool hasLeft = (x - 1 >= 0);
            bool hasTop = (y - 1 >= 0);

            TileType leftTile = hasLeft ? grid.GetTile(x - 1, y) : TileType.Path;
            TileType topTile = hasTop ? grid.GetTile(x, y - 1) : TileType.Path;

            Dictionary<TileType, float> scores = new();
            foreach (TileType t in Enum.GetValues(typeof(TileType)))
                scores[t] = 0f;

            switch (ContextMode)
            {
                case MarkovContextDirection.LeftNeighbor:
                    if (hasLeft)
                        AddDistribution(scores, leftTransitions[leftTile], 1f);
                    else
                        AddDistribution(scores, globalCounts, 1f); // Borde izquierdo
                    break;

                case MarkovContextDirection.TopNeighbor:
                    if (hasTop)
                        AddDistribution(scores, topTransitions[topTile], 1f);
                    else
                        AddDistribution(scores, globalCounts, 1f); // Borde superior
                    break;

                case MarkovContextDirection.CombinedLeftAndTop:
                default:
                    if (hasLeft && hasTop)
                    {
                        AddDistribution(scores, leftTransitions[leftTile], 0.5f);
                        AddDistribution(scores, topTransitions[topTile], 0.5f);
                    }
                    else if (hasLeft)
                    {
                        // Borde superior: usa contexto izquierdo + respaldo global
                        AddDistribution(scores, leftTransitions[leftTile], 0.75f);
                        AddDistribution(scores, globalCounts, 0.25f);
                    }
                    else if (hasTop)
                    {
                        // Borde izquierdo: usa contexto superior + respaldo global
                        AddDistribution(scores, topTransitions[topTile], 0.75f);
                        AddDistribution(scores, globalCounts, 0.25f);
                    }
                    else
                    {
                        // Esquina (0,0): distribución marginal del ejemplo
                        AddDistribution(scores, globalCounts, 1f);
                    }
                    break;
            }

            float total = 0f;
            foreach (var kv in scores)
                total += Mathf.Max(0.0001f, kv.Value);

            float roll = (float)(rng.NextDouble() * total);
            float acc = 0f;
            foreach (var kv in scores)
            {
                acc += Mathf.Max(0.0001f, kv.Value);
                if (roll <= acc)
                    return kv.Key;
            }

            return TileType.Path;
        }

        private static void AddDistribution(Dictionary<TileType, float> target, IDictionary<TileType, int> counts, float weight)
        {
            int sum = 0;
            foreach (var kv in counts)
                sum += Mathf.Max(0, kv.Value);

            if (sum <= 0) return;

            foreach (var kv in counts)
            {
                float prob = (float)kv.Value / sum;
                target[kv.Key] += prob * weight;
            }
        }

        private static Dictionary<TileType, int> InitTargetDict()
        {
            var d = new Dictionary<TileType, int>();
            foreach (TileType t in Enum.GetValues(typeof(TileType)))
                d[t] = 0;
            return d;
        }
    }
}
