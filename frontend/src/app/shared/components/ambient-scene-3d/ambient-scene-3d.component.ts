import {
  AfterViewInit,
  Component,
  ElementRef,
  HostListener,
  NgZone,
  OnDestroy,
  ViewChild,
  inject
} from '@angular/core';

interface Vec3 {
  x: number;
  y: number;
  z: number;
}

interface ProjectedPoint {
  x: number;
  y: number;
  z: number;
  scale: number;
}

interface OrbitParticle {
  theta: number;
  phi: number;
  radius: number;
  speed: number;
  size: number;
  color: string;
}

/**
 * Interactive 3D moving geometric background scene inspired by ReactBits animated backgrounds.
 * Renders a depth-projected 3D wireframe polyhedron + orbital ring + floating particles
 * over soft luminous gradient orbs in light mode.
 */
@Component({
  selector: 'app-ambient-scene-3d',
  standalone: true,
  template: `
    <div class="tf-scene-layer" aria-hidden="true">
      <div class="tf-aurora tf-aurora-indigo"></div>
      <div class="tf-aurora tf-aurora-cyan"></div>
      <div class="tf-aurora tf-aurora-violet"></div>
      <div class="tf-grid-overlay"></div>
      <canvas #sceneCanvas class="tf-3d-canvas"></canvas>
    </div>
  `,
  styles: `
    .tf-scene-layer {
      position: fixed;
      inset: 0;
      z-index: 0;
      pointer-events: none;
      overflow: hidden;
      background: linear-gradient(160deg, #f8fafc 0%, #f1f5fb 48%, #eef4ff 100%);
    }

    .tf-3d-canvas {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      display: block;
    }

    .tf-grid-overlay {
      position: absolute;
      inset: 0;
      background-image: radial-gradient(rgba(79, 70, 229, 0.09) 1px, transparent 1px);
      background-size: 28px 28px;
      mask-image: radial-gradient(circle at 55% 40%, rgba(0, 0, 0, 0.85), transparent 80%);
      opacity: 0.65;
    }

    .tf-aurora {
      position: absolute;
      border-radius: 999px;
      filter: blur(80px);
      opacity: 0.42;
      animation: tf-aurora-drift 18s ease-in-out infinite alternate;
    }

    .tf-aurora-indigo {
      width: 42vw;
      height: 42vw;
      max-width: 580px;
      max-height: 580px;
      top: -14%;
      right: -8%;
      background: radial-gradient(circle, rgba(99, 102, 241, 0.28), rgba(99, 102, 241, 0));
    }

    .tf-aurora-cyan {
      width: 36vw;
      height: 36vw;
      max-width: 500px;
      max-height: 500px;
      bottom: -12%;
      left: -8%;
      background: radial-gradient(circle, rgba(6, 182, 212, 0.25), rgba(6, 182, 212, 0));
      animation-delay: -6s;
    }

    .tf-aurora-violet {
      width: 28vw;
      height: 28vw;
      max-width: 420px;
      max-height: 420px;
      top: 38%;
      left: 38%;
      background: radial-gradient(circle, rgba(139, 92, 246, 0.16), rgba(139, 92, 246, 0));
      animation-delay: -11s;
    }

    @keyframes tf-aurora-drift {
      0% {
        transform: translate3d(0, 0, 0) scale(1);
      }
      100% {
        transform: translate3d(28px, -22px, 0) scale(1.08);
      }
    }

    @media (prefers-reduced-motion: reduce) {
      .tf-aurora {
        animation: none;
      }
    }
  `
})
export class AmbientScene3dComponent implements AfterViewInit, OnDestroy {
  @ViewChild('sceneCanvas', { static: true }) private canvasRef!: ElementRef<HTMLCanvasElement>;

  private readonly ngZone = inject(NgZone);
  private ctx: CanvasRenderingContext2D | null = null;
  private rafId: number | null = null;
  private width = 1280;
  private height = 720;
  private dpr = 1;
  private pointerX = 0;
  private pointerY = 0;
  private smoothPointerX = 0;
  private smoothPointerY = 0;
  private reducedMotion = false;
  private angleY = 0.4;
  private angleX = 0.25;

  private readonly vertices: Vec3[] = [];
  private readonly edges: [number, number][] = [];
  private readonly ringVertices: Vec3[] = [];
  private readonly particles: OrbitParticle[] = [];

