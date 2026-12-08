import fs from 'node:fs/promises';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { Presentation, PresentationFile } from 'file:///C:/Program%20Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1201-1055-0_26.1201.1055.0_x64__3k8sg7r9htsxt/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
function makeSpeakerNotesParagraphs({ cues = [], sources = [] }) {
  return [...cues.map((s) => `• ${s}`), ...(sources.length ? ['Fuentes: ' + sources.join(' | ')] : [])].join('\n\n');
}

const workspaceDir = 'C:/Users/Rafa/Desktop/PCG2026_Arevalo_Aravena_Catalan';
const projectDir = path.join(workspaceDir, 'PCG_2026_Catalan_Aravena_Arevalo');
const buildDir = path.join(workspaceDir, '.presentation-work');
const outputDir = path.join(workspaceDir, 'output', 'presentations');
const draftPath = path.join(buildDir, 'presentacion_pcg_draft.pptx');
const finalPath = path.join(outputDir, 'Presentacion_PCG_Unidad_III.pptx');
const screenshotPath = 'C:/Users/Rafa/AppData/Local/Temp/codex-clipboard-6df2b0ea-6828-4b40-b2d1-c10b240003d4.png';
const runtimePython = 'C:/Program Files/WindowsApps/OpenAI.CodexPrimaryRuntime.v26-1201-1055-0_26.1201.1055.0_x64__3k8sg7r9htsxt/dependencies/python/python.exe';

const C = {
  ink: '#173B34',
  forest: '#245747',
  green: '#56A873',
  mint: '#DCEFE2',
  aqua: '#53A9D0',
  water: '#3C8DCF',
  paleBlue: '#D9ECF6',
  grass: '#83C878',
  path: '#D9C89A',
  tree: '#315C3E',
  gold: '#EDBB4A',
  clay: '#D9785B',
  paper: '#F6F7F2',
  white: '#FFFFFF',
  muted: '#60756D',
  line: '#D5DED5',
  light: '#EAF0E8',
  red: '#BD5545',
};
const FONT = 'Arial';
const W = 1280, H = 720;
const presentation = Presentation.create({ slideSize: { width: W, height: H } });

function shape(slide, geometry, x, y, w, h, fill = 'none', name) {
  return slide.shapes.add({
    geometry,
    ...(name ? { name } : {}),
    position: { left: x, top: y, width: w, height: h },
    fill,
    line: { style: 'solid', fill: 'none', width: 0 },
  });
}

function rect(slide, x, y, w, h, fill, radius = 0, name) {
  const s = shape(slide, radius ? 'roundRect' : 'rect', x, y, w, h, fill, name);
  if (radius) s.borderRadius = radius;
  return s;
}

function text(slide, x, y, w, h, value, opts = {}) {
  const s = shape(slide, 'textbox', x, y, w, h, 'none', opts.name);
  s.text = value;
  s.text.style = {
    typeface: FONT,
    fontSize: opts.size ?? '18pt',
    color: opts.color ?? C.ink,
    bold: opts.bold ?? false,
    italic: opts.italic ?? false,
    alignment: opts.align ?? 'left',
    verticalAlignment: opts.valign ?? 'top',
    autoFit: opts.autoFit ?? 'shrinkText',
    wrap: 'square',
    insets: 0,
  };
  return s;
}

function line(slide, x, y, w, color = C.line, thickness = 2) {
  return shape(slide, 'rect', x, y, w, thickness, color);
}

function addHeader(slide, title, subtitle, section = 'PROYECTO PCG') {
  text(slide, 64, 34, 420, 24, section, { size: '11pt', color: C.green, bold: true });
  text(slide, 64, 66, 1150, 54, title, { name: 'Title', size: '32pt', bold: true, color: C.ink });
  text(slide, 64, 126, 1120, 48, subtitle, { name: 'Subtitle', size: '17pt', color: C.muted });
}

