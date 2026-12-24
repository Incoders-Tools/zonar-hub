# ZhOptionCardsComponent

## Propósito
Selector visual reutilizable para elegir una o varias opciones de un conjunto corto y visible (deportes, complejos, flags de un plan). Reemplaza las grillas de botones y checkboxes sueltos que cada formulario armaba por su cuenta (S7). Para listas largas o con búsqueda usar `zh-select` o `participant-search`; para un único booleano usar `zh-switch`.

## API pública

### Inputs
| Input | Tipo | Default | Uso |
|---|---:|---:|---|
| `options` | `ZhOptionCard[]` | `[]` | Opciones a mostrar, en el orden en que se renderizan. |
| `mode` | `'multiple' \| 'single'` | `'multiple'` | `multiple`: checkboxes nativos, valor `string[]`. `single`: radios nativos, valor `string \| null`. |
| `variant` | `'card' \| 'subtle' \| 'chip'` | `'card'` | Aspecto visual (ver Variantes). |
| `radius` | `'default' \| 'compact'` | `'default'` | `compact` usa `--zh-radius-sm` en las tarjetas `card` y `subtle` para flujos que piden menos redondeo; `chip` siempre queda como píldora. |
| `columns` | `number \| 'auto'` | `'auto'` | `auto` llena la fila con tarjetas de al menos 200 px. Un número fija el máximo de columnas en escritorio; en móvil siempre es una. No aplica a `chip`, que fluye en línea. |
| `ariaLabel` | `string` | `''` | Nombre accesible del grupo (texto ya traducido). |
| `ariaLabelledby` | `string` | `''` | Id del label visible del grupo; preferirlo a `ariaLabel` cuando hay un label en pantalla. |
| `invalid` | `boolean` | `false` | Marca el grupo con `aria-invalid` y borde de error en las opciones no elegidas. El mensaje lo muestra el consumidor. |
| `disabled` | `boolean` | `false` | Deshabilita todas las opciones fuera de Angular Forms. Con `formControlName` deshabilitar el control (`control.disable()`), no usar este input: Reactive Forms avisa si se combinan. |
| `value` | `string[] \| string \| null` | `undefined` | Valor controlado para formularios basados en signals (sin Angular Forms). |

### Outputs
| Output | Payload | Cuándo |
|---|---|---|
| `selectionChange` | `string[] \| string \| null` | Después de cada cambio hecho por el usuario (no en `writeValue`). |

### ControlValueAccessor
| Método | Uso |
|---|---|
| `writeValue(value)` | Acepta `string[]`, `string` o `null`; `null/undefined` => sin selección. |
| `registerOnChange(fn)` | Propaga cada cambio del usuario (marca el control como dirty). |
| `registerOnTouched(fn)` | Se llama cuando el foco sale del grupo (`focusout`). |
| `setDisabledState(isDisabled)` | Deshabilita todas las opciones desde el FormControl. |

### Modelo `ZhOptionCard`
| Campo | Tipo | Uso |
|---|---|---|
| `value` | `string` | Identificador que entra al valor. |
| `label` | `string` | Título en negrita, ya traducido. |
| `description?` | `string` | Línea secundaria apagada; se asocia al input con `aria-describedby`. No se muestra en `chip`. |
| `icon?` | `string` | Emoji, nombre de Material Symbols o key de SVG de deporte, según `iconSource`. |
| `iconSource?` | `'unicode' \| 'svg' \| 'material'` | Default `unicode`. `svg` usa `uploads/sports-icons/<icon>.svg` vía `app-sport-icon` (mismo origen que `Sport.iconSource`). |
| `initials?` | `string` | Avatar circular con iniciales cuando no hay `icon` (no en `chip`). |
| `badge?` | `string` | Etiqueta corta junto al título, por ejemplo "Principal". |
| `disabled?` | `boolean` | Deshabilita sólo esa opción. |

## Orden de selección
En modo `multiple` cada opción elegida se agrega al final del valor y al quitarla se elimina sin reordenar el resto. El valor refleja el orden en que el usuario eligió, no el orden de `options`. Los formularios que tratan la primera elección como principal (deporte principal del onboarding, complejo principal del torneo) dependen de esto.

## Variantes
| Variante | Aspecto | Uso recomendado |
|---|---|---|
| `card` | Tarjeta con avatar o icono circular, título, descripción y badge redondo con check arriba a la derecha cuando está elegida. | Entidades con identidad (deportes de la organización y del onboarding, complejos del torneo). |
| `subtle` | Tarjeta bordeada con checkbox (o radio) a la izquierda, título y descripción. | Flags o capacidades (recursos dedicados del plan). |
| `chip` | Píldora con checkbox, icono opcional y título. | Opciones cortas en línea (deportes de una cancha). |