  constructor() {
    this.buildIcosahedron();
    this.buildOrbitalRing();
    this.buildParticles();
  }

  ngAfterViewInit(): void {
    const canvas = this.canvasRef.nativeElement;
    if (typeof window !== 'undefined' && typeof window.matchMedia === 'function') {
      this.reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    }

    try {
      this.ctx = canvas.getContext('2d');
    } catch {
      this.ctx = null;
    }

    if (!this.ctx) {
      return;
    }

    this.resizeCanvas();
    this.drawFrame();

    if (!this.reducedMotion) {
      this.ngZone.runOutsideAngular(() => {
        const tick = (): void => {
          this.angleY += 0.0032;
          this.angleX += 0.0014;
          this.smoothPointerX += (this.pointerX - this.smoothPointerX) * 0.05;
          this.smoothPointerY += (this.pointerY - this.smoothPointerY) * 0.05;
          this.drawFrame();
          this.rafId = requestAnimationFrame(tick);
        };
        this.rafId = requestAnimationFrame(tick);
      });
    }
  }

  @HostListener('window:resize')
  onResize(): void {
    if (this.ctx) {
      this.resizeCanvas();
      if (this.reducedMotion) {
        this.drawFrame();
      }
    }
  }

  @HostListener('window:mousemove', ['$event'])
  onMouseMove(event: MouseEvent): void {
    if (this.width <= 0 || this.height <= 0) {
      return;
    }
    this.pointerX = (event.clientX / this.width - 0.5) * 2;
    this.pointerY = (event.clientY / this.height - 0.5) * 2;
  }

