using PokemonPCG.Core;
using UnityEditor;
using UnityEngine;

namespace PokemonPCG.Editor
{
    public static class SceneMapRenderer
    {
        private const string RootObjectName = "PokemonPCG_GeneratedMap";

        public static void RenderToScene(TileGridData grid, TilePaletteSO palette, bool centerAndFrameCamera = true)
        {
            if (grid == null || palette == null) return;

            GameObject existing = GameObject.Find(RootObjectName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            GameObject root = new GameObject(RootObjectName);
            Undo.RegisterCreatedObjectUndo(root, "Render Pokemon PCG Map");

            float size = Mathf.Max(0.1f, palette.TileSize);

            // Centrar la grilla alrededor de (0, 0) para que no quede desplazada hacia abajo/derecha
            float offsetX = -((grid.Width - 1) * size) * 0.5f;
            float offsetY = ((grid.Height - 1) * size) * 0.5f;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    TileType type = grid.GetTile(x, y);
                    var entry = palette.GetEntry(type);
                    if (entry == null) continue;

                    Vector3 worldPos = new Vector3(
                        offsetX + x * size,
                        offsetY - y * size,
                        0f
                    );

                    GameObject tileObj;

                    if (entry.prefab != null)
                    {
                        tileObj = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, root.transform);
                        tileObj.transform.localPosition = worldPos;
                    }
                    else
                    {
                        tileObj = new GameObject($"Tile_{x}_{y}_{TileCodec.ToChar(type)}");
                        tileObj.transform.SetParent(root.transform, false);
                        tileObj.transform.localPosition = worldPos;

                        var sr = tileObj.AddComponent<SpriteRenderer>();
                        sr.sprite = entry.fallbackSprite;
                        sr.color = entry.fallbackSprite != null ? Color.white : entry.editorTint;
                    }
                }
            }

            if (centerAndFrameCamera)
            {
                FrameMainCamera(grid, size);
            }

            Selection.activeGameObject = root;
        }

        private static void FrameMainCamera(TileGridData grid, float tileSize)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Undo.RecordObject(cam.transform, "Frame Pokemon PCG Map");
            Undo.RecordObject(cam, "Configure Pokemon PCG Camera");

            cam.transform.position = new Vector3(0f, 0f, -10f);

            float mapWorldWidth = grid.Width * tileSize;
            float mapWorldHeight = grid.Height * tileSize;

            if (cam.orthographic)
            {
                float verticalSize = (mapWorldHeight * 0.5f) + 1.5f;
                float horizontalSize = ((mapWorldWidth * 0.5f) / Mathf.Max(0.5f, cam.aspect)) + 1.5f;
                cam.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
            }
            else
            {
                cam.orthographic = true;
                float verticalSize = (mapWorldHeight * 0.5f) + 1.5f;
                float horizontalSize = ((mapWorldWidth * 0.5f) / Mathf.Max(0.5f, cam.aspect)) + 1.5f;
                cam.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
        }
    }
}