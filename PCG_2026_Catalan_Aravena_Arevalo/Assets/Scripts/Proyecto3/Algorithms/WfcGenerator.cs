using System;
using System.Collections.Generic;
using System.Text;
using PokemonPCG.Core;
using UnityEngine;

namespace PokemonPCG.Algorithms
{
    public struct GridRegion
    {
        public int minX;
        public int minY;
        public int maxX;
        public int maxY;

        public GridRegion(int minX, int minY, int maxX, int maxY)
        {
            this.minX = minX;
            this.minY = minY;
            this.maxX = maxX;
            this.maxY = maxY;
        }

        public bool Contains(int x, int y) => x >= minX && x <= maxX && y >= minY && y <= maxY;
    }

    public class GenerationResult
    {
        public TileGridData Grid { get; set; }
        public bool Success { get; set; }
        public int ContradictionsEncountered { get; set; }
        public string StatusMessage { get; set; }
    }

    public class WfcGenerator
    {
        private static readonly (int dx, int dy)[] CardinalDirs =
        {
            (0, -1), // Norte (arriba en matriz)
            (1, 0),  // Este (derecha)
            (0, 1),  // Sur (abajo en matriz)
            (-1, 0)  // Oeste (izquierda)
        };

        // allowedNeighbors[tileType][dirIndex] = HashSet de TileType válidos en esa dirección
        private readonly Dictionary<TileType, HashSet<TileType>[]> allowedNeighbors = new();
        private readonly Dictionary<TileType, int> tileWeights = new();

        public void Train(IList<TileGridData> trainingGrids)
        {
            allowedNeighbors.Clear();
            tileWeights.Clear();

            foreach (TileType t in Enum.GetValues(typeof(TileType)))
            {
                tileWeights[t] = 1; // Suavizado mínimo para evitar peso cero absoluto
                allowedNeighbors[t] = new HashSet<TileType>[4];
                for (int d = 0; d < 4; d++)
                    allowedNeighbors[t][d] = new HashSet<TileType>();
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
                        TileType current = sample.GetTile(x, y);
                        tileWeights[current] = tileWeights[current] + 1;

                        for (int d = 0; d < 4; d++)
                        {
                            int nx = x + CardinalDirs[d].dx;
                            int ny = y + CardinalDirs[d].dy;
                            if (!sample.IsInBounds(nx, ny)) continue;

                            TileType neighbor = sample.GetTile(nx, ny);
                            allowedNeighbors[current][d].Add(neighbor);
                        }
                    }
                }
            }

