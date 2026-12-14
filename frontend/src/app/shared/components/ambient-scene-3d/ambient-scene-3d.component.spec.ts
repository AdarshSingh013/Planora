import { TestBed } from '@angular/core/testing';
import { AmbientScene3dComponent } from './ambient-scene-3d.component';

describe('AmbientScene3dComponent', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AmbientScene3dComponent]
    }).compileComponents();
  });

  it('renders the 3D scene layer and canvas safely without errors', () => {
    const fixture = TestBed.createComponent(AmbientScene3dComponent);
    fixture.detectChanges();

    const layer = fixture.nativeElement.querySelector('.tf-scene-layer') as HTMLElement | null;
    const canvas = fixture.nativeElement.querySelector('canvas.tf-3d-canvas') as HTMLCanvasElement | null;

    expect(layer).not.toBeNull();
    expect(canvas).not.toBeNull();
    expect(layer?.getAttribute('aria-hidden')).toBe('true');

    window.dispatchEvent(new MouseEvent('mousemove', { clientX: 400, clientY: 250 }));
    window.dispatchEvent(new Event('resize'));
    fixture.destroy();
  });
});
