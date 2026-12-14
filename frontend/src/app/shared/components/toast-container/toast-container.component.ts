import { Component, inject } from '@angular/core';
import { ToastService } from '../../../core/services/toast.service';
import { TfIconComponent } from '../tf-icon/tf-icon.component';

@Component({
  selector: 'app-toast-container',
  standalone: true,
  imports: [TfIconComponent],
  template: `
    @if (toastService.toasts().length > 0) {
      <div class="tf-toast-stack" aria-live="polite" aria-atomic="true">
        @for (toast of toastService.toasts(); track toast.id) {
          <div
            class="tf-toast d-flex align-items-center gap-2 px-3 py-2 shadow-lg"
            [class.tf-toast-success]="toast.tone === 'success'"
            [class.tf-toast-danger]="toast.tone === 'danger'"
            [class.tf-toast-info]="toast.tone === 'info'"
            role="status">
            <app-tf-icon
              [name]="toast.tone === 'success' ? 'check-circle-2' : toast.tone === 'danger' ? 'alert-triangle' : 'zap'"
              [size]="16" />
            <span class="small flex-grow-1">{{ toast.message }}</span>
            <button
              type="button"
              class="btn btn-link btn-sm p-0 text-secondary"
              aria-label="Dismiss notification"
              (click)="toastService.dismiss(toast.id)">
              <app-tf-icon name="x" [size]="14" />
            </button>
          </div>
        }
      </div>
    }
  `,
  styles: `
    .tf-toast-stack {
      position: fixed;
      top: 4.75rem;
      right: 1rem;
      z-index: 1090;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      max-width: min(22rem, calc(100vw - 2rem));
    }

    .tf-toast {
      background-color: rgba(255, 255, 255, 0.96);
      backdrop-filter: blur(10px);
      border: 1px solid var(--tf-border);
      border-radius: 12px;
      color: var(--tf-text-primary);
      animation: tf-fade-up 160ms cubic-bezier(0.16, 1, 0.3, 1);
    }

    .tf-toast-success {
      border-left: 3px solid var(--tf-success);
    }

    .tf-toast-danger {
      border-left: 3px solid var(--tf-danger);
    }

    .tf-toast-info {
      border-left: 3px solid var(--tf-accent-secondary);
    }
  `
})
export class ToastContainerComponent {
  protected readonly toastService = inject(ToastService);
}
