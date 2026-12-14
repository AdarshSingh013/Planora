import { Component, computed, input } from '@angular/core';

export type LucideIconName =
  | 'layers'
  | 'layout-dashboard'
  | 'folder-kanban'
  | 'check-square'
  | 'columns-3'
  | 'users'
  | 'user'
  | 'search'
  | 'command'
  | 'bell'
  | 'bell-off'
  | 'plus'
  | 'arrow-right'
  | 'arrow-left'
  | 'refresh-cw'
  | 'calendar'
  | 'clock'
  | 'alert-circle'
  | 'alert-triangle'
  | 'check-circle-2'
  | 'zap'
  | 'list-todo'
  | 'hourglass'
  | 'trash-2'
  | 'pencil'
  | 'eye'
  | 'eye-off'
  | 'log-out'
  | 'lock'
  | 'grip-vertical'
  | 'message-square'
  | 'send'
  | 'x'
  | 'menu'
  | 'shield-alert'
  | 'pie-chart'
  | 'bar-chart-3'
  | 'folder-x'
  | 'user-plus'
  | 'panel-left-close'
  | 'panel-left-open'
  | 'sun'
  | 'moon'
  | 'shield-check'
  | 'chevron-right'
  | 'sparkles';

interface IconDefinition {
  paths: readonly string[];
  circles?: readonly { cx: number; cy: number; r: number }[];
  rects?: readonly { x: number; y: number; width: number; height: number; rx?: number }[];
  polylines?: readonly string[];
  lines?: readonly { x1: number; y1: number; x2: number; y2: number }[];
}

