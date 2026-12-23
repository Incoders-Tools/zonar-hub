# ZhSwitchComponent

## Propósito
Interruptor on/off para un booleano de formulario ("Cancha techada", consentimiento de nombres públicos). Es un `ControlValueAccessor`, así que se enlaza con `formControlName` o `ngModel` como un checkbox nativo.

`app-active-toggle` sigue siendo el componente del estado Activo/Inactivo (pill de estado con colores de éxito y peligro, enlazado por `value` + `toggled`). `zh-switch` es para cualquier otro flag: color primario neutro, label y ayuda propios, e integración directa con Reactive Forms.

## API pública

### Inputs
| Input | Tipo | Default | Uso |
|---|---:|---:|---|
| `label` | `string` | `''` | Texto visible, ya traducido. |
| `hint` | `string` | `''` | Ayuda apagada bajo el label, ya traducida; se asocia con `aria-describedby`. |
| `disabled` | `boolean` | `false` | Deshabilita fuera de Angular Forms. Con `formControlName` deshabilitar el control: Reactive Forms avisa si se combina `[disabled]` con la directiva. |
| `inputId` | `string` | `''` | Id estable del input; si falta se genera uno. |

### Outputs
| Output | Payload | Cuándo |
|---|---|---|
| `checkedChange` | `boolean` | Después de cada cambio del usuario. |

### ControlValueAccessor
| Método | Uso |
|---|---|
| `writeValue(value)` | `true` enciende; `false/null/undefined` apaga. |
| `registerOnChange(fn)` | Propaga cada cambio del usuario. |
| `registerOnTouched(fn)` | Se llama en `blur`. |
| `setDisabledState(isDisabled)` | Deshabilita desde el FormControl. |

## Ejemplo

```html
<zh-switch inputId="court-is-indoor" formControlName="isIndoor"
  [label]="'admin.complexes.courts.form.isIndoor' | t" />

<zh-switch formControlName="publicNameConsent"
  [label]="'registrations.form.publicNameConsent' | t"
  [hint]="'registrations.form.publicNameConsentHint' | t" />
```

## Estados
Apagado (pista `--zh-surface-muted` con borde, pulgar `--zh-text-muted`), encendido (pista `--zh-primary`, pulgar `--zh-on-primary` más grande), hover, foco por teclado (`focus-ring` en la pista), deshabilitado (opacidad y `not-allowed`).

## Accesibilidad
- Checkbox nativo con `role="switch"` y `aria-checked`, oculto visualmente dentro de un `<label for>`: clic en el texto alterna, Tab enfoca, Space alterna.
- Enter también alterna y cancela el submit implícito.
- Sin animación con `prefers-reduced-motion: reduce`.

## i18n
No tiene textos propios; `label` y `hint` llegan traducidos.

## Theming
Sólo tokens `--zh-*`. En `night-arena` el pulgar encendido usa `--zh-on-primary` (oscuro sobre índigo) y el apagado `--zh-text-muted`, ambos legibles sobre fondos oscuros.

## Testing
`zh-switch.component.spec.ts` cubre semántica `switch`, escritura y lectura CVA, dirty, `checkedChange`, Enter, deshabilitado por FormControl y por input, hint enlazado y touched en `blur`.

## Adopción actual
- Formulario de cancha: "Cancha techada" (`isIndoor`).
- Alta de inscripción: consentimiento de nombres públicos (`publicNameConsent`).
