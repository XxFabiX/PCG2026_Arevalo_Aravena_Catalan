using System.Collections.Generic;
using System.IO;
using PokemonPCG.Algorithms;
using PokemonPCG.Core;
using UnityEditor;
using UnityEngine;

namespace PokemonPCG.Editor
{
    public class PokemonPCGWindow : EditorWindow
    {
        private enum AlgorithmChoice { WaveFunctionCollapse, MarkovChain }
        private enum BrushTool { PaintTile, ToggleProtectCell, SetRegionStart, SetRegionEnd }

        private TilePaletteSO palette;
        private TextAsset trainingTxtAsset;
        private string customTrainingFilePath = "";

        private int mapWidth = 12;
        private int mapHeight = 10;

        private TileGridData currentGrid;
        private TileGridData proposedGrid;
        private RefinementComparison? lastComparison;

        private AlgorithmChoice selectedAlgorithm = AlgorithmChoice.WaveFunctionCollapse;
        private MarkovContextDirection markovContext = MarkovContextDirection.CombinedLeftAndTop;
        private int candidateCountForOptimization = 5;

        private BrushTool activeTool = BrushTool.PaintTile;
        private TileType selectedPaintTile = TileType.Path;
        private bool autoProtectPaintedCells = true;

        private bool useSubRegion = false;
        private int regionMinX = 2, regionMinY = 2, regionMaxX = 7, regionMaxY = 6;

        private string statusMessage = "Listo. Carga una matriz .txt y genera un mapa inicial.";
        private MessageType statusType = MessageType.Info;

        private readonly WfcGenerator wfc = new();
        private readonly MarkovChainGenerator markov = new();
        private readonly PokemonRouteEvaluator evaluator = new();

        private Vector2 scrollPos;

        [MenuItem("Window/Pokemon PCG/Mixed-Initiative Generator")]
        public static void ShowWindow()
        {
            var win = GetWindow<PokemonPCGWindow>("Pokemon PCG");
            win.minSize = new Vector2(780, 620);
        }

        private void OnEnable()
        {
            if (currentGrid == null)
                currentGrid = new TileGridData(mapWidth, mapHeight, TileType.Path);
        }

        private void OnGUI()
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            DrawHeaderConfig();
            EditorGUILayout.Space(6);
            DrawGenerationAndOptimizationControls();
            EditorGUILayout.Space(6);
            DrawProposalReviewPanel();
            EditorGUILayout.Space(6);
            DrawManualEditingAndRegionControls();
            EditorGUILayout.Space(6);
            DrawInteractiveGrid();

            EditorGUILayout.EndScrollView();
        }

