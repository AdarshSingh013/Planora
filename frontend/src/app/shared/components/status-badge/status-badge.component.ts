import { Component, computed, input } from '@angular/core';

export type BadgeTone = 'success' | 'danger' | 'warning' | 'secondary' | 'primary';

@Component({
  selector: 'app-status-badge',
  standalone: true,
  template: `
    <span [class]="badgeClass()">
      <span class="tf-dot me-1"></span>
      {{ label() }}
    </span>
  `,
  styles: `
    .tf-dot {
      display: inline-block;
      width: 0.42rem;
      height: 0.42rem;
      border-radius: 50%;
      background-color: currentColor;
      vertical-align: middle;
    }

    .tf-badge {
      display: inline-flex;
      align-items: center;
      font-size: 0.72rem;
      font-weight: 600;
      padding: 0.24rem 0.6rem;
      border-radius: 999px;
      border: 1px solid transparent;
      line-height: 1.1;
      letter-spacing: 0.01em;
    }

    .tf-badge-primary {
      background-color: #f4f4f5;
      color: #09090b;
      border-color: rgba(9, 9, 11, 0.15);
    }

    .tf-badge-success {
      background-color: #ecfdf5;
      color: #047857;
      border-color: #a7f3d0;
    }

    .tf-badge-warning {
      background-color: #fffbeb;
      color: #b45309;
      border-color: #fde68a;
    }

    .tf-badge-danger {
      background-color: #fef2f2;
      color: #b91c1c;
      border-color: #fecaca;
    }

    .tf-badge-secondary {
      background-color: #f1f5f9;
      color: #475569;
      border-color: #cbd5e1;
    }

    :host-context([data-tf-theme='black-dark']) .tf-badge-primary {
      background-color: rgba(99, 102, 241, 0.18);
      color: #a5b4fc;
      border-color: rgba(99, 102, 241, 0.35);
    }

    :host-context([data-tf-theme='black-dark']) .tf-badge-success {
      background-color: rgba(16, 185, 129, 0.18);
      color: #6ee7b7;
      border-color: rgba(16, 185, 129, 0.35);
    }

    :host-context([data-tf-theme='black-dark']) .tf-badge-warning {
      background-color: rgba(245, 158, 11, 0.18);
      color: #fcd34d;
      border-color: rgba(245, 158, 11, 0.35);
    }

    :host-context([data-tf-theme='black-dark']) .tf-badge-danger {
      background-color: rgba(239, 68, 68, 0.18);
      color: #fca5a5;
      border-color: rgba(239, 68, 68, 0.35);
    }

    :host-context([data-tf-theme='black-dark']) .tf-badge-secondary {
      background-color: rgba(161, 161, 170, 0.15);
      color: #d4d4d8;
      border-color: rgba(161, 161, 170, 0.28);
    }
  `
})
export class StatusBadgeComponent {
  readonly label = input.required<string>();
  readonly tone = input<BadgeTone>('secondary');

  protected readonly badgeClass = computed(() => `tf-badge tf-badge-${this.tone()}`);
}
