import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { DomSanitizer } from '@angular/platform-browser';

import { VideoEmbedComponent } from './video-embed';

describe('VideoEmbedComponent', () => {
  let fixture: ComponentFixture<VideoEmbedComponent>;
  let c: VideoEmbedComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [VideoEmbedComponent, TranslateModule.forRoot()],
    }).compileComponents();
    fixture = TestBed.createComponent(VideoEmbedComponent);
    c = fixture.componentInstance;
  });

  function setInputs(p: { provider?: string | null; videoId?: string | null; videoUrl?: string | null; title?: string | null }) {
    if ('provider' in p) fixture.componentRef.setInput('provider', p.provider);
    if ('videoId' in p) fixture.componentRef.setInput('videoId', p.videoId);
    if ('videoUrl' in p) fixture.componentRef.setInput('videoUrl', p.videoUrl);
    if ('title' in p) fixture.componentRef.setInput('title', p.title);
    fixture.detectChanges();
  }

  it('embedUrl null si rien de résolu', () => {
    setInputs({});
    expect(c['embedUrl']()).toBeNull();
  });

  it('utilise provider+id back en priorité', () => {
    setInputs({ provider: 'youtube', videoId: 'dQw4w9WgXcQ' });
    const url = TestBed.inject(DomSanitizer).sanitize(4 /* RESOURCE_URL */, c['embedUrl']());
    expect(url).toContain('youtube-nocookie.com/embed/dQw4w9WgXcQ');
  });

  it('fallback : parse videoUrl si provider/id absents', () => {
    setInputs({ videoUrl: 'https://vimeo.com/123456789' });
    const url = TestBed.inject(DomSanitizer).sanitize(4, c['embedUrl']());
    expect(url).toContain('player.vimeo.com/video/123456789');
  });

  it('embedUrl null si id invalide', () => {
    setInputs({ provider: 'youtube', videoId: 'bad' });
    expect(c['embedUrl']()).toBeNull();
  });

  it('titre et url d\'origine exposés', () => {
    setInputs({ title: 'Mon titre', videoUrl: 'https://youtu.be/dQw4w9WgXcQ' });
    expect(c['videoTitle']()).toBe('Mon titre');
    expect(c['originalUrl']()).toBe('https://youtu.be/dQw4w9WgXcQ');
  });
});