  ngOnDestroy(): void {
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
    }
  }

  private resizeCanvas(): void {
    const canvas = this.canvasRef.nativeElement;
    this.dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.width = window.innerWidth || 1280;
    this.height = window.innerHeight || 720;
    canvas.width = Math.floor(this.width * this.dpr);
    canvas.height = Math.floor(this.height * this.dpr);
    if (this.ctx) {
      this.ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    }
  }

  private buildIcosahedron(): void {
    const phi = (1 + Math.sqrt(5)) / 2;
    const raw: [number, number, number][] = [
      [-1, phi, 0], [1, phi, 0], [-1, -phi, 0], [1, -phi, 0],
      [0, -1, phi], [0, 1, phi], [0, -1, -phi], [0, 1, -phi],
      [phi, 0, -1], [phi, 0, 1], [-phi, 0, -1], [-phi, 0, 1]
    ];

    for (const [x, y, z] of raw) {
      const len = Math.hypot(x, y, z);
      this.vertices.push({ x: x / len, y: y / len, z: z / len });
    }

    for (let i = 0; i < this.vertices.length; i++) {
      for (let j = i + 1; j < this.vertices.length; j++) {
        const a = this.vertices[i];
        const b = this.vertices[j];
        const dist = Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);
        if (dist < 1.15) {
          this.edges.push([i, j]);
        }
      }
    }
  }

  private buildOrbitalRing(): void {
    const segments = 36;
    for (let i = 0; i < segments; i++) {
      const a = (i / segments) * Math.PI * 2;
      this.ringVertices.push({
        x: Math.cos(a) * 1.48,
        y: Math.sin(a) * 0.36,
        z: Math.sin(a) * 1.42
      });
    }
  }

  private buildParticles(): void {
    const colors = ['rgba(79, 70, 229, ', 'rgba(6, 182, 212, ', 'rgba(139, 92, 246, '];
    for (let i = 0; i < 24; i++) {
      this.particles.push({
        theta: (i / 24) * Math.PI * 2,
        phi: ((i * 7) % 11) / 11 * Math.PI - Math.PI / 2,
        radius: 1.35 + (i % 5) * 0.24,
        speed: (i % 2 === 0 ? 1 : -1) * (0.0012 + (i % 4) * 0.0004),
        size: 2.2 + (i % 3) * 1.1,
        color: colors[i % colors.length]
      });
    }
  }

  private project(v: Vec3, radiusPx: number, cx: number, cy: number, rx: number, ry: number): ProjectedPoint {
    // Rotate around Y then X
    const cosY = Math.cos(ry);
    const sinY = Math.sin(ry);
    const x1 = v.x * cosY - v.z * sinY;
    const z1 = v.x * sinY + v.z * cosY;

    const cosX = Math.cos(rx);
    const sinX = Math.sin(rx);
    const y2 = v.y * cosX - z1 * sinX;
    const z2 = v.y * sinX + z1 * cosX;

    const cameraDist = 4.2;
    const scale = cameraDist / (cameraDist - z2);
    return {
      x: cx + x1 * radiusPx * scale,
      y: cy + y2 * radiusPx * scale,
      z: z2,
      scale
    };
  }

  private drawFrame(): void {
    const ctx = this.ctx;
    if (!ctx) {
      return;
    }

    ctx.clearRect(0, 0, this.width, this.height);

    // Place hero 3D polyhedron gracefully in the upper-right / center-right field
    const cx = this.width * 0.78 + this.smoothPointerX * 22;
    const cy = this.height * 0.34 + this.smoothPointerY * 18;
    const radius = Math.min(this.width, this.height) * 0.24;

    const ry = this.angleY + this.smoothPointerX * 0.35;
    const rx = this.angleX - this.smoothPointerY * 0.28;

    // 1. Orbital ring
    const ringPts = this.ringVertices.map((v) => this.project(v, radius, cx, cy, rx * 0.85, ry * 0.7));
    ctx.beginPath();
    for (let i = 0; i < ringPts.length; i++) {
      const p = ringPts[i];
      if (i === 0) {
        ctx.moveTo(p.x, p.y);
      } else {
        ctx.lineTo(p.x, p.y);
      }
    }
    ctx.closePath();
    ctx.strokeStyle = 'rgba(6, 182, 212, 0.16)';
    ctx.lineWidth = 1.25;
    ctx.stroke();

    // 2. Wireframe 3D Icosahedron edges with depth opacity
    const projected = this.vertices.map((v) => this.project(v, radius, cx, cy, rx, ry));
    for (const [i, j] of this.edges) {
      const a = projected[i];
      const b = projected[j];
      const depth = (a.z + b.z) * 0.5;
      const alpha = Math.max(0.05, Math.min(0.24, 0.14 + depth * 0.09));
      ctx.beginPath();
      ctx.moveTo(a.x, a.y);
      ctx.lineTo(b.x, b.y);
      ctx.strokeStyle = `rgba(79, 70, 229, ${alpha.toFixed(3)})`;
      ctx.lineWidth = depth > 0 ? 1.45 : 0.9;
      ctx.stroke();
    }

    // 3. Icosahedron vertices
    for (const p of projected) {
      const alpha = Math.max(0.12, Math.min(0.42, 0.24 + p.z * 0.16));
      ctx.beginPath();
      ctx.arc(p.x, p.y, Math.max(1.8, 3.1 * p.scale), 0, Math.PI * 2);
      ctx.fillStyle = `rgba(79, 70, 229, ${alpha.toFixed(3)})`;
      ctx.fill();
    }

    // 4. Floating orbiting 3D nodes across canvas
    const secondaryCx = this.width * 0.22 - this.smoothPointerX * 14;
    const secondaryCy = this.height * 0.68 - this.smoothPointerY * 12;
    const secondaryRadius = Math.min(this.width, this.height) * 0.22;

    for (let idx = 0; idx < this.particles.length; idx++) {
      const pt = this.particles[idx];
      if (!this.reducedMotion) {
        pt.theta += pt.speed;
      }
      const vec: Vec3 = {
        x: Math.cos(pt.theta) * Math.cos(pt.phi) * pt.radius,
        y: Math.sin(pt.phi) * pt.radius,
        z: Math.sin(pt.theta) * Math.cos(pt.phi) * pt.radius
      };
      const originX = idx % 3 === 0 ? secondaryCx : cx;
      const originY = idx % 3 === 0 ? secondaryCy : cy;
      const rScale = idx % 3 === 0 ? secondaryRadius : radius;
      const p = this.project(vec, rScale, originX, originY, rx * 0.5, ry * 0.5);
      const alpha = Math.max(0.1, Math.min(0.36, 0.2 + p.z * 0.1));
      ctx.beginPath();
      ctx.arc(p.x, p.y, pt.size * p.scale, 0, Math.PI * 2);
      ctx.fillStyle = `${pt.color}${alpha.toFixed(3)})`;
      ctx.fill();
    }
  }
}
