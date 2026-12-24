import { Component, ElementRef, Injector, afterNextRender, computed, effect, inject, input, output, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { map } from 'rxjs';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { FormShellComponent } from '../../../../../shared/components/form-shell/form-shell.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { ZhOptionCard, ZhOptionCardsComponent } from '../../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { FieldHintComponent } from '../../../../../shared/components/field-hint/field-hint.component';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { NotificationService } from '../../../../../core/services/notification.service';
import {
  CreateOrganizationApiKeyRequest,
  CreatedOrganizationApiKey,
  ORGANIZATION_API_KEY_NAME_MAX_LENGTH,
  ORGANIZATION_API_KEY_SCOPES,
  OrganizationApiKeyScope
} from '../../../../../core/models';

let nextId = 0;

/**
 * Dialog of a new organization API key (S2). First a form (name and scopes); once the page passes the `created` key it
 * shows the full key, the only time it is ever shown, with a copy button and a warning. In that step only the explicit
 * "I saved it" button closes the dialog, so a stray click or Escape cannot lose the key.
 */
@Component({
  selector: 'app-api-key-create-dialog',
  standalone: true,
  imports: [ReactiveFormsModule, MatIcon, TranslatePipe, AsyncButtonComponent, FormShellComponent, ZhFormActionsComponent, ZhOptionCardsComponent, FieldHintComponent],
  templateUrl: './api-key-create-dialog.component.html',
  styleUrl: './api-key-create-dialog.component.scss'
})
export class ApiKeyCreateDialogComponent {
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** The page is creating the key: the form is locked and the submit spinner shows. */
  readonly saving = input(false);
  /** Translation key of the last create failure, shown inside the dialog. */
  readonly errorKey = input<string | null>(null);
  /** The created key with its secret: switches the dialog to the one-time display. */
  readonly created = input<CreatedOrganizationApiKey | null>(null);

  readonly submitted = output<CreateOrganizationApiKeyRequest>();
  /** Cancel in the form step, or "I saved it" in the key step. */
  readonly closed = output<void>();

  readonly idPrefix = `api-key-dialog-${nextId++}`;
  readonly nameMaxLength = ORGANIZATION_API_KEY_NAME_MAX_LENGTH;
  readonly copied = signal(false);

  readonly form = new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(ORGANIZATION_API_KEY_NAME_MAX_LENGTH), Validators.pattern(/\S/)]
    }),
    scopes: new FormControl<string[]>([...ORGANIZATION_API_KEY_SCOPES], { nonNullable: true, validators: [Validators.required] })
  });

  private readonly formValid = toSignal(this.form.statusChanges.pipe(map(() => this.form.valid)), { initialValue: this.form.valid });

  readonly canSubmit = computed(() => this.formValid() && !this.saving());

  readonly scopeOptions = computed<ZhOptionCard[]>(() =>
    ORGANIZATION_API_KEY_SCOPES.map(scope => ({
      value: scope,
      label: this.i18n.translate(`adminIntegrations.scopes.${scope}.label`),
      description: this.i18n.translate(`adminIntegrations.scopes.${scope}.description`),
      icon: scope === 'results:write' ? 'scoreboard' : 'visibility',
      iconSource: 'material' as const
    })));

  constructor() {
    // The focus starts on the name, then moves to the key once it is created (read and copied from there).
    effect(() => {
      const field = this.created() ? 'secret' : 'name';
      afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(`[data-field="${field}"]`)?.focus(), { injector: this.injector });
    });
  }

  nameInvalid(): boolean {
    const control = this.form.controls.name;
    return control.invalid && (control.dirty || control.touched);
  }

  scopesInvalid(): boolean {
    const control = this.form.controls.scopes;
    return control.invalid && (control.dirty || control.touched);
  }

  submit(): void {
    if (!this.canSubmit() || this.created()) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    this.submitted.emit({ name: value.name.trim(), scopes: value.scopes as OrganizationApiKeyScope[] });
  }

  /** Overlay click and Escape cancel the form only; the key step needs the explicit button. */
  dismiss(): void {
    if (this.created() || this.saving()) return;
    this.closed.emit();
  }

  close(): void {
    this.closed.emit();
  }

  async copy(): Promise<void> {
    const created = this.created();
    if (!created) return;
    try {
      await navigator.clipboard.writeText(created.key);
      this.copied.set(true);
      this.notifications.success('adminIntegrations.secret.copied');
    } catch {
      this.notifications.error('adminIntegrations.secret.copyError');
    }
  }

  selectKey(event: Event): void {
    (event.target as HTMLInputElement).select();
  }
}
