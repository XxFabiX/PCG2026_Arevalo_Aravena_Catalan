# Herramienta de Generación Procedural con Iniciativa Mixta (Rutas 2D estilo Pokémon)

Proyecto correspondiente a la **Unidad III: Generación Procedural con Iniciativa Mixta** de la carrera de Ingeniería en Desarrollo de Videojuegos y Realidad Virtual (Universidad de Talca).

---

## 1. Descripción del Proyecto

Esta herramienta está integrada directamente en el editor de Unity (`UnityEditor`) y permite diseñar niveles/rutas 2D estilo RPG clásico (inspirado en las rutas de *Pokémon*) mediante un proceso de **co-creación entre el diseñador y el sistema**:

* El diseñador puede iniciar desde una matriz vacía, cargar un mapa base en formato `.txt` o solicitar una generación completa.
* Puede pintar celdas manualmente, bloquear regiones específicas para proteger su diseño y solicitar variaciones parciales o totales utilizando **Wave Function Collapse (WFC)** o **Cadenas de Markov**.
* El sistema evalúa múltiples alternativas mediante **heurísticas cuantificables**, presenta una comparativa **Antes vs. Después** y permite al usuario **aceptar o rechazar** la propuesta sin sobrescribir jamás sus decisiones protegidas.

### Integrantes del Equipo
* **Fabián Arévalo**
* **Rafael Aravena**
* **Jonathan Catalán**

