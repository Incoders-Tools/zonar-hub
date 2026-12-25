import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { FormShellComponent } from '../../../../../shared/components/form-shell/form-shell.component';
import { ZhSelectComponent, ZhSelectOption } from '../../../../../shared/components/zh-select/zh-select.component';
import { ZhSwitchComponent } from '../../../../../shared/components/zh-switch/zh-switch.component';
import {
  DrawCourt,
  ScheduleEntry,
  ScheduleMatchUpdate,
  ScheduleWarning,
  isScheduleTime,
  minutesToTime,
  timeToMinutes
} from '../../../../../core/models';
import { ScheduleMatchInfo } from '../../../../../core/services/draw-schedule-rules';

let nextId = 0;

/**
 * Places or moves one match of the schedule by hand (match scheduling, S5): court, day, start time and lock. The end
 * follows from the match duration. Rules are not enforced here: the API saves the move and returns warnings, which
 * the panel shows. A scheduled match can also be taken off the schedule. The host saves and passes back `saving`,
 * the translated `errorKey` and the warnings of the match's last move.
 */
@Component({
  selector: 'app-schedule-match-dialog',
  standalone: true,
  imports: [ReactiveFormsModule, MatIcon, TranslatePipe, AsyncButtonComponent, ZhFormActionsComponent, FormShellComponent, ZhSelectComponent, ZhSwitchComponent],
  templateUrl: './schedule-match-dialog.component.html',
  styleUrl: './schedule-match-dialog.component.scss'
})
export class ScheduleMatchDialogComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);

  readonly match = input.required<ScheduleMatchInfo>();
  /** The match's current entry, or null when it is not scheduled. */
  readonly entry = input<ScheduleEntry | null>(null);
  readonly courts = input<DrawCourt[]>([]);
  /** Days the match can be moved to, already labelled. */
  readonly days = input<ZhSelectOption[]>([]);
  /** Day preselected for a match that is not scheduled yet (the day shown in the timeline). */
  readonly defaultDate = input('');
  readonly durationMinutes = input(90);
  readonly saving = input(false);
  readonly errorKey = input<string | null>(null);
  /** Warnings of the match's last saved move. */
  readonly warnings = input<ScheduleWarning[]>([]);

  readonly submitted = output<ScheduleMatchUpdate>();
  readonly unscheduled = output<void>();
  readonly cancelled = output<void>();

  readonly idPrefix = `schedule-match-${nextId++}`;

  readonly form = new FormGroup({
    courtId: new FormControl('', { nonNullable: true }),
    date: new FormControl('', { nonNullable: true }),
    start: new FormControl('', { nonNullable: true }),
    locked: new FormControl(true, { nonNullable: true })
  });

  private readonly value = signal(this.form.getRawValue());

  readonly courtOptions = computed<ZhSelectOption[]>(() => this.courts().map(court => ({ value: court.id, label: court.name })));
  readonly isComplete = computed(() => {
    const value = this.value();
    return !!value.courtId && !!value.date && isScheduleTime(value.start);
  });
  readonly end = computed(() => {
    const start = this.value().start;
    return isScheduleTime(start) ? minutesToTime(timeToMinutes(start) + this.durationMinutes()) : '';
  });
  readonly canSubmit = computed(() => this.isComplete() && !this.saving());

  ngOnInit(): void {
    const entry = this.entry();
    this.form.setValue({
      courtId: entry?.courtId ?? '',
      date: entry?.date ?? this.defaultDate(),
      start: entry?.start ?? '',
      // A manual placement is meant to stay: it is locked unless the admin says otherwise
      locked: entry?.locked ?? true
    });
    this.value.set(this.form.getRawValue());
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.value.set(this.form.getRawValue()));
  }

  submit(): void {
    if (!this.canSubmit()) return;
    this.submitted.emit(this.form.getRawValue());
  }

  unschedule(): void {
    if (!this.saving()) this.unscheduled.emit();
  }

  cancel(): void {
    if (!this.saving()) this.cancelled.emit();
  }
}
