import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ThemeService } from '../../core/services/theme.service';
import { AmbientScene3dComponent } from '../../shared/components/ambient-scene-3d/ambient-scene-3d.component';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';
import { SpotlightTiltDirective } from '../../shared/directives/spotlight-tilt.directive';

@Component({
  selector: 'app-landing',
  standalone: true,
  imports: [RouterLink, AmbientScene3dComponent, TfIconComponent, SpotlightTiltDirective],
  templateUrl: './landing.component.html',
  styleUrl: './landing.component.scss'
})
export class LandingComponent {
  private readonly authService = inject(AuthService);
  protected readonly themeService = inject(ThemeService);

  protected readonly isAuthenticated = computed(() => this.authService.hasValidToken());
  protected readonly isDark = this.themeService.isDark;
}