### Enlaces del Proyecto
* **Repositorio GitHub:** [https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan](https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan)
* **Página en itch.io:** [https://rafagamc.itch.io/inciativa-mixta](https://rafagamc.itch.io/inciativa-mixta)

---

## 2. Dominio y Representación del Contenido

### Dominio Elegido
**Rutas exteriores 2D (estilo Pokémon):** escenarios acotados donde el jugador transita por caminos seguros, atraviesa zonas de hierba alta (encuentros) y rodea obstáculos naturales como árboles y cuerpos de agua.

### Representación Compartida (`TileGridData`)
Ambos algoritmos (WFC y Cadenas de Markov), el editor interactivo y el renderizador de escena operan sobre una única estructura de datos (`TileGridData`): una matriz bidimensional de celdas de tamaño configurable (5 \times 5 hasta 30 \times 30) acompañada de una máscara booleana de protección (`protectedMask`) que registra qué celdas han sido fijadas por el diseñador.

Cada celda almacena uno de los **4 tipos de elementos (`TileType`)**, codificados mediante caracteres ASCII en archivos de texto plano (`.txt`) para facilitar la creación y carga de ejemplos de entrenamiento sin tocar el código fuente:

| Carácter | Enum (`TileType`) | Significado en el Juego | Transitabilidad (`isWalkable`) |
| :---: | :--- | :--- | :---: |
| **`C`** | `Path` | Camino libre / suelo transitable principal | Sí |
| **`H`** | `TallGrass` | Hierba alta (zona transitable de encuentros) | Sí |
| **`A`** | `Tree` | Árbol / bosque denso (obstáculo sólido) | No |
| **`W`** | `Water` | Agua / lagunas (obstáculo infranqueable) | No |

### Justificación de la Representación
* **Compatibilidad directa con ambas técnicas:** Una grilla discreta de tiles permite extraer tanto restricciones de adyacencia cardinal (Norte, Sur, Este, Oeste) para WFC como probabilidades de transición espacial para Cadenas de Markov.
* **Desacoplamiento visual (`TilePaletteSO`):** Mediante un `ScriptableObject` (`TilePaletteSO`), cada `TileType` se asocia a un *Prefab*, un *Sprite* de respaldo, un color en el editor y su propiedad de transitabilidad. Esto permite reemplazar la apariencia visual o el tamaño de celda (`tileSize`) sin modificar ningún script.
* **Representación alternativa:** Como alternativa se pudo haber utilizado un **grafo de zonas/nodos** (donde cada nodo represente un claro, bosque o bifurcación conectado por aristas de camino), lo cual habría facilitado garantizar rutas topológicas desde el inicio, aunque con menor granularidad para la edición celda a celda que ofrece una matriz de tiles.

---

## 3. Técnicas de Generación Implementadas

Ambas técnicas se entrenan a partir de matrices `.txt` externas o `TextAsset` cargados desde el editor (`MatrixTxtSerializer`), sin necesidad de recompilar código.

### 3.1. Wave Function Collapse (`WfcGenerator`)
* **Aprendizaje de restricciones:** Recorre las matrices de entrenamiento y registra, para cada `TileType`, qué vecinos son válidos en las 4 direcciones cardinales (`Norte`, `Este`, `Sur`, `Oeste`), además de contabilizar la frecuencia global de aparición de cada tile (con suavizado mínimo de peso `1`).
* **Observación y Propagación:**
  1. Inicializa los dominios de cada celda. Las celdas marcadas como protegidas o fuera de la sub-región seleccionada se fijan con su valor actual antes de iniciar.
  2. Propaga las restricciones iniciales de las celdas fijas hacia sus vecinos mediante una cola de consistencia de arcos (`Propagate`).
  3. Selecciona iterativamente la celda no colapsada con **menor entropía** (menor cantidad de candidatos válidos, con desempate aleatorio) y colapsa su estado ponderado por las frecuencias aprendidas.
* **Manejo de Contradicciones:** Si durante la propagación el dominio de una celda queda vacío (contradicción), el sistema aborta el intento actual, incrementa el contador de conflictos y realiza un **reinicio local hasta un máximo de `25` reintentos**. Si una celda protegida impide matemáticamente cualquier solución válida tras agotar los reintentos, **el sistema informa el conflicto en la barra de estado y conserva intacto el mapa del diseñador** sin sobrescribirlo.
* **Post-procesamiento:** Elimina tiles de agua aislados (`RemoveIsolatedWaterTiles`) dentro de las zonas editables, convirtiéndolos en camino (`C`) para evitar charcos de 1 \times 1 poco naturales.

### 3.2. Cadenas de Markov (`MarkovChainGenerator`)
* **Aprendizaje de transiciones:** Extrae matrices de conteo de transición direccional desde los ejemplos de entrenamiento con **suavizado de Laplace** (1) para evitar probabilidades nulas:
  * Transición horizontal: (x-1, y) \rightarrow (x, y) (`leftTransitions`).
  * Transición vertical: (x, y-1) \rightarrow (x, y) (`topTransitions`).
  * Distribución marginal global (`globalCounts`).
* **Orden de generación y contexto:** Recorre la grilla en orden *scanline* (fila por fila, de izquierda a derecha), omitiendo cualquier celda protegida o fuera de la sub-región activa. El usuario puede elegir entre tres modos de contexto:
  * `LeftNeighbor`: depende únicamente del vecino izquierdo.
  * `TopNeighbor`: depende únicamente del vecino superior.
  * `CombinedLeftAndTop` *(por defecto)*: combina equitativamente (50% y 50%) las distribuciones condicionadas al vecino izquierdo y al superior.
* **Tratamiento de bordes del mapa:**
  * En la esquina superior izquierda (0, 0) (sin vecino superior ni izquierdo), muestrea desde la distribución marginal global.
  * En el borde superior y = 0, solo vecino izquierdo) o borde izquierdo (x = 0, solo vecino superior), pondera 75% el vecino disponible y 25% la distribución global.

---

## 4. Iniciativa Mixta y Flujo de Co-Creación

La ventana personalizada `Window > Pokemon PCG > Mixed-Initiative Generator` (`PokemonPCGWindow`) centraliza el ciclo iterativo de diseño:

