import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UserProfile } from '../../core/models/auth.models';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { SidebarComponent } from './sidebar.component';

describe('SidebarComponent', () => {
  const userSignal = signal<UserProfile | null>({
    id: 1,
    fullName: 'Ada Lovelace',
    email: 'ada@taskflow.local',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-12-01T00:00:00Z'
  });

  beforeEach(async () => {
    localStorage.clear();
    userSignal.set({
      id: 1,
      fullName: 'Ada Lovelace',
      email: 'ada@taskflow.local',
      role: 'Admin',
      isActive: true,
      createdAt: '2026-12-01T00:00:00Z'
    });

    await TestBed.configureTestingModule({
      imports: [SidebarComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal.asReadonly()
          }
        }
      ]
    }).compileComponents();
  });

  it('shows Admin links and collapses into icon rail on toggle', () => {
    const fixture = TestBed.createComponent(SidebarComponent);
    const themeService = TestBed.inject(ThemeService);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Planora');
    expect(fixture.nativeElement.textContent).toContain('Users');
    expect(fixture.nativeElement.textContent).toContain('Ada Lovelace');

    const collapseBtn = fixture.nativeElement.querySelector('button[aria-label="Collapse sidebar"]') as HTMLButtonElement;
    collapseBtn.click();
    fixture.detectChanges();

    expect(themeService.sidebarCollapsed()).toBe(true);
    expect(fixture.nativeElement.querySelector('.tf-sidebar-collapsed')).not.toBeNull();
  });

  it('hides Users link for non-admin roles', () => {
    userSignal.set({
      id: 2,
      fullName: 'Member User',
      email: 'member@taskflow.local',
      role: 'TeamMember',
      isActive: true,
      createdAt: '2026-12-01T00:00:00Z'
    });

    const fixture = TestBed.createComponent(SidebarComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).not.toContain('Users');
    expect(fixture.nativeElement.textContent).toContain('Kanban Board');
  });
});
