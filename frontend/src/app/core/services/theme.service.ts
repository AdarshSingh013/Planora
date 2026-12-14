import { DOCUMENT } from '@angular/common';
import { Injectable, computed, effect, inject, signal } from '@angular/core';

export type TaskFlowTheme = 'white-navy' | 'black-dark';

const THEME_STORAGE_KEY = 'taskflow_ui_theme';
const SIDEBAR_STORAGE_KEY = 'taskflow_sidebar_collapsed';

@Injectable({
  providedIn: 'root'
})
export class ThemeService {
  private readonly document = inject(DOCUMENT);

  readonly theme = signal<TaskFlowTheme>(this.readStoredTheme());
  readonly isDark = computed(() => this.theme() === 'black-dark');
  readonly sidebarCollapsed = signal<boolean>(this.readStoredSidebarCollapsed());
  readonly mobileSidebarOpen = signal<boolean>(false);

  constructor() {
    effect(() => {
      const current = this.theme();
      const root = this.document?.documentElement;
      if (!root) {
        return;
      }

      root.setAttribute('data-tf-theme', current);
      root.setAttribute('data-bs-theme', current === 'black-dark' ? 'dark' : 'light');
    });
  }

  setTheme(next: TaskFlowTheme): void {
    this.theme.set(next);
    this.writeStorage(THEME_STORAGE_KEY, next);
  }

  toggleTheme(): void {
    this.setTheme(this.theme() === 'white-navy' ? 'black-dark' : 'white-navy');
  }

  toggleSidebar(): void {
    this.setSidebarCollapsed(!this.sidebarCollapsed());
  }

  setSidebarCollapsed(collapsed: boolean): void {
    this.sidebarCollapsed.set(collapsed);
    this.writeStorage(SIDEBAR_STORAGE_KEY, String(collapsed));
  }

  toggleMobileSidebar(): void {
    this.mobileSidebarOpen.update((v) => !v);
  }

  closeMobileSidebar(): void {
    this.mobileSidebarOpen.set(false);
  }

  private readStoredTheme(): TaskFlowTheme {
    try {
      const saved = localStorage.getItem(THEME_STORAGE_KEY);
      return saved === 'black-dark' ? 'black-dark' : 'white-navy';
    } catch {
      return 'white-navy';
    }
  }

  private readStoredSidebarCollapsed(): boolean {
    try {
      return localStorage.getItem(SIDEBAR_STORAGE_KEY) === 'true';
    } catch {
      return false;
    }
  }

  private writeStorage(key: string, value: string): void {
    try {
      localStorage.setItem(key, value);
    } catch {
      // Ignore storage failures in restricted browser environments
    }
  }
}