            // Si algún tile no tuvo vecinos en una dirección en el ejemplo, permitir su propio tipo como fallback
            foreach (TileType t in Enum.GetValues(typeof(TileType)))
            {
                for (int d = 0; d < 4; d++)
                {
                    if (allowedNeighbors[t][d].Count == 0)
                        allowedNeighbors[t][d].Add(t);
                }
            }
        }

        public GenerationResult GenerateOrRegenerate(
            TileGridData baseGrid,
            bool useRegion = false,
            GridRegion region = default,
            int maxRetries = 25,
            int? seed = null)
        {
            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            int contradictionsTotal = 0;


            //bucle para reintentar si aparece una cnotradiccion
            for (int attempt = 0; attempt <= maxRetries; attempt++)
            {
                var working = baseGrid.Clone();
                int w = working.Width;
                int h = working.Height;

                //domain y collapsed, si una celda es editable, domain[x,y] contiene todos los tipos de tile posibles, y collapsed[x,y] = false
                //si una celda es fija o protegida, domain[x,y] contiene solo el tipo de tile fijo, y collapsed[x,y] = true
                List<TileType>[,] domain = new List<TileType>[w, h];
                bool[,] collapsed = new bool[w, h];

                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        bool editable = IsCellEditable(working, x, y, useRegion, region);
                        if (!editable)
                        {
                            TileType fixedTile = working.GetTile(x, y);
                            domain[x, y] = new List<TileType> { fixedTile };
                            collapsed[x, y] = true;
                        }
                        else
                        {
                            domain[x, y] = GetAllTileTypes();
                            collapsed[x, y] = false;
                        }
                    }
                }

                //antes de elegir ninguna celda, propagar restricciones desde celdas fijas y protegidas, si hay conflicto con protegidas, aborta y avisa sin sobreescribir el mapa
                bool initialOk = Propagate(domain, w, h, out _, out _);
                if (!initialOk)
                {
                    return new GenerationResult
                    {
                        Grid = baseGrid.Clone(),
                        Success = false,
                        ContradictionsEncountered = contradictionsTotal + 1,
                        StatusMessage = "Contradicción directa con celdas protegidas o bordes fijos: no se sobrescribió el mapa."
                    };
                }

                bool stepContradiction = false;

                while (true)
                {
                    // Buscar celda no colapsada con menor entropía (menos candidatos)
                    int bestX = -1, bestY = -1;
                    int minCandidates = int.MaxValue;

                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            if (collapsed[x, y]) continue;
                            int count = domain[x, y].Count;
                            if (count == 0)
                            {
                                stepContradiction = true;
                                break;
                            }

                            // Pequeño jitter aleatorio para romper empates
                            if (count < minCandidates || (count == minCandidates && rng.NextDouble() < 0.35))
                            {
                                minCandidates = count;
                                bestX = x;
                                bestY = y;
                            }
                        }
                        if (stepContradiction) break;
                    }

                    if (stepContradiction)
                    {
                        contradictionsTotal++;
                        break;
                    }

                    // Todas las celdas colapsadas -> éxito
                    if (bestX == -1)
                    {
                        for (int y = 0; y < h; y++)
                        {
                            for (int x = 0; x < w; x++)
                            {
                                if (IsCellEditable(working, x, y, useRegion, region) && domain[x, y].Count > 0)
                                    working.SetTile(x, y, domain[x, y][0], markProtected: false);
                            }
                        }

                        int isolatedWaterRemoved = working.RemoveIsolatedWaterTiles((x, y) =>
                            IsCellEditable(working, x, y, useRegion, region));

                        return new GenerationResult
                        {
                            Grid = working,
                            Success = true,
                            ContradictionsEncountered = contradictionsTotal,
                            StatusMessage = (contradictionsTotal == 0
                                ? "WFC completado sin contradicciones."
                                : $"WFC completado tras resolver {contradictionsTotal} contradicción(es) mediante reintento local.")
                                + $" {isolatedWaterRemoved} tiles de agua aislados corregidos."
                        };
                    }

                    // Observación / Selección ponderada por frecuencia del ejemplo
                    TileType chosen = PickWeighted(domain[bestX, bestY], rng);
                    domain[bestX, bestY] = new List<TileType> { chosen };
                    collapsed[bestX, bestY] = true;

                    // Propagación
                    if (!Propagate(domain, w, h, out int cx, out int cy))
                    {
                        contradictionsTotal++;
                        stepContradiction = true;
                        Debug.LogWarning($"[WFC] Contradicción en ({cx},{cy}) durante intento {attempt + 1}.");
                        break;
                    }
                }
            }

            // Si tras maxRetries persiste contradicción, informar sin destruir celdas protegidas
            return new GenerationResult
            {
                Grid = baseGrid.Clone(),
                Success = false,
                ContradictionsEncountered = contradictionsTotal,
                StatusMessage = $"WFC no pudo converger tras {maxRetries} reintentos ({contradictionsTotal} contradicciones). Se conservaron las zonas protegidas."
            };
        }

        private bool Propagate(List<TileType>[,] domain, int w, int h, out int conflictX, out int conflictY)
        {
            conflictX = -1;
            conflictY = -1;


            //usp una cola para revisar vecinos en las 4 direcciones
            //si el dominio de alguna celda vacia ==0, se detecta contradiccion y se devuelve false
            Queue<(int x, int y)> queue = new();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    queue.Enqueue((x, y));

            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                var currentCandidates = domain[x, y];
                if (currentCandidates.Count == 0)
                {
                    conflictX = x;
                    conflictY = y;
                    return false;
                }

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + CardinalDirs[d].dx;
                    int ny = y + CardinalDirs[d].dy;
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;

                    var neighborCandidates = domain[nx, ny];
                    if (neighborCandidates.Count == 0)
                    {
                        conflictX = nx;
                        conflictY = ny;
                        return false;
                    }

                    // Construir conjunto de vecinos permitidos desde cualquiera de los candidatos actuales en (x,y)
                    HashSet<TileType> permitted = new();
                    foreach (TileType cand in currentCandidates)
                    {
                        foreach (TileType allowed in allowedNeighbors[cand][d])
                            permitted.Add(allowed);
                    }

                    // Filtrar candidatos inválidos en (nx, ny)
                    int beforeCount = neighborCandidates.Count;
                    neighborCandidates.RemoveAll(nTile => !permitted.Contains(nTile));

                    if (neighborCandidates.Count == 0)
                    {
                        conflictX = nx;
                        conflictY = ny;
                        return false;
                    }

                    if (neighborCandidates.Count < beforeCount)
                        queue.Enqueue((nx, ny));
                }
            }

            return true;
        }

        private static bool IsCellEditable(TileGridData grid, int x, int y, bool useRegion, GridRegion region)
        {
            if (grid.IsProtected(x, y)) return false;
            if (useRegion && !region.Contains(x, y)) return false;
            return true;
        }

        private static List<TileType> GetAllTileTypes()
        {
            return new List<TileType>
            {
                TileType.Path,
                TileType.TallGrass,
                TileType.Tree,
                TileType.Water
            };
        }

        //colapsar una celda eligiendo un tile de la lista de candidatos, ponderado por frecuencia de aparición en el ejempl
        //osea los tiles mas frecuentes es mas probable que se elija
        //ahora esta versión multiplica x2.5 el peso de un tile si alguno de sus vecinos ya tiene ese tile para favorecer parches continuos
        private TileType PickWeighted(List<TileType> options, System.Random rng, TileType?[] collapsedNeighbors = null)
        {
            int totalWeight = 0;
            int[] weights = new int[options.Count];

            for (int i = 0; i < options.Count; i++)
            {
                TileType opt = options[i];
                int w = Mathf.Max(1, tileWeights[opt]);

                if (collapsedNeighbors != null)
                {
                    for (int n = 0; n < collapsedNeighbors.Length; n++)
                    {
                        if (collapsedNeighbors[n].HasValue && collapsedNeighbors[n].Value == opt)
                            w = Mathf.RoundToInt(w * 2.5f); // Favorece parches continuos
                    }
                }

                weights[i] = w;
                totalWeight += w;
            }

            int roll = rng.Next(0, totalWeight);
            int acc = 0;
            for (int i = 0; i < options.Count; i++)
            {
                acc += weights[i];
                if (roll < acc) return options[i];
            }
            return options[options.Count - 1];
        }
    }
}
