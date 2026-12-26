# FormShellComponent

## Propósito
Shell visual compartido para formularios. Centraliza título, descripción, área de contenido y slot de acciones para evitar layouts de formulario ad-hoc.

## API pública

### Inputs
| Input | Tipo | Default | Uso real |
|---|---:|---:|---|
| `titleKey` | `string` | `''` | Si existe, renderiza título traducido. |
| `descriptionKey` | `string` | `''` | Si existe, renderiza descripción traducida. |

### Content projection
| Slot | Uso |
|---|---|
| default `ng-content` | Campos, secciones y helper content del formulario. |
| `[formActions]` | Barra de acciones hija directa del shell: `<zh-form-actions formActions>`. Si no se proyecta nada, el contenedor `.form-shell__actions` se oculta. Dentro de un `<form>` proyectado, `zh-form-actions` va al final del form sin `formActions` (el selector solo toma hijos directos del shell). |

### Outputs / two-way
No expone outputs ni modelos two-way.

## Dependencias
| Tipo | Dependencia |
|---|---|
| Angular | `input`, content projection, standalone component |
| Pipes | `TranslatePipe` |

## Comportamiento de template / estructura UI
- El template está inline en `form-shell.component.ts`; no existe `form-shell.component.html`.
- Renderiza `.form-shell`, título opcional, descripción opcional, `.form-shell__content` y `.form-shell__actions`.
- No crea `<form>` ni maneja Reactive Forms por sí mismo; el consumidor debe proveer el formulario y submit.

- En teléfonos (menos de 600px), dentro de un panel de diálogo marcado con el atributo `data-dialog-panel`, el shell pierde
  su propia tarjeta (sin borde, sombra, fondo ni padding): el diálogo ya ocupa la pantalla (mixins `dialog-overlay-phone`
  y `dialog-panel-phone`) y los campos ganan el ancho (`odd/tasks/production-review-round-4.md` S3).

## Estados y variantes
- Variantes reales: con/sin título y con/sin descripción.
- Loading/submitting/success/error/disabled: no son gestionados por el shell; deben implementarse en el formulario consumidor, normalmente con `app-async-button` para submit y estados de página/formulario.

## Accesibilidad
- Usa `<h2>` para título si `titleKey` está presente.
- No enlaza automáticamente `aria-describedby`, errores globales ni regiones live.
- La estructura accesible del `<form>` y sus controles queda a cargo del consumidor.

## i18n
- `titleKey` y `descriptionKey` pasan por `TranslatePipe`.
- No hay textos hardcodeados visibles en el template.
- El contenido proyectado debe seguir las reglas i18n del repositorio.

## Theming
- SCSS usa clases `.form-shell*`; verificar tokens en estilos antes de extender.
- No debe introducir colores hardcodeados en consumidores; extender con tokens semánticos.

## Testing
- `form-shell.component.spec.ts` cubre creación, el slot de acciones oculto cuando está vacío y la proyección de un
  `zh-form-actions formActions` en ese slot.
- Faltan pruebas de render de título/descripción.

## Guía de reutilización
- Usar como envoltorio estándar de formularios CRUD/admin.
- No usar como sustituto de `ReactiveFormsModule`; es solo shell visual.
- Combinar con validadores compartidos, `zh-form-actions` y `app-async-button` (cancelar `outline`, primaria por defecto).

## Compliance gaps
- Falta archivo externo `.component.html`; el componente usa template inline, lo que incumple la regla de completitud para primitivos no triviales.
- Tests superficiales.
- No gestiona estados de submit por sí mismo; los consumidores deben documentarlos/implementarlos.
