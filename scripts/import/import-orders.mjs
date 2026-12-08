import { readFile } from 'node:fs/promises';

const SHIPPING_NOTES = {
  Wysłane: ['ReadyToShip', 'Paid', 'Shipped'],
  Zapłacone: ['ReadyToShip', 'Paid'],
};

const args = process.argv.slice(2).filter((argument) => !argument.startsWith('--'));
const [url, filePath] = args;
if (!filePath) {
  console.error('Użycie: node scripts/import/import-orders.mjs <adres-api> <plik-zamowien.json>');
  process.exit(1);
}
const apiUrl = url.replace(/\/+$/, '');

async function request(method, path, body) {
  const response = await fetch(`${apiUrl}${path}`, {
    method,
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  const payload = text ? JSON.parse(text) : null;
  if (!response.ok) {
    const detail = payload?.detail ?? Object.values(payload?.errors ?? {}).flat().join(' ') ?? '';
    throw new Error(`${method} ${path} -> ${response.status}${detail ? `: ${detail}` : ''}`);
  }
  return payload;
}

function identity(order) {
  return `${order.modelOrService}|${order.company}|${order.deadline}`;
}

function byCode(items) {
  return new Map(items.map((item) => [item.code.toUpperCase(), item]));
}

function partIdsFor(code, partsByCode) {
  const exact = partsByCode.get(code.toUpperCase());
  if (exact) {
    return [exact.id];
  }

  const sides = [1, 2].map((side) => partsByCode.get(`${code}${side}`.toUpperCase())).filter(Boolean);
  return sides.map((part) => part.id);
}

async function importOrder(entry, month, dictionaries) {
  const fanType = dictionaries.fanTypes.get(entry.fanTypeCode.toUpperCase());
  const material = dictionaries.materials.get(entry.materialCode.toUpperCase());
  if (!fanType) {
    throw new Error(`Nieznany typ wentylatora: ${entry.fanTypeCode}`);
  }
  if (!material) {
    throw new Error(`Nieznany materiał: ${entry.materialCode}`);
  }

  const shippingSteps = SHIPPING_NOTES[entry.notes] ?? [];
  let order = await request('POST', '/api/orders', {
    orderNumber: entry.orderNumber,
    modelOrService: entry.modelOrService,
    fanTypeId: fanType.id,
    materialId: material.id,
    company: entry.company,
    quantity: entry.quantity,
    deadline: entry.deadline,
    isUrgent: false,
    motorNote: entry.motorNote ?? null,
    notes: shippingSteps.length > 0 ? null : (entry.notes ?? null),
    productionMonth: month,
  });

  const warnings = [];

  for (const [code, status] of Object.entries(entry.stages ?? {})) {
    const stage = dictionaries.stages.get(code.toUpperCase());
    const current = order.stages.find((candidate) => candidate.stageId === stage?.id);
    if (!stage || !current) {
      warnings.push(`brak etapu ${code}`);
    } else if (current.status !== status) {
      await request('PATCH', `/api/orders/${order.id}/stages/${stage.id}`, { status });
    }
  }

  for (const [code, status] of Object.entries(entry.cuttingParts ?? {})) {
    const ids = partIdsFor(code, dictionaries.parts);
    if (ids.length === 0) {
      warnings.push(`brak części ${code}`);
    }
    for (const id of ids) {
      const current = order.cuttingParts.find((candidate) => candidate.cuttingPartId === id);
      if (!current) {
        warnings.push(`część ${code} (id ${id}) niedostępna w zamówieniu`);
      } else if (current.status !== status) {
        await request('PATCH', `/api/orders/${order.id}/cutting-parts/${id}`, { status });
      }
    }
  }

  for (const step of shippingSteps) {
    order = await request('PATCH', `/api/orders/${order.id}/shipping`, { status: step });
  }

  return { id: order.id, warnings };
}

async function main() {
  const data = JSON.parse(await readFile(filePath, 'utf8'));
  const month = data.productionMonth;
  const dictionary = await request('GET', '/api/dictionaries');
  const dictionaries = {
    fanTypes: byCode(dictionary.fanTypes),
    materials: byCode(dictionary.materials),
    stages: byCode(dictionary.productionStages),
    parts: byCode(dictionary.cuttingParts),
  };

  const existing = new Map();
  for (const order of await request('GET', `/api/orders?month=${month}`)) {
    const key = identity(order);
    existing.set(key, (existing.get(key) ?? 0) + 1);
  }

  const summary = { added: [], skipped: [], errors: [] };

  for (const entry of data.orders) {
    const key = identity(entry);
    if ((existing.get(key) ?? 0) > 0) {
      existing.set(key, existing.get(key) - 1);
      summary.skipped.push(entry.orderNumber);
      continue;
    }

    try {
      const { id, warnings } = await importOrder(entry, month, dictionaries);
      summary.added.push(entry.orderNumber);
      console.log(`+ LP ${entry.orderNumber} ${entry.modelOrService} (id ${id})${warnings.length > 0 ? `, uwagi: ${warnings.join('; ')}` : ''}`);
    } catch (error) {
      summary.errors.push(entry.orderNumber);
      console.error(`! LP ${entry.orderNumber} ${entry.modelOrService}: ${error.message}`);
    }
  }

  console.log(`\nMiesiąc ${month}: dodane ${summary.added.length}, pominięte ${summary.skipped.length}, błędy ${summary.errors.length}.`);
  if (summary.skipped.length > 0) {
    console.log(`Pominięte LP (już istnieją): ${summary.skipped.join(', ')}`);
  }
  if (summary.errors.length > 0) {
    console.log(`LP z błędem (zamówienie mogło zostać utworzone częściowo): ${summary.errors.join(', ')}`);
    process.exitCode = 1;
  }
}

main().catch((error) => {
  console.error(`Import przerwany: ${error.message}`);
  process.exitCode = 1;
});
