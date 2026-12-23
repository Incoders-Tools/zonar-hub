# PlansPricingComponent

## Propósito
Tarjetas de planes (Starter, Pro, Enterprise) con precio mensual/anual, alcance y funcionalidades. Se usa en la home
pública (`home-page`) y en facturación (`admin-billing-page`).

## API pública

### Inputs
| Input | Tipo | Default | Uso |
|---|---|---|---|
| `mode` | `'public' \| 'authenticated'` | `'public'` | `public`: links a registro/contacto. `authenticated`: botones para elegir o mejorar el plan. |
| `showToggle` | `boolean` | `true` | Muestra el selector mensual/anual. |
| `initialSelection` | `PricingPlanKey` | `'pro'` | Tarjeta seleccionada al inicio. |
| `currentPlanKey` | `PricingPlanKey \| null` | `null` | Marca el plan actual (badge, botón deshabilitado). |
| `readOnly` | `boolean` | `false` | Deshabilita la selección y los botones. |

### Outputs
| Output | Payload | Cuándo emite |
|---|---|---|
| `planSelected` | `PricingPlanKey` | Click en la tarjeta o en su botón (una sola vez por click). |
| `billingCycleChanged` | `BillingCycle` | Cambio mensual/anual. |

## Dependencias
- `RouterLink`, `TranslatePipe`, `AsyncButtonComponent` (shared).

## Variantes y estados
- **Modo autenticado**: cada tarjeta usa `app-async-button` con `block`. El plan destacado (Pro) es `primary`; los demás
  y el plan actual son `outline`. El plan actual y el modo `readOnly` deshabilitan el botón.
- **Modo público**: el CTA es navegación, no una acción asíncrona, así que es un `<a routerLink>` con el estilo local
  `pricing-card__cta-link--primary|--outline`, que replica las variantes `primary` y `outline` de `app-async-button`
  (alto mínimo 44px, radio, foco visible). Starter y Pro llevan `?plan=<key>` a `/register`; Enterprise va a `/contact`.

## Accesibilidad
- Botones nativos con `disabled` real; links navegables con teclado y anillo de foco `--zh-border-focus`.
- Objetivo táctil mínimo de 44px.

## i18n
- Todo el texto sale de claves `home.pricing.*` y `plans.*`.

## Theming
- Solo tokens semánticos (`--zh-primary`, `--zh-on-primary`, `--zh-border-subtle`, `--zh-surface-muted`, ...).

## Guía de reutilización
- No usar clases globales `.btn`: no existen. Para acciones usar `app-async-button`; para links con aspecto de botón,
  seguir el patrón `pricing-card__cta-link`.
