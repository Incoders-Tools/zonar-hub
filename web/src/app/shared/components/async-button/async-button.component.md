# AsyncButtonComponent

## Propósito
Botón compartido para acciones asíncronas. Evita doble emisión mientras está deshabilitado o en loading y estandariza variantes visuales de acción.

## API pública

### Inputs
| Input | Tipo | Default | Uso real |
|---|---:|---:|---|
| `type` | `'button' \| 'submit'` | `'button'` | Tipo nativo del `<button>`. |
| `variant` | `'primary' \| 'secondary' \| 'outline' \| 'danger'` | `'primary'` | Clase visual `async-btn--{variant}`. |
| `disabled` | `boolean` | `false` | Deshabilita botón y bloquea emisión. |
| `loading` | `boolean` | `false` | Deshabilita botón, muestra spinner y oculta visualmente el texto. |
| `block` | `boolean` | `false` | Ocupa todo el ancho del contenedor (acciones de tarjetas, layouts mobile). |

### Outputs
| Output | Payload | Cuándo emite |
|---|---|---|
| `clicked` | `void` | Al click si `disabled === false` y `loading === false`. |

### Content projection
El label del botón se provee por `ng-content`. Un `<mat-icon aria-hidden="true">` seguido de un `<span>` con el texto
queda alineado y separado por `--zh-space-sm` (el wrapper `async-btn__label` es `inline-flex`). El tamaño del ícono lo
define el consumidor, que es quien declara el `mat-icon`.

## Dependencias
| Tipo | Dependencia |
|---|---|
| Angular | `input`, `output`, standalone component, inline template |
| Hijos/servicios | Ninguno |

## Comportamiento de template / estructura UI
- El template está inline en `async-button.component.ts`; no existe `async-button.component.html`.
- Renderiza un `<button>` con clase base `async-btn` y variante.
- En loading renderiza spinner `<span role="status" aria-label="loading">` y aplica clase para ocultar texto.

## Estados y variantes
- Variantes: `primary`, `secondary`, `outline`, `danger`.
- `outline`: fondo claro (transparente), borde sutil (`--zh-border-subtle`) y texto secundario; es la variante de
  cancelar, volver y las acciones de baja prioridad en toda la app (patrón `zh-form-actions`, S11).
- Tamaño único: `min-height: 44px`, padding horizontal `--zh-space-lg`, `--zh-font-size-md`, peso 600 y un borde de
  1px reservado en todas las variantes (transparente salvo `outline`), así que ningún botón cambia de tamaño por variante.
- Disabled (input `disabled`): un solo look para todas las variantes, sin opacidad: superficie `--zh-surface-muted`,
  borde `--zh-border-subtle`, texto `--zh-text-muted` y `cursor: not-allowed` (`outline` mantiene fondo transparente).
  Nunca texto desvanecido sobre fondo oscuro.
- Loading: bloquea el click (el `<button>` queda `disabled`), agrega `async-btn--loading` y `aria-busy="true"`, muestra
  el spinner y conserva el color de la variante con `cursor: progress`; no se ve como deshabilitado.
- Dentro de `zh-form-actions`, en mobile (`max-width: 599px`) el botón ocupa todo el ancho.
- Success/error: no se modelan en el componente; el consumidor debe cambiar copy/estado externo.

## Accesibilidad
- Usa botón nativo y `disabled` real.
- Muestra un anillo de foco (`--zh-border-focus`) con `:focus-visible`.
- Spinner tiene `role="status"`, pero `aria-label="loading"` está hardcodeado en inglés.
- No setea `aria-busy`; puede añadirse si se extiende.

## i18n
- El texto visible llega por contenido proyectado; el consumidor debe usar translation keys.
- Texto hardcodeado observado: `aria-label="loading"`.

## Theming
- SCSS define clases `async-btn` y variantes; debe mantenerse con tokens semánticos del sistema.
- No añadir variantes locales fuera del primitivo.

## Testing
- `async-button.component.spec.ts` cubre creación, emisión de `clicked`, no emisión con `disabled` o `loading`,
  `block`, la clase de cada variante (incluida `outline`), el look deshabilitado sin opacidad y el estado loading
  (`async-btn--loading`, `aria-busy`, `cursor: progress`).
- Falta probar el spinner.

## Guía de reutilización
- Usar para submits y acciones primarias/secundarias que disparan procesos asíncronos.
- En formularios admin, combinar con `form-shell` y deshabilitar hasta cumplir validación técnica + prerequisitos de negocio.
- No usar para links de navegación simples si no hay proceso asíncrono.

## Compliance gaps
- Falta archivo externo `.component.html`; usa template inline.
- Loading label no está internacionalizado.
- Tests no cubren los estados críticos anti-doble-submit.