Estados: seleccionada (borde primario y fondo `--zh-surface-selected`), hover, foco (anillo `focus-ring` sólo con teclado vía `:focus-visible`), deshabilitada (opacidad y `not-allowed`), inválida (borde `--zh-danger`). Loading, empty y error de carga los resuelve el consumidor (por ejemplo, el texto de "no hay deportes").

## Ejemplos

```html
<!-- Reactive Forms, chips -->
<span id="court-sports-label">{{ 'admin.complexes.courts.form.sport' | t }}</span>
<zh-option-cards formControlName="sportIds" variant="chip"
  ariaLabelledby="court-sports-label" [options]="sportOptions()" />

<!-- Formulario con signals -->
<zh-option-cards [options]="complexOptions()" [value]="selectedComplexIds()"
  [invalid]="submitted && !selectedComplexIds().length"
  (selectionChange)="onComplexesChange($event)" />

<!-- Selección única -->
<zh-option-cards formControlName="plan" mode="single" variant="subtle" [columns]="2" [options]="plans" />
```

```ts
readonly sportOptions = computed<ZhOptionCard[]>(() =>
  this.sports().map(s => ({ value: s.id, label: s.name, icon: s.icon, iconSource: s.iconSource })));
```

## Dependencias
| Tipo | Dependencia |
|---|---|
| Angular | `ControlValueAccessor`, `NG_VALUE_ACCESSOR`, `input`, `output`, `signal`, `linkedSignal`, `computed` |
| Material | `MatIcon` (check, iconos Material Symbols) |
| Shared | `SportIconComponent` (emoji y SVG de deportes) |

## Accesibilidad
- Cada opción es un `<input type="checkbox">` o `<input type="radio">` nativo, oculto visualmente dentro de un `<label>`: lectores de pantalla anuncian estado y nombre, Tab recorre las opciones y Space las alterna. En `single` los radios comparten `name`, así que las flechas mueven la selección.
- Enter también alterna (checkbox) o elige (radio); se cancela el submit implícito del formulario.
- El contenedor tiene `role="group"` (multiple) o `role="radiogroup"` (single); darle nombre con `ariaLabelledby` o `ariaLabel`.
- La descripción se asocia con `aria-describedby`; el check, el avatar y el icono son decorativos (`aria-hidden`).
- Las transiciones se desactivan con `prefers-reduced-motion: reduce`.

## i18n
- `label`, `description` y `badge` se renderizan literales: el consumidor pasa texto traducido (con `I18nService.translate` dentro de un `computed`, que se recalcula al cambiar el idioma) o datos de negocio como `sport.name`.
- El componente no tiene textos propios, así que no agrega keys.

## Theming
- Sólo tokens `--zh-*` (superficies, bordes, primario, `--zh-on-primary`, peligro, radios, espaciado, transiciones); sin colores literales. Funciona en `court-energy`, `clay-match` y `night-arena` porque el estado elegido usa `--zh-primary` / `--zh-surface-selected`, que cada tema redefine.
- `--zh-option-cards-min` (200 px) controla el ancho mínimo de la grilla `auto`; un consumidor puede redefinirlo en su host.

## Testing
`zh-option-cards.component.spec.ts` cubre: render de checkboxes y radios con su grupo, iconos SVG/emoji, iniciales y descripción enlazada, escritura y lectura CVA, orden de selección, required, opción y control deshabilitados, Enter, touched en `focusout`, modo single, variantes `subtle`/`chip`, radio `compact` (y chips sin cambio), columnas fijas, y uso controlado con `[value]`/`selectionChange` (incluido `disabled`).

## Adopción actual
| Lugar | Variante | Enlace |
|---|---|---|
| Formulario de cancha (`complex-courts-panel`) — deportes | `chip`, multiple | `formControlName="sportIds"` |
| Formulario de organización — deportes | `card`, multiple | `[value]` + `selectionChange` |
| Onboarding paso 3 — deportes (badge "Principal" en el primero) | `card`, multiple | `[value]` + `selectionChange` |
| Formulario de torneo — complejos (primero = principal) | `card`, multiple, icono `stadium` y dirección | `[value]` + `selectionChange` |
| Formulario de plan — recursos dedicados | `subtle`, multiple, 3 columnas | `[value]` + `selectionChange` sobre tres booleanos |
| Inscripción pública — email de contacto (emails de los participantes y "Usar otro email") | `card`, single, `radius="compact"`, icono Material | `[value]` + `selectionChange` |

## Guía de reutilización
- Usarlo para hasta ~12 opciones que conviene ver todas a la vez. Más opciones, búsqueda o carga remota: `zh-select` o `participant-search`.
- No usarlo cuando el orden se decide arrastrando (modalidades del deporte usan `app-child-collection-grid` con reorden) ni para la matriz de permisos.
- Para un solo booleano usar `zh-switch`.
