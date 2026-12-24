import { ChangeDetectorRef, Pipe, PipeTransform, inject } from '@angular/core';
import { I18nService } from '../../core/i18n/i18n.service';

/** `{{ 'dashboard.kpi.players' | tp: count }}` renders the `.one` or `.other` form of the key with the count in place. */
@Pipe({
  name: 'tp',
  standalone: true,
  pure: false
})
export class TranslatePluralPipe implements PipeTransform {
  private readonly i18nService = inject(I18nService);
  private readonly changeDetectorRef = inject(ChangeDetectorRef);

  transform(baseKey: string, count: number): string {
    this.changeDetectorRef.markForCheck();
    return this.i18nService.plural(baseKey, count);
  }
}
