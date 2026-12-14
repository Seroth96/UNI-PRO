import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AppInfoService } from './app-info.service';

describe('AppInfoService', () => {
  let http: HttpTestingController;
  let service: AppInfoService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(AppInfoService);
  });

  afterEach(() => http.verify());

  it('pobiera dane raz i nie ponawia po powrocie na kartę', () => {
    expect(service.versionLine()).toBeNull();
    http.expectOne('/api/app-info').flush({ environment: 'Staging', version: 'edge', commitSha: 'a1b2c3d' });

    document.dispatchEvent(new Event('visibilitychange'));
    TestBed.inject(AppInfoService);

    http.expectNone('/api/app-info');
    expect(service.isStaging()).toBe(true);
    expect(service.versionLine()).toBe('STAGING · edge · a1b2c3d');
  });

  it('po błędzie sieci zostaje bez danych', () => {
    http.expectOne('/api/app-info').error(new ProgressEvent('error'));

    expect(service.info()).toBeNull();
    expect(service.isStaging()).toBe(false);
    expect(service.versionLine()).toBeNull();
  });
});
