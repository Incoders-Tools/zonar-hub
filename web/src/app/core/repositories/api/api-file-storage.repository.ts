import { Injectable } from '@angular/core';
import {
  FileStorageRepository,
  ImageTransformOptions,
  StorageBucket
} from '../file-storage.repository';

/**
 * Lightweight FE-only storage stub. File storage is not implemented in the API
 * yet, so the file stays in memory and the UI receives a Data URL it can render;
 * flows that already wired image upload keep working.
 */
@Injectable({ providedIn: 'root' })
export class ApiFileStorageRepository implements FileStorageRepository {
  async upload(_bucket: StorageBucket, _path: string, file: File): Promise<string> {
    return await this.readAsDataUrl(file);
  }

  async delete(_bucket: StorageBucket, _path: string): Promise<void> {
    // No-op: nothing persisted server-side until the upload endpoint exists.
  }

  buildTransformUrl(url: string, _options: ImageTransformOptions): string {
    return url;
  }

  private readAsDataUrl(file: File): Promise<string> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(reader.result as string);
      reader.onerror = () => reject(reader.error ?? new Error('common.unexpectedError'));
      reader.readAsDataURL(file);
    });
  }
}
