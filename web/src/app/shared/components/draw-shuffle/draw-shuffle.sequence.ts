import { DrawMatch, DrawParticipant, DrawPhase, DrawSlot, TournamentDraw } from '../../../core/models';

/** One folded paper of the draw: a participant, its label as the draw shows it and the placement announcement. */
export interface DrawShufflePaper {
  /** Draw-local participant id; also the `data-draw-slot` value of its slot. */
  id: string;
  /** Pair, team or player name exactly as the draw shows it (the participant's display name). */
  label: string;
  /** Spoken when the paper lands, e.g. "Los Halcones al grupo A". */
  announcement: string;
}

/** Times of one run (ms from its start). */
export interface DrawShuffleTimeline {
  /** Papers shuffling in the bowl before the first one is drawn. */
  shuffleMs: number;
  /** Between two consecutive landings. */
  gapMs: number;
  /** One paper's trip from the bowl to its slot (it unfolds on the way). */
  flightMs: number;
  /** Whole run, the final settle included. */
  totalMs: number;
}

export type DrawShuffleTranslate = (key: string) => string;

const SHUFFLE_MS = 1500;
const CAP_MS = 12000;
const MAX_GAP_MS = 700;
const MIN_FLIGHT_MS = 240;
const MAX_FLIGHT_MS = 650;
/** After the last landing: the paper fades into its slot. */
export const DRAW_SHUFFLE_SETTLE_MS = 200;

/**
 * Timeline for `count` papers: 1.5 s of shuffle, then one landing every 700 ms at most, faster as the count grows so
 * the whole run stays within 12 s (16 papers land ~640 ms apart, 24 ~420 ms, 64 ~150 ms).
 */
export function drawShuffleTimeline(count: number): DrawShuffleTimeline {
  const papers = Math.max(0, Math.floor(count));
  const available = CAP_MS - SHUFFLE_MS - MAX_FLIGHT_MS - DRAW_SHUFFLE_SETTLE_MS;
  const gapMs = papers <= 1 ? MAX_GAP_MS : Math.min(MAX_GAP_MS, Math.floor(available / (papers - 1)));
  const flightMs = Math.round(Math.min(MAX_FLIGHT_MS, Math.max(MIN_FLIGHT_MS, gapMs * 1.1)));
  const totalMs = papers === 0 ? 0 : SHUFFLE_MS + (papers - 1) * gapMs + flightMs + DRAW_SHUFFLE_SETTLE_MS;
  return { shuffleMs: SHUFFLE_MS, gapMs, flightMs, totalMs };
}

function interpolate(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

/** The name the draw shows: the display name (team name, pair "A / B", player), else the members. */
function labelOf(participant: DrawParticipant): string {
  return participant.displayName.trim() || participant.members.join(' / ');
}

function participantOf(slot: DrawSlot): string | null {
  return slot.kind === 'participant' ? slot.participantId ?? null : null;
}

interface Placement {
  id: string;
  key: string;
  params: Record<string, string | number>;
}

/** Group tables in zone order, each in the order of its rows (standings, else the group's participants). */
function groupPlacements(phase: DrawPhase): Placement[] {
  return (phase.groups ?? []).flatMap(group => {
    const ids = group.standings.length > 0 ? group.standings.map(standing => standing.participantId) : group.participantIds;
    return ids.map(id => ({ id, key: 'adminDraw.animation.toGroup', params: { group: group.id } }));
  });
}

/** Matches in order (round, then match), home before away; byes and undecided slots are skipped. */
function matchPlacements(matches: DrawMatch[]): Placement[] {
  return matches.flatMap(match => [match.home, match.away]
    .map(participantOf)
    .filter((id): id is string => id != null)
    .map(id => ({ id, key: 'adminDraw.animation.toMatch', params: { match: match.number } })));
}

function phasePlacements(phase: DrawPhase): Placement[] {
  switch (phase.kind) {
    case 'groupStage':
      return groupPlacements(phase);
    case 'roundRobin': {
      const table = phase.groups?.[0]?.standings ?? [];
      if (table.length > 0) {
        return table.map((standing, index) => ({ id: standing.participantId, key: 'adminDraw.animation.toTable', params: { position: index + 1 } }));
      }
      return phase.rounds.flatMap(round => matchPlacements(round.matches));
    }
    default:
      return phase.rounds.flatMap(round => matchPlacements(round.matches));
  }
}

/**
 * Papers of a draw in slot order, the order the grid shows the slots: zone by zone and row by row for groups, table rows
 * for a round robin, first-round matches top to bottom (home, then away) for a knockout. Each participant is drawn once,
 * at its first slot; byes and empty slots have no paper.
 */
export function drawShufflePapers(draw: TournamentDraw, translate: DrawShuffleTranslate): DrawShufflePaper[] {
  const participants = new Map(draw.participants.map(participant => [participant.id, participant]));
  const placed = new Set<string>();
  const papers: DrawShufflePaper[] = [];
  for (const placement of draw.phases.flatMap(phasePlacements)) {
    const participant = participants.get(placement.id);
    if (!participant || placed.has(placement.id)) continue;
    placed.add(placement.id);
    const label = labelOf(participant);
    papers.push({ id: participant.id, label, announcement: interpolate(translate(placement.key), { ...placement.params, name: label }) });
  }
  return papers;
}

/**
 * Slot of a paper inside the rendered grid: the earliest, in document order, of an element marked
 * `data-draw-slot="<id>"`, a name carrying the label as its title (match cards) or a table row header with the label
 * (group and round-robin tables). Slots in `used` are taken by an earlier paper.
 */
export function findDrawSlotTarget(root: ParentNode, paper: DrawShufflePaper, used: ReadonlySet<Element>): HTMLElement | null {
  const candidates: HTMLElement[] = [];
  root.querySelectorAll<HTMLElement>('[data-draw-slot]').forEach(element => {
    if (element.getAttribute('data-draw-slot') === paper.id) candidates.push(element);
  });
  root.querySelectorAll<HTMLElement>('[title]').forEach(element => {
    if (element.getAttribute('title') === paper.label) candidates.push(element);
  });
  root.querySelectorAll<HTMLElement>('th[scope="row"]').forEach(element => {
    if (element.textContent?.trim() === paper.label) candidates.push(element);
  });
  const free = candidates.filter(element => !used.has(element));
  free.sort((a, b) => (a === b ? 0 : a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING ? -1 : 1));
  return free[0] ?? null;
}

/** Seeded random numbers in [0, 1) (mulberry32 over a string hash): the same draw shuffles the same way. */
export function drawShuffleRandom(seed: string): () => number {
  let state = 2166136261;
  for (let index = 0; index < seed.length; index++) {
    state = Math.imul(state ^ seed.charCodeAt(index), 16777619);
  }
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let value = Math.imul(state ^ (state >>> 15), 1 | state);
    value = (value + Math.imul(value ^ (value >>> 7), 61 | value)) ^ value;
    return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
  };
}

/** False under `prefers-reduced-motion: reduce` or without the Web Animations API: the grid shows at once. */
export function drawShuffleMotionAllowed(): boolean {
  if (typeof window === 'undefined' || typeof Element === 'undefined' || typeof Element.prototype.animate !== 'function') {
    return false;
  }
  return !(typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
}
