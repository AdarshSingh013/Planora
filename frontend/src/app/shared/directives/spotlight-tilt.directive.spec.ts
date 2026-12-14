import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SpotlightTiltDirective } from './spotlight-tilt.directive';

@Component({
  standalone: true,
  imports: [SpotlightTiltDirective],
  template: `
    <div id="tilt-card" [appSpotlightTilt]="true" [tiltMax]="6">Tilt Box</div>
    <div id="spot-card" [appSpotlightTilt]="'spot-only'">Spot Box</div>
  `
})
class TestHostComponent {}

describe('SpotlightTiltDirective', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [TestHostComponent]
    }).compileComponents();
  });

  it('adds spotlight and tilt classes and resets CSS vars on mouseleave', () => {
    const fixture = TestBed.createComponent(TestHostComponent);
    fixture.detectChanges();

    const tiltCard = fixture.nativeElement.querySelector('#tilt-card') as HTMLElement;
    const spotCard = fixture.nativeElement.querySelector('#spot-card') as HTMLElement;

    expect(tiltCard.classList.contains('tf-spotlight-box')).toBe(true);
    expect(tiltCard.classList.contains('tf-tilt-box')).toBe(true);
    expect(spotCard.classList.contains('tf-spotlight-box')).toBe(true);
    expect(spotCard.classList.contains('tf-tilt-box')).toBe(false);

    tiltCard.dispatchEvent(new MouseEvent('mouseleave'));
    expect(tiltCard.style.getPropertyValue('--tf-spot-opacity')).toBe('0');
    expect(tiltCard.style.getPropertyValue('--tf-tilt-x')).toBe('0deg');
    expect(tiltCard.style.getPropertyValue('--tf-tilt-y')).toBe('0deg');
  });
});
