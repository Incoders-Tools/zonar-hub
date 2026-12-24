# ZhSelectComponent

## Propósito
Control select reutilizable de toda la app (admin y público). Un botón con el look compartido de los controles abre un
listbox propio en un overlay de la CDK: navegación por teclado, búsqueda por tipeo (type-ahead), caja de búsqueda cuando
hay muchas opciones, grupos, estado vacío, check en la opción elegida y animación de apertura/cierre. Reemplaza la
lista nativa del `<select>`, que no se puede estilizar. Compatible con Angular Forms mediante `ControlValueAccessor`.

## API pública

### Inputs
| Input | Tipo | Default | Uso real |
|---|---:|---:|---|
| `label` | `string` | `''` | Texto visible del label (ya traducido). Nombra al combobox y al listbox. |
| `required` | `boolean` | `false` | Muestra marcador `*` y `aria-required`. |
| `options` | `ZhSelectOption[]` | `[]` | Opciones. |
| `placeholder` | `string` | `''` | Texto del control sin valor y primera fila del listbox (valor `''`), que permite volver a "sin valor". |
| `hint` | `string` | `''` | Ayuda bajo el control si no hay error, con `app-field-hint` (en línea si entra en un renglón; si no, botón "i"). |
| `errorMessage` | `string` | `''` | Mensaje de error si `hasError()`. |
| `error` | `boolean` | `false` | Fuerza estado inválido. |
| `disabled` | `boolean` | `false` | Alias de `disabledInput`; se combina con disabled del FormControl. |
| `inputId` | `string` | `''` | Id del botón (el `label[for]` apunta a él); si falta se genera uno estable. |
| `ariaLabel` | `string` | `''` | Nombre accesible cuando no hay `label` visible (p. ej. el código de país del teléfono). |
| `searchThreshold` | `number` | `8` | La caja de búsqueda aparece con más opciones que este número. |
| `searchPlaceholder` | `string` | `''` | Placeholder de la búsqueda; por defecto `controls.select.searchPlaceholder`. |
| `emptyText` | `string` | `''` | Texto de la lista vacía; por defecto `controls.select.empty`. |
| `panelClass` | `string` | `''` | Clases extra del pane del overlay, para re-estilar el popover en un contexto (vive fuera del host). |

Todos los inputs nuevos son opcionales: los consumidores existentes no cambian.

### ControlValueAccessor
| Método | Uso |
|---|---|
| `writeValue(value)` | Sincroniza valor externo; `null/undefined` => `''`. No emite. |
| `registerOnChange(fn)` | Se llama al elegir una opción distinta de la actual. |
| `registerOnTouched(fn)` | Touched al salir del control con el listbox cerrado, o al cerrar el listbox. Abrirlo y pasar el foco a la búsqueda no cuenta como salir. |
| `setDisabledState(isDisabled)` | Deshabilita el botón (y cierra el listbox si estaba abierto). |

### Outputs
No expone outputs propios. El valor se comunica por CVA (`formControlName`, `[formControl]`, `ngModel`).

### Modelo
`ZhSelectOption`: `value`, `label`, `description?` (segunda línea en la fila y texto bajo el control cuando está
elegida), `disabled?`, `group?` (encabezado del grupo), `meta?` (texto corto al final de la fila, también se busca),
`selectedLabel?` (texto más corto en el control cerrado; la lista muestra siempre `label`).

## Comportamiento
- **Control cerrado**: muestra `selectedLabel ?? label` de la opción elegida; sin valor, el `placeholder` atenuado y, si
  tampoco hay placeholder, `controls.select.fallbackPlaceholder` ("Seleccionar"). Nunca muestra una opción que no está
  elegida (el `<select>` nativo mostraba la primera opción aunque el valor fuera `''`).
- **Abrir**: clic, `ArrowDown`/`ArrowUp`/`Enter`/`Espacio`, `Home`/`End`, o tipear una letra. Se resalta la opción
  elegida (o la primera habilitada).
- **Con el listbox abierto**: flechas (saltan las deshabilitadas), `Home`/`End`, `PageUp`/`PageDown` (10 filas),
  `Enter`/`Espacio` eligen, `Alt+ArrowUp` elige, `Escape` cierra sin cambiar y devuelve el foco, `Tab` cierra sin cambiar
  y sigue el orden de tabulación desde el control. Tipear letras mueve a la opción que empieza con ellas; repetir una
  letra recorre las que empiezan con ella.
- **Búsqueda** (más de `searchThreshold` opciones): el foco pasa a la caja; filtra sin distinguir mayúsculas ni acentos
  sobre label, descripción, meta y grupo; `Enter` elige la primera coincidencia resaltada; sin coincidencias muestra
  `controls.select.noResults`. Se limpia al cerrar.
- **Grupos**: las opciones con el mismo `group` se listan juntas bajo su encabezado, en el orden en que aparece cada
  grupo; el orden del teclado es el visual.
- **Cierre**: elegir, `Escape`, `Tab`, clic fuera (el clic sobre el propio botón no cuenta como fuera) o deshabilitar.
  `Escape` no se propaga: un diálogo alrededor no se cierra con la misma tecla.
