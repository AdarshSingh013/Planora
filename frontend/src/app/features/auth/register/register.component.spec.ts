import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RegisterComponent } from './register.component';

describe('RegisterComponent', () => {
  let fixture: ComponentFixture<RegisterComponent>;
  let component: RegisterComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    fixture = TestBed.createComponent(RegisterComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('enforces complexity, confirm password match, and exposes no role field', () => {
    const html = fixture.nativeElement as HTMLElement;
    expect(html.querySelector('[formControlName="role"]')).toBeNull();

    const form = (component as unknown as {
      form: {
        invalid: boolean;
        hasError: (err: string) => boolean;
        setValue: (v: { fullName: string; email: string; password: string; confirmPassword: string }) => void;
        controls: { password: { hasError: (err: string) => boolean } };
      };
    }).form;

    form.setValue({
      fullName: 'Ada Lovelace',
      email: 'ada@taskflow.local',
      password: 'weak',
      confirmPassword: 'different'
    });

    expect(form.invalid).toBe(true);
    expect(form.controls.password.hasError('passwordComplexity')).toBe(true);
    expect(form.hasError('passwordsMismatch')).toBe(true);

    form.setValue({
      fullName: 'Ada Lovelace',
      email: 'ada@taskflow.local',
      password: 'Password123!',
      confirmPassword: 'Password123!'
    });

    expect(form.invalid).toBe(false);
  });
});