function addFooter(slide, page) {
  text(slide, 64, 683, 460, 18, 'PCG · UNIDAD III · UNITY 6000.5.9f1', { size: '9pt', color: C.muted });
  text(slide, 1185, 680, 40, 20, String(page).padStart(2, '0'), { size: '10pt', color: C.muted, align: 'right' });
}

function bodySlide(title, subtitle, section) {
  const slide = presentation.slides.add();
  slide.background.fill = C.paper;
  addHeader(slide, title, subtitle, section);
  return slide;
}

function note(slide, cues, sources) {
  slide.speakerNotes.text = makeSpeakerNotesParagraphs({ cues, sources });
}

function tile(slide, x, y, size, type, gap = 3) {
  const color = ({ C: C.path, H: C.grass, A: C.tree, W: C.water })[type] ?? C.light;
  const r = rect(slide, x, y, size, size, color, 4);
  if (type === 'A') {
    rect(slide, x + size * 0.3, y + size * 0.38, size * 0.4, size * 0.4, '#213F2E', 3);
    rect(slide, x + size * 0.4, y + size * 0.52, size * 0.2, size * 0.18, '#6E5840', 2);
  } else if (type === 'H') {
    rect(slide, x + size * 0.22, y + size * 0.22, size * 0.12, size * 0.12, '#A8E088', 2);
    rect(slide, x + size * 0.65, y + size * 0.62, size * 0.12, size * 0.12, '#A8E088', 2);
  } else if (type === 'W') {
    line(slide, x + size * 0.18, y + size * 0.28, size * 0.56, '#8CC5EA', Math.max(1, size * 0.05));
    line(slide, x + size * 0.3, y + size * 0.66, size * 0.54, '#8CC5EA', Math.max(1, size * 0.05));
  }
  return r;
}

function badge(slide, x, y, w, label, fill, ink = C.ink) {
  rect(slide, x, y, w, 30, fill, 15);
  text(slide, x + 10, y + 6, w - 20, 18, label, { size: '10pt', color: ink, bold: true, align: 'center' });
}

// 1. Cover
{
  const slide = presentation.slides.add();
  slide.background.fill = C.ink;
  rect(slide, 0, 0, 730, H, C.ink);
  slide.images.add({
    path: screenshotPath,
    alt: 'Mapa de prueba del proyecto con terreno, árboles y celdas de agua',
    fit: 'cover',
    position: { left: 730, top: 0, width: 550, height: H },
  });
  rect(slide, 694, 0, 36, H, C.ink);
  text(slide, 72, 78, 560, 30, 'PROYECTO DE UNIDAD III', { size: '13pt', color: '#A8D6B4', bold: true });
  text(slide, 72, 176, 575, 185, 'Generación\nprocedural de mapas', { size: '42pt', color: C.white, bold: true });
  text(slide, 74, 384, 555, 100, 'Herramienta de iniciativa mixta con WFC y cadenas de Markov', { size: '22pt', color: '#DDECE1' });
  line(slide, 74, 515, 460, '#4D8B6C', 3);
  text(slide, 74, 548, 550, 32, 'Equipo: Catalan, Aravena y Arevalo', { size: '16pt', color: C.white, bold: true });
  text(slide, 74, 600, 550, 24, 'Defensa del proyecto · Diciembre 2026', { size: '12pt', color: '#C6D8CC' });
  note(slide, ['Abrir con el objetivo: el diseñador trabaja sobre el mismo mapa que los generadores y conserva las decisiones que quiere fijar. La imagen corresponde a una captura de prueba del proyecto.'], ['Captura de mapa compartida en el chat por el usuario.', 'Enunciado Proyecto de Unidad III, secciones 1 a 3.']);
}

