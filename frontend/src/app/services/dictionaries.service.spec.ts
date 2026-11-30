import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FanTypeDto } from '../models/api.models';
import { CNC_DICTIONARY, DICTIONARY } from '../testing/fixtures';
import { DictionariesService } from './dictionaries.service';

describe('DictionariesService', () => {
  let service: DictionariesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DictionariesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('pobiera słowniki tylko raz i zapisuje je w sygnale current', () => {
    service.load().subscribe();
    service.load().subscribe();

    http.expectOne('/api/dictionaries').flush(DICTIONARY);

    expect(service.current()).toEqual(DICTIONARY);
  });

  it('reload pobiera słowniki ponownie i odświeża current', () => {
    service.load().subscribe();
    http.expectOne('/api/dictionaries').flush(DICTIONARY);

    service.reload().subscribe();
    http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);

    expect(service.current()).toEqual(CNC_DICTIONARY);
  });

  it('po udanym zapisie typu wentylatora odświeża słowniki', () => {
    const request = { code: 'WX', name: 'Nowy', displayOrder: 5 };
    let result: FanTypeDto | null = null;
    service.createFanType(request).subscribe((value) => (result = value));

    const post = http.expectOne('/api/dictionaries/fan-types');
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual(request);
    post.flush({ id: 9, ...request });
    http.expectOne('/api/dictionaries').flush(DICTIONARY);

    expect(result).toEqual({ id: 9, ...request });
    expect(service.current()).toEqual(DICTIONARY);
  });

  it('wysyła aktualizacje i usunięcia na właściwe adresy i odświeża słowniki', () => {
    const calls: [() => void, string, string][] = [
      [() => service.updateFanType(1, { code: 'A', name: 'B', displayOrder: 1 }).subscribe(), 'PUT', '/api/dictionaries/fan-types/1'],
      [() => service.deleteFanType(1).subscribe(), 'DELETE', '/api/dictionaries/fan-types/1'],
      [
        () => service.createCuttingPart({ code: 'A', name: 'B', isCnc: true, displayOrder: 1, columnGroup: null }).subscribe(),
        'POST',
        '/api/dictionaries/cutting-parts',
      ],
      [
        () => service.updateCuttingPart(2, { code: 'A', name: 'B', isCnc: true, displayOrder: 1, columnGroup: null }).subscribe(),
        'PUT',
        '/api/dictionaries/cutting-parts/2',
      ],
      [() => service.deleteCuttingPart(2).subscribe(), 'DELETE', '/api/dictionaries/cutting-parts/2'],
      [
        () => service.createMaterial({ code: 'A', name: 'B', displayOrder: 1, isDefault: false }).subscribe(),
        'POST',
        '/api/dictionaries/materials',
      ],
      [
        () => service.updateMaterial(3, { code: 'A', name: 'B', displayOrder: 1, isDefault: true }).subscribe(),
        'PUT',
        '/api/dictionaries/materials/3',
      ],
      [() => service.deleteMaterial(3).subscribe(), 'DELETE', '/api/dictionaries/materials/3'],
    ];

    for (const [run, method, url] of calls) {
      run();
      const write = http.expectOne(url);
      expect(write.request.method).toBe(method);
      write.flush(null);
      http.expectOne('/api/dictionaries').flush(DICTIONARY);
    }
  });

  it('zapisuje przypisania części i odświeża słowniki', () => {
    service.saveFanTypeParts(4, [1, 2]).subscribe();

    const put = http.expectOne('/api/dictionaries/fan-types/4/parts');
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual({ cuttingPartIds: [1, 2] });
    put.flush([]);
    http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);

    expect(service.current()).toEqual(CNC_DICTIONARY);
  });

  it('nie odświeża słowników, gdy zapis się nie powiódł', () => {
    let failed = false;
    service.deleteFanType(1).subscribe({ error: () => (failed = true) });

    http.expectOne('/api/dictionaries/fan-types/1').flush({ detail: 'Konflikt' }, { status: 409, statusText: 'Conflict' });

    expect(failed).toBe(true);
    http.expectNone('/api/dictionaries');
  });
});
