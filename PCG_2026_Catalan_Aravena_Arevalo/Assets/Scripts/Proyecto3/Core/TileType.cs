using System;

namespace PokemonPCG.Core
{
    public enum TileType
    {
        Path = 0,       // C - Camino libre
        TallGrass = 1,  // H - Hierba alta
        Tree = 2,       // A - Árbol / Obstáculo
        Water = 3       // W - Agua
    }

    public static class TileCodec
    {
        public static char ToChar(TileType type)
        {
            return type switch
            {
                TileType.Path => 'C',
                TileType.TallGrass => 'H',
                TileType.Tree => 'A',
                TileType.Water => 'W',
                _ => 'C'
            };
        }

        public static bool TryFromChar(char c, out TileType type)
        {
            switch (char.ToUpperInvariant(c))
            {
                case 'C': type = TileType.Path; return true;
                case 'H': type = TileType.TallGrass; return true;
                case 'A': type = TileType.Tree; return true;
                case 'W': type = TileType.Water; return true;
                default:
                    type = TileType.Path;
                    return false;
            }
        }
    }
}