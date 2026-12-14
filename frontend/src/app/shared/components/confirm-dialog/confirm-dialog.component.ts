import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-confirm-dialog',
  standalone: true,
  template: `
    @if (isOpen()) {
      <div class="modal d-block tf-modal-backdrop" tabindex="-1" role="dialog" aria-modal="true">
        <div class="modal-dialog modal-dialog-centered">
          <div class="modal-content shadow-lg">
            <div class="modal-header">
              <h2 class="modal-title h6 fw-semibold mb-0">{{ title() }}</h2>
              <button
                type="button"
                class="btn-close"
                aria-label="Close"
                [disabled]="busy()"
                (click)="cancelled.emit()"></button>
            </div>
            <div class="modal-body">
              <p class="mb-0 text-secondary small">{{ message() }}</p>
            </div>
            <div class="modal-footer">
              <button
                type="button"
                class="btn btn-outline-secondary btn-sm px-3"
                [disabled]="busy()"
                (click)="cancelled.emit()">
                Cancel
              </button>
              <button
                type="button"
                class="btn btn-sm px-3"
                [class.btn-danger]="tone() === 'danger'"
                [class.btn-primary]="tone() !== 'danger'"
                [disabled]="busy()"
                (click)="confirmed.emit()">
                @if (busy()) {
                  <span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>
                }
                {{ confirmLabel() }}
              </button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    .tf-modal-backdrop {
      background-color: rgba(15, 23, 42, 0.38);
      backdrop-filter: blur(6px);
      z-index: 1080;
    }
  `
})
export class ConfirmDialogComponent {
  readonly isOpen = input(false);
  readonly title = input('Confirm Action');
  readonly message = input('Are you sure you want to continue?');
  readonly confirmLabel = input('Confirm');
  readonly tone = input<'primary' | 'danger'>('primary');
  readonly busy = input(false);

  readonly confirmed = output<void>();
  readonly cancelled = output<void>();
}