1. **Edición Manual y Bloqueo:** El diseñador puede hacer clic directamente sobre la grilla interactiva para pintar tiles (`PaintTile`), bloquear/desbloquear celdas individuales (`ToggleProtectCell`, marcadas con `*` y tinte rojizo) o delimitar una sub-región rectangular (`SetRegionStart` / `SetRegionEnd`, resaltada en cian). Al pintar manualmente, las celdas pueden protegerse automáticamente (`autoProtectPaintedCells`).
2. **Regeneración Parcial Persistente:** Al activar *"Regenerar solo Sub-Región"* o proteger celdas, tanto WFC como Markov respetan estrictamente las celdas bloqueadas y el entorno exterior, generando variaciones coherentes alrededor de las decisiones del usuario.
3. **Sistema de Propuestas (Aceptar / Rechazar):** Cada ejecución genera una vista previa (`proposedGrid`) renderizada en la escena (`SceneMapRenderer`) junto con la comparativa de métricas. El diseñador decide explícitamente si **Acepta** la propuesta para consolidarla o la **Rechaza** para volver exactamente al estado previo.

---

## 5. Heurísticas y Optimización del Contenido (`PokemonRouteEvaluator`)

Para guiar la co-creación, el sistema implementa tres heurísticas cuantificables normalizadas en el rango `[0, 1]`:

1. **Conectividad Transitables (`connectivityScore` — Peso: 50%):**
   * **Qué mide:** Utiliza una búsqueda en anchura (**BFS en 4 direcciones**) para encontrar el componente conexo más grande de celdas transitables (`Path` y `TallGrass`) y calcula su proporción respecto al total de celdas transitables del mapa.
   * **Por qué es relevante:** En una ruta estilo Pokémon, es crítico evitar que árboles o lagos dividan el nivel en islas inaccesibles para el jugador. Una puntuación de `1.00` garantiza que todo el terreno caminable está conectado.
2. **Balance de Hierba Alta (`grassBalanceScore` — Peso: 30%):**
   * **Qué mide:** Evalúa qué tan cerca está la proporción actual de hierba alta (`TallGrass`) respecto a un objetivo de diseño (`targetGrassRatio = 30%`, con una tolerancia aceptable de `±15%`).
   * **Por qué es relevante:** Demasiada hierba alta vuelve frustrante el avance del jugador por exceso de encuentros aleatorios; muy poca elimina la mecánica principal de exploración y captura de la ruta.
3. **Cohesión Espacial (`cohesionScore` — Peso: 20%):**
   * **Qué mide:** Calcula la fracción de celdas de la grilla que cuentan con al menos un vecino ortogonal (Norte, Sur, Este u Oeste) del mismo `TileType`.
   * **Por qué es relevante:** Penaliza mapas con ruido visual o tiles sueltos dispersos, favoreciendo la formación de parches naturales de hierba, claros de camino y agrupaciones coherentes de árboles o agua.

### Fórmula de Puntuación Combinada y Optimización

> `Score_total = (0.5 * Conectividad) + (0.3 * BalanceHierba) + (0.2 * Cohesión)`

* **Proceso de optimización:** Al solicitar una generación o refinamiento, el sistema genera **N** candidatos (`candidateCountForOptimization`, configurable de `1` a `15`), evalúa cada uno con `PokemonRouteEvaluator`, selecciona automáticamente el candidato con mayor `Score_total` y muestra en el panel **Antes vs. Después** el desglose de las tres heurísticas y el diferencial (`Δ`) obtenido antes de que el diseñador apruebe el cambio.

---

## 6. Requisitos, Instalación y Uso

### Requisitos Técnicos
* **Motor:** Unity `2022.3 LTS` o superior *(ajustar según versión exacta utilizada en el proyecto)*.
* **Dependencias:** Únicamente paquetes nativos de Unity (`UnityEngine`, `UnityEditor`). No requiere paquetes externos.

### Instalación y Apertura
1. Clonar el repositorio:
   ```bash
   git clone [https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan.git](https://github.com/XxFabiX/PCG2026_Arevalo_Aravena_Catalan.git)
