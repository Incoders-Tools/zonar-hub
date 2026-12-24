# FilterPanelComponent

## Propósito
Panel compartido para filtros simples y construcción de reglas de ordenamiento multi-criterio en pantallas administrativas/listados.

## API pública

### Inputs
| Input | Tipo | Default | Uso real |
|---|---:|---:|---|
| `fields` | `FilterField[]` | requerido | Campos renderizados como búsqueda (texto) o `zh-select`. |
| `sortFields` | `SortOption[]` | `[]` | Campos disponibles para reglas de ordenamiento. |
| `defaultSortRules` | `SortRule[]` | `[]` | Copiadas a `sortRules` en `ngOnInit` (si no hay `activeSortRules`). |
| `activeSortRules` | `SortRule[] \| null` | `null` | Reglas que el host aplicó por otra vía (click en un encabezado): el builder las muestra sin volver a emitir `sortRulesChanged`. `null` deja al builder a cargo de sus reglas. |
| `collapsible` | `boolean` | `false` | Muestra botón de colapsar/expandir. |
| `defaultCollapsed` | `boolean` | `false` | Inicializa el panel colapsado en `ngOnInit`. |

### Outputs
| Output | Payload | Cuándo emite |
|---|---|---|
| `filtersApplied` | `Record<string, string>` | Al hacer click en aplicar, al presionar Enter en un campo de texto, o al borrar un campo de texto con su botón (con ese campo vacío). |
| `filtersCleared` | `void` | Al limpiar filtros. |
| `sortRulesChanged` | `SortRule[]` | Al agregar, remover, cambiar o reordenar reglas; también emite `[]` al limpiar. No emite cuando el valor elegido es el mismo. |

### Modelos auxiliares
| Modelo | Campos |
|---|---|
| `FilterField` | `key`, `labelKey`, `type: 'text' | 'select'`, `options?: { value; labelKey }[]` |
| `SortOption` | `key`, `labelKey` |
| `SortRule` | `field`, `dir: 'asc' | 'desc'` |

## Dependencias
| Tipo | Dependencia |
|---|---|
| Angular | `input`, `output`, `signal`, `computed`, `effect`, `FormsModule` con `ngModel` |
| CDK | `CdkDropList`, `CdkDrag`, `CdkDragHandle`, `moveItemInArray` |
| Material | `MatIcon` (Material Symbols) |
| Componentes | `ZhSelectComponent` (selects del filtro y del sort builder) |
| Servicios / pipes | `I18nService` (opciones traducidas), `TranslatePipe` |

## Comportamiento de template / estructura UI
- Cabecera colapsable (`tune` + "Filtros" + chevron que gira) con `aria-expanded`.
- Campo `text` = buscador (S12): ícono de lupa dentro del control, `type="search"`, `enterkeyhint="search"`, botón de
  borrar (solo con texto) y los tokens `--zh-control-*` (mixin `form-control`) para reposo, hover y foco. **Enter aplica
  todos los filtros**, igual que el botón; borrar con la X vacía el campo y vuelve a aplicar.
- Campo `select` = `zh-select` con fila "Ver todos" (`common.viewAll`, valor `''`) y opciones traducidas.
- El subpanel `sort-builder` es el contenedor de ordenamientos custom: cada regla tiene prioridad numerada, campo
  (`zh-select`, sin repetir campos entre reglas) y dirección (`zh-select` asc/desc), se reordena por drag/drop
  (`drag_indicator`) y se quita con su botón.
- `values` y `sortRules` son estado público del componente (`sortRules` vive en un signal con getter/setter).

## Estados y variantes
- Collapsed/expanded por `collapsible` + `collapsed`.
- Sort panel abierto/cerrado por `sortsOpen`; badge con la cantidad de reglas.
- Empty de sort rules: muestra `filter.noSortRules`.
- Búsqueda con texto: aparece el botón de borrar.
- Loading/error/success: no forman parte de este primitivo.

## Accesibilidad
- Labels asociados con `for="filter-{key}"` (texto) o el label de `zh-select` (`inputId` = `filter-{key}`).
- Toggles con `type="button"` y `aria-expanded`.
- Botón de borrar búsqueda con `aria-label`/`title` `filter.clearSearch`; selects de cada regla con `aria-label`
  `filter.sortField` y `filter.sortDirection`; quitar regla con `common.remove`.
- Íconos `aria-hidden`; la prioridad numerada es visual (`aria-hidden`), el orden del DOM ya es el de prioridad.
- Drag handle con `title` `filter.dragSortRule`; el reordenamiento por teclado no está disponible.

## i18n
`filter.title`, `filter.search`, `filter.clearSearch`, `filter.apply`, `filter.clear`, `filter.sorts`,
`filter.noSortRules`, `filter.sortAsc`, `filter.sortDesc`, `filter.sortField`, `filter.sortDirection`,
`filter.dragSortRule`, `filter.addSortRule`, `common.viewAll`, `common.remove`; labelKeys de campos/opciones del host.
Las opciones de los `zh-select` se traducen en `computed` y siguen el cambio de idioma.

## Theming
Solo tokens `--zh-*` (controles `--zh-control-*`, foco con el mixin `focus-ring`, movimiento `--zh-motion-*`).

## Testing
`filter-panel.component.spec.ts`: Enter en la búsqueda aplica; ícono, placeholder y `enterkeyhint`; botón de borrar
(visible solo con texto, vacía y re-aplica); `zh-select` con "Ver todos" y opciones traducidas; valor del select al
aplicar; aplicar/limpiar; `aria-expanded`; sort builder (agregar, quitar, cambiar campo y dirección vía `zh-select`,
campos disponibles por regla, límite, defaults, `activeSortRules` sin re-emitir, toggle).

## Guía de reutilización
- Panel estándar de filtros en CRUD/listados; no crear filtros locales.
- Para ordenar en el navegador las filas visibles, combinar `sortRulesChanged`/`activeSortRules` con `sortRows`
  (`shared/components/data-table/data-table-sort.ts`) y el `sortState` de la tabla (ejemplo: `admin-players-page`).
- El consumidor ejecuta la consulta o filtra datos al recibir `filtersApplied`/`sortRulesChanged`.

## Compliance gaps
- Sin rangos de fechas, autocomplete ni multiselect.
- Reordenar reglas por teclado no está soportado.
