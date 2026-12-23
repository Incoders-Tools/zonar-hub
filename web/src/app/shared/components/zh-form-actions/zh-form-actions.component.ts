import { Component } from '@angular/core';

/**
 * The one action bar for forms, panels and dialogs (S11): cancel (`app-async-button variant="outline"`) first and the
 * primary `app-async-button` last, right-aligned; `[actionsStart]` content (back, destructive) leads on the left.
 */
@Component({
  selector: 'zh-form-actions',
  standalone: true,
  host: { class: 'zh-form-actions' },
  templateUrl: './zh-form-actions.component.html',
  styleUrl: './zh-form-actions.component.scss'
})
export class ZhFormActionsComponent {}
