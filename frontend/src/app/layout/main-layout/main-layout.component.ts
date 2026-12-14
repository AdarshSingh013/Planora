import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { AmbientScene3dComponent } from '../../shared/components/ambient-scene-3d/ambient-scene-3d.component';
import { TfIconComponent } from '../../shared/components/tf-icon/tf-icon.component';
import { ToastContainerComponent } from '../../shared/components/toast-container/toast-container.component';
import { CommandPaletteComponent } from '../command-palette/command-palette.component';
import { QuickActionDockComponent } from '../quick-action-dock/quick-action-dock.component';
import { TopbarComponent } from '../topbar/topbar.component';

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [
    RouterOutlet,
    AmbientScene3dComponent,
    TopbarComponent,
    CommandPaletteComponent,
    QuickActionDockComponent,
    ToastContainerComponent,
    TfIconComponent
  ],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent {
  private readonly authService = inject(AuthService);

  protected readonly accessDeniedMessage = this.authService.accessDeniedMessage;

  protected dismissAccessDenied(): void {
    this.authService.clearAccessDenied();
  }
}
