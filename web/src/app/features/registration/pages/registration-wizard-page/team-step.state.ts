import { computed, signal } from '@angular/core';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { PublicPlayerMatch, PublicTeamMatch } from '../../../../core/models';
import { ParticipantDraft, TEAM_NAME_MAX, TeamDraft, TeamSize } from './wizard-facade.service';

/** How the delegate fills the team (teams S2): searching a circuit team, the chosen one, or creating a new one. */
export type TeamMode = 'search' | 'selected' | 'create';

/** How the next member of a new team is added: from the circuit player search or typed by hand. */
export type MemberAdder = 'search' | 'manual';

/** Field limits of the API player contract (`PlayerBody`), as the slot forms. */
const NAME_MAX = 100;
const SHORT_FIELD_MAX = 40;
const EMAIL_MAX = 200;

type MemberFields = 'firstName' | 'lastName' | 'email' | 'documentId' | 'birthDate' | 'genderId' | 'categoryId';
export type MemberForm = FormGroup<{ [K in MemberFields]: FormControl<string> }>;

/**
 * State of the "Equipo" step of a teams tournament (`odd/tasks/teams.md`, S2), owned by the wizard page so it survives
 * going back and forth between the steps: the team mode, the chosen circuit team, or the name and members of a new
 * team, and the form of the member being typed. `draft` is what the submission carries.
 */
export class TeamStepState {
  readonly mode = signal<TeamMode>('search');
  readonly selectedTeam = signal<PublicTeamMatch | null>(null);
  readonly name = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(TEAM_NAME_MAX)] });
  private readonly nameValue = signal('');
  readonly members = signal<ParticipantDraft[]>([]);
  readonly adder = signal<MemberAdder>('search');
  readonly memberForm: MemberForm = newMemberForm();
  /** An "Agregar integrante" press with the typed member incomplete: its problems show. */
  readonly memberAttempted = signal(false);

  readonly draft = computed<TeamDraft | null>(() => {
    switch (this.mode()) {
      case 'selected': {
        const team = this.selectedTeam();
        return team ? { kind: 'existing', team } : null;
      }
      case 'create': return { kind: 'new', name: this.nameValue(), members: this.members() };
      default: return null;
    }
  });
  /** The new team reached the tournament's maximum: no more members can be added. */
  readonly full = computed(() => {
    const max = this.size().max;
    return max !== null && this.members().length >= max;
  });
  /** Circuit players already in the new team, which the player search lists but does not let pick again. */
  readonly excludedIds = computed(() => this.members().filter(m => m.chosen).map(m => m.chosen!.id));

  constructor(private readonly size: () => TeamSize) {
    this.name.valueChanges.subscribe(value => this.nameValue.set(value));
  }

  chooseTeam(team: PublicTeamMatch): void {
    if (team.alreadyRegistered) return;
    this.selectedTeam.set(team);
    this.mode.set('selected');
  }

  /** Back to the team search; the new team being created stays for a later "Crear equipo nuevo". */
  searchTeam(): void {
    this.selectedTeam.set(null);
    this.mode.set('search');
  }

  createTeam(): void {
    this.selectedTeam.set(null);
    this.mode.set('create');
  }

  addChosen(player: PublicPlayerMatch): void {
    if (this.full() || player.alreadyRegistered || this.excludedIds().includes(player.id)) return;
    this.members.update(members => renumber([...members, { ...emptyMember(), chosen: player }]));
  }

  openManual(): void {
    this.adder.set('manual');
  }

  /** Closes the typed member without adding it; its data is cleared. */
  closeManual(): void {
    this.adder.set('search');
    this.resetMemberForm();
  }

  /** Adds the typed member when its data is valid; otherwise its problems show and nothing is added. */
  addTyped(): boolean {
    if (this.full()) return false;
    if (this.memberForm.invalid) {
      this.memberAttempted.set(true);
      this.memberForm.markAllAsTouched();
      return false;
    }
    const value = this.memberForm.getRawValue();
    this.members.update(members => renumber([...members, { ...emptyMember(), ...value, chosen: null }]));
    this.closeManual();
    return true;
  }

  removeMember(slotNumber: number): void {
    this.members.update(members => renumber(members.filter(m => m.slotNumber !== slotNumber)));
  }

  /** A typed member field error shows once the field changed, was left, or "Agregar integrante" was pressed. */
  memberFieldError(field: MemberFields, error: string): boolean {
    const control = this.memberForm.controls[field];
    return control.hasError(error) && (control.dirty || control.touched || this.memberAttempted());
  }

  private resetMemberForm(): void {
    this.memberForm.reset();
    this.memberAttempted.set(false);
  }
}

function newMemberForm(): MemberForm {
  const text = (validators = [Validators.maxLength(SHORT_FIELD_MAX)]) => new FormControl('', { nonNullable: true, validators });
  return new FormGroup({
    firstName: text([Validators.required, Validators.maxLength(NAME_MAX)]),
    lastName: text([Validators.required, Validators.maxLength(NAME_MAX)]),
    email: text([Validators.email, Validators.maxLength(EMAIL_MAX)]),
    documentId: text(),
    birthDate: text([]),
    genderId: text([]),
    categoryId: text([])
  });
}

function emptyMember(): ParticipantDraft {
  return {
    slotNumber: 0, chosen: null, firstName: '', lastName: '', email: '', phone: '', documentId: '', birthDate: '',
    genderId: '', categoryId: '', club: ''
  };
}

/** Members are numbered by position, 1..n. */
function renumber(members: ParticipantDraft[]): ParticipantDraft[] {
  return members.map((member, i) => ({ ...member, slotNumber: i + 1 }));
}

/**
 * The member counter of a new team: "3 de 5–11 integrantes", "3 de 5 integrantes" when both limits match, or "3
 * integrantes (mínimo 5)" without an upper limit.
 */
export function teamCounterText(count: number, size: TeamSize, translate: (key: string) => string): string {
  const key = size.max === null ? 'registration.public.team.counter.min'
    : size.max === size.min ? 'registration.public.team.counter.exact' : 'registration.public.team.counter.range';
  return translate(key)
    .replace('{count}', String(count))
    .replace('{min}', String(size.min))
    .replace('{max}', String(size.max ?? ''));
}
