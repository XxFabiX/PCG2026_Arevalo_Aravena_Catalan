using System;
using System.Collections.Generic;
using PokemonPCG.Core;
using UnityEngine;

namespace PokemonPCG.Algorithms
{
    //define cuales vecinos previos mira la cadena de Markov para decidir el siguiente tile
    public enum MarkovContextDirection
    {
        LeftNeighbor,   //mira la celda de la izquierda (x - 1, y)
        TopNeighbor,    //mira la celda de arriba (x, y - 1)
        CombinedLeftAndTop  //combina 50% izquierda y 50% arriba , 2d
    }

    public class MarkovChainGenerator
    {
        //tablas de conteo de transiciones tileAnterior,tileSiguiente = veces que ocurre
        private readonly Dictionary<TileType, Dictionary<TileType, int>> leftTransitions = new();
        private readonly Dictionary<TileType, Dictionary<TileType, int>> topTransitions = new();

        //frecuencia global de cada tile en los ejemplos, ee usa como respaldo en los bordes
        private readonly Dictionary<TileType, int> globalCounts = new();

        public MarkovContextDirection ContextMode { get; set; } = MarkovContextDirection.CombinedLeftAndTop;

        //recorre las matrices .txt y cuenta cuántas veces un tile sigue a otro
        public void Train(IList<TileGridData> trainingGrids)
        {
            leftTransitions.Clear();
            topTransitions.Clear();
            globalCounts.Clear();

            //inicializa contadores con suavizado de Laplace +1 para evitar probabilidades en cero
            foreach (TileType t in Enum.GetValues(typeof(TileType)))
            {
                globalCounts[t] = 1;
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

                        // registra transicion horizontal: vecino izquierdo a celda actual
                        if (x - 1 >= 0)
                        {
                            TileType left = sample.GetTile(x - 1, y);
                            leftTransitions[left][curr] = leftTransitions[left][curr] + 1;
                        }

                        // registra transicion vertical: vecino superior a celda actual
                        if (y - 1 >= 0)
                        {
                            TileType top = sample.GetTile(x, y - 1);
                            topTransitions[top][curr] = topTransitions[top][curr] + 1;
                        }
                    }
                }
            }
        }

        //recorre el mapa fila por fila "scanline" respetando zonas que estan protegidas
        public GenerationResult GenerateOrRegenerate(
            TileGridData baseGrid,
            bool useRegion = false,
            GridRegion region = default,
            int? seed = null)
        {
            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            var resultGrid = baseGrid.Clone(); //trabaja sobre una copia para permitir aceptar o descartar cambios

            int modifiedCount = 0;
            int skippedProtectedCount = 0;

            //orden de generacion: de arriba hacia abajo y y de izquierda a derecha x
            for (int y = 0; y < resultGrid.Height; y++)
            {
                for (int x = 0; x < resultGrid.Width; x++)
                {
                    //si hay una sub region activa ignora celdas fuera de ella
                    bool inTargetArea = !useRegion || region.Contains(x, y);
                    if (!inTargetArea) continue;

                    //si la celda fue pintada o protegida manualmente no se modifica
                    if (resultGrid.IsProtected(x, y))
                    {
                        skippedProtectedCount++;
                        continue;
                    }

                    //elige el nuevo tile según las probabilidades de transicion y lo escribe
                    TileType nextTile = SampleNextTile(resultGrid, x, y, rng);
                    resultGrid.SetTile(x, y, nextTile, markProtected: false);
                    modifiedCount++;
                }
            }

            //limpia tiles de agua sueltos de 1 sola celda solo en zonas editables
            int isolatedWaterRemoved = resultGrid.RemoveIsolatedWaterTiles((x, y) =>
                !resultGrid.IsProtected(x, y) && (!useRegion || region.Contains(x, y)));

            return new GenerationResult
            {
                Grid = resultGrid,
                Success = true,
                ContradictionsEncountered = 0, //markov es constructivo y nunca entra en contradicción
                StatusMessage = $"Markov ({ContextMode}) aplicado: {modifiedCount} celdas actualizadas, {skippedProtectedCount} protegidas conservadas, {isolatedWaterRemoved} tiles de agua aislados corregidos."
            };
        }

        //calcula probabilidades segun vecinos disponibles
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
                        AddDistribution(scores, globalCounts, 1f); //borde izquierdo x=0
                    break;

                case MarkovContextDirection.TopNeighbor:
                    if (hasTop)
                        AddDistribution(scores, topTransitions[topTile], 1f);
                    else
                        AddDistribution(scores, globalCounts, 1f); //borde superior y=0
                    break;

                case MarkovContextDirection.CombinedLeftAndTop:
                default:
                    if (hasLeft && hasTop)
                    {
                        //celda interior: 50% transición desde izquierda + 50% desde arriba
                        AddDistribution(scores, leftTransitions[leftTile], 0.5f);
                        AddDistribution(scores, topTransitions[topTile], 0.5f);
                    }
                    else if (hasLeft)
                    {
                        //borde arriba y=0: 75% izquierda + 25% frecuencia global
                        AddDistribution(scores, leftTransitions[leftTile], 0.75f);
                        AddDistribution(scores, globalCounts, 0.25f);
                    }
                    else if (hasTop)
                    {
                        //borde izquierdo x=0 75% arriba + 25% frecuencia global
                        AddDistribution(scores, topTransitions[topTile], 0.75f);
                        AddDistribution(scores, globalCounts, 0.25f);
                    }
                    else
                    {
                        //esquina arriba izquierda 0,0: sin vecinos previos usa frecuencia global
                        AddDistribution(scores, globalCounts, 1f);
                    }
                    break;
            }

            //seleccion por ruleta ponderada segun los puntajes acumulados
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

        //Convierte conteos enteros en probabilidades 0..1 y aplica su peso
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

        //Crea un diccionario con todos los TileType iniciados en 0
        private static Dictionary<TileType, int> InitTargetDict()
        {
            var d = new Dictionary<TileType, int>();
            foreach (TileType t in Enum.GetValues(typeof(TileType)))
                d[t] = 0;
            return d;
        }
    }
}