# ApiKeyCreateDialogComponent

## Purpose

Dialog of a new organization API key (S2), used by the integrations page. Step 1: a Reactive Form with the key name and its scopes. Step 2, once the page passes the created key: the full key, shown this one time only, with a warning and a copy button.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `saving` | `boolean` | `false` | The page is creating the key: the submit button spins and is disabled; overlay click and Escape do nothing. |
| `errorKey` | `string \| null` | `null` | Translation key of the last create failure, shown inside the form (`role="alert"`). |
| `created` | `CreatedOrganizationApiKey \| null` | `null` | Switches the dialog to the one-time key display. |

## Outputs

| Output | Payload | When |
|---|---|---|
| `submitted` | `CreateOrganizationApiKeyRequest` (`name` trimmed, `scopes`) | The valid form is submitted. |
| `closed` | `void` | Cancel / overlay click / Escape in the form step, or "Ya la guardé" in the key step. |

## Form

| Control | Rules |
|---|---|
| `name` | Required, not blank, at most 100 characters (`ORGANIZATION_API_KEY_NAME_MAX_LENGTH`). Hint through `app-field-hint`. |
| `scopes` | `zh-option-cards` (multiple, cards with Material icon and description), at least one; both scopes preselected, the bot use case needs them. |

The primary action stays disabled until the form is valid and while saving.

## Dependencies

`FormShellComponent`, `ZhFormActionsComponent`, `AsyncButtonComponent`, `ZhOptionCardsComponent`, `FieldHintComponent`, `MatIcon`, `TranslatePipe`, `I18nService`, `NotificationService` (copy feedback), `navigator.clipboard`.

## States

Form (pristine, invalid with messages, saving, API error) and key display (copied / copy failed).

## Accessibility notes

- `role="dialog"`, `aria-modal`, translated `aria-label` per step. The focus starts on the name and moves to the key field once the key is created (focusing it selects the key, so it can also be copied by hand).
- The warning is `role="alert"`. In the key step a stray overlay click or Escape cannot close the dialog, so the key is not lost by accident.
- Native inputs with labels; invalid fields set `aria-invalid`; the scopes group is labelled by its legend.

## i18n notes

`adminIntegrations.create.*`, `adminIntegrations.scopes.*`, `adminIntegrations.secret.*` and `common.cancel`, in es, en and pt.

## Theming notes

Same overlay and panel tokens as the match result dialog (`--zh-surface-overlay`, `--zh-surface-elevated`, `--zh-elevation-lg`); the warning uses `--zh-warning-soft` / `--zh-warning`; the key uses `--zh-font-mono`.

## Reuse guidance

Specific to API keys. A future "show once" secret (for example webhook signing secrets) should extract the key step into a shared component instead of copying it.