// 2. Opening thesis
{
  const slide = bodySlide('El diseñador participa en cada refinamiento', 'La herramienta propone cambios sobre un mapa editable y deja la decisión final en manos del usuario', 'OBJETIVO');
  const steps = [
    { x: 74, title: 'Diseñador', sub: 'Edita y fija celdas', fill: C.mint, mark: '01' },
    { x: 366, title: 'Generador', sub: 'Crea alternativas', fill: C.paleBlue, mark: '02' },
    { x: 658, title: 'Heurísticas', sub: 'Comparan los mapas', fill: '#F8EBC8', mark: '03' },
    { x: 950, title: 'Decisión', sub: 'Aceptar o rechazar', fill: '#F3DED5', mark: '04' },
  ];
  for (const st of steps) {
    rect(slide, st.x, 254, 244, 188, C.white, 18);
    badge(slide, st.x + 20, 274, 54, st.mark, st.fill);
    text(slide, st.x + 20, 326, 204, 38, st.title, { size: '21pt', bold: true });
    text(slide, st.x + 20, 376, 204, 44, st.sub, { size: '15pt', color: C.muted });
  }
  for (const x of [326, 618, 910]) {
    rect(slide, x, 338, 24, 4, C.green, 2);
    rect(slide, x + 17, 331, 12, 18, C.green, 5);
  }
  rect(slide, 74, 490, 1132, 106, C.ink, 16);
  text(slide, 102, 514, 1080, 58, 'Una sola grilla conecta edición manual, WFC, Markov y evaluación', { size: '23pt', color: C.white, bold: true, align: 'center', valign: 'middle' });
  addFooter(slide, 2);
  note(slide, ['Relacionar el flujo con iniciativa mixta: el sistema recomienda, el diseñador conserva el control y el contenido sigue siendo el mismo mapa.'], ['Enunciado Proyecto de Unidad III, secciones 1 y 3.', 'PokemonPCGWindow.cs.']);
}

// 3. Shared representation and training samples
{
  const slide = bodySlide('Una matriz compartida conecta los dos algoritmos', 'Cada celda representa un elemento del mapa y conserva el mismo significado en generación y edición', 'REPRESENTACIÓN');
  const legend = [
    ['C', 'Camino', C.path, 'Transitable'],
    ['H', 'Hierba alta', C.grass, 'Transitable'],
    ['A', 'Árbol', C.tree, 'Obstáculo'],
    ['W', 'Agua', C.water, 'Obstáculo'],
  ];
  legend.forEach((it, i) => {
    const y = 212 + i * 86;
    tile(slide, 78, y, 54, it[0]);
    text(slide, 154, y + 1, 230, 28, `${it[0]}  ${it[1]}`, { size: '17pt', bold: true });
    text(slide, 154, y + 34, 250, 24, it[3], { size: '12pt', color: C.muted });
  });
  text(slide, 490, 198, 650, 26, 'EJEMPLO DE ENTRENAMIENTO · RUTA LAGO', { size: '11pt', color: C.green, bold: true });
  const matrixPath = path.join(projectDir, 'Assets', 'Scripts', 'Proyecto3', 'TrainingMatrices', 'ruta_lago_01.txt');
  const rows = (await fs.readFile(matrixPath, 'utf8')).trim().split(/\r?\n/).map(r => r.trim());
  const cell = 23, gap = 2, gx = 815, gy = 238;
  rows.forEach((row, yi) => [...row].forEach((ch, xi) => tile(slide, gx + xi * (cell + gap), gy + yi * (cell + gap), cell, ch)));
  rect(slide, 488, 238, 290, 443, C.white, 14);
  text(slide, 514, 270, 242, 42, 'La grilla es el contrato común', { size: '17pt', bold: true });
  text(slide, 514, 326, 235, 158, 'WFC aprende qué tiles pueden tocarse.\n\nMarkov aprende qué tile suele aparecer después del contexto.', { size: '14pt', color: C.muted });
  badge(slide, 514, 526, 224, '2 matrices de entrenamiento', C.mint);
  text(slide, 514, 575, 242, 56, 'Rutas de bosque y lago incluidas en el proyecto', { size: '12pt', color: C.muted });
  text(slide, 815, 674, 250, 18, `${rows[0]?.length ?? 0} columnas · ${rows.length} filas`, { size: '9pt', color: C.muted, align: 'center' });
  addFooter(slide, 3);
  note(slide, ['Nombrar el significado de C, H, A y W. Explicar que ambas técnicas reciben TileGridData y que las matrices se pueden seleccionar desde la ventana del editor.'], ['TileType.cs y TilePaletteSO.cs.', 'TrainingMatrices/ruta_bosque_01.txt y ruta_lago_01.txt.', 'Enunciado Proyecto de Unidad III, sección 2.']);
}

