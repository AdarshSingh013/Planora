import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { UserProfile } from '../models/auth.models';
import { AuthService } from './auth.service';
import { CommandCenterService } from './command-center.service';
import { ProjectService } from './project.service';
import { TaskService } from './task.service';

describe('CommandCenterService', () => {
  const userSignal = signal<UserProfile | null>({
    id: 1,
    fullName: 'Admin User',
    email: 'admin@taskflow.local',
    role: 'Admin',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z'
  });

  const projectServiceMock = {
    getProjects: vi.fn()
  };

  const taskServiceMock = {
    getTasks: vi.fn()
  };

  beforeEach(() => {
    sessionStorage.clear();
    projectServiceMock.getProjects.mockReset();
    taskServiceMock.getTasks.mockReset();
    userSignal.set({
      id: 1,
      fullName: 'Admin User',
      email: 'admin@taskflow.local',
      role: 'Admin',
      isActive: true,
      createdAt: '2026-01-01T00:00:00Z'
    });

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal.asReadonly(),
            isAuthenticated: () => userSignal() !== null
          }
        },
        { provide: ProjectService, useValue: projectServiceMock },
        { provide: TaskService, useValue: taskServiceMock }
      ]
    });
  });

  it('filters commands by current user role', () => {
    const service = TestBed.inject(CommandCenterService);
    expect(service.availableCommands().some((c) => c.id === 'mod-users')).toBe(true);
    expect(service.availableCommands().some((c) => c.id === 'act-new-project')).toBe(true);

    userSignal.set({
      id: 2,
      fullName: 'Member User',
      email: 'member@taskflow.local',
      role: 'TeamMember',
      isActive: true,
      createdAt: '2026-01-01T00:00:00Z'
    });

    expect(service.availableCommands().some((c) => c.id === 'mod-users')).toBe(false);
    expect(service.availableCommands().some((c) => c.id === 'act-new-project')).toBe(false);
    expect(service.availableCommands().some((c) => c.id === 'mod-board')).toBe(true);
  });

  it('toggles palette state', () => {
    const service = TestBed.inject(CommandCenterService);
    expect(service.isOpen()).toBe(false);
    service.open();
    expect(service.isOpen()).toBe(true);
    service.toggle();
    expect(service.isOpen()).toBe(false);
  });

  it('queries projects and tasks during live command search', () => {
    const service = TestBed.inject(CommandCenterService);
    projectServiceMock.getProjects.mockReturnValue(
      of({
        items: [
          {
            id: 5,
            projectName: 'Platform Alpha',
            description: null,
            startDate: '2026-01-01',
            endDate: '2026-06-01',
            status: 'Active',
            managerId: 1,
            managerName: 'Admin User',
            createdAt: '2026-01-01T00:00:00Z'
          }
        ],
        page: 1,
        pageSize: 4,
        totalCount: 1
      })
    );
    taskServiceMock.getTasks.mockReturnValue(
      of({
        items: [
          {
            id: 11,
            title: 'Alpha Task',
            projectId: 5,
            projectName: 'Platform Alpha',
            assignedTo: 1,
            assigneeName: 'Admin User',
            priority: 'High',
            status: 'InProgress',
            dueDate: null,
            isOverdue: false,
            createdAt: '2026-01-01T00:00:00Z',
            updatedAt: '2026-01-01T00:00:00Z'
          }
        ],
        page: 1,
        pageSize: 4,
        totalCount: 1
      })
    );

    let resultsCount = 0;
    service.searchLiveData('Alpha').subscribe((items) => {
      resultsCount = items.length;
      expect(items[0].route).toBe('/projects/5');
      expect(items[1].route).toBe('/tasks/11');
    });

    expect(resultsCount).toBe(2);
  });
});
