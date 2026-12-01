import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DictionaryDto } from '../../models/api.models';
import { CNC_DICTIONARY } from '../../testing/fixtures';
import { DictionariesAdminPage } from './dictionaries-admin';

describe('DictionariesAdminPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<DictionariesAdminPage>;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const all = <T extends HTMLElement>(selector: string): T[] => Array.from(root().querySelectorAll<T>(selector));
  const one = <T extends HTMLElement>(selector: string): T => {
    const element = root().querySelector<T>(selector);
    if (element === null) {
      throw new Error(`Brak elementu ${selector}`);
    }
    return element;
  };
  const buttonByText = (text: string): HTMLButtonElement => {
    const button = all<HTMLButtonElement>('button').find((candidate) => candidate.textContent?.trim() === text);
    if (button === undefined) {
      throw new Error(`Brak przycisku ${text}`);
    }
    return button;
  };

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function setup(dictionary: DictionaryDto = CNC_DICTIONARY): Promise<void> {
    await TestBed.configureTestingModule({
      imports: [DictionariesAdminPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(DictionariesAdminPage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(dictionary);
    await settle();
  }

  async function openTab(label: string): Promise<void> {
    one<HTMLElement>('[role=tablist]');
    const tab = all<HTMLButtonElement>('[role=tab]').find((candidate) => candidate.textContent?.trim() === label);
    tab?.click();
    await settle();
  }

  async function flushWrite(url: string, method: string, body: object | null, status = 200, refreshed: DictionaryDto = CNC_DICTIONARY): Promise<void> {
    const request = http.expectOne(url);
    expect(request.request.method).toBe(method);
    if (status >= 400) {
      request.flush(body, { status, statusText: 'Error' });
    } else {
      request.flush(body);
      http.expectOne('/api/dictionaries').flush(refreshed);
    }
    await settle();
  }

  const type = async (selector: string, value: string): Promise<void> => {
    const input = one<HTMLInputElement>(selector);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };

  afterEach(() => http.verify());

  it('pokazuje pięć zakładek i domyślnie Przypisania', async () => {
    await setup();

    expect(all('[role=tab]').map((tab) => tab.textContent?.trim())).toEqual([
      'Przypisania',
      'Części CNC',
      'Typy wentylatorów',
      'Materiały',
      'Etapy produkcji',
    ]);
    expect(one('[role=tab][aria-selected=true]').textContent?.trim()).toBe('Przypisania');
    expect(root().querySelector('app-assignments-tab')).not.toBeNull();
  });

  it('przełącza zakładki', async () => {
    await setup();

    await openTab('Materiały');
    expect(root().querySelector('app-materials-tab')).not.toBeNull();
    expect(root().querySelector('app-assignments-tab')).toBeNull();

    await openTab('Etapy produkcji');
    expect(root().querySelector('app-stages-tab')).not.toBeNull();
  });

  it('pokazuje błąd, gdy nie uda się wczytać słowników', async () => {
    await TestBed.configureTestingModule({
      imports: [DictionariesAdminPage],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(DictionariesAdminPage);
    fixture.detectChanges();
    http.expectOne('/api/dictionaries').flush(null, { status: 500, statusText: 'Error' });
    await settle();

    expect(one('.error-banner').textContent).toContain('Nie udało się wczytać słowników.');
  });

  describe('Przypisania', () => {
    const checkboxes = (): HTMLInputElement[] => all<HTMLInputElement>('.assignment-item input');
    const checked = (): string[] =>
      all<HTMLElement>('.assignment-item')
        .filter((item) => item.querySelector<HTMLInputElement>('input')?.checked)
        .map((item) => item.querySelector('b')?.textContent ?? '');

    it('zaznacza części przypisane do pierwszego typu i pokazuje licznik wszystkich części, także spoza CNC', async () => {
      await setup();

      expect(checkboxes().length).toBe(8);
      expect(checked()).toEqual(['Ł', 'TW', 'S', 'TN', 'BN', 'Kszt']);
      expect(one('.counter').textContent).toContain('Wybrano 6 z 8');
      expect(buttonByText('Zapisz przypisania').disabled).toBe(true);
    });

    it('po zmianie zaznaczenia aktualizuje licznik i odblokowuje zapis', async () => {
      await setup();

      checkboxes()[3].click();
      await settle();

      expect(one('.counter').textContent).toContain('Wybrano 7 z 8');
      expect(buttonByText('Zapisz przypisania').disabled).toBe(false);

      checkboxes()[3].click();
      await settle();

      expect(buttonByText('Zapisz przypisania').disabled).toBe(true);
    });

    it('po zmianie typu pokazuje jego przypisania i odrzuca niezapisane zmiany', async () => {
      await setup();
      checkboxes()[3].click();
      await settle();

      const select = one<HTMLSelectElement>('#assignment-fan-type');
      select.value = '2';
      select.dispatchEvent(new Event('change'));
      await settle();

      expect(checked()).toEqual(['Ł', 'TW', 'TW2', 'TN', 'PNK', 'Kszt']);
      expect(buttonByText('Zapisz przypisania').disabled).toBe(true);

      select.value = '4';
      select.dispatchEvent(new Event('change'));
      await settle();

      expect(checked()).toEqual([]);
      expect(one('.counter').textContent).toContain('Wybrano 0 z 8');
    });

    it('zapisuje przypisania, w tym części spoza CNC, i odświeża słowniki', async () => {
      await setup();
      checkboxes()[3].click();
      await settle();

      buttonByText('Zapisz przypisania').click();
      const put = http.expectOne('/api/dictionaries/fan-types/1/parts');
      expect(put.request.method).toBe('PUT');
      expect((put.request.body as { cuttingPartIds: number[] }).cuttingPartIds.sort((a, b) => a - b)).toEqual([1, 2, 3, 4, 5, 6, 13]);
      put.flush([]);
      http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
      await settle();

      expect(one('.success-banner').textContent).toContain('Przypisania zapisane');
    });

    it('pokazuje komunikat serwera, gdy zapis przypisań się nie powiedzie', async () => {
      await setup();
      checkboxes()[3].click();
      await settle();
      buttonByText('Zapisz przypisania').click();

      await flushWrite('/api/dictionaries/fan-types/1/parts', 'PUT', { detail: 'Nieznana część.' }, 400);

      expect(one('.error-banner').textContent).toContain('Nieznana część.');
    });
  });

  describe('Typy wentylatorów', () => {
    beforeEach(async () => {
      await setup();
      await openTab('Typy wentylatorów');
    });

    it('wyświetla kod, nazwę i kolejność', async () => {
      const rows = all('tbody tr').map((row) => row.textContent?.replace(/\s+/g, ' ').trim());

      expect(rows.length).toBe(4);
      expect(rows[0]).toContain('WP');
      expect(rows[0]).toContain('Wentylator promieniowy');
    });

    it('dodaje typ i odświeża listę', async () => {
      buttonByText('+ Dodaj typ').click();
      await settle();
      await type('input[aria-label=Kod]', 'WX');
      await type('input[aria-label=Nazwa]', 'Nowy typ');

      buttonByText('Zapisz').click();
      const post = http.expectOne('/api/dictionaries/fan-types');
      expect(post.request.body).toEqual({ code: 'WX', name: 'Nowy typ', displayOrder: 5 });
      post.flush({ id: 9, code: 'WX', name: 'Nowy typ', displayOrder: 5 });
      http.expectOne('/api/dictionaries').flush({
        ...CNC_DICTIONARY,
        fanTypes: [...CNC_DICTIONARY.fanTypes, { id: 9, code: 'WX', name: 'Nowy typ', displayOrder: 5 }],
      });
      await settle();

      expect(all('tbody tr').length).toBe(5);
      expect(root().querySelector('tr.editing')).toBeNull();
    });

    it('nie wysyła formularza z pustym kodem i pokazuje błąd pola', async () => {
      buttonByText('+ Dodaj typ').click();
      await settle();
      await type('input[aria-label=Nazwa]', 'Nowy typ');

      buttonByText('Zapisz').click();
      await settle();

      expect(one('.field-error').textContent).toContain('wymagane');
      http.expectNone('/api/dictionaries/fan-types');
    });

    it('pokazuje komunikat 409 o zajętym kodzie i zostawia wiersz w edycji', async () => {
      buttonByText('+ Dodaj typ').click();
      await settle();
      await type('input[aria-label=Kod]', 'WP');
      await type('input[aria-label=Nazwa]', 'Duplikat');
      buttonByText('Zapisz').click();

      await flushWrite('/api/dictionaries/fan-types', 'POST', { detail: 'Typ o tym kodzie już istnieje.' }, 409);

      expect(one('.error-banner').textContent).toContain('Typ o tym kodzie już istnieje.');
      expect(root().querySelector('tr.editing')).not.toBeNull();
    });

    it('edytuje typ przez PUT', async () => {
      buttonByText('Edytuj').click();
      await settle();
      await type('input[aria-label=Nazwa]', 'Zmieniona nazwa');
      buttonByText('Zapisz').click();

      const put = http.expectOne('/api/dictionaries/fan-types/1');
      expect(put.request.method).toBe('PUT');
      expect(put.request.body).toEqual({ code: 'WP', name: 'Zmieniona nazwa', displayOrder: 1 });
      put.flush({});
      http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
      await settle();
    });

    it('usuwa typ po potwierdzeniu, a po anulowaniu nic nie wysyła', async () => {
      buttonByText('Usuń').click();
      await settle();
      expect(root().querySelector('app-confirm-dialog')).not.toBeNull();

      buttonByText('Anuluj').click();
      await settle();
      expect(root().querySelector('app-confirm-dialog')).toBeNull();
      http.expectNone('/api/dictionaries/fan-types/1');

      buttonByText('Usuń').click();
      await settle();
      one<HTMLButtonElement>('app-confirm-dialog .danger-button').click();
      await flushWrite('/api/dictionaries/fan-types/1', 'DELETE', null);

      expect(root().querySelector('app-confirm-dialog')).toBeNull();
    });

    it('pokazuje komunikat, gdy typ jest używany przez zamówienia', async () => {
      buttonByText('Usuń').click();
      await settle();
      one<HTMLButtonElement>('app-confirm-dialog .danger-button').click();

      await flushWrite('/api/dictionaries/fan-types/1', 'DELETE', { detail: 'Typ jest używany przez zamówienia.' }, 409);

      expect(one('.error-banner').textContent).toContain('Typ jest używany przez zamówienia.');
      expect(root().querySelector('app-confirm-dialog')).toBeNull();
    });
  });

  describe('Części CNC', () => {
    beforeEach(async () => {
      await setup();
      await openTab('Części CNC');
    });

    it('wyświetla części bez kolumny i pola CNC', async () => {
      const rows = all('tbody tr');

      expect(rows.length).toBe(8);
      expect(rows[0].textContent).toContain('Ł');
      expect(all('thead th').map((header) => header.textContent?.trim())).toEqual(['Kod', 'Nazwa', 'Kolejność', 'Akcje']);
      expect(rows[0].textContent).not.toContain('Tak');
    });

    it('dodaje część bez wysyłania oznaczenia CNC', async () => {
      buttonByText('+ Dodaj część').click();
      await settle();
      await type('input[aria-label=Kod]', 'X1');
      await type('input[aria-label=Nazwa]', 'Nowa część');
      buttonByText('Zapisz').click();

      const post = http.expectOne('/api/dictionaries/cutting-parts');
      expect(post.request.body).toEqual({ code: 'X1', name: 'Nowa część', displayOrder: 14, columnGroup: null });
      post.flush({});
      http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
      await settle();
    });

    it('zachowuje grupę kolumn przy edycji i pokazuje błąd 409 przy usuwaniu używanej części', async () => {
      all<HTMLButtonElement>('button.link').find((button) => button.textContent?.trim() === 'Edytuj' && button.closest('tr')?.textContent?.includes('Spirala'))?.click();
      await settle();
      buttonByText('Zapisz').click();
      const put = http.expectOne('/api/dictionaries/cutting-parts/3');
      expect((put.request.body as { columnGroup: string | null }).columnGroup).toBe('S-TW2');
      put.flush({});
      http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
      await settle();

      buttonByText('Usuń').click();
      await settle();
      one<HTMLButtonElement>('app-confirm-dialog .danger-button').click();
      await flushWrite('/api/dictionaries/cutting-parts/1', 'DELETE', { detail: 'Część jest używana w zamówieniach.' }, 409);

      expect(one('.error-banner').textContent).toContain('Część jest używana w zamówieniach.');
    });
  });

  describe('Materiały', () => {
    beforeEach(async () => {
      await setup();
      await openTab('Materiały');
    });

    it('oznacza materiał domyślny', async () => {
      const rows = all('tbody tr');

      expect(rows.length).toBe(3);
      expect(rows[0].textContent).toContain('Tak');
      expect(rows[1].textContent).not.toContain('Tak');
    });

    it('wysyła flagę domyślności przy edycji materiału', async () => {
      all<HTMLButtonElement>('button.link')
        .filter((button) => button.textContent?.trim() === 'Edytuj')[1]
        .click();
      await settle();
      one<HTMLInputElement>('input[aria-label=Domyślny]').click();
      await settle();
      buttonByText('Zapisz').click();

      const put = http.expectOne('/api/dictionaries/materials/2');
      expect(put.request.body).toEqual({ code: '304', name: 'Stal nierdzewna 304', displayOrder: 2, isDefault: true });
      put.flush({});
      http.expectOne('/api/dictionaries').flush(CNC_DICTIONARY);
      await settle();
    });

    it('pokazuje komunikat przy próbie usunięcia materiału domyślnego', async () => {
      buttonByText('Usuń').click();
      await settle();
      one<HTMLButtonElement>('app-confirm-dialog .danger-button').click();

      await flushWrite('/api/dictionaries/materials/1', 'DELETE', { detail: 'Nie można usunąć materiału domyślnego.' }, 409);

      expect(one('.error-banner').textContent).toContain('Nie można usunąć materiału domyślnego.');
    });
  });

  describe('Etapy produkcji', () => {
    it('wyświetla etapy tylko do odczytu z informacją', async () => {
      await setup();
      await openTab('Etapy produkcji');

      expect(all('tbody tr').length).toBe(8);
      expect(one('.admin-note').textContent).toContain('nie podlegają edycji');
      expect(all('button').filter((button) => button.textContent?.trim() === 'Edytuj').length).toBe(0);
    });
  });
});
