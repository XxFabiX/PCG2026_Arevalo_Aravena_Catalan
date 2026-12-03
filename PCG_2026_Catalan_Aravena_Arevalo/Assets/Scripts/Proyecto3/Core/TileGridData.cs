using System;
using UnityEngine;

namespace PokemonPCG.Core
{
    [Serializable]
    public class TileGridData
    {
        [SerializeField] private int width;
        [SerializeField] private int height;
        [SerializeField] private TileType[] tiles;
        [SerializeField] private bool[] protectedMask;

        public int Width => width;
        public int Height => height;

        public TileGridData(int width, int height, TileType defaultTile = TileType.Path)
        {
            this.width = Mathf.Max(1, width);
            this.height = Mathf.Max(1, height);
            int size = this.width * this.height;
            tiles = new TileType[size];
            protectedMask = new bool[size];

            for (int i = 0; i < size; i++)
                tiles[i] = defaultTile;
        }

        public bool IsInBounds(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

        private int ToIndex(int x, int y) => y * width + x;

        public TileType GetTile(int x, int y)
        {
            if (!IsInBounds(x, y)) throw new IndexOutOfRangeException($"({x},{y}) fuera de rango.");
            return tiles[ToIndex(x, y)];
        }

        public void SetTile(int x, int y, TileType type, bool markProtected = false)
        {
            if (!IsInBounds(x, y)) return;
            int idx = ToIndex(x, y);
            tiles[idx] = type;
            if (markProtected)
                protectedMask[idx] = true;
        }

        public bool IsProtected(int x, int y)
        {
            if (!IsInBounds(x, y)) return true;
            return protectedMask[ToIndex(x, y)];
        }

        public void SetProtected(int x, int y, bool isProtected)
        {
            if (!IsInBounds(x, y)) return;
            protectedMask[ToIndex(x, y)] = isProtected;
        }

        public void ClearProtection()
        {
            Array.Clear(protectedMask, 0, protectedMask.Length);
        }

        public int RemoveIsolatedWaterTiles(Func<int, int, bool> canModify = null)
        {
            bool[,] isolatedWater = new bool[width, height];
            int removedCount = 0;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (GetTile(x, y) != TileType.Water)
                        continue;

                    bool hasWaterNeighbor =
                        (IsInBounds(x, y - 1) && GetTile(x, y - 1) == TileType.Water) ||
                        (IsInBounds(x + 1, y) && GetTile(x + 1, y) == TileType.Water) ||
                        (IsInBounds(x, y + 1) && GetTile(x, y + 1) == TileType.Water) ||
                        (IsInBounds(x - 1, y) && GetTile(x - 1, y) == TileType.Water);

                    bool editable = !IsProtected(x, y) && (canModify == null || canModify(x, y));
                    if (!hasWaterNeighbor && editable)
                    {
                        isolatedWater[x, y] = true;
                        removedCount++;
                    }
                }
            }

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (isolatedWater[x, y])
                        SetTile(x, y, TileType.Path, markProtected: false);

            return removedCount;
        }

        public TileGridData Clone()
        {
            var copy = new TileGridData(width, height);
            Array.Copy(tiles, copy.tiles, tiles.Length);
            Array.Copy(protectedMask, copy.protectedMask, protectedMask.Length);
            return copy;
        }

        public void CopyFrom(TileGridData source)
        {
            if (source == null) return;
            width = source.width;
            height = source.height;
            tiles = (TileType[])source.tiles.Clone();
            protectedMask = (bool[])source.protectedMask.Clone();
        }
    }
}
