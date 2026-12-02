using System;
using System.Collections.Generic;
using UnityEngine;

namespace PokemonPCG.Core
{
    [CreateAssetMenu(fileName = "NewTilePalette", menuName = "Pokemon PCG/Tile Palette")]
    public class TilePaletteSO : ScriptableObject
    {
        [Serializable]
        public class TileVisualEntry
        {
            public TileType tileType;
            public string displayName;
            public GameObject prefab;
            public Sprite fallbackSprite;
            public Color editorTint = Color.white;
            public bool isWalkable = true;
        }

        [SerializeField] private float tileSize = 1f;
        [SerializeField]
        private List<TileVisualEntry> entries = new List<TileVisualEntry>
        {
            new TileVisualEntry { tileType = TileType.Path, displayName = "Camino (C)", editorTint = new Color(0.86f, 0.78f, 0.58f), isWalkable = true },
            new TileVisualEntry { tileType = TileType.TallGrass, displayName = "Hierba Alta (H)", editorTint = new Color(0.32f, 0.72f, 0.34f), isWalkable = true },
            new TileVisualEntry { tileType = TileType.Tree, displayName = "Árbol (A)", editorTint = new Color(0.14f, 0.40f, 0.18f), isWalkable = false },
            new TileVisualEntry { tileType = TileType.Water, displayName = "Agua (W)", editorTint = new Color(0.24f, 0.56f, 0.88f), isWalkable = false }
        };

        public float TileSize => tileSize;

        public TileVisualEntry GetEntry(TileType type)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].tileType == type)
                    return entries[i];
            }
            return null;
        }

        public bool IsWalkable(TileType type)
        {
            var entry = GetEntry(type);
            return entry != null && entry.isWalkable;
        }
    }
}