import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { LandingComponent } from './landing.component';

describe('LandingComponent', () => {
  let hasValidTokenMock: ReturnType<typeof vi.fn>;

  beforeEach(async () => {
    localStorage.clear();
    hasValidTokenMock = vi.fn(() => false);

    await TestBed.configureTestingModule({
      imports: [LandingComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            hasValidToken: hasValidTokenMock
          }
        }
      ]
    }).compileComponents();
  });

  it('renders hero, feature cards, and Sign In / Get Started CTAs for visitors', () => {
    const fixture = TestBed.createComponent(LandingComponent);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Ship projects.');
    expect(text).toContain('Move with clarity.');
    expect(text).toContain('Role-Based Access Control');
    expect(text).toContain('Interactive Kanban Boards');
    expect(text).toContain('Sign In');
    expect(text).toContain('Get Started');
  });

  it('switches theme with Sun/Moon buttons', () => {
    const fixture = TestBed.createComponent(LandingComponent);
    const themeService = TestBed.inject(ThemeService);
    fixture.detectChanges();

    const darkBtn = fixture.nativeElement.querySelector('button[aria-label="Dark theme"]') as HTMLButtonElement;
    darkBtn.click();
    fixture.detectChanges();

    expect(themeService.theme()).toBe('black-dark');
  });

  it('shows Open Dashboard CTA when user is authenticated', () => {
    hasValidTokenMock.mockReturnValue(true);
    const fixture = TestBed.createComponent(LandingComponent);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Open Dashboard');
  });
});
