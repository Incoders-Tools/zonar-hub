// Guard for the single action-bar pattern (S11): every converted form, panel and dialog renders its actions through
// `zh-form-actions` with `app-async-button`, and none brings back the per-page action classes this pattern replaced.
// Inline templates (confirm dialog, player profile) are covered by their own component specs.
import { adoptionTemplates as templates } from './zh-form-actions.adoption-templates.js';

// Class names of the removed per-page action bars and cancel/save buttons.
const LEGACY_ACTION_CLASS =
  /class="[^"]*(?<![\w-])(form-actions(__cancel)?|btn-cancel|btn-save|[\w-]+__btn-(cancel|save)|[\w-]+__form-actions|form-field--actions|[\w-]+__button-group|onboarding__(actions(-right)?|back|skip-step)|match-result__(actions|cancel)|impersonate-dialog__actions|share-dialog__btn)(?![\w-])/;

describe('zh-form-actions adoption', () => {
  for (const [name, source] of templates) {
    it(`${name} uses the shared action bar`, () => {
      expect(source).toContain('<zh-form-actions');
      expect(source.match(LEGACY_ACTION_CLASS)?.[0] ?? null).toBeNull();
    });
  }
});
