import { TestBed } from '@angular/core/testing';
import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-tf-theme');
    document.documentElement.removeAttribute('data-bs-theme');
  });

  it('defaults to white-navy theme and switches cleanly to black-dark', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ThemeService);
    TestBed.flushEffects();

    expect(service.theme()).toBe('white-navy');
    expect(document.documentElement.getAttribute('data-tf-theme')).toBe('white-navy');
    expect(document.documentElement.getAttribute('data-bs-theme')).toBe('light');

    service.setTheme('black-dark');
    TestBed.flushEffects();

    expect(service.theme()).toBe('black-dark');
    expect(service.isDark()).toBe(true);
    expect(document.documentElement.getAttribute('data-tf-theme')).toBe('black-dark');
    expect(document.documentElement.getAttribute('data-bs-theme')).toBe('dark');
    expect(localStorage.getItem('taskflow_ui_theme')).toBe('black-dark');
  });

  it('toggles and persists sidebar collapsed state', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ThemeService);

    expect(service.sidebarCollapsed()).toBe(false);
    service.toggleSidebar();
    expect(service.sidebarCollapsed()).toBe(true);
    expect(localStorage.getItem('taskflow_sidebar_collapsed')).toBe('true');
  });
});
