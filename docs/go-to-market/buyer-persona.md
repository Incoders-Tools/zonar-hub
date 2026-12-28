# Buyer Persona: Zonar Hub

> **Status: partially validated (2026-12-28).** The owner reports completed organizer interviews; the number of interviews and the segments interviewed are not recorded yet. Fields marked **validated** come from those interviews; everything else is still a hypothesis. Template and definitions: handbook `templates/buyer-persona.md` and `handbook/go-to-market.md`.

## Product

- **Product:** Zonar Hub, the tournament builder for any competition with rules.
- **Last updated:** 2026-12-28
- **Evidence:** owner's organizer interviews (summary in [interview findings](#interview-findings)); the product [README](../../README.md); the owner's description. Record the interview count and segments when available.

## Interview findings

Source: owner's interviews with tournament organizers, reported 2026-12-28.

1. **Organizers run tournaments on spreadsheets** ("planillas"). The people who keep them are called **"planilleros"**. Use this word in copy and searches.
2. **Building the grid is hard** because of court and player availability.
3. **Keeping the grid up to date is tedious**: after building it, they keep updating it as matches are played.
4. **They also update social media** with the tournament status, as a second, manual job on top of the spreadsheet.
5. **Opportunity:** a grid that can be captured as an image (screenshot or export) ready for social media would remove that second job.

## Value proposition (validated pains, wording to test)

> For **tournament organizers and planilleros** who **build grids around court and player availability, keep spreadsheets updated match after match, and post the tournament status on social media by hand**, **Zonar Hub** lets them **load results once and get the grid, standings, and a ready-to-share image updated automatically**, unlike **spreadsheets, WhatsApp groups, and hand-made social posts**.

## Segments to test

The README names organizers and clubs, venues and sports complexes, and players and teams. Players use the product, but the hypothesis is that **organizers and venues pay**. Interview each segment and keep the one with the most frequent pain and budget.

| # | Segment | Why it may fit | Main doubt |
|---|---------|----------------|------------|
| A | Club or venue staff running weekly padel, tennis, or football tournaments | Runs tournaments often; manages courts; tournaments are revenue | Do they already use a club management system with tournaments? |
| B | Independent league or tournament organizers (amateur football, padel circuits) | Tournament organizing is their business; many entries | Budget and willingness to pay per tournament or per month |
| C | Organizers of card, board, or esports tournaments (truco, poker, chess, esports cups) | Rules vary; few tools cover them | Lower budget; often volunteers |
| D | School, company, or community sports events | Occasional large events | Infrequent; buyer is often an institution with slow decisions |

## ICP (hypothesis)

| Field | Answer |
|-------|--------|
| Segment / industry | Amateur sports and games: clubs, venues, league organizers (segments A and B first) |
| Size (people, revenue) | One to five people organizing; several tournaments per month |
| Geography and language | Spanish-speaking first; the product vocabulary (zonas, cruces, grilla, truco) points to Argentina. To validate |
| Tools they already use | Spreadsheets, WhatsApp groups, paper or image brackets, possibly club management software |
| Budget available for this problem | Unknown. Ask what they pay today for software, courts, or help |

## Persona (hypothesis: segment A or B organizer)

| Field | Answer |
|-------|--------|
| Role / who they are | **Validated:** the organizer or "planillero" who keeps the tournament spreadsheet; builds the grid, assigns courts and times, updates results, and posts the status on social media |
| User, buyer, or both | Both for independent organizers; for clubs the buyer may be the owner or manager |
| Job to be done | "Run my tournament from registration to final without spending my nights on spreadsheets and messages" |
| Top three pains (in their words) | **Validated:** (1) building the grid around court and player availability; (2) updating the spreadsheet grid as the tournament advances; (3) updating social media with the tournament status. Still a guess: collecting registrations and payments from chats |
| Current workaround | **Validated:** spreadsheets ("planillas") plus manual social media posts. Still a guess: WhatsApp groups, paper, generic apps |
| What triggers them to look for a solution now | Season start; a tournament with more entries than usual; complaints about mistakes or delays in results |
| Objections before buying | Price; learning time; "players will not sign up in another app"; trust in an automatic draw; losing control of adjustments |
| Willingness to pay | Unknown. Ask how they charge players and what a tournament earns |
| What success looks like for them | Fewer hours updating spreadsheets and posts; no draw or schedule mistakes; players follow results by themselves; a shareable image of the tournament status in one step |

## Where to find them (hypotheses)

| Channel | Specific places |
|---------|-----------------|
| X | Probably weak for this persona; test before investing. Useful for building in public |
| Reddit / forums | Sport-specific communities; low priority for Spanish-speaking amateur organizers |
| LinkedIn | Venue and sports-complex owners and managers |
| WhatsApp / Telegram / communities | Player and organizer groups; tournament announcement groups |
| Instagram / Facebook | Club and tournament accounts that publish fixtures and results; local league groups |
| Search | See phrases below |
| Competitor reviews | Tournament and club management apps the organizers mention in interviews |
| In person | Clubs and venues on tournament days |

**Problem-signal search phrases** (Spanish, to test): "planillero torneo", "planilla de torneo", "cómo armar un torneo de pádel", "planilla excel torneo", "armar zonas y cruces", "fixture torneo amateur", "app para organizar torneos", "cuadro de torneo eliminatorio".

## Acquisition hypotheses to test

| Hypothesis | Notes |
|------------|-------|
| **Free draw generator → paid management** | Issue #1 already describes a free public draw generator ("build my grilla for free") that gives away construction and keeps management in the paid backoffice. This is the handbook's free-tool funnel; measure generator users → sign-ups → paying organizers |
| **Shareable grid image** | Interviews show organizers post the tournament status on social media by hand. An image of the grid ready for social media both saves that job and puts Zonar Hub in front of every follower of the tournament; add a discreet "made with Zonar Hub" mark and measure visits from it |
| **Results bot as differentiator** | A planned Telegram or WhatsApp bot to load match results by voice or text. It attacks the validated "keep the spreadsheet updated" pain; ask how results reach the planillero today (chat, paper, phone) to choose the channel |
| **Players as a distribution loop** | Every tournament has a public page that players share; test a "Organize your own tournament with Zonar Hub" CTA on it |
| **Concierge setup for first clubs** | Set up the first tournaments ourselves to learn onboarding |

## Interview script

Use the handbook's problem interview script, replacing *[job]* with "organize a tournament". Add these questions:

1. How do players sign up and pay today?
2. How do you build the zones and brackets? How long does it take?
3. What happens when a court or a player is not available?
4. How do you collect and publish match results?
5. What software do you pay for today, and how much?

## Validation status

- [x] Organizer interviews done (owner, 2026-12-28).
- [ ] Interview count and segments recorded (target: 10+ with segment A or B organizers).
- [ ] One segment chosen as primary, with evidence.
- [x] Top pains identified in organizers' own words (planillas, planilleros, updating grids and social media).
- [ ] Top pains confirmed as repeating across a recorded number of interviews.
- [ ] At least a few organizers asked for access or offered to pay.
- [ ] Persona reviewed after the private beta.