        private void DrawHeaderConfig()
        {
            EditorGUILayout.LabelField("1. Configuración de Recursos y Entrenamiento (.txt)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                palette = (TilePaletteSO)EditorGUILayout.ObjectField("Paleta Visual (SO)", palette, typeof(TilePaletteSO), false);

                EditorGUILayout.BeginHorizontal();
                trainingTxtAsset = (TextAsset)EditorGUILayout.ObjectField("Matriz Entrenamiento (.txt)", trainingTxtAsset, typeof(TextAsset), false);
                if (GUILayout.Button("Entrenar desde Asset", GUILayout.Width(160)))
                {
                    TrainFromSelectedAsset();
                }
                if (GUILayout.Button("Cargar .txt a Grilla", GUILayout.Width(145)))
                {
                    LoadAssetIntoCurrentGrid();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Abrir .txt externo...", GUILayout.Width(150)))
                {
                    string path = EditorUtility.OpenFilePanel("Seleccionar matriz .txt", Application.dataPath, "txt");
                    if (!string.IsNullOrEmpty(path))
                    {
                        customTrainingFilePath = path;
                        TrainFromExternalFile(path);
                    }
                }
                if (GUILayout.Button("Guardar Grilla Actual como .txt", GUILayout.Width(210)))
                {
                    SaveCurrentGridToTxt();
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                mapWidth = EditorGUILayout.IntSlider("Ancho Mapa", mapWidth, 5, 30);
                mapHeight = EditorGUILayout.IntSlider("Alto Mapa", mapHeight, 5, 30);
                if (GUILayout.Button("Nueva Grilla Vacía", GUILayout.Width(140)))
                {
                    proposedGrid = null;
                    lastComparison = null;
                    currentGrid = new TileGridData(mapWidth, mapHeight, TileType.Path);
                    SceneMapRenderer.RenderToScene(currentGrid, palette);
                    SetStatus("Nueva grilla inicializada.", MessageType.Info);
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.HelpBox(statusMessage, statusType);
        }

        private void DrawGenerationAndOptimizationControls()
        {
            EditorGUILayout.LabelField("2. Generación y Optimización por Heurísticas", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                selectedAlgorithm = (AlgorithmChoice)EditorGUILayout.EnumPopup("Algoritmo PCG", selectedAlgorithm);

                if (selectedAlgorithm == AlgorithmChoice.MarkovChain)
                {
                    markovContext = (MarkovContextDirection)EditorGUILayout.EnumPopup("Contexto Markov", markovContext);
                    markov.ContextMode = markovContext;
                }

                candidateCountForOptimization = EditorGUILayout.IntSlider("Alternativas a evaluar (Heurística)", candidateCountForOptimization, 1, 15);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Generar / Proponer Variación", GUILayout.Height(30)))
                {
                    GenerateProposal();
                }
                if (GUILayout.Button("Renderizar en Escena Unity", GUILayout.Height(30), GUILayout.Width(200)))
                {
                    TileGridData toRender = proposedGrid ?? currentGrid;
                    SceneMapRenderer.RenderToScene(toRender, palette);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawProposalReviewPanel()
        {
            if (proposedGrid == null || !lastComparison.HasValue)
                return;

            var comp = lastComparison.Value;
            EditorGUILayout.LabelField("3. Revisión de Propuesta (Comparación Antes vs. Después)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"ANTES   -> {comp.before}");
                EditorGUILayout.LabelField($"DESPUÉS -> {comp.after}");

                string deltaSign = comp.deltaCombined >= 0 ? "+" : "";
                EditorGUILayout.LabelField($"Cambio Heurística Combinada: {deltaSign}{comp.deltaCombined:F3}", EditorStyles.boldLabel);

                EditorGUILayout.BeginHorizontal();
                GUI.backgroundColor = new Color(0.55f, 0.9f, 0.55f);
                if (GUILayout.Button("Aceptar Propuesta", GUILayout.Height(28)))
                {
                    currentGrid.CopyFrom(proposedGrid);
                    proposedGrid = null;
                    lastComparison = null;
                    SceneMapRenderer.RenderToScene(currentGrid, palette);
                    SetStatus("Propuesta aceptada y aplicada al mapa actual.", MessageType.Info);
                }

                GUI.backgroundColor = new Color(0.95f, 0.55f, 0.55f);
                if (GUILayout.Button("Rechazar Propuesta", GUILayout.Height(28)))
                {
                    proposedGrid = null;
                    lastComparison = null;
                    SceneMapRenderer.RenderToScene(currentGrid, palette);
                    SetStatus("Propuesta rechazada. Se restauró el estado previo.", MessageType.Warning);
                }
                GUI.backgroundColor = Color.white;
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawManualEditingAndRegionControls()
        {
            EditorGUILayout.LabelField("4. Edición Manual y Protección de Regiones (Iniciativa Mixta)", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                activeTool = (BrushTool)EditorGUILayout.EnumPopup("Herramienta de Clic en Grilla", activeTool);

                if (activeTool == BrushTool.PaintTile)
                {
                    selectedPaintTile = (TileType)EditorGUILayout.EnumPopup("Tile a Pintar", selectedPaintTile);
                    autoProtectPaintedCells = EditorGUILayout.Toggle("Proteger automáticamente al pintar", autoProtectPaintedCells);
                }

                EditorGUILayout.Space(4);
                useSubRegion = EditorGUILayout.Toggle("Regenerar solo Sub-Región", useSubRegion);
                if (useSubRegion)
                {
                    EditorGUILayout.BeginHorizontal();
                    regionMinX = EditorGUILayout.IntField("Min X", Mathf.Clamp(regionMinX, 0, currentGrid.Width - 1));
                    regionMinY = EditorGUILayout.IntField("Min Y", Mathf.Clamp(regionMinY, 0, currentGrid.Height - 1));
                    regionMaxX = EditorGUILayout.IntField("Max X", Mathf.Clamp(regionMaxX, regionMinX, currentGrid.Width - 1));
                    regionMaxY = EditorGUILayout.IntField("Max Y", Mathf.Clamp(regionMaxY, regionMinY, currentGrid.Height - 1));
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Proteger Sub-Región"))
                {
                    SetProtectionInRegion(true);
                }
                if (GUILayout.Button("Desproteger Sub-Región"))
                {
                    SetProtectionInRegion(false);
                }
                if (GUILayout.Button("Desproteger Todo el Mapa"))
                {
                    currentGrid.ClearProtection();
                    SetStatus("Todas las celdas fueron desbloqueadas.", MessageType.Info);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void DrawInteractiveGrid()
        {
            TileGridData displayGrid = proposedGrid ?? currentGrid;
            if (displayGrid == null) return;

            string title = proposedGrid != null
                ? "Vista Previa PROPUESTA ( [P] = Celda Protegida )"
                : "Mapa Actual Editable ( [P] = Celda Protegida )";

            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

            var currentEval = evaluator.Evaluate(displayGrid, palette);
            EditorGUILayout.LabelField($"Heurística Actual -> {currentEval}");

            float cellSize = 34f;
            GridRegion activeRegion = new GridRegion(regionMinX, regionMinY, regionMaxX, regionMaxY);

            for (int y = 0; y < displayGrid.Height; y++)
            {
                EditorGUILayout.BeginHorizontal();
                for (int x = 0; x < displayGrid.Width; x++)
                {
                    TileType t = displayGrid.GetTile(x, y);
                    bool isProt = displayGrid.IsProtected(x, y);
                    bool inReg = useSubRegion && activeRegion.Contains(x, y);

                    Color baseColor = GetTileColor(t);
                    if (isProt)
                        baseColor = Color.Lerp(baseColor, Color.red, 0.35f);
                    else if (inReg)
                        baseColor = Color.Lerp(baseColor, Color.cyan, 0.35f);

                    GUI.backgroundColor = baseColor;
                    string label = isProt ? $"{TileCodec.ToChar(t)}*" : TileCodec.ToChar(t).ToString();

                    if (GUILayout.Button(label, GUILayout.Width(cellSize), GUILayout.Height(cellSize)))
                    {
                        HandleCellClick(x, y);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            GUI.backgroundColor = Color.white;
        }

        private void HandleCellClick(int x, int y)
        {
            if (proposedGrid != null)
            {
                SetStatus("Acepta o rechaza la propuesta pendiente antes de editar manualmente.", MessageType.Warning);
                return;
            }

            switch (activeTool)
            {
                case BrushTool.PaintTile:
                    currentGrid.SetTile(x, y, selectedPaintTile, autoProtectPaintedCells);
                    SceneMapRenderer.RenderToScene(currentGrid, palette);
                    break;

                case BrushTool.ToggleProtectCell:
                    bool nextProt = !currentGrid.IsProtected(x, y);
                    currentGrid.SetProtected(x, y, nextProt);
                    break;

                case BrushTool.SetRegionStart:
                    useSubRegion = true;
                    regionMinX = x;
                    regionMinY = y;
                    if (regionMaxX < regionMinX) regionMaxX = regionMinX;
                    if (regionMaxY < regionMinY) regionMaxY = regionMinY;
                    break;

                case BrushTool.SetRegionEnd:
                    useSubRegion = true;
                    regionMaxX = Mathf.Max(regionMinX, x);
                    regionMaxY = Mathf.Max(regionMinY, y);
                    break;
            }
        }

        private void SetProtectionInRegion(bool state)
        {
            GridRegion reg = new GridRegion(regionMinX, regionMinY, regionMaxX, regionMaxY);
            for (int y = 0; y < currentGrid.Height; y++)
            {
                for (int x = 0; x < currentGrid.Width; x++)
                {
                    if (reg.Contains(x, y))
                        currentGrid.SetProtected(x, y, state);
                }
            }
            SetStatus(state ? "Sub-región protegida." : "Sub-región desprotegida.", MessageType.Info);
        }

        private void TrainFromSelectedAsset()
        {
            if (trainingTxtAsset == null)
            {
                SetStatus("Asigna primero un archivo .txt en 'Matriz Entrenamiento (.txt)'.", MessageType.Warning);
                return;
            }

            try
            {
                TileGridData sample = MatrixTxtSerializer.ParseFromString(trainingTxtAsset.text);
                var list = new List<TileGridData> { sample };
                wfc.Train(list);
                markov.Train(list);
                SetStatus($"WFC y Markov entrenados correctamente con '{trainingTxtAsset.name}' ({sample.Width}x{sample.Height}).", MessageType.Info);
            }
            catch (System.Exception ex)
            {
                SetStatus($"Error al leer matriz: {ex.Message}", MessageType.Error);
            }
        }

        private void TrainFromExternalFile(string path)
        {
            try
            {
                TileGridData sample = MatrixTxtSerializer.LoadFromFile(path);
                var list = new List<TileGridData> { sample };
                wfc.Train(list);
                markov.Train(list);
                SetStatus($"Entrenado con archivo externo: {Path.GetFileName(path)}", MessageType.Info);
            }
            catch (System.Exception ex)
            {
                SetStatus($"Error al cargar archivo externo: {ex.Message}", MessageType.Error);
            }
        }

        private void LoadAssetIntoCurrentGrid()
        {
            if (trainingTxtAsset == null)
            {
                SetStatus("Selecciona un .txt primero.", MessageType.Warning);
                return;
            }

            try
            {
                TileGridData loaded = MatrixTxtSerializer.ParseFromString(trainingTxtAsset.text);
                currentGrid = loaded;
                mapWidth = loaded.Width;
                mapHeight = loaded.Height;
                proposedGrid = null;
                lastComparison = null;
                SceneMapRenderer.RenderToScene(currentGrid, palette);
                SetStatus($"Matriz '{trainingTxtAsset.name}' cargada en la grilla editable.", MessageType.Info);
            }
            catch (System.Exception ex)
            {
                SetStatus($"Error al cargar matriz: {ex.Message}", MessageType.Error);
            }
        }

        private void SaveCurrentGridToTxt()
        {
            string path = EditorUtility.SaveFilePanel("Guardar matriz como .txt", Application.dataPath, "nueva_matriz", "txt");
            if (string.IsNullOrEmpty(path)) return;

            MatrixTxtSerializer.SaveToFile(currentGrid, path, separateWithCommas: false);
            AssetDatabase.Refresh();
            SetStatus($"Matriz guardada en: {path}", MessageType.Info);
        }

        private void GenerateProposal()
        {
            if (trainingTxtAsset != null && string.IsNullOrEmpty(customTrainingFilePath))
            {
                TrainFromSelectedAsset();
            }

            GridRegion region = new GridRegion(regionMinX, regionMinY, regionMaxX, regionMaxY);
            GenerationResult bestResult = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < candidateCountForOptimization; i++)
            {
                GenerationResult candidate = selectedAlgorithm == AlgorithmChoice.WaveFunctionCollapse
                    ? wfc.GenerateOrRegenerate(currentGrid, useSubRegion, region)
                    : markov.GenerateOrRegenerate(currentGrid, useSubRegion, region);

                if (!candidate.Success)
                {
                    if (bestResult == null)
                        bestResult = candidate;
                    continue;
                }

                var eval = evaluator.Evaluate(candidate.Grid, palette);
                if (bestResult == null || !bestResult.Success || eval.combinedScore > bestScore)
                {
                    bestScore = eval.combinedScore;
                    bestResult = candidate;
                }
            }

            if (bestResult == null || !bestResult.Success)
            {
                SetStatus(bestResult != null ? bestResult.StatusMessage : "No se pudo generar una solución válida.", MessageType.Error);
                return;
            }

            proposedGrid = bestResult.Grid;
            lastComparison = evaluator.Compare(currentGrid, proposedGrid, palette);
            SceneMapRenderer.RenderToScene(proposedGrid, palette);
            SetStatus($"{bestResult.StatusMessage} Mejor alternativa seleccionada entre {candidateCountForOptimization} intento(s).", MessageType.Info);
        }

        private Color GetTileColor(TileType type)
        {
            if (palette != null)
            {
                var entry = palette.GetEntry(type);
                if (entry != null) return entry.editorTint;
            }

            return type switch
            {
                TileType.Path => new Color(0.86f, 0.78f, 0.58f),
                TileType.TallGrass => new Color(0.32f, 0.72f, 0.34f),
                TileType.Tree => new Color(0.14f, 0.40f, 0.18f),
                TileType.Water => new Color(0.24f, 0.56f, 0.88f),
                _ => Color.white
            };
        }

        private void SetStatus(string msg, MessageType type)
        {
            statusMessage = msg;
            statusType = type;
            Repaint();
        }
    }
}