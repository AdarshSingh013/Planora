import {
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  ViewChild,
  computed,
  effect,
  inject,
  signal
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, debounceTime, distinctUntilChanged, switchMap } from 'rxjs';
import { CommandCenterService, CommandItem } from '../../core/services/command-center.service';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';

@Component({
  selector: 'app-command-palette',
  standalone: true,
  imports: [FormsModule, TfIconComponent],
  template: `
    @if (isOpen()) {
      <div
        class="tf-palette-backdrop"
        role="dialog"
        aria-modal="true"
        aria-label="Command Center Search"
        (click)="close()">
        <div class="tf-palette-card shadow-lg" (click)="$event.stopPropagation()">
          <div class="tf-palette-header d-flex align-items-center gap-2 px-3 py-2 border-bottom">
            <app-tf-icon name="search" [size]="18" class="text-secondary" />
            <input
              #searchInput
              type="text"
              class="tf-palette-input flex-grow-1"
              placeholder="Jump to module, project, or task..."
              aria-label="Command search input"
              [ngModel]="query()"
              (ngModelChange)="onQueryChange($event)"
              (keydown)="onInputKeydown($event)" />
            @if (searching()) {
              <span class="spinner-border spinner-border-sm text-primary" aria-hidden="true"></span>
            }
            <button type="button" class="btn btn-sm btn-link text-secondary p-1" aria-label="Close command bar" (click)="close()">
              <span class="tf-kbd">Esc</span>
            </button>
          </div>

          <div class="tf-palette-body p-2">
            @if (flattenedItems().length === 0) {
              <div class="text-center py-4 text-secondary small">
                No matching modules, projects, or tasks found.
              </div>
            } @else {
              @if (!query().trim() && recentCommands().length > 0) {
                <div class="tf-palette-section-title px-2 py-1">Recently Accessed</div>
                @for (item of recentCommands(); track 'recent-' + item.id; let idx = $index) {
                  <button
                    type="button"
                    class="tf-palette-item w-100 d-flex align-items-center justify-content-between gap-2 px-3 py-2 text-start"
                    [class.tf-palette-item-active]="activeIndex() === idx"
                    (mouseenter)="activeIndex.set(idx)"
                    (click)="execute(item)">
                    <span class="d-flex align-items-center gap-2 min-w-0">
                      <app-tf-icon [name]="item.icon" [size]="16" class="text-info" />
                      <span class="min-w-0">
                        <span class="d-block small fw-medium text-dark text-truncate">{{ item.label }}</span>
                        <span class="d-block tf-item-sub text-truncate">{{ item.description }}</span>
                      </span>
                    </span>
                    <span class="badge text-bg-dark border tf-cat-badge">Recent</span>
                  </button>
                }
              }

              @if (filteredModules().length > 0) {
                <div class="tf-palette-section-title px-2 py-1 mt-1">Workspace Modules &amp; Actions</div>
                @for (item of filteredModules(); track item.id) {
                  @let flatIdx = getFlatIndex(item);
                  <button
                    type="button"
                    class="tf-palette-item w-100 d-flex align-items-center justify-content-between gap-2 px-3 py-2 text-start"
                    [class.tf-palette-item-active]="activeIndex() === flatIdx"
                    (mouseenter)="activeIndex.set(flatIdx)"
                    (click)="execute(item)">
                    <span class="d-flex align-items-center gap-2 min-w-0">
                      <app-tf-icon [name]="item.icon" [size]="16" class="text-primary" />
                      <span class="min-w-0">
                        <span class="d-block small fw-medium text-dark text-truncate">{{ item.label }}</span>
                        <span class="d-block tf-item-sub text-truncate">{{ item.description }}</span>
                      </span>
                    </span>
                    <span class="badge text-bg-dark border tf-cat-badge">{{ item.category }}</span>
                  </button>
                }
              }

              @if (liveResults().length > 0) {
                <div class="tf-palette-section-title px-2 py-1 mt-1">Matching Projects &amp; Tasks</div>
                @for (item of liveResults(); track item.id) {
                  @let flatIdx = getFlatIndex(item);
                  <button
                    type="button"
                    class="tf-palette-item w-100 d-flex align-items-center justify-content-between gap-2 px-3 py-2 text-start"
                    [class.tf-palette-item-active]="activeIndex() === flatIdx"
                    (mouseenter)="activeIndex.set(flatIdx)"
                    (click)="execute(item)">
                    <span class="d-flex align-items-center gap-2 min-w-0">
                      <app-tf-icon [name]="item.icon" [size]="16" class="text-info" />
                      <span class="min-w-0">
                        <span class="d-block small fw-medium text-dark text-truncate">{{ item.label }}</span>
                        <span class="d-block tf-item-sub text-truncate">{{ item.description }}</span>
                      </span>
                    </span>
                    <span class="badge text-bg-dark border tf-cat-badge">{{ item.category }}</span>
                  </button>
                }
              }
            }
          </div>

          <div class="tf-palette-footer d-flex align-items-center justify-content-between px-3 py-2 border-top small text-secondary">
            <div class="d-flex align-items-center gap-3">
              <span><span class="tf-kbd">↑</span> <span class="tf-kbd">↓</span> Navigate</span>
              <span><span class="tf-kbd">Enter</span> Open</span>
            </div>
            <span><span class="tf-kbd">Ctrl</span> + <span class="tf-kbd">K</span></span>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    .tf-palette-backdrop {
      position: fixed;
      inset: 0;
      background-color: rgba(15, 23, 42, 0.32);
      backdrop-filter: blur(8px);
      z-index: 1095;
      display: flex;
      align-items: flex-start;
      justify-content: center;
      padding: 10vh 1rem 1rem;
    }

    .tf-palette-card {
      width: 100%;
      max-width: 620px;
      background-color: var(--tf-bg-surface);
      border: 1px solid var(--tf-border);
      border-radius: 16px;
      overflow: hidden;
      animation: tf-fade-up 150ms cubic-bezier(0.16, 1, 0.3, 1);
    }

    .tf-palette-input {
      background: transparent;
      border: 0;
      color: var(--tf-text-primary);
      outline: none;
      font-size: 0.95rem;
      padding: 0.35rem 0;
    }

    .tf-palette-input::placeholder {
      color: var(--tf-text-secondary);
    }

    .tf-palette-body {
      max-height: 22rem;
      overflow-y: auto;
    }

    .tf-palette-section-title {
      font-size: 0.7rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      color: var(--tf-text-secondary);
    }

    .tf-palette-item {
      border: 0;
      background: transparent;
      border-radius: 10px;
      transition: background-color 0.12s ease;
    }

    .tf-palette-item-active {
      background-color: rgba(79, 70, 229, 0.1);
    }

    .tf-item-sub {
      font-size: 0.74rem;
      color: var(--tf-text-secondary);
    }

    .tf-cat-badge {
      font-size: 0.68rem;
      color: var(--tf-text-secondary) !important;
      background-color: var(--tf-bg-elevated) !important;
      flex-shrink: 0;
    }

    .tf-palette-footer {
      background-color: var(--tf-bg-secondary);
      font-size: 0.72rem;
    }
  `
})
export class CommandPaletteComponent {
  private readonly commandCenter = inject(CommandCenterService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  @ViewChild('searchInput') private searchInput?: ElementRef<HTMLInputElement>;

  protected readonly isOpen = this.commandCenter.isOpen;
  protected readonly recentCommands = this.commandCenter.recentCommands;
  protected readonly query = signal('');
  protected readonly liveResults = signal<CommandItem[]>([]);
  protected readonly searching = signal(false);
  protected readonly activeIndex = signal(0);

  private readonly searchTerms$ = new Subject<string>();

  protected readonly filteredModules = computed(() => {
    const q = this.query().trim().toLowerCase();
    const commands = this.commandCenter.availableCommands();
    if (!q) {
      return commands;
    }

    return commands.filter(
      (cmd) =>
        cmd.label.toLowerCase().includes(q) ||
        cmd.description.toLowerCase().includes(q) ||
        (cmd.keywords?.toLowerCase().includes(q) ?? false)
    );
  });

  protected readonly flattenedItems = computed<CommandItem[]>(() => {
    const recents = !this.query().trim() ? this.recentCommands() : [];
    return [...recents, ...this.filteredModules(), ...this.liveResults()];
  });

  constructor() {
    effect(() => {
      if (this.isOpen()) {
        this.query.set('');
        this.liveResults.set([]);
        this.activeIndex.set(0);
        setTimeout(() => this.searchInput?.nativeElement.focus(), 20);
      }
    });

    this.searchTerms$
      .pipe(
        debounceTime(200),
        distinctUntilChanged(),
        switchMap((term) => {
          if (term.trim().length < 2) {
            this.searching.set(false);
            return [[] as CommandItem[]];
          }
          this.searching.set(true);
          return this.commandCenter.searchLiveData(term);
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((results) => {
        this.liveResults.set(results);
        this.searching.set(false);
        this.activeIndex.set(0);
      });
  }

  @HostListener('document:keydown', ['$event'])
  protected onGlobalKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      this.commandCenter.toggle();
      return;
    }

    if (event.key === 'Escape' && this.isOpen()) {
      event.preventDefault();
      this.close();
    }
  }

  protected onQueryChange(value: string): void {
    this.query.set(value);
    this.activeIndex.set(0);
    this.searchTerms$.next(value);
  }

  protected onInputKeydown(event: KeyboardEvent): void {
    const items = this.flattenedItems();
    if (items.length === 0) {
      return;
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.activeIndex.update((i) => (i + 1) % items.length);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.activeIndex.update((i) => (i - 1 + items.length) % items.length);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const target = items[this.activeIndex()];
      if (target) {
        this.execute(target);
      }
    }
  }

  protected getFlatIndex(item: CommandItem): number {
    const recentsCount = !this.query().trim() ? this.recentCommands().length : 0;
    const modIdx = this.filteredModules().findIndex((m) => m.id === item.id);
    if (modIdx >= 0) {
      return recentsCount + modIdx;
    }
    const liveIdx = this.liveResults().findIndex((l) => l.id === item.id);
    return recentsCount + this.filteredModules().length + Math.max(0, liveIdx);
  }

  protected execute(item: CommandItem): void {
    this.close();
    void this.router.navigate([item.route], item.queryParams ? { queryParams: item.queryParams } : undefined);
  }

  protected close(): void {
    this.commandCenter.close();
  }
}