// 4. WFC
{
  const slide = bodySlide('WFC aprende vecindades y propaga restricciones', 'La selección de una celda reduce los candidatos de sus vecinos hasta completar la grilla o detectar una contradicción', 'ALGORITMO 1 · WFC');
  const cards = [
    ['1', 'Aprender', 'Registra vecinos válidos en norte, este, sur y oeste a partir de los ejemplos.', C.mint],
    ['2', 'Observar', 'Elige una celda no resuelta con el menor número de candidatos.', C.paleBlue],
    ['3', 'Colapsar', 'Selecciona un tile, ponderado por la frecuencia observada.', '#F8EBC8'],
    ['4', 'Propagar', 'Filtra los dominios vecinos y repite hasta terminar o hallar un conflicto.', '#F3DED5'],
  ];
  cards.forEach((c, i) => {
    const x = 70 + i * 294;
    rect(slide, x, 230, 264, 274, C.white, 16);
    badge(slide, x + 22, 252, 42, c[0], c[3]);
    text(slide, x + 22, 314, 220, 36, c[1], { size: '20pt', bold: true });
    text(slide, x + 22, 364, 220, 106, c[2], { size: '14pt', color: C.muted });
  });
  rect(slide, 70, 548, 1138, 82, C.ink, 14);
  text(slide, 95, 568, 1080, 42, 'Si hay contradicción, reintenta hasta 25 veces; si no converge, informa y conserva el mapa base', { size: '16pt', color: C.white, bold: true, align: 'center', valign: 'middle' });
  addFooter(slide, 4);
  note(slide, ['Aclarar que este WFC usa restricciones de adyacencia por tile y dirección. Describe cómo se detecta el conflicto y qué ocurre tras los reintentos.'], ['WfcGenerator.cs.', 'Enunciado Proyecto de Unidad III, sección 3.']);
}

// 5. Markov
{
  const slide = bodySlide('Markov elige tiles según el contexto inmediato', 'El generador recorre la matriz por filas y usa las transiciones aprendidas en los ejemplos', 'ALGORITMO 2 · MARKOV');
  text(slide, 76, 205, 420, 28, 'RECORRIDO DE GENERACIÓN', { size: '11pt', color: C.green, bold: true });
  const rowY = 276, rowX = 84, box = 70;
  ['A', 'C', 'H', '?', '·', '·'].forEach((v, i) => {
    tile(slide, rowX + i * 88, rowY, box, v === '?' ? 'C' : v);
    if (v === '?') {
      rect(slide, rowX + i * 88, rowY, box, box, '#E9F5EB', 10);
      text(slide, rowX + i * 88, rowY + 12, box, 48, '?', { size: '27pt', color: C.green, bold: true, align: 'center', valign: 'middle' });
    }
  });
  text(slide, 86, 362, 540, 34, 'Izquierda  →  derecha, fila por fila', { size: '14pt', color: C.muted });
  rect(slide, 84, 432, 88, 68, C.white, 12);
  text(slide, 94, 450, 68, 30, '↑', { size: '27pt', color: C.aqua, bold: true, align: 'center' });
  rect(slide, 186, 432, 88, 68, C.white, 12);
  text(slide, 196, 450, 68, 30, '←', { size: '27pt', color: C.green, bold: true, align: 'center' });
  text(slide, 86, 522, 320, 42, 'Contexto superior e izquierdo', { size: '13pt', color: C.muted });
  rect(slide, 682, 214, 520, 370, C.ink, 18);
  text(slide, 720, 248, 435, 38, 'Contexto seleccionable', { size: '22pt', color: C.white, bold: true });
  const modes = [['Vecino izquierdo', C.mint], ['Vecino superior', C.paleBlue], ['Combinado', '#F8EBC8']];
  modes.forEach((m, i) => {
    const y = 328 + i * 74;
    badge(slide, 720, y, 246, m[0], m[1]);
  });
  text(slide, 720, 548, 430, 44, 'En los bordes usa la distribución global aprendida', { size: '13pt', color: '#D7E7DC' });
  addFooter(slide, 5);
  note(slide, ['Mostrar el orden de generación. El contexto combinado promedia las distribuciones de transiciones izquierda y superior. En el borde sin contexto local, el código usa conteos globales.'], ['MarkovChainGenerator.cs.', 'Enunciado Proyecto de Unidad III, sección 3.']);
}

