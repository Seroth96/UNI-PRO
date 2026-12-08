import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HealthService } from './health.service';

describe('HealthService', () => {
  let http: HttpTestingController;
  let visibility: DocumentVisibilityState;

  function setup(): HealthService {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(HealthService);
  }

  function changeVisibility(state: DocumentVisibilityState): void {
    visibility = state;
    document.dispatchEvent(new Event('visibilitychange'));
  }

  const answer = (database = true): void => http.expectOne('/api/health').flush({ status: 'ok', database });

  beforeEach(() => {
    vi.useFakeTimers();
    visibility = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it('sprawdza API raz przy starcie i nie odpytuje cyklicznie', () => {
    const service = setup();
    answer();

    vi.advanceTimersByTime(60 * 60 * 1000);

    http.expectNone('/api/health');
    expect(service.state()).toBe('ok');
  });

  it('nie wysyła żądań, gdy karta jest ukryta', () => {
    setup();
    answer();

    changeVisibility('hidden');
    vi.advanceTimersByTime(60 * 60 * 1000);

    http.expectNone('/api/health');
  });

  it('sprawdza API od razu po każdym powrocie na kartę', () => {
    const service = setup();
    answer();

    changeVisibility('hidden');
    changeVisibility('visible');
    answer(false);
    expect(service.state()).toBe('database-down');

    changeVisibility('hidden');
    changeVisibility('visible');
    answer();
    expect(service.state()).toBe('ok');
  });

  it('przestaje nasłuchiwać po zniszczeniu', () => {
    setup();
    answer();

    TestBed.resetTestingModule();
    changeVisibility('visible');

    http.expectNone('/api/health');
  });
});
