import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { UserProfile } from '../../core/models/auth.models';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { ProjectService } from '../../core/services/project.service';
import { TaskService } from '../../core/services/task.service';
import { CommandPaletteComponent } from './command-palette.component';

describe('CommandPaletteComponent', () => {
  const userSignal = signal<UserProfile | null>({
    id: 1,
    fullName: 'Admin User',
    email: 'admin@taskflow.local',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z'
  });

  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [CommandPaletteComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal.asReadonly(),
            isAuthenticated: () => true
          }
        },
        {
          provide: ProjectService,
          useValue: {
            getProjects: vi.fn(() => of({ items: [], page: 1, pageSize: 4, totalCount: 0 }))
          }
        },
        {
          provide: TaskService,
          useValue: {
            getTasks: vi.fn(() => of({ items: [], page: 1, pageSize: 4, totalCount: 0 }))
          }
        }
      ]
    }).compileComponents();
  });

  it('opens with Ctrl+K and closes on Escape', () => {
    const fixture = TestBed.createComponent(CommandPaletteComponent);
    const service = TestBed.inject(CommandCenterService);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', ctrlKey: true }));
    fixture.detectChanges();
    expect(service.isOpen()).toBe(true);
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).not.toBeNull();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(service.isOpen()).toBe(false);
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();
  });

  it('filters commands and navigates on selection', () => {
    const fixture = TestBed.createComponent(CommandPaletteComponent);
    const service = TestBed.inject(CommandCenterService);
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    service.open();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input[aria-label="Command search input"]') as HTMLInputElement;
    input.value = 'Kanban';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const items = fixture.nativeElement.querySelectorAll('.tf-palette-item') as NodeListOf<HTMLButtonElement>;
    expect(items.length).toBeGreaterThan(0);
    items[0].click();
    fixture.detectChanges();

    expect(navigateSpy).toHaveBeenCalledWith(['/board'], undefined);
    expect(service.isOpen()).toBe(false);
  });
});
