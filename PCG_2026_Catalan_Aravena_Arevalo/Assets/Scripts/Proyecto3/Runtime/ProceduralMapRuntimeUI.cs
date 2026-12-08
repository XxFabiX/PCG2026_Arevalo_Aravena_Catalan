using System;
using System.Collections.Generic;
using PokemonPCG.Algorithms;
using PokemonPCG.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PokemonPCG.Runtime
{
    /// <summary>
    /// Player-build version of the PCG editor. It starts automatically in the
    /// Proyecto3 scene so the algorithms can be demonstrated in a standalone build.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ProceduralMapRuntimeUI : MonoBehaviour
    {
        private enum EditMode { Paint, Protect, Region }
        private enum AlgorithmMode { Wfc, Markov }

        private static readonly Color Ink = Hex("193B33");
        private static readonly Color Forest = Hex("285747");
        private static readonly Color Leaf = Hex("397849");
        private static readonly Color Cream = Hex("F6F2E5");
        private static readonly Color Paper = Hex("FFFCF4");
        private static readonly Color Muted = Hex("708078");
        private static readonly Color Blue = Hex("245B8A");
        private static readonly Color Gold = Hex("E3B64C");
        private static readonly Color Line = Hex("D9E1D8");

        private readonly WfcGenerator wfc = new WfcGenerator();
        private readonly MarkovChainGenerator markov = new MarkovChainGenerator();
        private readonly PokemonRouteEvaluator evaluator = new PokemonRouteEvaluator();
        private readonly List<Button> selectionButtons = new List<Button>();

        private TileGridData currentGrid;
        private TileGridData proposedGrid;
        private string sampleResource = "ruta_lago_01";
        private string sampleLabel = "Ruta del lago";
        private AlgorithmMode algorithm = AlgorithmMode.Wfc;
        private MarkovContextDirection context = MarkovContextDirection.CombinedLeftAndTop;
        private EditMode editMode = EditMode.Paint;
        private TileType selectedTile = TileType.Path;
        private bool autoProtectPainted = true;
        private bool useRegion;
        private bool waitingForRegionEnd;
        private Vector2Int regionStart;
        private Vector2Int regionEnd;
        private int candidateCount = 5;
        private string status = "Listo. Pinta el mapa o genera una propuesta.";

        private readonly List<Button> cellButtons = new List<Button>();
        private readonly List<Image> cellImages = new List<Image>();
        private readonly List<Outline> cellOutlines = new List<Outline>();
        [SerializeField] private TilePaletteSO tilePalette;
        private TextMeshProUGUI statusText;
        private TextMeshProUGUI scoresText;
        private Button paintModeButton;
        private Button protectModeButton;
        private Button regionModeButton;
        private Button autoProtectButton;
        private Button wfcButton;
        private Button markovButton;
        private Button leftContextButton;
        private Button topContextButton;
        private Button combinedContextButton;
        private Button pathButton;
        private Button grassButton;
        private Button treeButton;
        private Button waterButton;
        private Button lakeButton;
        private Button forestButton;
        private TextMeshProUGUI candidateCountText;
        private TextMeshProUGUI regionText;
        private RectTransform gridRoot;
        private TMP_FontAsset uiFont;

        private void Awake()
        {
            EnsureEventSystem();
            uiFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (uiFont == null)
                uiFont = TMP_Settings.defaultFontAsset;
            BuildCanvas();
            LoadSample(sampleResource, sampleLabel);
        }

        private static Color Hex(string value)
        {
            if (!value.StartsWith("#", StringComparison.Ordinal))
                value = "#" + value;
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }

        private static Color ReadableTextColor(Color background)
        {
            float red = Linearize(background.r);
            float green = Linearize(background.g);
            float blue = Linearize(background.b);
            float luminance = 0.2126f * red + 0.7152f * green + 0.0722f * blue;
            float inkLuminance = 0.2126f * Linearize(Ink.r) + 0.7152f * Linearize(Ink.g) + 0.0722f * Linearize(Ink.b);
            float whiteContrast = 1.05f / (luminance + 0.05f);
            float inkContrast = (luminance + 0.05f) / (inkLuminance + 0.05f);
            return whiteContrast > inkContrast ? Color.white : Ink;
        }

        private static float Linearize(float channel)
        {
            return channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        }

        private static void EnsureEventSystem()
        {
            EventSystem system = EventSystem.current;
            if (system == null)
            {
                var eventRoot = new GameObject("EventSystem", typeof(EventSystem));
                system = eventRoot.GetComponent<EventSystem>();
            }

            if (system.GetComponent<BaseInputModule>() == null)
                system.gameObject.AddComponent<StandaloneInputModule>();
        }

        private void BuildCanvas()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
            if (raycaster == null) raycaster = gameObject.AddComponent<GraphicRaycaster>();

            RectTransform root = GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            Image background = AddImage(root, "Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Cream);
            background.raycastTarget = false;

            BuildHeader(root);
            BuildMapCard(root);
            BuildControlPanel(root);
            BuildFooter(root);
        }

        private void BuildHeader(RectTransform root)
        {
            RectTransform header = Rect(root, "Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 92f), Vector2.zero);
            AddImage(header, "Header Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Ink).raycastTarget = false;
            AddText(header, "Title", "PCG PROYECTO  /  MAPAS PROCEDURALES", new Vector2(42f, -18f), new Vector2(900f, 42f), 28f, Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(header, "Subtitle", "Edición colaborativa con Wave Function Collapse y cadenas de Markov", new Vector2(44f, -58f), new Vector2(1200f, 24f), 17f, Hex("C8D9CB"), FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            RectTransform badge = Rect(header, "Build Badge", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(330f, 40f), new Vector2(-36f, -24f));
            AddImage(badge, "Badge Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Forest).raycastTarget = false;
            AddText(badge, "Badge Label", "HERRAMIENTA DE INICIATIVA MIXTA", new Vector2(8f, -3f), new Vector2(314f, 32f), 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        }

        private void BuildMapCard(RectTransform root)
        {
            RectTransform card = TopLeftRect(root, "Map Card", 38f, 112f, 970f, 918f);
            AddImage(card, "Map Card Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Paper).raycastTarget = false;
            AddImage(card, "Map Card Border", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Line).raycastTarget = false;
            // An inset paper panel keeps tile colors and labels distinct from the card edge.
            RectTransform inner = Rect(card, "Map Card Inner", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-4f, -4f), new Vector2(2f, 2f));
            AddImage(inner, "Inner Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Paper).raycastTarget = false;
            AddText(inner, "Map Heading", "MAPA EDITABLE", new Vector2(28f, -26f), new Vector2(420f, 34f), 23f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(inner, "Map Instructions", "Clic en una celda para pintar, proteger o marcar la zona a regenerar.", new Vector2(30f, -62f), new Vector2(870f, 28f), 16f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            gridRoot = Rect(inner, "Tile Grid", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            RectTransform legend = TopLeftRect(inner, "Legend", 26f, 850f, 910f, 42f);
            AddImage(legend, "Legend Hint Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Hex("EAF0E8")).raycastTarget = false;
            AddText(legend, "Legend C", "C  Camino", new Vector2(0f, 0f), new Vector2(170f, 36f), 16f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(legend, "Legend H", "H  Hierba alta", new Vector2(198f, 0f), new Vector2(205f, 36f), 16f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(legend, "Legend A", "A  Árbol", new Vector2(442f, 0f), new Vector2(160f, 36f), 16f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(legend, "Legend W", "W  Agua / lago", new Vector2(630f, 0f), new Vector2(230f, 36f), 16f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        }

        private void BuildControlPanel(RectTransform root)
        {
            RectTransform panel = TopLeftRect(root, "Control Panel", 1030f, 112f, 852f, 918f);
            AddImage(panel, "Panel Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Paper).raycastTarget = false;
            AddImage(panel, "Panel Border", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Line).raycastTarget = false;
            RectTransform surface = Rect(panel, "Panel Surface", Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-4f, -4f), new Vector2(2f, 2f));
            AddImage(surface, "Surface Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Paper).raycastTarget = false;
            AddText(surface, "Panel Title", "CONTROLES DE GENERACIÓN", new Vector2(24f, -18f), new Vector2(700f, 34f), 22f, Ink, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddText(surface, "Panel Subtitle", "Prepara el mapa, genera opciones y decide cuál conservar.", new Vector2(26f, -52f), new Vector2(770f, 26f), 15f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            RectTransform scrollRoot = TopLeftRect(surface, "Controls Scroll", 20f, 88f, 808f, 642f);
            AddImage(scrollRoot, "Scroll Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Hex("F4F6EF")).raycastTarget = false;
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 38f;
            scroll.inertia = true;

            RectTransform viewport = Rect(scrollRoot, "Viewport", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = Color.white;
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            RectTransform content = Rect(viewport, "Content", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1000f), Vector2.zero);
            scroll.viewport = viewport;
            scroll.content = content;

            AddText(content, "Matrix Label", "MATRIZ DE ENTRENAMIENTO", new Vector2(16f, -12f), new Vector2(400f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            lakeButton = AddButton(content, "Lake Sample", "RUTA DEL LAGO", new Vector2(16f, -40f), new Vector2(374f, 46f), () => LoadSample("ruta_lago_01", "Ruta del lago"), Forest);
            forestButton = AddButton(content, "Forest Sample", "RUTA DEL BOSQUE", new Vector2(400f, -40f), new Vector2(374f, 46f), () => LoadSample("ruta_bosque_01", "Ruta del bosque"), Forest);

            AddText(content, "Algorithm Label", "ALGORITMO", new Vector2(16f, -102f), new Vector2(300f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            wfcButton = AddButton(content, "WFC Algorithm", "WFC · RESTRICCIONES", new Vector2(16f, -130f), new Vector2(374f, 46f), () => SetAlgorithm(AlgorithmMode.Wfc), Blue);
            markovButton = AddButton(content, "Markov Algorithm", "MARKOV · TRANSICIONES", new Vector2(400f, -130f), new Vector2(374f, 46f), () => SetAlgorithm(AlgorithmMode.Markov), Blue);

            AddText(content, "Context Label", "CONTEXTO MARKOV", new Vector2(16f, -192f), new Vector2(400f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            leftContextButton = AddButton(content, "Left Context", "IZQUIERDA", new Vector2(16f, -220f), new Vector2(242f, 44f), () => SetContext(MarkovContextDirection.LeftNeighbor), Hex("DDEAF1"));
            topContextButton = AddButton(content, "Top Context", "ARRIBA", new Vector2(274f, -220f), new Vector2(242f, 44f), () => SetContext(MarkovContextDirection.TopNeighbor), Hex("DDEAF1"));
            combinedContextButton = AddButton(content, "Combined Context", "COMBINADO", new Vector2(532f, -220f), new Vector2(242f, 44f), () => SetContext(MarkovContextDirection.CombinedLeftAndTop), Hex("DDEAF1"));

            AddText(content, "Brush Label", "TILES PARA PINTAR", new Vector2(16f, -280f), new Vector2(400f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            pathButton = AddButton(content, "Path Tile", "C  CAMINO", new Vector2(16f, -308f), new Vector2(180f, 46f), () => SetTile(TileType.Path), Hex("E7D6A9"));
            grassButton = AddButton(content, "Grass Tile", "H  HIERBA", new Vector2(210f, -308f), new Vector2(180f, 46f), () => SetTile(TileType.TallGrass), Hex("83C878"));
            treeButton = AddButton(content, "Tree Tile", "A  ÁRBOL", new Vector2(404f, -308f), new Vector2(180f, 46f), () => SetTile(TileType.Tree), Hex("315C3E"));
            waterButton = AddButton(content, "Water Tile", "W  AGUA", new Vector2(598f, -308f), new Vector2(176f, 46f), () => SetTile(TileType.Water), Hex("74B8E2"));

            AddText(content, "Edit Mode Label", "EDICIÓN DEL MAPA", new Vector2(16f, -368f), new Vector2(400f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            paintModeButton = AddButton(content, "Paint Mode", "PINTAR", new Vector2(16f, -396f), new Vector2(242f, 46f), () => SetEditMode(EditMode.Paint), Leaf);
            protectModeButton = AddButton(content, "Protect Mode", "PROTEGER CELDAS", new Vector2(274f, -396f), new Vector2(242f, 46f), () => SetEditMode(EditMode.Protect), Gold);
            regionModeButton = AddButton(content, "Region Mode", "MARCAR REGIÓN", new Vector2(532f, -396f), new Vector2(242f, 46f), () => SetEditMode(EditMode.Region), Hex("77B9D8"));

            autoProtectButton = AddButton(content, "Auto Protect", "[X]  PROTEGER LAS CELDAS QUE PINTO", new Vector2(16f, -456f), new Vector2(758f, 42f), ToggleAutoProtect, Hex("E3EFE3"));
            regionText = AddText(content, "Region Description", "Zona: mapa completo. Para delimitar, marca dos esquinas en el mapa.", new Vector2(20f, -510f), new Vector2(744f, 42f), 14f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            AddButton(content, "Full Map Region", "USAR MAPA COMPLETO", new Vector2(16f, -554f), new Vector2(758f, 40f), ResetRegion, Hex("E3EFE3"));
            AddButton(content, "Protect Region", "PROTEGER ZONA", new Vector2(16f, -602f), new Vector2(374f, 40f), () => SetRegionProtection(true), Hex("F5E7BD"));
            AddButton(content, "Unprotect Region", "LIBERAR ZONA", new Vector2(400f, -602f), new Vector2(374f, 40f), () => SetRegionProtection(false), Hex("F5E7BD"));

            AddText(content, "Candidate Label", "ALTERNATIVAS A COMPARAR", new Vector2(16f, -656f), new Vector2(400f, 24f), 14f, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            AddButton(content, "Fewer Candidates", "−", new Vector2(16f, -684f), new Vector2(70f, 42f), () => AdjustCandidateCount(-1), Hex("E8ECE5"));
            candidateCountText = AddText(content, "Candidate Count", "5", new Vector2(96f, -684f), new Vector2(100f, 42f), 20f, Ink, FontStyles.Bold, TextAlignmentOptions.Center);
            AddButton(content, "More Candidates", "+", new Vector2(206f, -684f), new Vector2(70f, 42f), () => AdjustCandidateCount(1), Hex("E8ECE5"));
            AddText(content, "Candidate Help", "Se elige la alternativa con mejor puntaje para que la revises.", new Vector2(292f, -684f), new Vector2(468f, 42f), 14f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            AddButton(content, "Generate Proposal", "GENERAR Y COMPARAR", new Vector2(16f, -746f), new Vector2(758f, 54f), GenerateProposal, Forest, true);
            AddButton(content, "Accept Proposal", "ACEPTAR", new Vector2(16f, -812f), new Vector2(374f, 46f), AcceptProposal, Leaf, true);
            AddButton(content, "Reject Proposal", "DESCARTAR", new Vector2(400f, -812f), new Vector2(374f, 46f), RejectProposal, Hex("F0DDD4"), true);
            AddText(content, "Help Text", "Si WFC no encuentra solución, el mapa se conserva. Las celdas protegidas y las zonas externas se respetan.", new Vector2(20f, -876f), new Vector2(744f, 54f), 14f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            UpdateControlStates();
            BuildScoresPanel(surface);
        }

        private void BuildScoresPanel(RectTransform surface)
        {
            RectTransform panel = TopLeftRect(surface, "Metrics Panel", 20f, 748f, 808f, 150f);
            AddImage(panel, "Metrics Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Hex("EAF0E8")).raycastTarget = false;
            AddText(panel, "Metrics Title", "HEURÍSTICAS  ·  CONECTIVIDAD + BALANCE DE HIERBA", new Vector2(16f, -10f), new Vector2(770f, 24f), 13f, Forest, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            scoresText = AddText(panel, "Metrics Values", "Antes: calculando...       Propuesta: -", new Vector2(16f, -40f), new Vector2(772f, 50f), 15f, Ink, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            AddText(panel, "Metric Formula", "Puntaje combinado = 0,60 × conectividad + 0,40 × balance de hierba", new Vector2(16f, -94f), new Vector2(772f, 24f), 14f, Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            RectTransform statusPanel = TopLeftRect(surface, "Status Panel", 20f, 856f, 808f, 54f);
            AddImage(statusPanel, "Status Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Ink).raycastTarget = false;
            statusText = AddText(statusPanel, "Status Message", status, new Vector2(10f, -3f), new Vector2(784f, 48f), 14f, Color.white, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        }

        private void BuildFooter(RectTransform root)
        {
            RectTransform footer = Rect(root, "Footer", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), Vector2.zero);
            AddImage(footer, "Footer Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Vector2.zero, Ink).raycastTarget = false;
            AddText(footer, "Footer Text", "PCG PROYECTO   |   Matriz compartida   |   La decisión final es del diseñador", new Vector2(20f, 2f), new Vector2(1880f, 28f), 14f, Hex("D5E1D7"), FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        }

        private void LoadSample(string resourceName, string label)
        {
            TextAsset sampleAsset = Resources.Load<TextAsset>("PCG/TrainingMatrices/" + resourceName);
            if (sampleAsset == null)
            {
                SetStatus("No se encontró la matriz de entrenamiento: " + resourceName + ".txt");
                return;
            }

            try
            {
                TileGridData sample = MatrixTxtSerializer.ParseFromString(sampleAsset.text);
                sampleResource = resourceName;
                sampleLabel = label;
                currentGrid = sample.Clone();
                proposedGrid = null;
                var samples = new List<TileGridData> { sample };
                wfc.Train(samples);
                markov.Train(samples);
                ResetRegion();
                SetStatus($"Entrenado con {sampleLabel} ({sample.Width} × {sample.Height}).");
            }
            catch (Exception exception)
            {
                SetStatus("No se pudo leer la matriz: " + exception.Message);
            }

            RefreshAll();
        }

        private void SetAlgorithm(AlgorithmMode value)
        {
            algorithm = value;
            proposedGrid = null;
            UpdateControlStates();
            RefreshAll();
            SetStatus(value == AlgorithmMode.Wfc ? "WFC seleccionado: restricciones de vecindad." : "Markov seleccionado: contexto local de transición.");
        }

        private void SetContext(MarkovContextDirection value)
        {
            context = value;
            markov.ContextMode = value;
            UpdateControlStates();
            SetStatus("Contexto Markov: " + ContextLabel(value) + ".");
        }

        private void SetTile(TileType type)
        {
            selectedTile = type;
            editMode = EditMode.Paint;
            UpdateControlStates();
            SetStatus("Tile seleccionado: " + TileLabel(type) + ". Haz clic en el mapa para pintar.");
        }

        private void SetEditMode(EditMode value)
        {
            editMode = value;
            waitingForRegionEnd = false;
            UpdateControlStates();
            SetStatus(value == EditMode.Paint ? "Modo pintura." : value == EditMode.Protect ? "Modo protección: clic en una celda para fijarla o liberarla." : "Marca dos esquinas de la zona que quieras regenerar.");
        }

        private void ToggleAutoProtect()
        {
            autoProtectPainted = !autoProtectPainted;
            UpdateControlStates();
            SetStatus(autoProtectPainted ? "Las celdas pintadas quedarán protegidas automáticamente." : "Las celdas pintadas quedarán editables.");
        }

        private void AdjustCandidateCount(int delta)
        {
            candidateCount = Mathf.Clamp(candidateCount + delta, 1, 15);
            UpdateControlStates();
        }

        private void ResetRegion()
        {
            useRegion = false;
            waitingForRegionEnd = false;
            regionStart = Vector2Int.zero;
            regionEnd = Vector2Int.zero;
            UpdateRegionLabel();
            RefreshMap();
        }

        private void SetRegionProtection(bool value)
        {
            if (currentGrid == null) return;
            if (!useRegion)
            {
                SetStatus("Marca primero una zona con el modo Región.");
                return;
            }
            for (int y = 0; y < currentGrid.Height; y++)
            {
                for (int x = 0; x < currentGrid.Width; x++)
                {
                    if (CurrentRegion.Contains(x, y))
                        currentGrid.SetProtected(x, y, value);
                }
            }
            proposedGrid = null;
            RefreshAll();
            SetStatus(value ? "La zona quedó protegida." : "La zona quedó liberada para regeneración.");
        }

        private void GenerateProposal()
        {
            if (currentGrid == null) return;

            GenerationResult bestResult = null;
            float bestScore = float.MinValue;
            GridRegion region = CurrentRegion;

            for (int i = 0; i < candidateCount; i++)
            {
                GenerationResult candidate = algorithm == AlgorithmMode.Wfc
                    ? wfc.GenerateOrRegenerate(currentGrid, useRegion, region)
                    : markov.GenerateOrRegenerate(currentGrid, useRegion, region);

                if (candidate == null || !candidate.Success || candidate.Grid == null || HasIsolatedWater(candidate.Grid))
                    continue;

                float score = evaluator.Evaluate(candidate.Grid, null).combinedScore;
                if (bestResult == null || score > bestScore)
                {
                    bestResult = candidate;
                    bestScore = score;
                }
            }

            if (bestResult == null)
            {
                SetStatus(algorithm == AlgorithmMode.Wfc
                    ? "WFC no encontró una propuesta válida sin agua aislada. El mapa original se conserva."
                    : "No se encontró una propuesta válida sin agua aislada. El mapa original se conserva.");
                return;
            }

            proposedGrid = bestResult.Grid;
            RefreshAll();
            SetStatus(bestResult.StatusMessage + $" Mejor de {candidateCount} alternativas; revisa los puntajes y acepta o descarta.");
        }

        private void AcceptProposal()
        {
            if (proposedGrid == null)
            {
                SetStatus("Primero genera una propuesta para poder aceptarla.");
                return;
            }

            currentGrid = proposedGrid;
            proposedGrid = null;
            RefreshAll();
            SetStatus("Propuesta aceptada. Este mapa será el punto de partida del siguiente ciclo.");
        }

        private void RejectProposal()
        {
            if (proposedGrid == null)
            {
                SetStatus("No hay una propuesta pendiente.");
                return;
            }

            proposedGrid = null;
            RefreshAll();
            SetStatus("Propuesta descartada. Se conserva el mapa anterior.");
        }

        private void OnCellClicked(int x, int y)
        {
            if (currentGrid == null) return;

            if (editMode == EditMode.Protect)
            {
                currentGrid.SetProtected(x, y, !currentGrid.IsProtected(x, y));
                proposedGrid = null;
                RefreshAll();
                SetStatus(currentGrid.IsProtected(x, y) ? "Celda protegida." : "Celda liberada.");
                return;
            }

            if (editMode == EditMode.Region)
            {
                if (!waitingForRegionEnd)
                {
                    regionStart = new Vector2Int(x, y);
                    regionEnd = regionStart;
                    waitingForRegionEnd = true;
                    useRegion = true;
                    SetStatus("Primera esquina marcada. Selecciona la esquina opuesta.");
                }
                else
                {
                    regionEnd = new Vector2Int(x, y);
                    waitingForRegionEnd = false;
                    useRegion = true;
                    editMode = EditMode.Paint;
                    UpdateControlStates();
                    SetStatus("Zona delimitada. La regeneración solo actuará dentro de este rectángulo.");
                }
                UpdateRegionLabel();
                RefreshMap();
                return;
            }

            PaintCell(x, y);
        }

        private void PaintCell(int x, int y)
        {
            if (currentGrid.IsProtected(x, y))
            {
                SetStatus("Esa celda está protegida. Usa el modo Proteger para liberarla primero.");
                return;
            }

            TileGridData before = currentGrid.Clone();
            if (selectedTile == TileType.Water)
            {
                if (!TryPlaceWaterPair(x, y))
                {
                    SetStatus("Para pintar agua, elige una celda junto a otra agua o deja espacio para formar un lago de al menos dos tiles.");
                    return;
                }
            }
            else
            {
                currentGrid.SetTile(x, y, selectedTile, markProtected: autoProtectPainted);
                currentGrid.RemoveIsolatedWaterTiles();
            }

            if (HasIsolatedWater(currentGrid))
            {
                currentGrid.CopyFrom(before);
                SetStatus("No se aplicó el cambio porque dejaría una celda de agua aislada.");
                return;
            }

            proposedGrid = null;
            RefreshAll();
            SetStatus("Cambio manual aplicado" + (autoProtectPainted ? " y protegido." : "."));
        }

        private bool TryPlaceWaterPair(int x, int y)
        {
            int[,] directions = { { 0, -1 }, { 1, 0 }, { 0, 1 }, { -1, 0 } };
            int partnerX = -1;
            int partnerY = -1;

            for (int i = 0; i < 4; i++)
            {
                int nx = x + directions[i, 0];
                int ny = y + directions[i, 1];
                if (!currentGrid.IsInBounds(nx, ny)) continue;
                if (useRegion && !CurrentRegion.Contains(nx, ny)) continue;

                if (currentGrid.GetTile(nx, ny) == TileType.Water)
                {
                    partnerX = nx;
                    partnerY = ny;
                    break;
                }

                if (partnerX < 0 && !currentGrid.IsProtected(nx, ny))
                {
                    partnerX = nx;
                    partnerY = ny;
                }
            }

            if (partnerX < 0) return false;

            bool partnerAlreadyWater = currentGrid.GetTile(partnerX, partnerY) == TileType.Water;
            if (!partnerAlreadyWater && currentGrid.IsProtected(partnerX, partnerY)) return false;

            currentGrid.SetTile(x, y, TileType.Water, markProtected: autoProtectPainted);
            if (!partnerAlreadyWater)
                currentGrid.SetTile(partnerX, partnerY, TileType.Water, markProtected: autoProtectPainted);
            return true;
        }

        private void RefreshAll()
        {
            RefreshMap();
            RefreshScores();
            UpdateRegionLabel();
            UpdateControlStates();
        }

        private void RefreshMap()
        {
            if (currentGrid == null || gridRoot == null) return;

            TileGridData displayGrid = proposedGrid ?? currentGrid;
            for (int i = 0; i < cellButtons.Count; i++)
                if (cellButtons[i] != null) Destroy(cellButtons[i].gameObject);
            cellButtons.Clear();
            cellImages.Clear();
            cellOutlines.Clear();

            const float gap = 2f;
            float cellSize = Mathf.Min(60f, (880f - (displayGrid.Width - 1) * gap) / displayGrid.Width, (700f - (displayGrid.Height - 1) * gap) / displayGrid.Height);
            float totalWidth = displayGrid.Width * cellSize + (displayGrid.Width - 1) * gap;
            float totalHeight = displayGrid.Height * cellSize + (displayGrid.Height - 1) * gap;
            gridRoot.sizeDelta = new Vector2(totalWidth, totalHeight);

            for (int y = 0; y < displayGrid.Height; y++)
            {
                for (int x = 0; x < displayGrid.Width; x++)
                {
                    int cellX = x;
                    int cellY = y;
                    GameObject buttonObject = new GameObject($"Tile_{x}_{y}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
                    RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
                    buttonRect.SetParent(gridRoot, false);
                    buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
                    buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
                    buttonRect.pivot = new Vector2(0.5f, 0.5f);
                    float px = -totalWidth * 0.5f + cellSize * 0.5f + x * (cellSize + gap);
                    float py = totalHeight * 0.5f - cellSize * 0.5f - y * (cellSize + gap);
                    buttonRect.anchoredPosition = new Vector2(px, py);
                    buttonRect.sizeDelta = new Vector2(cellSize, cellSize);

                    Image image = buttonObject.GetComponent<Image>();
                    TileType tileType = displayGrid.GetTile(x, y);
                    TilePaletteSO.TileVisualEntry visual = tilePalette != null ? tilePalette.GetEntry(tileType) : null;
                    image.sprite = visual != null ? visual.fallbackSprite : null;
                    image.preserveAspect = image.sprite != null;
                    image.color = image.sprite != null ? Color.white : TileColor(tileType);
                    Button button = buttonObject.GetComponent<Button>();
                    button.targetGraphic = image;
                    button.transition = Selectable.Transition.ColorTint;
                    button.onClick.AddListener(() => OnCellClicked(cellX, cellY));

                    Outline outline = buttonObject.GetComponent<Outline>();
                    outline.effectDistance = new Vector2(2f, -2f);
                    outline.effectColor = currentGrid.IsProtected(x, y) ? Gold : (useRegion && CurrentRegion.Contains(x, y) ? Blue : Ink);
                    outline.enabled = currentGrid.IsProtected(x, y) || (useRegion && CurrentRegion.Contains(x, y));

                    cellButtons.Add(button);
                    cellImages.Add(image);
                    cellOutlines.Add(outline);
                }
            }
        }

        private void RefreshScores()
        {
            if (scoresText == null || currentGrid == null) return;
            HeuristicEvaluation before = evaluator.Evaluate(currentGrid, null);
            if (proposedGrid == null)
            {
                scoresText.text = $"Actual  ·  conectividad {before.connectivityScore:P0}   hierba {before.tallGrassRatio:P0}   total {before.combinedScore:P0}\nPropuesta  ·  genera opciones para comparar";
                return;
            }

            HeuristicEvaluation after = evaluator.Evaluate(proposedGrid, null);
            scoresText.text = $"Antes  ·  con. {before.connectivityScore:P0}  hierba {before.tallGrassRatio:P0}  total {before.combinedScore:P0}\nPropuesta  ·  con. {after.connectivityScore:P0}  hierba {after.tallGrassRatio:P0}  total {after.combinedScore:P0}";
        }

        private void UpdateControlStates()
        {
            SetSelected(lakeButton, sampleResource == "ruta_lago_01");
            SetSelected(forestButton, sampleResource == "ruta_bosque_01");
            SetSelected(wfcButton, algorithm == AlgorithmMode.Wfc);
            SetSelected(markovButton, algorithm == AlgorithmMode.Markov);
            SetSelected(leftContextButton, context == MarkovContextDirection.LeftNeighbor);
            SetSelected(topContextButton, context == MarkovContextDirection.TopNeighbor);
            SetSelected(combinedContextButton, context == MarkovContextDirection.CombinedLeftAndTop);
            SetSelected(pathButton, selectedTile == TileType.Path);
            SetSelected(grassButton, selectedTile == TileType.TallGrass);
            SetSelected(treeButton, selectedTile == TileType.Tree);
            SetSelected(waterButton, selectedTile == TileType.Water);
            SetSelected(paintModeButton, editMode == EditMode.Paint);
            SetSelected(protectModeButton, editMode == EditMode.Protect);
            SetSelected(regionModeButton, editMode == EditMode.Region);

            if (autoProtectButton != null)
                SetButtonColor(autoProtectButton, autoProtectPainted ? Hex("D6EBD8") : Hex("E8ECE5"));
            if (candidateCountText != null)
                candidateCountText.text = candidateCount.ToString();
        }

        private void SetSelected(Button button, bool selected)
        {
            if (button == null) return;
            ColorBlock colors = button.colors;
            Color baseColor = button.GetComponent<Image>().color;
            Color stateColor = selected ? Color.Lerp(baseColor, Gold, 0.18f) : baseColor;
            colors.normalColor = stateColor;
            colors.highlightedColor = Color.Lerp(stateColor, Color.white, 0.1f);
            colors.pressedColor = Color.Lerp(stateColor, Ink, 0.12f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.color = ReadableTextColor(stateColor);
        }

        private static void SetButtonColor(Button button, Color color)
        {
            if (button == null) return;
            Image image = button.GetComponent<Image>();
            if (image != null) image.color = color;
            ColorBlock colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.2f);
            colors.pressedColor = Color.Lerp(color, Ink, 0.12f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.color = ReadableTextColor(color);
        }

        private void UpdateRegionLabel()
        {
            if (regionText == null) return;
            if (currentGrid == null || !useRegion)
            {
                regionText.text = "Zona: mapa completo. Para delimitar, marca dos esquinas en el mapa.";
                return;
            }

            if (waitingForRegionEnd)
                regionText.text = $"Primera esquina ({regionStart.x},{regionStart.y}) marcada. Falta la opuesta.";
            else
                regionText.text = $"Zona activa: ({Mathf.Min(regionStart.x, regionEnd.x)},{Mathf.Min(regionStart.y, regionEnd.y)}) a ({Mathf.Max(regionStart.x, regionEnd.x)},{Mathf.Max(regionStart.y, regionEnd.y)}).";
        }

        private void SetStatus(string message)
        {
            status = message;
            if (statusText != null) statusText.text = message;
        }

        private GridRegion CurrentRegion => new GridRegion(
            Mathf.Min(regionStart.x, regionEnd.x),
            Mathf.Min(regionStart.y, regionEnd.y),
            Mathf.Max(regionStart.x, regionEnd.x),
            Mathf.Max(regionStart.y, regionEnd.y));

        private static string TileLabel(TileType type)
        {
            switch (type)
            {
                case TileType.TallGrass: return "Hierba alta";
                case TileType.Tree: return "Árbol";
                case TileType.Water: return "Agua";
                default: return "Camino";
            }
        }

        private static string ContextLabel(MarkovContextDirection value)
        {
            switch (value)
            {
                case MarkovContextDirection.LeftNeighbor: return "vecino izquierdo";
                case MarkovContextDirection.TopNeighbor: return "vecino superior";
                default: return "vecinos izquierdo y superior";
            }
        }

        private static Color TileColor(TileType type)
        {
            switch (type)
            {
                case TileType.TallGrass: return Hex("64AE53");
                case TileType.Tree: return Hex("315C3E");
                case TileType.Water: return Hex("438FC7");
                default: return Hex("D9C89A");
            }
        }

        private static bool HasIsolatedWater(TileGridData grid)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    if (grid.GetTile(x, y) != TileType.Water) continue;
                    bool hasNeighbor =
                        (grid.IsInBounds(x, y - 1) && grid.GetTile(x, y - 1) == TileType.Water) ||
                        (grid.IsInBounds(x + 1, y) && grid.GetTile(x + 1, y) == TileType.Water) ||
                        (grid.IsInBounds(x, y + 1) && grid.GetTile(x, y + 1) == TileType.Water) ||
                        (grid.IsInBounds(x - 1, y) && grid.GetTile(x - 1, y) == TileType.Water);
                    if (!hasNeighbor) return true;
                }
            }
            return false;
        }

        private static RectTransform Rect(Transform parent, string objectName, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 anchoredPosition)
        {
            GameObject child = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
            return rect;
        }

        private static RectTransform TopLeftRect(Transform parent, string objectName, float x, float y, float width, float height)
        {
            return Rect(parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(width, height), new Vector2(x, -y));
        }

        private static Image AddImage(Transform parent, string objectName, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size, Vector2 position, Color color)
        {
            RectTransform rect = Rect(parent, objectName, anchorMin, anchorMax, pivot, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI AddText(Transform parent, string objectName, string value, Vector2 topLeftPosition, Vector2 size, float fontSize, Color color, FontStyles style, TextAlignmentOptions alignment)
        {
            RectTransform rect = Rect(parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), size, topLeftPosition);
            rect.pivot = new Vector2(0f, 1f);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = uiFont;
            text.fontSize = fontSize;
            text.color = color;
            text.fontStyle = style;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        private Button AddButton(Transform parent, string objectName, string label, Vector2 topLeftPosition, Vector2 size, Action onClick, Color color, bool primary = false)
        {
            RectTransform rect = Rect(parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), size, topLeftPosition);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.onClick.AddListener(() => onClick?.Invoke());
            ColorBlock colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.2f);
            colors.pressedColor = Color.Lerp(color, Ink, 0.12f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = Color.Lerp(color, Paper, 0.5f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            Color textColor = ReadableTextColor(color);
            AddText(rect, "Label", label, new Vector2(9f, -3f), new Vector2(size.x - 18f, size.y - 6f), primary ? 17f : 14f, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            selectionButtons.Add(button);
            return button;
        }
    }
}
