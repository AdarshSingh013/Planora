import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UserProfile } from '../../core/models/auth.models';
import { AuthService } from '../../core/services/auth.service';
import { CommandCenterService } from '../../core/services/command-center.service';
import { ProjectService } from '../../core/services/project.service';
import { TaskService } from '../../core/services/task.service';
import { DynamicIslandComponent } from './dynamic-island.component';

describe('DynamicIslandComponent', () => {
  const userSignal = signal<UserProfile | null>({
    id: 1,
    fullName: 'Admin User',
    email: 'admin@taskflow.local',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-12-01T00:00:00Z'
  });

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [DynamicIslandComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal.asReadonly(),
            isAuthenticated: () => true
          }
        },
        { provide: ProjectService, useValue: {} },
        { provide: TaskService, useValue: {} }
      ]
    }).compileComponents();
  });

  it('shows Admin/PM quick actions and opens Command Bar on click', () => {
    const fixture = TestBed.createComponent(DynamicIslandComponent);
    const commandCenter = TestBed.inject(CommandCenterService);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('New Task');

    const cmdBtn = fixture.nativeElement.querySelector('button[aria-label="Open command search"]') as HTMLButtonElement;
    cmdBtn.click();
    fixture.detectChanges();

    expect(commandCenter.isOpen()).toBe(true);
  });
});
