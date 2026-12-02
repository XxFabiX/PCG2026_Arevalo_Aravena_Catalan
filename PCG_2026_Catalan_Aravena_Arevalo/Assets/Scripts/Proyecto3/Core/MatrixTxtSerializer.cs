using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PokemonPCG.Core
{
    public static class MatrixTxtSerializer
    {
        public static TileGridData LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("No se encontró la matriz de entrenamiento.", filePath);

            string rawText = File.ReadAllText(filePath, Encoding.UTF8);
            return ParseFromString(rawText);
        }

        public static TileGridData ParseFromString(string rawText)
        {
            string[] rawLines = rawText.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
            var rows = new List<List<TileType>>();

            foreach (string line in rawLines)
            {
                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#"))
                    continue;

                var row = new List<TileType>();
                foreach (char c in trimmed)
                {
                    if (c == ',' || c == ';' || char.IsWhiteSpace(c))
                        continue;

                    if (!TileCodec.TryFromChar(c, out TileType tile))
                        throw new FormatException($"Carácter inválido '{c}' en la matriz de entrenamiento.");

                    row.Add(tile);
                }

                if (row.Count > 0)
                    rows.Add(row);
            }

            if (rows.Count == 0)
                throw new FormatException("El archivo .txt no contiene filas válidas.");

            int width = rows[0].Count;
            int height = rows.Count;

            for (int y = 0; y < height; y++)
            {
                if (rows[y].Count != width)
                    throw new FormatException($"Fila {y} tiene {rows[y].Count} columnas, se esperaban {width}.");
            }

            var grid = new TileGridData(width, height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetTile(x, y, rows[y][x]);
                }
            }

            return grid;
        }

        public static void SaveToFile(TileGridData grid, string filePath, bool separateWithCommas = false)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            var sb = new StringBuilder();
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    sb.Append(TileCodec.ToChar(grid.GetTile(x, y)));
                    if (separateWithCommas && x < grid.Width - 1)
                        sb.Append(',');
                }
                if (y < grid.Height - 1)
                    sb.AppendLine();
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }
    }
}