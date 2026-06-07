import {AfterViewInit, Component, inject} from '@angular/core';
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { ScrollToPlugin } from 'gsap/ScrollToPlugin';
import {ViewportScroller} from '@angular/common';

gsap.registerPlugin(ScrollTrigger);
gsap.registerPlugin(ScrollToPlugin);

@Component({
  selector: 'app-hero-elem',
  imports: [],
  templateUrl: './hero-elem.html',
  styleUrl: './hero-elem.css',
})
export class HeroElem implements AfterViewInit {

  ngAfterViewInit(): void {

    // =========================
    // 🎬 1. INTRO (safe)
    // =========================

    const tl = gsap.timeline();

    tl.from('.base-layer', {
      opacity: 0,
      scale: 1.1,
      duration: 1.2,
      ease: 'power2.out'
    });

    tl.from('.layer', {
      opacity: 0,
      y: 40, // ⚠️ temporaire uniquement
      stagger: 0.15,
      duration: 0.8,
      ease: 'power3.out'
    }, "-=0.8");

    // =========================
    // 🌊 2. FLOAT (SANS toucher y)
    // =========================

    gsap.utils.toArray('.layer').forEach((layer: any, i) => {
      gsap.to(layer, {
        yPercent: 2 + i, // 🔥 IMPORTANT → pas y
        duration: 4 + i,
        repeat: -1,
        yoyo: true,
        ease: "sine.inOut"
      });
    });

    // =========================
    // 🎥 4. CAMERA (safe)
    // =========================

    gsap.fromTo('.hero',
      {scale: 1.03},
      {
        scale: 1,
        duration: 1.5,
        ease: 'power2.out'
      }
    );
  }

  public scrollToSection() {

    gsap.to('.hero', {
      opacity: 0.8,
      scale: 0.98,
      duration: 0.3
    });

    gsap.to(window, {
      duration: 1,
      scrollTo: { y: '#reward' },
      ease: 'power2.out'
    });
  }
}