- **Posición**: overlay conectado de la CDK, debajo del control y arriba si no hay lugar, alineado al inicio o al final,
  con margen de 8px al viewport, reposicionado al hacer scroll. El ancho mínimo es el del control.
- **Diálogos y side sheets**: el overlay vive en `.cdk-overlay-container` (al final de `body`) con
  `z-index: var(--zh-z-popover)` (10000, `styles.scss`), por encima de los diálogos (1000) y capas de bloqueo (9999).
- **Animación**: entrada con fade + desplazamiento de 6px y escala 0.98 (`--zh-motion-duration-base`, easing
  decelerate), salida más corta (accelerate), chevron que rota y check que aparece con escala. Con
  `prefers-reduced-motion: reduce` no hay animación y el cierre es inmediato.

## Decisión móvil
No hay fallback al `<select>` nativo: el mismo listbox en todos los dispositivos. Motivo: la queja del dueño (S3) es la
lista nativa; con una sola implementación el aspecto, la búsqueda y los grupos son iguales en iOS, Android y desktop, y
hay un único camino de código que testear. En punteros gruesos (`pointer: coarse`) las filas miden 44px; el popover se
limita a `min(336px, 100vh - 32px)` de alto y `100vw - 16px` de ancho. Si se necesitara el selector de rueda nativo en
algún formulario puntual, se usa un `<select>` nativo en ese formulario: el estilo global le da el mismo look cerrado y,
en Chromium 135+, la misma lista (`appearance: base-select`).

## Estados y variantes
- Disabled (input o FormControl): botón `disabled`, fondo `--zh-control-bg-disabled`.
- Invalid: clase `zh-select--invalid`, borde y halo `--zh-control-invalid*`, `aria-invalid=true`, mensaje con
  `role="alert"` asociado con `aria-describedby`.
- Abierto: clase `zh-select--open`, anillo de foco y chevron rotado.
- Required: marcador visual y `aria-required`.
- Descripción de la opción elegida: bajo el control, asociada con `aria-describedby`.
- Lista vacía y búsqueda sin resultados: mensaje con `role="status"`.

## Accesibilidad
- Patrón "select-only combobox" de WAI-ARIA APG: botón `role="combobox"`, `aria-haspopup="listbox"`, `aria-expanded`,
  `aria-controls`, `aria-activedescendant` (en el botón sin búsqueda; en la caja de búsqueda, que también es
  `role="combobox"`, cuando la hay).
- Listbox `role="listbox"` nombrado por el label (`aria-labelledby`) o `ariaLabel`; filas `role="option"` con
  `aria-selected` y `aria-disabled`; grupos con nombre `role="group"` + `aria-labelledby`.
- La fila activa por teclado lleva una barra de color de marca además del fondo, distinta del hover.
- Contraste (AA): borde del control ≥3:1 y placeholder ≥4.5:1 en los tres temas; foco en el color de marca (≥3:1).

## i18n
- `label`, `placeholder`, `hint`, `errorMessage` y textos de opciones llegan ya traducidos.
- Textos propios: `controls.select.fallbackPlaceholder`, `controls.select.searchPlaceholder`,
  `controls.select.searchLabel`, `controls.select.noResults`, `controls.select.empty` (es/en/pt).

## Theming
- Control: mixins `form-control`, `form-control-invalid`, `form-label`, `form-message`, `form-error`
  (`styles/_mixins.scss`) con los tokens `--zh-control-*`.
- Popover: `--zh-popover-bg`, `--zh-popover-border`, `--zh-popover-radius`, `--zh-popover-shadow`; filas con
  `--zh-surface-hover` y `--zh-surface-selected`; check y barra activa en `--zh-control-border-focus`.
- Íconos (chevron, check, lupa) son máscaras pintadas con tokens: sin SVG de color ni ligaduras de fuente.
- Movimiento: `--zh-motion-*`.

## Testing
- `zh-select.component.spec.ts`: required/touched y error explícito, label/combobox/required, valor previo al render y
  opciones tardías, placeholder y fila para limpiar, placeholder genérico, emisión por CVA y check de la opción elegida,
  abrir/cerrar con clic, clic fuera (touched sin cambiar el valor), `Escape` (foco, no propaga), fin de la animación,
  disabled, teclado (flechas que saltan deshabilitadas, `Enter`, `Home`/`End`, `Espacio`, type-ahead, `Tab`), opción
  deshabilitada, búsqueda (umbral, foco sin marcar touched, sin acentos, meta, sin resultados, se limpia), grupos,
  `ariaLabel` y lista vacía.
- `zh-select.testing.ts`: helpers para specs de pantallas (`zhSelectTrigger`, `openZhSelect`, `closeZhSelect`,
  `zhSelectOptions`, `chooseZhSelectOption`). El listbox vive en el overlay (fuera del fixture) y solo existe abierto;
  `trigger.value` es el valor actual.

## Guía de reutilización
- Usar para todo select de opción única en formularios y filtros, también en páginas públicas (el popover respeta los
  tokens del tema; para un fondo especial usar `panelClass` con una clase global).
- Para listas largas (países, jugadores precargados) basta con pasar las opciones: la búsqueda aparece sola.
- No usar para búsqueda remota/asíncrona ni multiselección: esos patrones tienen su componente (`participant-search`,
  chips de `zh-option-cards`).
