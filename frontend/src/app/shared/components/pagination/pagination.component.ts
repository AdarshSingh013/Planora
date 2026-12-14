import { Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-pagination',
  standalone: true,
  template: `
    @if (totalPages() > 1) {
      <div class="d-flex flex-column flex-sm-row align-items-center justify-content-between gap-2 pt-3 mt-3 border-top">
        <span class="small text-secondary">
          Page {{ page() }} of {{ totalPages() }} · {{ totalCount() }} total
        </span>
        <nav aria-label="Pagination">
          <ul class="pagination pagination-sm mb-0 tf-pagination">
            <li class="page-item" [class.disabled]="page() <= 1">
              <button type="button" class="page-link" (click)="goTo(page() - 1)">Previous</button>
            </li>
            @for (pageNumber of pages(); track pageNumber) {
              <li class="page-item" [class.active]="pageNumber === page()">
                <button type="button" class="page-link" (click)="goTo(pageNumber)">{{ pageNumber }}</button>
              </li>
            }
            <li class="page-item" [class.disabled]="page() >= totalPages()">
              <button type="button" class="page-link" (click)="goTo(page() + 1)">Next</button>
            </li>
          </ul>
        </nav>
      </div>
    }
  `,
  styles: `
    .tf-pagination .page-link {
      background-color: var(--tf-bg-surface);
      border-color: var(--tf-border);
      color: var(--tf-text-secondary);
      transition: background-color 0.15s ease, color 0.15s ease;
    }

    .tf-pagination .page-link:hover {
      background-color: var(--tf-bg-elevated);
      color: var(--tf-text-primary);
    }

    .tf-pagination .page-item.active .page-link {
      background-color: var(--tf-accent-primary);
      border-color: var(--tf-accent-primary);
      color: #ffffff;
    }

    .tf-pagination .page-item.disabled .page-link {
      opacity: 0.45;
    }
  `
})
export class PaginationComponent {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly pageChanged = output<number>();

  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / Math.max(1, this.pageSize())))
  );

  protected readonly pages = computed(() =>
    Array.from({ length: this.totalPages() }, (_, index) => index + 1)
  );

  protected goTo(target: number): void {
    if (target >= 1 && target <= this.totalPages() && target !== this.page()) {
      this.pageChanged.emit(target);
    }
  }
}
