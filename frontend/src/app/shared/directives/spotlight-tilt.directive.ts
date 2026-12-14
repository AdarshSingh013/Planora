import {
  Directive,
  ElementRef,
  HostListener,
  Input,
  NgZone,
  OnChanges,
  OnDestroy,
  OnInit,
  Renderer2,
  inject
} from '@angular/core';

/**
 * ReactBits-inspired cursor spotlight and subtle 3D perspective tilt directive.
 * Apply `[appSpotlightTilt]` on cards/boxes for cursor glow + optional 3D tilt.
 */
@Directive({
  selector: '[appSpotlightTilt]',
  standalone: true
})
export class SpotlightTiltDirective implements OnInit, OnChanges, OnDestroy {
  private readonly el = inject(ElementRef<HTMLElement>);
  private readonly renderer = inject(Renderer2);
  private readonly ngZone = inject(NgZone);

  /** Pass `false` to disable effects or `'spot-only'` to keep cursor spotlight without 3D tilt rotation. */
  @Input('appSpotlightTilt') mode: boolean | '' | 'spot-only' = true;

  /** Max tilt angle in degrees. Kept subtle by default for crisp enterprise feel. */
  @Input() tiltMax = 5;

  private rafId: number | null = null;
  private lastX = 0;
  private lastY = 0;
  private isHovering = false;

  ngOnInit(): void {
    this.syncClasses();
  }

  ngOnChanges(): void {
    this.syncClasses();
  }

  @HostListener('mousemove', ['$event'])
  onMouseMove(event: MouseEvent): void {
    if (!this.isEnabled()) {
      return;
    }

    this.lastX = event.clientX;
    this.lastY = event.clientY;
    this.isHovering = true;

    if (this.rafId !== null) {
      return;
    }

    this.ngZone.runOutsideAngular(() => {
      this.rafId = requestAnimationFrame(() => {
        this.rafId = null;
        if (!this.isHovering) {
          return;
        }
        this.applyPointerVars();
      });
    });
  }

  @HostListener('mouseleave')
  onMouseLeave(): void {
    this.isHovering = false;
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }

    const host = this.el.nativeElement;
    host.style.setProperty('--tf-spot-opacity', '0');
    host.style.setProperty('--tf-tilt-x', '0deg');
    host.style.setProperty('--tf-tilt-y', '0deg');
  }

  ngOnDestroy(): void {
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
    }
  }

  private isEnabled(): boolean {
    return this.mode !== false;
  }

  private shouldTilt(): boolean {
    return this.mode === true || this.mode === '';
  }

  private syncClasses(): void {
    const host = this.el.nativeElement;
    if (this.isEnabled()) {
      this.renderer.addClass(host, 'tf-spotlight-box');
    } else {
      this.renderer.removeClass(host, 'tf-spotlight-box');
    }

    if (this.shouldTilt()) {
      this.renderer.addClass(host, 'tf-tilt-box');
    } else {
      this.renderer.removeClass(host, 'tf-tilt-box');
    }
  }

  private applyPointerVars(): void {
    const host = this.el.nativeElement;
    const rect = host.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) {
      return;
    }

    const relX = this.lastX - rect.left;
    const relY = this.lastY - rect.top;

    host.style.setProperty('--tf-spot-x', `${relX.toFixed(1)}px`);
    host.style.setProperty('--tf-spot-y', `${relY.toFixed(1)}px`);
    host.style.setProperty('--tf-spot-opacity', '1');

    if (this.shouldTilt()) {
      const normX = (relX / rect.width) * 2 - 1;
      const normY = (relY / rect.height) * 2 - 1;
      const rotateY = (normX * this.tiltMax).toFixed(2);
      const rotateX = (-normY * this.tiltMax).toFixed(2);
      host.style.setProperty('--tf-tilt-x', `${rotateX}deg`);
      host.style.setProperty('--tf-tilt-y', `${rotateY}deg`);
    } else {
      host.style.setProperty('--tf-tilt-x', '0deg');
      host.style.setProperty('--tf-tilt-y', '0deg');
    }
  }
}