// 6. Mixed initiative editor workflow
{
  const slide = bodySlide('El mismo editor reúne creación, edición y revisión', 'Los cambios manuales y las regiones protegidas acompañan el mapa entre propuestas', 'INICIATIVA MIXTA');
  const stages = [
    ['Configurar', 'Elegir paleta y matriz'],
    ['Editar', 'Pintar tiles y fijarlos'],
    ['Delimitar', 'Proteger o regenerar región'],
    ['Proponer', 'Elegir WFC o Markov'],
    ['Revisar', 'Comparar y decidir'],
  ];
  stages.forEach((s, i) => {
    const x = 68 + i * 235;
    rect(slide, x, 236, 206, 204, C.white, 16);
    text(slide, x + 20, 260, 168, 30, `0${i + 1}`, { size: '12pt', color: C.green, bold: true });
    text(slide, x + 20, 308, 168, 36, s[0], { size: '18pt', bold: true });
    text(slide, x + 20, 361, 166, 56, s[1], { size: '13pt', color: C.muted });
    if (i < stages.length - 1) rect(slide, x + 210, 336, 22, 3, C.green, 2);
  });
  rect(slide, 68, 490, 1143, 118, C.mint, 16);
  text(slide, 96, 513, 320, 28, 'DECISIÓN DEL DISEÑADOR', { size: '11pt', color: C.forest, bold: true });
  text(slide, 96, 548, 1070, 42, 'Aceptar la propuesta actualiza el mapa; rechazarla devuelve la vista al estado anterior', { size: '18pt', color: C.ink, bold: true });
  addFooter(slide, 6);
  note(slide, ['Señalar que la pintura manual protege automáticamente las celdas por defecto. Las propuestas se revisan antes de aceptarse y el mapa elegido sirve como base de la siguiente ronda.'], ['PokemonPCGWindow.cs y TileGridData.cs.', 'Enunciado Proyecto de Unidad III, sección “Edición e Iniciativa Mixta”.']);
}

