# ZhFormActionsComponent

## Propósito
Barra de acciones única de la app (S11): crear, editar/actualizar, guardar, cancelar, volver y eliminar se ven y se
ordenan igual en todos los formularios ABM, paneles inline, diálogos, onboarding y registro. Reemplaza los contenedores
por página (`.form-actions`, `__btn-cancel`, `__form-actions`, `form-field--actions`, etc.).

## Patrón canónico
- Cancelar primero, la acción primaria al final, alineadas a la derecha.
- Cancelar / volver / acciones de baja prioridad: `<app-async-button variant="outline">`.
- Acción primaria (crear, actualizar, guardar, siguiente): `<app-async-button>` (variante `primary` por defecto) con
  `[loading]` mientras guarda y `[disabled]` con las mismas condiciones de negocio de siempre.
- Acción destructiva dentro de un formulario: `variant="danger"`, normalmente en el grupo `actionsStart`.
- Todos los botones comparten tamaño, tipografía y el mismo estado deshabilitado (ver `async-button.component.md`).

## API pública

### Inputs / outputs
No tiene. Es solo layout.

### Content projection
| Slot | Uso |
|---|---|
| default `ng-content` | Grupo final (derecha): cancelar y luego la acción primaria. |
| `[actionsStart]` | Grupo inicial (izquierda): volver en asistentes, eliminar/limpiar en diálogos. Se oculta si está vacío. |

## Ejemplo

```html
<zh-form-actions>
  <app-async-button variant="outline" data-action="cancel" (clicked)="onCancel()">
    {{ 'common.cancel' | t }}
  </app-async-button>
  <app-async-button type="submit" [disabled]="!canSubmit" [loading]="saving()">
    {{ (isEditing ? 'common.update' : 'common.create') | t }}
  </app-async-button>
</zh-form-actions>

<!-- Asistente: volver a la izquierda -->
<zh-form-actions>
  <app-async-button actionsStart variant="outline" (clicked)="prevStep()">{{ 'common.back' | t }}</app-async-button>
  <app-async-button [disabled]="!canProceed()" (clicked)="nextStep()">{{ 'common.next' | t }}</app-async-button>
</zh-form-actions>
```

Con `app-form-shell`, una barra hija directa del shell puede llevar `formActions` para ir al slot de acciones
(`<zh-form-actions formActions>`); dentro de un `<form>` se usa tal cual, al final del formulario.

## Dependencias
| Tipo | Dependencia |
|---|---|
| Angular | Standalone component, content projection |
| Hijos esperados | `app-async-button` |

## Estados y variantes
- Sin estado propio: loading, disabled y error viven en los botones y en el formulario consumidor.
- El grupo `actionsStart` se oculta (`:empty`) cuando no se proyecta nada.

## Responsive
- Desktop: fila, separador superior (`--zh-border-subtle`), `margin-top: --zh-space-lg`, `padding-top: --zh-space-md`,
  `gap: --zh-space-sm`. Ocupa toda la fila si el formulario es una grilla (`grid-column: 1 / -1`).
- Mobile (`max-width: 599px`): columna, botones a todo el ancho, en el orden del DOM (cancelar arriba, primaria abajo)
  para que el orden visual coincida con el de foco.

## Accesibilidad
- No altera el orden de foco: el orden visual es el del DOM.
- Los botones son `<button>` nativos de `app-async-button` con foco visible y `aria-busy` durante loading.

## i18n
- Sin textos propios; los labels llegan proyectados con translation keys (`common.cancel`, `common.create`,
  `common.update`, `common.save`, `common.back`, `common.next`).

## Theming
- Solo tokens semánticos (`--zh-border-subtle`, `--zh-space-*`); funciona en court-energy, clay-match y night-arena.

## Testing
- `zh-form-actions.component.spec.ts`: layout (fila alineada a la derecha con separador), orden cancelar → primaria,
  grupo inicial oculto o visible, y que los clicks llegan a los botones proyectados.
- `zh-form-actions.adoption.spec.ts`: guard que lee como texto cada template convertido
  (`zh-form-actions.adoption-templates.js`) y verifica que usa `<zh-form-actions` y ninguna clase de acciones legacy.
  Al convertir un template nuevo, agregarlo a esa lista.

## Guía de reutilización
- Usar en todo formulario, panel o diálogo con acciones de crear/editar/guardar/cancelar/eliminar.
- No crear contenedores de acciones ni estilos de botón por página; si falta algo, extender este componente o
  `app-async-button`.
