import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';

describe('App', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  it('shows that the API works when /api/health succeeds', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/health').flush({ status: 'ok', database: true });
    await fixture.whenStable();

    const text = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="health"]')?.textContent;
    expect(text).toContain('API działa');
  });

  it('shows an error when /api/health fails', async () => {
    const fixture = TestBed.createComponent(App);
    http.expectOne('/api/health').flush(null, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    const text = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="health"]')?.textContent;
    expect(text).toContain('Brak połączenia');
  });
});