// 7. Heuristics
{
  const slide = bodySlide('Dos métricas guían la selección de propuestas', 'El editor puntúa alternativas y muestra los valores antes y después para que el diseñador elija', 'HEURÍSTICAS');
  rect(slide, 72, 213, 520, 252, C.white, 16);
  badge(slide, 98, 238, 202, 'CONECTIVIDAD', C.mint);
  text(slide, 98, 296, 450, 68, 'Tamaño del mayor componente transitable ÷ total de celdas transitables', { size: '18pt', bold: true });
  text(slide, 98, 386, 446, 46, 'Mide qué proporción de las zonas caminables está conectada', { size: '13pt', color: C.muted });
  rect(slide, 620, 213, 588, 252, C.white, 16);
  badge(slide, 646, 238, 242, 'BALANCE DE HIERBA', '#E4F2D9');
  text(slide, 646, 296, 524, 68, 'Objetivo: 30% de hierba alta\nTolerancia: 15 puntos porcentuales', { size: '18pt', bold: true });
  text(slide, 646, 386, 510, 46, 'La puntuación baja al alejarse del objetivo', { size: '13pt', color: C.muted });
  rect(slide, 72, 500, 1136, 116, C.ink, 16);
  text(slide, 102, 522, 1060, 30, 'PUNTAJE COMBINADO', { size: '11pt', color: '#A8D6B4', bold: true });
  text(slide, 102, 557, 1060, 42, '0,60 × conectividad  +  0,40 × balance de hierba', { size: '22pt', color: C.white, bold: true, align: 'center' });
  text(slide, 72, 636, 1136, 24, 'Se generan varias alternativas (1–15, valor inicial 5) y se recomienda la de mayor puntuación', { size: '12pt', color: C.muted, align: 'center' });
  addFooter(slide, 7);
  note(slide, ['Explicar que la heurística afecta la selección: el editor evalúa varias alternativas y conserva la de mayor puntaje para que el diseñador la revise. No significa que toda propuesta supere al mapa actual.'], ['OrchardRouteHeuristics.cs y PokemonPCGWindow.cs.', 'Enunciado Proyecto de Unidad III, sección “Heurísticas y optimización”.']);
}

// 8. Water island correction
{
  const slide = bodySlide('El agua debe formar un lago, no una celda suelta', 'Se añadió una regla posterior a WFC y Markov para quitar agua sin vecino ortogonal', 'AJUSTE DE CONTINUIDAD');
  text(slide, 84, 213, 350, 24, 'ANTES · AGUA AISLADA', { size: '11pt', color: C.red, bold: true });
  const gx = 112, gy = 264, s = 68;
  for (let yy = 0; yy < 3; yy++) for (let xx = 0; xx < 3; xx++) tile(slide, gx + xx * 76, gy + yy * 76, s, xx === 1 && yy === 1 ? 'W' : 'H');
  text(slide, 84, 513, 300, 46, 'W sin agua al norte, sur, este u oeste', { size: '13pt', color: C.muted });
  rect(slide, 390, 348, 128, 4, C.green, 2);
  text(slide, 414, 315, 80, 38, '→', { size: '30pt', color: C.green, bold: true, align: 'center' });
  text(slide, 590, 213, 360, 24, 'DESPUÉS · CAMINO EN ESA CELDA', { size: '11pt', color: C.forest, bold: true });
  for (let yy = 0; yy < 3; yy++) for (let xx = 0; xx < 3; xx++) tile(slide, 610 + xx * 76, gy + yy * 76, s, xx === 1 && yy === 1 ? 'C' : 'H');
  text(slide, 590, 513, 420, 46, 'Las celdas protegidas y fuera de la región se conservan', { size: '13pt', color: C.muted });
  rect(slide, 1000, 258, 204, 260, '#F8EBC8', 16);
  text(slide, 1023, 284, 160, 32, 'Validación', { size: '18pt', bold: true });
  text(slide, 1023, 337, 160, 120, 'La regla está en el código. Falta comprobar en Unity el resultado al generar mapas.', { size: '14pt', color: C.ink });
  badge(slide, 1022, 471, 164, 'PRUEBA PENDIENTE', '#F3DED5', C.red);
  addFooter(slide, 8);
  note(slide, ['La corrección elimina solo componentes de agua de una celda y convierte esas celdas editables a camino. Un grupo de dos o más celdas contiguas permanece. La regla no garantiza un tamaño mínimo de lago, y el resultado todavía debe validarse en Unity.'], ['TileGridData.cs, RemoveIsolatedWaterTiles.', 'WfcGenerator.cs y MarkovChainGenerator.cs.', 'Captura de mapa proporcionada por el usuario en el chat, que motivó el ajuste.']);
}