const ICONS: Record<LucideIconName, IconDefinition> = {
  layers: {
    paths: [
      'm12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83Z',
      'm22 17.65-9.17 4.16a2 2 0 0 1-1.66 0L2 17.65',
      'm22 12.65-9.17 4.16a2 2 0 0 1-1.66 0L2 12.65'
    ]
  },
  'layout-dashboard': {
    paths: [],
    rects: [
      { x: 3, y: 3, width: 7, height: 9, rx: 1 },
      { x: 14, y: 3, width: 7, height: 5, rx: 1 },
      { x: 14, y: 12, width: 7, height: 9, rx: 1 },
      { x: 3, y: 16, width: 7, height: 5, rx: 1 }
    ]
  },
  'folder-kanban': {
    paths: [
      'M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.93a2 2 0 0 1-1.66-.9l-.82-1.2A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2Z',
      'M8 10v4',
      'M12 10v2',
      'M16 10v6'
    ]
  },
  'check-square': {
    paths: ['m9 11 3 3L22 4', 'M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11']
  },
  'columns-3': {
    paths: ['M9 3v18', 'M15 3v18'],
    rects: [{ x: 3, y: 3, width: 18, height: 18, rx: 2 }]
  },
  users: {
    paths: [
      'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2',
      'M22 21v-2a4 4 0 0 0-3-3.87',
      'M16 3.13a4 4 0 0 1 0 7.75'
    ],
    circles: [{ cx: 9, cy: 7, r: 4 }]
  },
  user: {
    paths: ['M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2'],
    circles: [{ cx: 12, cy: 7, r: 4 }]
  },
  search: {
    paths: ['m21 21-4.3-4.3'],
    circles: [{ cx: 11, cy: 11, r: 8 }]
  },
  command: {
    paths: [
      'M15 6v12a3 3 0 1 0 3-3H6a3 3 0 1 0 3 3V6a3 3 0 1 0-3 3h12a3 3 0 1 0-3-3'
    ]
  },
  bell: {
    paths: [
      'M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9',
      'M10.3 21a1.94 1.94 0 0 0 3.4 0'
    ]
  },
  'bell-off': {
    paths: [
      'M8.7 3A6 6 0 0 1 18 8a21.3 21.3 0 0 0 .6 5',
      'M17 17H3s3-2 3-9a4.67 4.67 0 0 1 .3-1.7',
      'M10.3 21a1.94 1.94 0 0 0 3.4 0',
      'm2 2 20 20'
    ]
  },
  plus: {
    paths: ['M5 12h14', 'M12 5v14']
  },
  'arrow-right': {
    paths: ['M5 12h14', 'm12 5 7 7-7 7']
  },
  'arrow-left': {
    paths: ['m12 19-7-7 7-7', 'M19 12H5']
  },
  'refresh-cw': {
    paths: [
      'M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8',
      'M21 3v5h-5',
      'M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16',
      'M8 16H3v5'
    ]
  },
  calendar: {
    paths: ['M8 2v4', 'M16 2v4', 'M3 10h18'],
    rects: [{ x: 3, y: 4, width: 18, height: 18, rx: 2 }]
  },
  clock: {
    paths: ['M12 6v6l4 2'],
    circles: [{ cx: 12, cy: 12, r: 10 }]
  },
  'alert-circle': {
    paths: ['M12 8v4', 'M12 16h.01'],
    circles: [{ cx: 12, cy: 12, r: 10 }]
  },
  'alert-triangle': {
    paths: [
      'm21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3',
      'M12 9v4',
      'M12 17h.01'
    ]
  },
  'check-circle-2': {
    paths: ['m9 12 2 2 4-4'],
    circles: [{ cx: 12, cy: 12, r: 10 }]
  },
  zap: {
    paths: ['M4 14a1 1 0 0 1-.78-1.63l9.9-10.2a.5.5 0 0 1 .86.46l-1.92 6.02A1 1 0 0 0 13 10h7a1 1 0 0 1 .78 1.63l-9.9 10.2a.5.5 0 0 1-.86-.46l1.92-6.02A1 1 0 0 0 11 14z']
  },
  'list-todo': {
    paths: ['m3 17 2 2 4-4', 'M13 6h8', 'M13 12h8', 'M13 18h8'],
    rects: [{ x: 3, y: 5, width: 6, height: 6, rx: 1 }]
  },
  hourglass: {
    paths: [
      'M5 22h14',
      'M5 2h14',
      'M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22',
      'M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2'
    ]
  },
  'trash-2': {
    paths: [
      'M3 6h18',
      'M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6',
      'M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2',
      'M10 11v6',
      'M14 11v6'
    ]
  },
  pencil: {
    paths: [
      'M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z',
      'm15 5 4 4'
    ]
  },
  eye: {
    paths: ['M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0'],
    circles: [{ cx: 12, cy: 12, r: 3 }]
  },
  'eye-off': {
    paths: [
      'M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49',
      'M14.084 14.158a3 3 0 0 1-4.242-4.242',
      'M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143',
      'm2 2 20 20'
    ]
  },
  'log-out': {
    paths: ['M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4', 'm16 17 5-5-5-5', 'M21 12H9']
  },
  lock: {
    paths: ['M7 11V7a5 5 0 0 1 10 0v4'],
    rects: [{ x: 3, y: 11, width: 18, height: 11, rx: 2 }]
  },
  'grip-vertical': {
    paths: [],
    circles: [
      { cx: 9, cy: 12, r: 1 },
      { cx: 9, cy: 5, r: 1 },
      { cx: 9, cy: 19, r: 1 },
      { cx: 15, cy: 12, r: 1 },
      { cx: 15, cy: 5, r: 1 },
      { cx: 15, cy: 19, r: 1 }
    ]
  },
  'message-square': {
    paths: ['M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z']
  },
  send: {
    paths: ['M14.536 21.686a.5.5 0 0 0 .937-.024l6.5-19a.496.496 0 0 0-.635-.635l-19 6.5a.5.5 0 0 0-.024.937l7.93 3.18a2 2 0 0 1 1.112 1.11z', 'm21.854 2.147-10.94 10.939']
  },
  x: {
    paths: ['M18 6 6 18', 'm6 6 12 12']
  },
  menu: {
    paths: ['M4 12h16', 'M4 6h16', 'M4 18h16']
  },
  'shield-alert': {
    paths: [
      'M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z',
      'M12 8v4',
      'M12 16h.01'
    ]
  },
  'pie-chart': {
    paths: [
      'M21 12c.552 0 1.005-.449.95-.998a10 10 0 0 0-8.953-8.951c-.55-.055-.998.398-.998.95v8a1 1 0 0 0 1 1z',
      'M21.21 15.89A10 10 0 1 1 8 2.83'
    ]
  },
  'bar-chart-3': {
    paths: ['M3 3v16a2 2 0 0 0 2 2h16', 'M18 17V9', 'M13 17V5', 'M8 17v-3']
  },
  'folder-x': {
    paths: [
      'M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z',
      'm9.5 10.5 5 5',
      'm14.5 10.5-5 5'
    ]
  },
  'user-plus': {
    paths: ['M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2', 'M19 8v6', 'M22 11h-6'],
    circles: [{ cx: 9, cy: 7, r: 4 }]
  },
  'panel-left-close': {
    paths: ['M9 3v18', 'm16 15-3-3 3-3'],
    rects: [{ x: 3, y: 3, width: 18, height: 18, rx: 2 }]
  },
  'panel-left-open': {
    paths: ['M9 3v18', 'm14 9 3 3-3 3'],
    rects: [{ x: 3, y: 3, width: 18, height: 18, rx: 2 }]
  },
  sun: {
    paths: [
      'M12 2v2',
      'M12 20v2',
      'm4.93 4.93 1.41 1.41',
      'm17.66 17.66 1.41 1.41',
      'M2 12h2',
      'M20 12h2',
      'm6.34 17.66-1.41 1.41',
      'm19.07 4.93-1.41 1.41'
    ],
    circles: [{ cx: 12, cy: 12, r: 4 }]
  },
  moon: {
    paths: ['M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z']
  },
  'shield-check': {
    paths: [
      'M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z',
      'm9 12 2 2 4-4'
    ]
  },
  'chevron-right': {
    paths: ['m9 18 6-6-6-6']
  },
  sparkles: {
    paths: [
      'm12 3-1.912 5.813a2 2 0 0 1-1.275 1.275L3 12l5.813 1.912a2 2 0 0 1 1.275 1.275L12 21l1.912-5.813a2 2 0 0 1 1.275-1.275L21 12l-5.813-1.912a2 2 0 0 1-1.275-1.275L12 3Z',
      'M5 3v4',
      'M19 17v4',
      'M3 5h4',
      'M17 19h4'
    ]
  }
};

@Component({
  selector: 'app-tf-icon',
  standalone: true,
  template: `
    <svg
      xmlns="http://www.w3.org/2000/svg"
      [attr.width]="size()"
      [attr.height]="size()"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="1.8"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden="true"
      class="tf-lucide-icon">
      @for (d of def().paths; track d) {
        <path [attr.d]="d" />
      }
      @for (r of def().rects ?? []; track $index) {
        <rect
          [attr.x]="r.x"
          [attr.y]="r.y"
          [attr.width]="r.width"
          [attr.height]="r.height"
          [attr.rx]="r.rx ?? 0" />
      }
      @for (c of def().circles ?? []; track $index) {
        <circle [attr.cx]="c.cx" [attr.cy]="c.cy" [attr.r]="c.r" />
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      flex-shrink: 0;
      line-height: 1;
    }
    .tf-lucide-icon {
      display: block;
    }
  `
})
export class TfIconComponent {
  readonly name = input.required<LucideIconName>();
  readonly size = input<number>(18);

  protected readonly def = computed(() => ICONS[this.name()] ?? ICONS['layers']);
}
