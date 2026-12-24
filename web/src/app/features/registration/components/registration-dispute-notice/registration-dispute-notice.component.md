# RegistrationDisputeNoticeComponent

## Purpose

Short notice for a player registered by someone else without agreeing to be their partner (`odd/tasks/registration-and-admin-polish.md`, S3; L3): "¿Te inscribieron sin tu acuerdo?" and "Contactá al organizador", who can cancel the registration ("Dar de baja la pareja" in the admin, T5) and free the players.

## Data

Only what the public API already returns: `PublicTournament.organization` (sent when the organization turned on its public profile) and its `links.contactEmail` and `links.whatsappPhone`. No new API fields. The WhatsApp link follows the public organization card: the digits of the stored number make `https://wa.me/<digits>`.

## Inputs

| Input | Type | Default | Use |
|---|---|---|---|
| `organization` | `PublicOrganization \| null` | `null` | Names the organizer and provides the contacts |
| `tone` | `'surface' \| 'hero'` | `'surface'` | `hero` sits on the dark glass registration panel of the tournament page |

No outputs.

## Variants and states

- With an organization: "Contactá al organizador (Club Norte): …" plus the links it has (email as `mailto:`, same tab; WhatsApp in a new tab with `noopener noreferrer`).
- Without contacts in the profile: the named advice only.
- Without an organization profile: the generic advice only.

## Where it is used

- Wizard result step (`registration-wizard-page`), `tone="surface"`.
- Registration panel of the public tournament page (`tournament-detail-page`), `tone="hero"`.

## Accessibility

An `aside` named by its title (generated id). Links have accessible names with the organization name (`publicOrganization.links.email|whatsapp`); the visible text is the address or "WhatsApp". Icons are decorative.

## i18n

`registration.public.dispute.title`, `registration.public.dispute.text`, `registration.public.dispute.textNamed`, `publicOrganization.links.email`, `publicOrganization.links.whatsapp`.

## Theming

`surface`: `--zh-surface-muted` card with theme inks. `hero`: a divider with `--zh-public-glass-border`, `--zh-public-hero-ink*` inks and the `--zh-public-ball` icon. Tokens only.

## Reuse guidance

Use it on any public page that tells someone how to dispute a registration. It is presentational; pass the public organization as received.