// 9. Comparison
{
  const slide = bodySlide('WFC y Markov varían el mismo mapa de formas distintas', 'Comparten tiles, editor, regiones y evaluación heurística', 'COMPARACIÓN');
  rect(slide, 72, 210, 542, 384, C.white, 18);
  badge(slide, 98, 236, 128, 'WFC', C.mint);
  text(slide, 98, 292, 468, 40, 'Reglas de compatibilidad', { size: '21pt', bold: true });
  text(slide, 98, 350, 462, 172, 'Aprende vecinos permitidos por dirección.\n\nPropaga restricciones después de cada selección.\n\nSi entra en contradicción, reintenta o informa el fallo.', { size: '15pt', color: C.muted });
  rect(slide, 666, 210, 542, 384, C.white, 18);
  badge(slide, 692, 236, 160, 'MARKOV', C.paleBlue);
  text(slide, 692, 292, 468, 40, 'Probabilidades locales', { size: '21pt', bold: true });
  text(slide, 692, 350, 462, 172, 'Aprende frecuencias de transición.\n\nGenera en orden por filas con contexto izquierdo, superior o combinado.\n\nEn los bordes usa la distribución global.', { size: '15pt', color: C.muted });
  rect(slide, 72, 618, 1136, 38, C.ink, 12);
  text(slide, 95, 627, 1090, 20, 'La comparación justa se hace sobre la misma matriz inicial y con las mismas celdas protegidas', { size: '12pt', color: C.white, bold: true, align: 'center' });
  addFooter(slide, 9);
  note(slide, ['No afirmar que un método es mejor. Mostrar la diferencia de mecanismo y comparar resultados observados durante la defensa, usando el mismo mapa de partida.'], ['WfcGenerator.cs y MarkovChainGenerator.cs.', 'Enunciado Proyecto de Unidad III, secciones 3 y 4.']);
}

// 10. Live demonstration script
{
  const slide = bodySlide('Demostración: dos ciclos sobre el mismo mapa', 'La secuencia deja visible la edición manual, la regeneración parcial y el papel de las heurísticas', 'GUION DE DEMOSTRACIÓN');
  rect(slide, 72, 210, 542, 380, C.white, 18);
  badge(slide, 98, 236, 168, 'CICLO 1 · WFC', C.mint);
  text(slide, 98, 290, 468, 240, '1. Pinta una celda y déjala protegida\n\n2. Selecciona una subregión\n\n3. Genera varias propuestas con WFC\n\n4. Compara los puntajes y acepta una', { size: '15pt', color: C.ink });
  rect(slide, 666, 210, 542, 380, C.white, 18);
  badge(slide, 692, 236, 198, 'CICLO 2 · MARKOV', C.paleBlue);
  text(slide, 692, 290, 468, 240, '1. Continúa desde el mapa aceptado\n\n2. Elige contexto Markov\n\n3. Regenera otra subregión\n\n4. Compara, decide y verifica que lo protegido no cambió', { size: '15pt', color: C.ink });
  rect(slide, 72, 616, 1136, 42, '#F8EBC8', 12);
  text(slide, 94, 627, 1090, 20, 'En ambos ciclos: mostrar valores antes/después y revisar que no aparezca agua aislada', { size: '12pt', bold: true, color: C.ink, align: 'center' });
  addFooter(slide, 10);
  note(slide, ['Este guion cubre la demostración solicitada por la pauta. Antes de exponer, ejecutar la prueba y capturar los resultados reales para el README.'], ['Enunciado Proyecto de Unidad III, sección “Interfaz y demostración”.']);
}

