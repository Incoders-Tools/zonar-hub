# Production review round 3

UI consistency and draw usability from the owner's third production review (2026-12-23).
Branch per slice from `dev` → PR into `dev` → promotion to `main` deploys (Railway push deploys are broken; deploy with
`railway redeploy --service api|web --from-source --yes` and confirm the commit).

## Specs

- **S1** "Desalineado el pill" (screenshot: registrations Importer, the "Torneo seleccionado" pill is not aligned with the "Seleccioná el torneo" select).
- **S2** "Cuando hablo con el agente IA de inscripciones o cualquier otro si salgo y vuelvo a esa pantalla pierdo el progreso. Deberia recuperar siempre lo ultimo hablado."
- **S3** "Mejorar esteticamente los cards de la vista de cards" (screenshot: tournament card with title, status badge, "Complejo:", "Inicio:/Fin:", "Máx. parejas: ∞", and actions Editar, Grilla, Compartir, Eliminar wrapping onto two lines).
- **S4** "Los cuadros deberian poder seleccionarse mediante los headers de R32, R16 etc ademas de mover hacia derecha o izquierda"
- **S5** "Desde publicar grilla me lleva a otro lugar que la url del torneo?"
- **S6** "Permitir minimizar los participantes y mejorar los checks" (screenshot: draw planner "Participantes" table and the checkboxes "Jugar partido por el tercer puesto", "Tercer set como super tie-break a 10").
- **S7** "Cuando agrega participante automaticamente debe posicionar el cursor en el primer campo jugador 1."
- **S8** "Si mejoramos la vista de cards las mejoramos como componente general, es decir global a todo el sistema porque se usa en todo el sitio."
- **S9** "En el menu lateral cuando abro sistema y catalogo a la vez se desalinea todo" (screenshot: "ENTIDADES AUXILIARES" wraps onto two centered lines and its chevron and children are misaligned).
- **S10** "Desalineados los information de conjuntos de reglas y maximo de parejas, y cuando es mas de 1 renglon podemos ponerlo quiza o colapsado o en un \"i\" toogleable [...] ademas se encuentra muy pegado el enlace publico a la leyenda." (screenshot: tournament form hints under Perfil de elegibilidad, Conjunto de reglas, Máximo de parejas, Mostrar públicamente; Enlace público box right under the legend)
- **S11** "Existen diferentes botones que debemos alinear y dejar todo el sistema identico de crear, editar, actualizar, cancelar [...] unifiquemos" (screenshots: three forms with different Cancelar/Crear styles: outline vs filled muted cancel, disabled Crear pale green vs dark green with faded text)

## Tasks

- [x] T1 (S11) One form-actions pattern for the whole app (primary create/update/save, outline cancel, identical disabled/loading states, order and spacing) — worker R3A — commit: see L3
- [x] T2 (S3, S8) Global list/grid card component redesign adopted by every card view — worker R3B — commit: see L3
- [x] T3 (S4, S5, S6, S7) Bracket round headers selectable; publish link = tournament public URL; collapsible participants and switches for draw options; focus Jugador 1 on add — worker R3C — commit: see L3
- [x] T4 (S1, S2, S9, S10) Importer pill alignment; assistant conversations persist per user and context; sidebar nested groups aligned; tournament form hints aligned with long hints behind an info toggle and spacing before the public link — worker R3D — commit: see L3

## Log

- **L1** (user, original request) "1. Desalineado el pill [screenshot] 2. Cuando hablo con el agente IA de inscripciones o cualquier otro si salgo y vuelvo a esa pantalla pierdo el progreso. Deberia recuperar siempre lo ultimo hablado. 3. Mejorar esteticamente los cards de la vista de cards [screenshot] 4. Los cuadros deberian poder seleccionarse mediante los headers de R32, R16 etc ademas de mover hacia derecha o izquierda [screenshot] 5. Desde publicar grilla me lleva a otro lugar que la url del torneo? [screenshot] 6. Permitir minimizar los participantes y mejorar los checks [screenshot] 7. Cuando agrega participante automaticamente debe posicionar el cursor en el primer campo jugador 1. 8. Si mejoramos la vista de cards las mejoramos como componente general, es decir global a todo el sistema porque se usa en todo el sitio. 9. En el menu lateral cuando abro sistema y catalogo a la vez se desalinea todo [screenshot] 9. Desalineados los information de conjuntos de reglas y maximo de parejas, y cuando es mas de 1 renglon podemos ponerlo quiza o colapsado o en un \"i\" toogleable [screenshot] ademas se encuentra muy pegado el enlace publico a la leyenda. 10. Existen diferentes botones que debemos alinear y dejar todo el sistema identico de crear, editar, actualizar, cancelar mira: 1 caso que encuentro [screenshots] unifiquemos"
- **L2** (decision, S5) The published-draw link is the tournament's public URL `/tournaments/<slug>` (the same link shown in the tournament form); the public tournament page already has the Cuadros tab. "Abrir" opens it on that tab if the page supports a tab parameter.
- **L3** (evidence) Four workers in isolated worktrees, integrated on `feature/production-review-round-3` without conflicts: `feat(web)` cards T2, `feat(web)` bracket/draw T3, `feat(web)` polish T4, `feat(web)` form actions T1, plus `docs(web)` updating the card-view contract in `web/.github`. Integrated checks: web 1690 tests, production build OK (API unchanged). Choices: round selector is a row of round buttons above the bracket bar (the bar shows only visible rounds); the published-draw link opens `/tournaments/<slug>?tab=bracket`; long hints collapse behind an "i" toggle through `app-field-hint`, also inside every `zh-select`; assistant chats persist per real user and context (not while impersonating) and clear on logout; the importer follows the page tournament selector. Not converted to `zh-form-actions`: auth single submits, the public registration wizard, home CTAs, the session-timeout dialog, the filter panel and the guided tour. No high-risk item; no independent verifier.
