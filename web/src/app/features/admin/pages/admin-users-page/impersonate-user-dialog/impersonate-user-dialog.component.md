# ImpersonateUserDialogComponent

## Purpose
Confirmation for the "Ingresar como" action of the Users ABM. It states who the system admin will act as (name, role,
organization, session length) and requires the reason that the API records in the impersonation audit log. The page
starts the session; the dialog only collects and validates the reason.

## Inputs
| Input | Type | Default | Use |
|---|---|---|---|
| `targetName` | `string` (required) | — | Target user's full name. |
| `roleLabel` | `string` | `''` | Translated role; `—` when empty. |
| `organizationName` | `string` | `''` | Organizations of the user; `—` when empty. |
| `minutes` | `number` | `30` | Session length enforced by the API. |
| `loading` | `boolean` | `false` | The session is starting: confirm shows the spinner, cancel and the backdrop are disabled. |

## Outputs
| Output | Payload | When |
|---|---|---|
| `confirmed` | `string` | Confirm clicked with a valid reason; the reason is trimmed. |
| `cancelled` | `void` | Cancel, backdrop click or Escape, unless `loading`. |

## Dependencies
`ReactiveFormsModule`, `TranslatePipe`, `AsyncButtonComponent` (primary confirm, outline cancel), `I18nService`.

## States and validation
- Reason: required, at least one non-blank character, at most 500 characters (`IMPERSONATION_REASON_MAX_LENGTH`, the
  API limit). Confirm stays disabled until the reason is valid.
- Errors (`common.required`, `admin.impersonation.errors.reasonTooLong`) appear after the field is left or a
  confirmation is attempted.

## Accessibility
- `role="dialog"`, `aria-modal`, labelled by the title and described by the message.
- The reason textarea gets focus when the dialog opens; it has a visible label, a hint and an `aria-live` error
  region referenced by `aria-describedby`, and `aria-invalid` when invalid.
- Escape cancels.

## i18n
`admin.impersonation.confirmTitle`, `confirmBody` (placeholders `{{targetName}}`, `{{role}}`, `{{tenant}}`,
`{{minutes}}` replaced in the component), `reasonRequiredLabel`, `reasonPlaceholder`, `reasonHint`, `confirmCta`,
`errors.reasonTooLong`, `common.cancel`, `common.required`.

## Theming
Semantic tokens only; overlay and surface match the shared `app-confirm-dialog`.

## Reuse guidance
Specific to the impersonation start. For a confirmation without a form field, use `app-confirm-dialog`.
