# ChatbotBubbleComponent

## Purpose

"Asistente Zonar": a floating help bubble (FAQ + chat) or an embedded chat panel inside an admin page. The chat is a
local keyword mock (`generateReply`); no AI service is called yet.

## Inputs

| Input | Type | Default | Description |
| --- | --- | --- | --- |
| `mode` | `'floating' \| 'embedded'` | `'floating'` | Floating bubble with trigger, or a panel that fills its container and opens in chat mode. |
| `context` | `'general' \| 'registrations' \| 'players' \| 'tournaments'` | `'general'` | Picks the greeting (`chatbot.<context>.greeting`, `chatbot.chat.greeting` for `general`). |
| `tournaments` | `ChatbotTournamentOption[]` (`{ id, name, startDate?, createdAt? }`) | `[]` | Tournaments of the active organization. Used by the `registrations` context to offer and match tournaments. |

## Outputs

| Output | Payload | Description |
| --- | --- | --- |
| `modeChanged` | `ChatbotMode` | The embedded panel was closed (`floating`) or the mode switched. |
| `tournamentSelected` | `string` (tournament id) | A tournament was chosen in the conversation, so the host page can select it too. |

## Position

The floating bubble sits at `bottom: var(--zh-floating-action-bottom, <spacing>)`. A layout with a bottom bar sets the
variable so the bubble never covers it: the admin layout sets it above its 64px bottom nav below 960px (round 4 S3).

## Quick replies (S12)

- A message may carry `quickReplies` (`ChatQuickReply`: `id`, `label`, `kind` `tournament` \| `otherTournament`,
  `value` = tournament id). They render as buttons in a `role="group"` labelled `chatbot.quickReplies.label`, under the
  latest assistant message only and never while the assistant is typing.
- Choosing one sends its label as the user's message:
  - a tournament selects it (`selectedTournamentId`), emits `tournamentSelected` and confirms
    (`chatbot.registrations.tournamentSelected`, `{name}`);
  - "Other" (`chatbot.registrations.otherTournament`) asks for the name (`chatbot.registrations.askTournamentName`);
    the next typed message is matched case and accent insensitively (exact name first, then "contains"). One match is
    selected; several are offered as quick replies (`tournamentAmbiguous`, `{query}`); none keeps asking
    (`tournamentNotFound`, `{query}`) with the recent tournaments offered again.
- The `registrations` greeting offers the 3 most recent tournaments (`recentTournaments`: start date descending, then
  creation) plus "Other". Without tournaments the greeting has no options. When the tournaments arrive after the
  greeting, and the user has not answered yet, the greeting gets its options.
- Other contexts (`players`, `tournaments`, `general`) keep the greeting without options and the keyword replies.

## Stored conversation (S2)

- Each conversation is kept in `localStorage` per signed-in user and context through `ChatHistoryService`
  (`core/services/chat-history.service.ts`), key `zh.chatbot.v1.<userId>.<context>`. Leaving the screen and coming back
  restores the messages, the quick replies of the latest assistant message, the chosen tournament
  (`selectedTournamentId`) and a pending "type the tournament name" question. Restoring does not emit
  `tournamentSelected` again.
- Only the latest `CHAT_HISTORY_LIMIT` (50) messages are stored, and only the chat text, timestamps and quick replies.
- Nothing is stored without a session or while impersonating (`realUser().id !== currentUser().id`); if the identity
  or the context changes while the component lives, it starts a new conversation instead of carrying the old one.
- The header button "New conversation" (`chatbot.chat.newConversation`, `data-action="new-conversation"`, disabled
  while the assistant is typing) forgets the stored conversation and starts again from the greeting.
- `AuthService.logout()` removes every stored conversation (`clearAllChatHistory`, every `zh.chatbot.*` key).
- Malformed or older-version entries read as no conversation; bump `CHAT_HISTORY_VERSION` when the shape changes.

## Dependencies

`I18nService`, `AuthService` (real and effective user), `ChatHistoryService`, `TranslatePipe`, `FormsModule`. Listens to the window events `zh-open-chatbot` (open with an optional
pre-filled message).

## Accessibility notes

Header buttons carry translated `aria-label`s; quick replies are native `button type="button"` elements with visible
text and a focus ring; the group has a translated `aria-label`.

## i18n notes

Keys under `chatbot.*` (`chatbot.quickReplies.label`, `chatbot.registrations.*`), in es, en and pt. Placeholders
`{name}` and `{query}` are interpolated in the component.

## Theming notes

Only semantic `--zh-*` tokens. Quick replies use the primary color outline; "Other" a dashed neutral outline.

## Reuse guidance

Pass the page's tournaments through `tournaments` and react to `tournamentSelected`; do not inject page services into
the bubble. New option kinds extend `ChatQuickReply.kind` and `selectQuickReply`.

## Tests

`chatbot-bubble.component.spec.ts`: recent-tournament order, greeting options and their group label, late tournaments,
choosing a tournament, "Other" then typed name (accent insensitive), several matches, no match, players context
unchanged, no tournaments; stored conversation: restore with quick replies and pending question, per context, per
user, nothing stored anonymously or while impersonating, 50-message cap, "New conversation", malformed entry.
