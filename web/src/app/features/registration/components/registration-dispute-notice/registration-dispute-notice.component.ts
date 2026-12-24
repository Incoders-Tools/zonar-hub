import { Component, computed, inject, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicOrganization } from '../../../../core/models';

/** One way to reach the organizer, from the public organization profile only. */
export interface DisputeContact {
  kind: 'email' | 'whatsapp';
  href: string;
  icon: string;
  /** Visible text: the address, or "WhatsApp". */
  text: string;
  /** Accessible name with the organization name. */
  label: string;
  newTab: boolean;
}

let nextId = 0;

/**
 * Short notice for a player registered without their agreement (`odd/tasks/registration-and-admin-polish.md`, S3):
 * contact the organizer, who can cancel the registration and free the players. It shows the organization's public
 * email and WhatsApp when its public profile carries them (`PublicOrganization.links`), else only the advice.
 * Used on the wizard result and on the registration panel of the public tournament page.
 */
@Component({
  selector: 'app-registration-dispute-notice',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './registration-dispute-notice.component.html',
  styleUrl: './registration-dispute-notice.component.scss'
})
export class RegistrationDisputeNoticeComponent {
  private readonly i18n = inject(I18nService);

  /** Public profile of the tournament's organization; null when it has none. */
  readonly organization = input<PublicOrganization | null>(null);
  /** `hero` sits on the dark glass registration panel of the tournament page; `surface` on a regular card. */
  readonly tone = input<'surface' | 'hero'>('surface');
  readonly titleId = `rdn-title-${nextId++}`;

  readonly contacts = computed<DisputeContact[]>(() => {
    const organization = this.organization();
    this.i18n.locale();
    if (!organization) return [];
    const name = organization.displayName;
    const contacts: DisputeContact[] = [];
    const email = organization.links.contactEmail?.trim();
    if (email) {
      contacts.push({
        kind: 'email', href: `mailto:${email}`, icon: 'mail', text: email, newTab: false,
        label: this.i18n.translate('publicOrganization.links.email').replace('{name}', name)
      });
    }
    // Same rule as the public organization card: the digits of the stored number make the wa.me link.
    const digits = organization.links.whatsappPhone?.replace(/\D/g, '');
    if (digits) {
      contacts.push({
        kind: 'whatsapp', href: `https://wa.me/${digits}`, icon: 'chat', text: 'WhatsApp', newTab: true,
        label: this.i18n.translate('publicOrganization.links.whatsapp').replace('{name}', name)
      });
    }
    return contacts;
  });
}
