# AdminBillingPageComponent

## Purpose
Billing screen at `/admin/billing`: current plan, upgrade options, and payment methods for the signed-in account.

## Inputs
None (route-level container component).

## Outputs
None.

## Dependencies
- `TenantContextService` — account (tenant) name, plan type, and active state
- `ActiveOrganizationService` — name of the organization selected in the sidebar ("Organización activa")
- `PlansPricingComponent` — shared plan comparison for upgrades
- `AsyncButtonComponent` — trial upgrade and payment actions
- `NotificationService`, `I18nService` — toasts and the chatbot upgrade message
- `TranslatePipe` — i18n key resolution

## Current plan card
- The plan belongs to the account, not to one organization. The card shows two fields:
  - `billing.accountHolder` ("Titular de la cuenta"): the tenant name from the session.
  - `billing.activeOrganization` ("Organización activa"): the active organization name; `org.selector.none` when none is selected.
- `billing.status` shows whether the account is active.

## States
- Trial banner while the trial is running on a non-enterprise plan.
- Upgrade section hidden on the enterprise plan.
- Payment methods: list, add card, PayPal, and bank transfer (simulated until a payment provider is integrated).

## Accessibility
- Each field pairs a visible label with its value; the active organization falls back to a readable text instead of an empty value.

## i18n
- All labels use `billing.*` keys in es, en and pt.

## Theming
- Uses the `billing-page__*` styles built on semantic `--zh-*` tokens.
