# Match scheduling by court and time

Schedule a tournament's draw matches on its courts and time slots, honoring each pair's availability, and publish
day, time and court on the public tournament page. Plan written 2026-12-23; implementation waits for the owner's go-ahead.

## Specs

- **S1** Origin: "El planificador de cuadros actualmente no veo la posibilidad de generar la grilla, segun los horarios disponibles de las canchas y las parejas o los equipos, o los jugadores. Esto desde donde lo deberia realizar?"
- **S2** Court availability: "Franjas por torneo (Recomendado)" — for each tournament the admin picks days and hours per court.
- **S3** Rules: "Duración fija por partido", "Orden por ronda", "Restricciones de jugadores". On rest between matches: "El caso del descanso no es siempre asi porque en zonas de 3 parejas (cuando el torneo es en parejas) 1 de las 3 parejas va a tener que jugar 2 partidos seguidos inevitablemente."
- **S4** Pair availability at registration: "La idea es que los usuarios cuando se inscriban digan a que torneo y su horarios de disponibilidad o NO diposnibilidad para tomar el caso contrario, que eso quede en el backoffice, el admin acepta la pareja (si la conoce desde su circuito porque al conocer los jugadores saben si son de la categoria del torneo en caso que el torneo defina categoria). Y una vez aprobada la pareja ya queda como una pareja que va a formar parte del armado de la grilla de torneo por sorteo. Y luego tambien de que el usuario administrador definio los cabezas de serie (porque en los casos donde no se tienen registrados los jugadores y su ranking, los cabezas de serie si existen se definen a mano)"
- **S5** Publication: "Sí, con día, hora y cancha (Recomendado)" — visible when the draw is published; the admin can move matches by hand before publishing.

## Design (proposal)

- **Data** (one migration): `tournaments.match_duration_minutes`; `tournament_court_slots` (tournament, court, date, start, end); `tournament_registration_time_preferences` (registration, kind available|unavailable, date, start, end); a schedule per draw match (court, start, end, locked flag) stored with the draw.
- **Engine** (domain, deterministic): walk rounds in order (a match is schedulable only after the matches feeding it end); place each match in the earliest free court slot of the match duration where neither participant is unavailable (or, when a pair declared availability, inside it); rest between a pair's matches is a soft preference (prefer a gap, never block); locked matches stay; report every match it could not place and why.
- **Registration**: the public wizard and the admin "Nueva inscripción" capture availability or non-availability windows over the tournament dates; the registrations workspace shows them on each registration.
- **Admin UI**: a "Cronograma" step in the draw planner: match duration, court slots per day (quick presets), "Generar cronograma", a day/court grid with drag-to-move or edit and lock, conflicts highlighted, then publish with the draw.
- **Public**: day, time and court on each match in Cuadros/Resultados and a "Programación" list by day.

## Tasks

- [ ] T1 (S2, S3, S5) API: data model, migration, endpoints for court slots, duration and the schedule (generate, update one match, lock) — pending go-ahead
- [ ] T2 (S3) Domain scheduling engine with tests for round order, slot fit, pair restrictions, soft rest and unplaceable reports — pending go-ahead
- [ ] T3 (S4) Availability capture in public and admin registration, shown in the backoffice — pending go-ahead
- [ ] T4 (S2, S5) Draw planner "Cronograma" step (settings, generate, grid edit, lock, publish) — pending go-ahead
- [ ] T5 (S5) Public schedule display — pending go-ahead

## Log

- **L1** (user, original question and answers) "6. El planificador de cuadros actualmente no veo la posibilidad de generar la grilla, segun los horarios disponibles de las canchas y las parejas o los equipos, o los jugadores. Esto desde donde lo deberia realizar?" Answers: "Franjas por torneo (Recomendado)"; rules: "El caso del descanso no es siempre asi porque en zonas de 3 parejas (cuando el torneo es en parejas) 1 de las 3 parejas va a tener que jugar 2 partidos seguidos inevitablemente. La idea es que los usuarios cuando se inscriban digan a que torneo y su horarios de disponibilidad o NO diposnibilidad para tomar el caso contrario, que eso quede en el backoffice, el admin acepta la pareja (si la conoce desde su circuito porque al conocer los jugadores saben si son de la categoria del torneo en caso que el torneo defina categoria). Y una vez aprobada la pareja ya queda como una pareja que va a formar parte del armado de la grilla de torneo por sorteo. Y luego tambien de que el usuario administrador definio los cabezas de serie (porque en los casos donde no se tienen registrados los jugadores y su ranking, los cabezas de serie si existen se definen a mano) — selected: Duración fija por partido, Orden por ronda, Restricciones de jugadores"; publication: "Sí, con día, hora y cancha (Recomendado)".
- **L2** (evidence) Court availability UI exists in complexes but is a stub (`ApiComplexRepository.getAvailabilityByCourtId` returns `[]`); only round-robin matchday ordering exists in the domain. Approval, seeds and closing registrations already exist (public-registrations feature, deployed `bae3b8d`).