// 11. Defense questions
{
  const slide = bodySlide('Decisiones que conviene defender', 'Explicar la representación, las reglas y los límites con ejemplos del proyecto', 'PREGUNTAS DE DEFENSA');
  const items = [
    ['¿Por qué una matriz?', 'Ubica cada tile en una grilla 2D y permite consultar vecinos cardinales.'],
    ['¿Cómo se entrenan?', 'WFC registra compatibilidades; Markov cuenta transiciones izquierda y superior.'],
    ['¿Qué alternativa usar?', 'Un grafo: regiones o salas como nodos y caminos o puertas como aristas.'],
    ['¿Qué límite reconocer?', 'El contexto Markov es local; WFC puede no encontrar solución. La regla de agua evita solitarios, no fija el tamaño del lago.'],
  ];
  items.forEach((it, i) => {
    const col = i % 2, row = Math.floor(i / 2);
    const x = 72 + col * 574, y = 212 + row * 202;
    rect(slide, x, y, 538, 170, C.white, 16);
    text(slide, x + 24, y + 22, 490, 32, it[0], { size: '17pt', bold: true });
    text(slide, x + 24, y + 70, 490, 78, it[1], { size: '13pt', color: C.muted });
  });
  addFooter(slide, 11);
  note(slide, ['Invitar a cada integrante a explicar un componente del código. Si preguntan por una representación alternativa, explicar que un grafo modela mejor conectividad entre zonas, aunque pierde detalle tile a tile.'], ['TileGridData.cs, TileType.cs, WfcGenerator.cs y MarkovChainGenerator.cs.', 'Enunciado Proyecto de Unidad III, secciones 2 y 4.']);
}

// 12. Submission checklist
{
  const slide = bodySlide('La entrega reúne código, guía y evidencia', 'La pauta solicita el repositorio público y una página de itch.io enlazados desde Educandus', 'CIERRE');
  rect(slide, 74, 216, 560, 365, C.ink, 18);
  text(slide, 108, 246, 492, 34, 'REPOSITORIO PÚBLICO', { size: '12pt', color: '#A8D6B4', bold: true });
  const link = text(slide, 108, 302, 480, 90, 'github.com/XxFabiX/\nPCG2026_Arevalo_Aravena_Catalan', { size: '19pt', color: C.white, bold: true });
  try { link.text.get('github.com/XxFabiX/\nPCG2026_Arevalo_Aravena_Catalan').link = { uri: 'https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan', isExternal: true }; } catch {}
  text(slide, 108, 422, 478, 108, 'Completar README con instalación, versión de Unity, representación, algoritmos, heurísticas y capturas.', { size: '15pt', color: '#DDECE1' });
  rect(slide, 680, 216, 526, 365, C.white, 18);
  text(slide, 714, 246, 452, 32, 'ANTES DE ENTREGAR EN EDUCANDUS', { size: '12pt', color: C.green, bold: true });
  text(slide, 714, 300, 450, 220, '□ Probar el arreglo de agua en Unity\n\n□ Preparar capturas o video de dos ciclos\n\n□ Publicar la página de itch.io\n\n□ Pegar ambos enlaces en Educandus', { size: '15pt', color: C.ink });
  rect(slide, 74, 610, 1132, 54, C.mint, 14);
  text(slide, 100, 626, 1080, 22, 'Proyecto configurado con Unity 6000.5.9f1', { size: '14pt', color: C.forest, bold: true, align: 'center' });
  addFooter(slide, 12);
  note(slide, ['El repositorio público ya existe. La revisión previa no encontró README ni página de itch.io. Confirmar su estado actual antes de la entrega. La captura final, itch.io y subida del arreglo deben completarse por el equipo.'], ['Repositorio público: https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan.', 'Enunciado Proyecto de Unidad III, secciones 4 y 6.', 'ProjectSettings/ProjectVersion.txt.']);
}

await fs.mkdir(buildDir, { recursive: true });
await fs.mkdir(outputDir, { recursive: true });
const draft = await PresentationFile.exportPptx(presentation);
await draft.save(draftPath);

await fs.copyFile(draftPath, finalPath);
console.log(JSON.stringify({ finalPath, slides: presentation.slides.items.length }, null, 2));
