import { AfterViewInit, Component, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { I18nService } from '../../../../../core/i18n/i18n.service';

export const IMPERSONATION_REASON_MAX_LENGTH = 500;

/**
 * Confirms "Ingresar como" for a user: shows who, which role and organization, and how long the session lasts, and
 * requires the reason that the API records in the audit log. The parent starts the session and owns `loading`.
 */
@Component({
  selector: 'app-impersonate-user-dialog',
  standalone: true,
  imports: [ReactiveFormsModule, TranslatePipe, AsyncButtonComponent, ZhFormActionsComponent],
  templateUrl: './impersonate-user-dialog.component.html',
  styleUrl: './impersonate-user-dialog.component.scss'
})
export class ImpersonateUserDialogComponent implements AfterViewInit {
  private readonly i18n = inject(I18nService);
  private readonly reasonInput = viewChild<ElementRef<HTMLTextAreaElement>>('reasonInput');

  readonly targetName = input.required<string>();
  readonly roleLabel = input('');
  readonly organizationName = input('');
  /** Session length enforced by the API. */
  readonly minutes = input(30);
  readonly loading = input(false);

  readonly confirmed = output<string>();
  readonly cancelled = output<void>();

  readonly reason = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.pattern(/\S/), Validators.maxLength(IMPERSONATION_REASON_MAX_LENGTH)]
  });

  private readonly reasonStatus = toSignal(this.reason.statusChanges, { initialValue: this.reason.status });
  readonly canConfirm = computed(() => this.reasonStatus() === 'VALID');

  readonly message = computed(() =>
    this.i18n.translate('admin.impersonation.confirmBody')
      .replace('{{targetName}}', this.targetName())
      .replace('{{role}}', this.roleLabel() || '—')
      .replace('{{tenant}}', this.organizationName() || '—')
      .replace('{{minutes}}', String(this.minutes())));

  /** Errors show after the field is left or a confirmation is attempted, not while the user starts typing. */
  readonly reasonTouched = signal(false);

  readonly errorKey = computed(() => {
    this.reasonStatus();
    if (!this.reasonTouched() || !this.reason.errors) return null;
    return this.reason.errors['maxlength'] ? 'admin.impersonation.errors.reasonTooLong' : 'common.required';
  });

  ngAfterViewInit(): void {
    // The reason is the only field, so keyboard and screen reader users land on it.
    this.reasonInput()?.nativeElement.focus();
  }

  onConfirm(): void {
    this.reasonTouched.set(true);
    if (!this.canConfirm() || this.loading()) return;
    this.confirmed.emit(this.reason.value.trim());
  }

  onCancel(): void {
    if (!this.loading()) {
      this.cancelled.emit();
    }
  }
}
