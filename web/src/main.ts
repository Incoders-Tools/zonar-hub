import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { AppComponent } from './app/app.component';
import { installChunkLoadRecovery } from './app/core/services/chunk-load-recovery';

// A tab opened before a deploy loads the new version when one of its old lazy chunks is gone.
installChunkLoadRecovery();

bootstrapApplication(AppComponent, appConfig).catch((err) => console.error(err));
