import { Component } from '@angular/core';

/**
 * Decorative background of the public tournament heroes (round 4 S3): a floodlit court built from the theme hero
 * gradient, with a padel court drawn in perspective (CSS and SVG only). It fills its positioned parent, is hidden
 * from assistive technology and draws its lines once on load unless the user prefers reduced motion.
 */
@Component({
  selector: 'app-public-court-backdrop',
  standalone: true,
  templateUrl: './public-court-backdrop.component.html',
  styleUrl: './public-court-backdrop.component.scss',
  host: { 'aria-hidden': 'true' }
})
export class PublicCourtBackdropComponent {}
