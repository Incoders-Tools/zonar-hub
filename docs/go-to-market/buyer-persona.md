# Buyer Persona: Zonar Hub

> **Status: hypothesis draft (2026-12-28). 0 interviews.** Every answer below is a guess to validate or discard in problem interviews. Mark a field **validated** only with interview evidence. Template and definitions: handbook `templates/buyer-persona.md` and `handbook/go-to-market.md`.

## Product

- **Product:** Zonar Hub, the tournament builder for any competition with rules.
- **Last updated:** 2026-12-28
- **Evidence:** none yet. Sources so far: the product [README](../../README.md) and the owner's description.

## Value proposition (hypothesis)

> For **tournament organizers** who **manage registrations, draws, courts, players' availability, and results by hand in spreadsheets and group chats**, **Zonar Hub** lets them **run the whole tournament from registration to final, with the draw and standings built automatically as they load data**, unlike **spreadsheets, WhatsApp groups, and hand-drawn brackets**.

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
| Role / who they are | The person who sets up the tournament, takes registrations, builds the draw, assigns courts and times, and publishes results |
| User, buyer, or both | Both for independent organizers; for clubs the buyer may be the owner or manager |
| Job to be done | "Run my tournament from registration to final without spending my nights on spreadsheets and messages" |
| Top three pains (in their words) | To hear in interviews. Guesses: collecting registrations and payments from chats; building fair zones and brackets by hand; rescheduling matches when courts or players are unavailable |
| Current workaround | Spreadsheets, WhatsApp groups, paper, generic apps |
| What triggers them to look for a solution now | Season start; a tournament with more entries than usual; complaints about mistakes or delays in results |
| Objections before buying | Price; learning time; "players will not sign up in another app"; trust in an automatic draw; losing control of adjustments |
| Willingness to pay | Unknown. Ask how they charge players and what a tournament earns |
| What success looks like for them | Fewer messages and hours; no draw or schedule mistakes; players follow results by themselves |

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

**Problem-signal search phrases** (Spanish, to test): "cómo armar un torneo de pádel", "planilla excel torneo", "armar zonas y cruces", "fixture torneo amateur", "app para organizar torneos", "cuadro de torneo eliminatorio".

## Acquisition hypotheses to test

| Hypothesis | Notes |
|------------|-------|
| **Free draw generator → paid management** | Issue #1 already describes a free public draw generator ("build my grilla for free") that gives away construction and keeps management in the paid backoffice. This is the handbook's free-tool funnel; measure generator users → sign-ups → paying organizers |
| **Results bot as differentiator** | A planned Telegram or WhatsApp bot to load match results by voice or text. Ask organizers how they collect results today before building it |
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

- [ ] 10+ interviews with segment A or B organizers.
- [ ] One segment chosen as primary, with evidence.
- [ ] Top pains repeat across interviews, recorded in their own words.
- [ ] At least a few organizers asked for access or offered to pay.
- [ ] Persona reviewed after the private beta.
