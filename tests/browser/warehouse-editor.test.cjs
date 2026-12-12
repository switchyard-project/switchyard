const { test, before, after } = require('node:test');
const assert = require('node:assert/strict');
const { execFileSync, spawn } = require('node:child_process');
const { once } = require('node:events');
const { mkdtemp, rm } = require('node:fs/promises');
const { tmpdir } = require('node:os');
const path = require('node:path');
const net = require('node:net');
const { chromium } = require('playwright');

let browser, server, serverExit, directory, baseUrl;
const root = path.resolve(__dirname, '../..');
let sequence = 0;
const nativeFetch = global.fetch;
const cookies = new Map();
let csrf;
global.fetch = async (url, options = {}) => {
    const response = await nativeFetch(url, { ...options, headers: { ...options.headers,
        Cookie: [...cookies].map(([key, value]) => `${key}=${value}`).join('; '), ...(csrf ? { 'X-CSRF-TOKEN': csrf } : {}) } });
    for (const cookie of response.headers.getSetCookie()) {
        const [pair] = cookie.split(';'); const split = pair.indexOf('='); cookies.set(pair.slice(0, split), pair.slice(split + 1));
    }
    return response;
};

before(async () => {
    directory = await mkdtemp(path.join(tmpdir(), 'switchyard-editor-'));
    const listener = net.createServer();
    await new Promise(resolve => listener.listen(0, '127.0.0.1', resolve));
    const port = listener.address().port;
    await new Promise(resolve => listener.close(resolve));
    baseUrl = `http://127.0.0.1:${port}`;
    server = spawn('dotnet', [path.join(root, 'src/Switchyard.Api/bin/Release/net10.0/Switchyard.Api.dll')], {
        cwd: path.join(root, 'src/Switchyard.Api'),
        env: { ...process.env, ASPNETCORE_URLS: baseUrl.replace("127.0.0.1", "0.0.0.0"), ASPNETCORE_ENVIRONMENT: 'Development', Demo__Enabled: 'false', LocalRobots__AutoStart: 'false', Bootstrap__AdminEmail: 'browser@switchyard.local', Bootstrap__AdminPassword: 'Browser.Tests-2026!', Database__Path: path.join(directory, 'test.db') },
        stdio: ['ignore', 'pipe', 'pipe']
    });
    let output = '';
    server.stdout.on('data', data => { output += data; });
    server.stderr.on('data', data => { output += data; });
    serverExit = new Promise(resolve => server.on('exit', resolve));
    for (let attempt = 0; attempt < 100; attempt++) {
        try { if ((await fetch(`${baseUrl}/api/auth/csrf`)).ok) break; } catch { /* Wait for this test server. */ }
        if (attempt === 99 || server.exitCode !== null) throw new Error(`API did not start. Build Release first.\n${output}`);
        await new Promise(resolve => setTimeout(resolve, 100));
    }
    csrf = (await (await fetch(`${baseUrl}/api/auth/csrf`)).json()).token;
    const login = await fetch(`${baseUrl}/api/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: 'browser@switchyard.local', password: 'Browser.Tests-2026!' }) });
    assert.equal(login.status, 200);
    csrf = (await (await fetch(`${baseUrl}/api/auth/csrf`)).json()).token;
    browser = await chromium.launch();
    const newContext = browser.newContext.bind(browser);
    browser.newContext = async options => {
        const context = await newContext({ ...options, extraHTTPHeaders: { 'X-CSRF-TOKEN': csrf } });
        await context.addCookies([...cookies].map(([name, value]) => ({ name, value, url: baseUrl, sameSite: 'Strict' })));
        return context;
    };
});

async function stopTestApi(api, exited) {
    if (api.exitCode === null && api.signalCode === null) {
        // Node terminates the parent abruptly on Windows. Include its local robot processes.
        if (process.platform === 'win32') execFileSync('taskkill', ['/PID', String(api.pid), '/T', '/F'], { windowsHide: true });
        else api.kill('SIGTERM');
    }
    await exited;
}

after(async () => {
    await browser?.close();
    if (server) await stopTestApi(server, serverExit);
    if (directory) await rm(directory, { recursive: true, force: true });
});

async function post(route, data) {
    const response = await fetch(baseUrl + route, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(data) });
    assert.equal(response.status, 201, await response.clone().text());
    return response.json();
}

test('Swagger UI can claim work using only the robot bearer credential', async t => {
    const warehouse = await post('/api/warehouses', { name: 'Flota Swagger', rows: 5, columns: 5 });
    const robot = await post('/api/robots', { name: 'Robot de ensayo', warehouseId: warehouse.id });
    const credential = await fetch(`${baseUrl}/api/robots/${robot.id}/credential`, { method: 'POST' });
    assert.equal(credential.status, 200);
    const { token } = await credential.json();
    const context = await browser.newContext();
    t.after(() => context.close());
    await context.clearCookies();
    await context.setExtraHTTPHeaders({});
    const page = await context.newPage();
    await page.goto(baseUrl + '/swagger/');
    await page.getByRole('button', { name: 'Authorize', exact: true }).click();
    const bearer = page.locator('.auth-container').filter({ has: page.locator('#auth-bearer-value') });
    await bearer.getByRole('textbox').fill(token);
    await bearer.getByRole('button', { name: 'Apply credentials' }).click();
    await page.locator('.dialog-ux .close-modal').click();

    const operation = page.locator('.opblock-post').filter({ has: page.locator('[data-path="/api/robots/{robotId}/tasks/claim"]') });
    await operation.locator('.opblock-summary-control').click();
    await operation.getByRole('button', { name: 'Try it out' }).click();
    await operation.getByRole('textbox').fill(robot.id);
    const response = page.waitForResponse(item => item.url() === `${baseUrl}/api/robots/${robot.id}/tasks/claim`);
    await operation.getByRole('button', { name: 'Execute', exact: true }).click();
    assert.equal((await response).status(), 204);
});

test('Swagger UI signs in, creates a warehouse and reads it back', async t => {
    const context = await browser.newContext();
    t.after(() => context.close());
    // Exercise Swagger itself, including the first anonymous CSRF exchange.
    await context.clearCookies();
    await context.setExtraHTTPHeaders({});
    const page = await context.newPage();
    await page.goto(baseUrl + '/swagger/');

    async function execute(method, route, body) {
        const operation = page.locator('.opblock-' + method.toLowerCase())
            .filter({ has: page.locator(`[data-path="${route}"]`) });
        await operation.locator('.opblock-summary-control').click();
        await operation.getByRole('button', { name: 'Try it out' }).click();
        if (body) await operation.locator('textarea.body-param__text').fill(JSON.stringify(body));
        const response = page.waitForResponse(item => item.url() === baseUrl + route && item.request().method() === method);
        await operation.getByRole('button', { name: 'Execute', exact: true }).click();
        return response;
    }

    const login = await execute('POST', '/api/auth/login', { email: 'browser@switchyard.local', password: 'Browser.Tests-2026!' });
    assert.equal(login.status(), 200);
    const created = await execute('POST', '/api/warehouses', { name: 'Almacén Swagger', rows: 8, columns: 8 });
    assert.equal(created.status(), 201);
    const { id } = await created.json();
    const list = await execute('GET', '/api/warehouses');
    assert.equal(list.status(), 200);
    assert.ok((await list.json()).some(warehouse => warehouse.id === id));
});

async function fixture(t, { mobile = false, rows = 10, columns = 12 } = {}) {
    const warehouse = await post('/api/warehouses', { name: `Editor ${++sequence}`, rows, columns });
    const context = await browser.newContext(mobile
        ? { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true }
        : { viewport: { width: 1440, height: 1100 } });
    t.after(() => context.close());
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    t.after(() => assert.deepEqual(errors, []));
    await page.goto(`${baseUrl}/design.html?warehouse=${warehouse.id}`);
    await page.waitForFunction(() => !document.querySelector('#draw-mode').disabled);
    return { page, context, warehouse, zones: async () => (await fetch(`${baseUrl}/api/warehouses/${warehouse.id}/zones`)).json() };
}

async function coordinates(page, warehouse, row, column) {
    const bounds = await page.locator('#warehouse-map').boundingBox();
    return { x: bounds.x + (column - .5) / warehouse.columns * bounds.width, y: bounds.y + (row - .5) / warehouse.rows * bounds.height };
}

async function draw(page, warehouse, from, to) {
    await page.locator('#map-scroll').scrollIntoViewIfNeeded();
    const start = await coordinates(page, warehouse, ...from);
    const end = await coordinates(page, warehouse, ...to);
    await page.mouse.move(start.x, start.y);
    await page.mouse.down();
    await page.mouse.move(end.x, end.y, { steps: 8 });
    await page.mouse.up();
}

async function save(page, name, kind = 'shelf') {
    await page.locator('#name').fill(name);
    await page.locator('#kind').selectOption(kind);
    await page.getByRole('button', { name: 'Guardar zona', exact: true }).click();
    await page.locator('#form-message[data-state="success"]').waitFor();
    await page.locator('.zone-entry').filter({ hasText: name }).waitFor();
}

test('draws in either direction, saves only on confirmation and keeps metre measurements after reload', async t => {
    const { page, warehouse, zones } = await fixture(t);
    await draw(page, warehouse, [2, 2], [4, 5]);
    assert.equal(await page.locator('#columns').inputValue(), '4');
    assert.equal(await page.locator('#rows').inputValue(), '3');
    assert.equal((await zones()).length, 0);
    await save(page, 'Estantería A');
    await draw(page, warehouse, [8, 10], [6, 8]);
    await save(page, 'Bahía sur', 'dock');
    const records = await zones();
    assert.deepEqual(records.map(({ startRow, startColumn, rows, columns }) => ({ startRow, startColumn, rows, columns })), [
        { startRow: 2, startColumn: 2, rows: 3, columns: 4 }, { startRow: 6, startColumn: 8, rows: 3, columns: 3 }
    ]);
    await page.reload();
    await page.locator('.map-zone.dock').click();
    assert.match(await page.locator('#detail-size').textContent(), /3 m de ancho × 3 m de largo/);
    assert.equal(await page.locator('#detail-area').textContent(), '9 m²');
});

test('rejects overlapping drafts, handles manual input and cancels without saving', async t => {
    const { page, warehouse, zones } = await fixture(t);
    await draw(page, warehouse, [2, 2], [3, 3]);
    await save(page, 'Ocupada');
    await draw(page, warehouse, [1, 1], [3, 3]);
    assert.equal(await page.locator('.map-preview').getAttribute('data-invalid'), 'true');
    await page.locator('#name').fill('No guardar');
    await page.getByRole('button', { name: 'Guardar zona', exact: true }).click();
    await page.locator('#form-message[data-state="error"]').waitFor();
    assert.equal((await zones()).length, 1);
    await page.getByRole('button', { name: 'Cancelar borrador' }).click();
    assert.equal(await page.locator('.map-preview').isVisible(), false);
    assert.equal(await page.locator('#rows').inputValue(), '1');
    for (const [id, value] of Object.entries({ startRow: '5', startColumn: '6', rows: '2', columns: '3' })) await page.locator(`#${id}`).fill(value);
    await save(page, 'Carga manual', 'charging');
    assert.equal((await zones())[1].kind, 'charging');
    await page.locator('#rows').fill('50');
    assert.match(await page.locator('#drawing-message').textContent(), /sale del almacén/);
    assert.equal(await page.locator('.map-preview').isVisible(), false);
});

test('selects with the keyboard and preserves focus, selection and a draft across polling', async t => {
    const { page, warehouse } = await fixture(t);
    await draw(page, warehouse, [2, 2], [3, 3]);
    await save(page, 'Seleccionada');
    await draw(page, warehouse, [6, 7], [7, 9]);
    const zone = page.locator('.map-zone');
    await zone.focus();
    await page.keyboard.press('Enter');
    await page.waitForResponse(response => response.url().endsWith(`/api/warehouses/${warehouse.id}/zones`) && response.request().method() === 'GET');
    assert.equal(await zone.evaluate(element => document.activeElement === element), true);
    assert.equal(await zone.getAttribute('aria-pressed'), 'true');
    assert.equal(await page.locator('#columns').inputValue(), '3');
    assert.equal(await page.locator('.map-preview').isVisible(), true);
    assert.equal(await page.locator('#detail-name').textContent(), 'Seleccionada');
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('.map-preview').isVisible(), false);
});

test('restores a previous draft after pointer cancellation and preserves it when the network fails', async t => {
    const { page, warehouse, zones } = await fixture(t);
    await draw(page, warehouse, [2, 2], [3, 3]);
    const start = await coordinates(page, warehouse, 6, 6);
    await page.mouse.move(start.x, start.y); await page.mouse.down();
    await page.keyboard.press('Escape'); await page.mouse.up();
    assert.equal(await page.locator('#startRow').inputValue(), '2');
    await page.route('**/api/warehouses/*/zones', route => route.abort());
    await page.locator('#refresh-button').click();
    await page.locator('#list-error:not([hidden])').waitFor();
    assert.equal(await page.locator('.map-preview').isVisible(), true);
    await page.locator('#name').fill('Sin respuesta');
    await page.getByRole('button', { name: 'Guardar zona', exact: true }).click();
    await page.locator('#form-message[data-state="error"]').waitFor();
    assert.equal(await page.locator('#name').inputValue(), 'Sin respuesta');
    assert.equal((await zones()).length, 0);
});

test('draws with touch, inspects a zone and keeps an exploration mode on mobile', async t => {
    const { page, context, warehouse, zones } = await fixture(t, { mobile: true });
    assert.equal(await page.locator('#explore-mode').getAttribute('aria-pressed'), 'true');
    await page.locator('#draw-mode').tap();
    await page.locator('#map-scroll').scrollIntoViewIfNeeded();
    const start = await coordinates(page, warehouse, 1, 1);
    const end = await coordinates(page, warehouse, 3, 3);
    const client = await context.newCDPSession(page);
    await client.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [start] });
    await client.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [end] });
    await client.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    assert.equal(await page.locator('#rows').inputValue(), '3');
    await save(page, 'Zona táctil', 'dock');
    assert.equal((await zones())[0].columns, 3);
    await page.locator('.zone-entry').tap();
    assert.equal(await page.locator('#detail-kind').textContent(), 'Bahía');
    await page.locator('#explore-mode').tap();
    assert.equal(await page.locator('#warehouse-map').evaluate(element => getComputedStyle(element).touchAction), 'auto');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
    await page.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
    const violations = await page.evaluate(async () => (await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21aa'] } })).violations.map(v => ({ id: v.id, targets: v.nodes.map(n => n.target) })));
    assert.deepEqual(violations, []);
});

test('fits a 50 by 50 metre warehouse without scrollbars and maps its corners', async t => {
    const { page, warehouse, zones } = await fixture(t, { rows: 50, columns: 50 });
    assert.equal(await page.locator('#map-scroll').evaluate(element => element.scrollWidth > element.clientWidth || element.scrollHeight > element.clientHeight), false);
    await draw(page, warehouse, [48, 48], [50, 50]);
    await save(page, 'Esquina');
    const zone = (await zones())[0];
    assert.equal(zone.startRow, 48); assert.equal(zone.startColumn, 48);
    assert.equal(zone.rows, 3); assert.equal(zone.columns, 3);
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
});

test('keeps a rejected draft when another client saves an overlapping zone first', async t => {
    const { page, warehouse, zones } = await fixture(t);
    await draw(page, warehouse, [2, 2], [4, 4]);
    await post(`/api/warehouses/${warehouse.id}/zones`, { name: 'Otro cliente', kind: 'shelf', startRow: 3, startColumn: 3, rows: 1, columns: 1 });
    await page.locator('#name').fill('Mi borrador');
    await page.getByRole('button', { name: 'Guardar zona', exact: true }).click();
    await page.locator('#form-message[data-state="error"]').waitFor();
    assert.equal(await page.locator('#name').inputValue(), 'Mi borrador');
    assert.equal(await page.locator('#columns').inputValue(), '3');
    assert.equal((await zones()).length, 1);
    await page.locator('#refresh-button').click();
    await page.locator('.zone-entry').filter({ hasText: 'Otro cliente' }).waitFor();
    assert.equal(await page.locator('.map-preview').getAttribute('data-invalid'), 'true');
});

test('opens each warehouse section directly from a narrow warehouse selector', async t => {
    const north = await post('/api/warehouses', { name: 'Almacén norte', rows: 8, columns: 12 });
    const south = await post('/api/warehouses', { name: 'Almacén sur', rows: 5, columns: 6 });
    const context = await browser.newContext({ viewport: { width: 320, height: 740 }, isMobile: true });
    t.after(() => context.close());
    const page = await context.newPage();
    await page.goto(baseUrl);
    const northNav = page.getByRole('navigation', { name: north.name, exact: true });
    const southNav = page.getByRole('navigation', { name: south.name, exact: true });
    await northNav.waitFor({ timeout: 3000 });
    for (const { name, id } of [north, south]) {
        const nav = page.getByRole('navigation', { name, exact: true });
        for (const [label, path] of [['Abrir almacén', 'warehouse']]) {
            assert.equal(await nav.getByRole('link', { name: label, exact: true }).getAttribute('href'), `/${path}.html?warehouse=${id}`);
        }
    }
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth));

    const tasksLink = southNav.getByRole('link', { name: 'Abrir almacén', exact: true });
    await tasksLink.focus();
    const refresh = page.waitForResponse(response => response.url() === `${baseUrl}/api/warehouses` && response.ok());
    await page.locator('#refresh-button').evaluate(button => button.click());
    await refresh;
    await page.waitForFunction(() => !document.querySelector('#refresh-button').disabled);
    assert.equal(await tasksLink.evaluate(link => document.activeElement === link), true);
    await tasksLink.press('Enter');
    await page.waitForURL(`**/warehouse.html?warehouse=${south.id}`);
    await page.waitForFunction(name => document.querySelector('#warehouse-name').textContent === name, south.name);
});

test('keeps links in the same warehouse during a slow context lookup', async t => {
    const warehouse = await post('/api/warehouses', { name: 'Contexto lento', rows: 6, columns: 6 });
    const context = await browser.newContext();
    t.after(() => context.close());
    const page = await context.newPage();
    const warehouseUrl = `${baseUrl}/api/warehouses/${warehouse.id}`;
    let firstLookup = true;
    await page.route(warehouseUrl, route => {
        if (firstLookup) {
            firstLookup = false;
            return;
        }
        return route.continue();
    });
    const lookup = page.waitForRequest(warehouseUrl);
    await page.goto(`${baseUrl}/design.html?warehouse=${warehouse.id}`, { waitUntil: 'domcontentloaded' });
    await lookup;
    assert.equal(await page.locator('#warehouse-name').textContent(), 'Cargando almacén…');

    const nav = page.getByRole('navigation', { name: 'Secciones del almacén' });
    const robotLink = nav.getByRole('link', { name: 'Robots', exact: true });
    assert.equal(new URL(await robotLink.getAttribute('href'), baseUrl).searchParams.get('warehouse'), String(warehouse.id));
    await robotLink.click();
    await page.waitForURL(`**/robots.html?warehouse=${warehouse.id}`);
    await page.waitForFunction(name => document.querySelector('#warehouse-name').textContent === name, warehouse.name);
    assert.equal(await page.getByRole('link', { name: 'Robots', exact: true }).getAttribute('aria-current'), 'page');
});

test('places a robot from the Robots panel and updates the existing plan after relocating it', async t => {
    const { page, context, warehouse } = await fixture(t, { mobile: true });
    const robotId = 'MAP-01';
    await post('/api/robots', { id: robotId, warehouseId: warehouse.id });
    const robots = await context.newPage();
    await robots.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);


    const marker = page.locator('.map-robot').filter({ hasText: robotId });
    assert.equal(await marker.count(), 0);
    for (const [row, column] of [[2, 3], [4, 2]]) {
        await robots.bringToFront();
        await robots.getByRole('button', { name: 'Colocar en el plano' }).click();
        await robots.getByRole('dialog').locator(`[data-row="${row}"][data-column="${column}"]`).click();
        const position = `Fila ${row}, columna ${column}`;
        await robots.locator('.robot-position').filter({ hasText: position }).waitFor();

        await page.bringToFront();
        await page.locator('#map-robot-list li').filter({ hasText: position }).waitFor({ timeout: 10000 });
        assert.equal(await marker.count(), 1);
        assert.deepEqual(await marker.evaluate(node => [node.style.gridRow, node.style.gridColumn]),
            [String(row), String(column)]);
    }
    assert.deepEqual(await robots.pageErrors(), []);
});

async function chooseCell(page, location, row, column) {
    await page.locator(`[data-location="${location}"]`).click();
    await page.getByRole('dialog').getByRole('button', { name: new RegExp(`^Fila ${row}, columna ${column}\\.`) }).click();
}

test('selects exact cells, edits and deletes pending tasks and keeps history separate', async t => {
    const { page, warehouse } = await fixture(t);
    await post(`/api/warehouses/${warehouse.id}/zones`, { name: 'Estantería', kind: 'shelf', startRow: 2, startColumn: 2, rows: 1, columns: 1 });
    await page.goto(`${baseUrl}/tasks.html?warehouse=${warehouse.id}`);
    await page.locator('[data-location="pickup"]').click();
    await page.getByRole('dialog').getByRole('button', { name: /^Fila 2, columna 3\./ }).click();
    await chooseCell(page, 'destination', 2, 5);
    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    const [task] = await fetch(`${baseUrl}/api/tasks?warehouseId=${warehouse.id}`).then(response => response.json());
    assert.deepEqual(task.pickupCell, { row: 2, column: 3 });
    await page.getByRole('button', { name: 'Editar', exact: true }).click();
    await chooseCell(page, 'destination', 3, 5);
    await page.getByRole('button', { name: 'Guardar cambios', exact: true }).click();
    await page.getByText('Pasillo (3, 5)', { exact: true }).waitFor();
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Borrar', exact: true }).click();
    await page.locator('.task-row').waitFor({ state: 'detached' });
});

test('chooses a nearby aisle by clicking a shelf for pickup and using the keyboard for delivery', async t => {
    const { page, warehouse } = await fixture(t, { rows: 7, columns: 8 });
    const addShelf = (name, startRow, startColumn, rows = 1, columns = 1) =>
        post(`/api/warehouses/${warehouse.id}/zones`, { name, kind: 'shelf', startRow, startColumn, rows, columns });
    await addShelf('Estantería A', 2, 2, 3, 2);
    await addShelf('Estantería B', 3, 6, 2, 2);
    await addShelf('Estantería encerrada', 1, 8);
    await addShelf('Estantería oeste', 1, 7);
    await addShelf('Estantería sur', 2, 8);

    await page.goto(`${baseUrl}/tasks.html?warehouse=${warehouse.id}`);
    const dialog = page.getByRole('dialog');
    const pickup = page.locator('[data-location="pickup"]');
    const destination = page.locator('[data-location="destination"]');

    await pickup.click();
    await dialog.waitFor();
    const shelf = dialog.getByRole('button', { name: /Estantería A.*Fila 4, columna 2/ });
    assert.equal(await shelf.count(), 1);
    assert.equal(await dialog.getByRole('button', { name: /Estantería encerrada/ }).count(), 0);
    await shelf.click();
    await dialog.waitFor({ state: 'hidden' });
    assert.equal(await pickup.textContent(), 'Estantería A (5, 2)');

    await destination.click();
    const aisle = dialog.getByRole('button', { name: /^Fila 2, columna 7\./ });
    await aisle.focus();
    await aisle.press('ArrowDown');
    const otherShelf = dialog.getByRole('button', { name: /Estantería B.*Fila 3, columna 7/ });
    assert.equal(await otherShelf.evaluate(element => element === document.activeElement), true);
    await otherShelf.press('Enter');
    await dialog.waitFor({ state: 'hidden' });
    assert.equal(await destination.textContent(), 'Estantería B (2, 7)');

    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    const [task] = await fetch(`${baseUrl}/api/tasks?warehouseId=${warehouse.id}`).then(response => response.json());
    assert.equal(task.pickup, 'Estantería A (5, 2)');
    assert.deepEqual(task.pickupCell, { row: 5, column: 2 });
    assert.equal(task.destination, 'Estantería B (2, 7)');
    assert.deepEqual(task.destinationCell, { row: 2, column: 7 });

    await page.getByRole('button', { name: 'Editar', exact: true }).click();
    assert.equal(await pickup.textContent(), 'Estantería A (5, 2)');
    await chooseCell(page, 'destination', 6, 7);
    await page.getByRole('button', { name: 'Guardar cambios', exact: true }).click();
    await page.getByText('Pasillo (6, 7)', { exact: true }).waitFor();
    const updated = await fetch(`${baseUrl}/api/tasks/${task.id}`).then(response => response.json());
    assert.equal(updated.pickup, task.pickup);
    assert.deepEqual(updated.pickupCell, task.pickupCell);
});

test('selects the destination at the edge and corner of a cell with mouse and touch', async t => {
    const { page, warehouse } = await fixture(t, { mobile: true });
    const addZone = (name, kind, startRow, startColumn) =>
        post(`/api/warehouses/${warehouse.id}/zones`, { name, kind, startRow, startColumn, rows: 1, columns: 1 });
    await addZone('Estantería', 'shelf', 3, 3);
    await addZone('Bahía', 'dock', 1, 4);
    await page.goto(`${baseUrl}/tasks.html?warehouse=${warehouse.id}`);
    const dialog = page.getByRole('dialog');
    await page.locator('[data-location="pickup"]').tap();
    await dialog.getByRole('button', { name: /Estantería/ }).tap();

    const destination = page.locator('[data-location="destination"]');
    const choices = [
        { row: 2, column: 2, offsetX: .04, offsetY: .5, label: 'Pasillo (2, 2)', input: page.mouse },
        { row: 1, column: 4, offsetX: .96, offsetY: .96, label: 'Bahía (1, 4)', input: page.touchscreen }
    ];
    for (const { row, column, offsetX, offsetY, label, input } of choices) {
        await destination.tap();
        const point = await dialog.locator('svg').evaluate((svg, data) => {
            const { width, height } = svg.viewBox.baseVal;
            const x = (data.column - 1 + data.offsetX) * width / data.columns;
            const y = (data.row - 1 + data.offsetY) * height / data.rows;
            const screenPoint = new DOMPoint(x, y).matrixTransform(svg.getScreenCTM());
            return { x: screenPoint.x, y: screenPoint.y };
        }, { row, column, offsetX, offsetY, rows: warehouse.rows, columns: warehouse.columns });
        if (input === page.mouse) await page.mouse.click(point.x, point.y);
        else await page.touchscreen.tap(point.x, point.y);
        await dialog.waitFor({ state: 'hidden', timeout: 2000 });
        assert.equal(await destination.textContent(), label);
    }

    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    const [task] = await fetch(`${baseUrl}/api/tasks?warehouseId=${warehouse.id}`).then(response => response.json());
    assert.deepEqual(task.destinationCell, { row: 1, column: 4 });
});

test('edits and deletes zones through their details without creating duplicates', async t => {
    const { page, warehouse, zones } = await fixture(t);
    await draw(page, warehouse, [2, 2], [3, 3]); await save(page, 'Original', 'dock');
    await page.locator('#edit-zone').click();
    await page.locator('#name').fill('Renombrada');
    await page.locator('#startRow').fill('5');
    await page.getByRole('button', { name: 'Guardar zona', exact: true }).click();
    await page.locator('.zone-entry').filter({ hasText: 'Renombrada' }).waitFor();
    assert.equal((await zones()).length, 1); assert.equal((await zones())[0].startRow, 5);
    page.once('dialog', dialog => dialog.accept()); await page.locator('#delete-zone').click();
    await page.locator('.zone-entry').waitFor({ state: 'detached' });
    assert.equal((await zones()).length, 0);
});

test('follows the system, preserves the editor when toggled and remembers the choice across pages and tabs', async t => {
    const { page, context, warehouse } = await fixture(t);
    await page.emulateMedia({ colorScheme: 'dark' });
    await page.waitForFunction(() => document.documentElement.dataset.theme === 'dark');
    await draw(page, warehouse, [2, 2], [3, 3]);
    await save(page, 'Tema');
    await draw(page, warehouse, [6, 6], [7, 8]);
    await page.getByRole('button', { name: 'Activar modo claro', exact: true }).click();
    assert.equal(await page.locator('#columns').inputValue(), '3');
    assert.equal(await page.locator('#detail-name').textContent(), 'Tema');
    assert.equal(await page.locator('.map-preview').isVisible(), true);
    assert.equal(await page.evaluate(() => localStorage.getItem('switchyard.theme')), 'light');
    await page.reload();
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'light');
    for (const route of ['/', `/robots.html?warehouse=${warehouse.id}`, `/tasks.html?warehouse=${warehouse.id}`]) {
        await page.goto(baseUrl + route);
        assert.equal(await page.locator('html').getAttribute('data-theme'), 'light');
    }
    const second = await context.newPage();
    await second.goto(baseUrl);
    await second.getByRole('button', { name: 'Activar modo oscuro', exact: true }).click();
    await page.waitForFunction(() => document.documentElement.dataset.theme === 'dark');
    await page.reload();
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'dark');
});

test('keeps every panel coherent and accessible in both themes, including task states and mobile widths', async t => {
    const { page, warehouse } = await fixture(t);
    await draw(page, warehouse, [2, 2], [3, 3]);
    await save(page, 'Estantería');
    const robotId = `THEME-${warehouse.id}`;
    await post('/api/robots', { id: robotId, warehouseId: warehouse.id });
    const task = await post('/api/tasks', { pickup: 'A', destination: 'B', warehouseId: warehouse.id });
    for (const route of [`/api/robots/${robotId}/tasks/claim`, `/api/robots/${robotId}/tasks/${task.id}/completion`]) {
        const response = await fetch(baseUrl + route, { method: route.endsWith('claim') ? 'POST' : 'PUT' });
        assert.equal(response.status, 200);
    }
    await post('/api/tasks', { pickup: 'C', destination: 'D', warehouseId: warehouse.id });
    await fetch(`${baseUrl}/api/robots/${robotId}/tasks/claim`, { method: 'POST' });
    await post('/api/tasks', { pickup: 'E', destination: 'F', warehouseId: warehouse.id });
    for (const theme of ['dark', 'light']) {
        await page.evaluate(value => localStorage.setItem('switchyard.theme', value), theme);
        for (const route of ['/', '/users.html', ...['warehouse', 'design', 'robots', 'tasks', 'history'].map(name => `/${name}.html?warehouse=${warehouse.id}`)]) {
            await page.goto(baseUrl + route);
            if (route === '/users.html') await page.locator('#users-list article').first().waitFor();
            else await page.waitForFunction(() => document.querySelector('#loading-state').hidden);
            if (route.includes('?warehouse=')) {
                const heading = await page.locator('h1').boundingBox();
                const tabs = await page.locator('.section-nav').boundingBox();
                assert.ok(heading.y + heading.height < tabs.y, `Warehouse heading must precede tabs: ${route}`);
            }
            if (route.includes('design.html')) await page.locator('.map-zone').click();
            assert.equal(await page.locator('html').getAttribute('data-theme'), theme);
            const surfaces = await page.evaluate(() => [...document.querySelectorAll('.topbar, .register-panel, .registry-panel, .plan-panel, .zone-form-panel, .zone-details')].map(element => getComputedStyle(element).backgroundColor));
            assert.equal(new Set(surfaces).size, 1, `${theme} ${route}: inconsistent surfaces`);
            await page.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
            const violations = await page.evaluate(async () => (await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21aa'] } })).violations.map(v => ({ id: v.id, targets: v.nodes.map(n => n.target) })));
            assert.deepEqual(violations, [], `${theme} ${route}`);
            await page.setViewportSize({ width: 390, height: 844 });
            assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
            assert.equal(await page.locator('#theme-toggle').isVisible(), true);
            await page.setViewportSize({ width: 1440, height: 1100 });
        }
    }
});

test('the theme selector still works when local storage is blocked', async t => {
    const { page } = await fixture(t);
    await page.addInitScript(() => Object.defineProperty(window, 'localStorage', { get() { throw new DOMException('Blocked', 'SecurityError'); } }));
    await page.emulateMedia({ colorScheme: 'dark' });
    await page.reload();
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'dark');
    await page.getByRole('button', { name: 'Activar modo claro', exact: true }).click();
    assert.equal(await page.locator('html').getAttribute('data-theme'), 'light');
});

test('shows an automatic robot return to a charger after finishing its delivery', { timeout: 35000 }, async t => {
    const { page, warehouse } = await fixture(t, { rows: 1, columns: 6 });
    const robotId = 'CHARGE-01';
    await post('/api/robots', { id: robotId, warehouseId: warehouse.id });
    await post(`/api/warehouses/${warehouse.id}/zones`, {
        name: 'Cargador', kind: 'charging', startRow: 1, startColumn: 1, rows: 1, columns: 1
    });
    const placement = await page.request.put(`${baseUrl}/api/robots/${robotId}/position`, {
        data: { row: 1, column: 2 }
    });
    assert.equal(placement.status(), 200);
    const task = await post('/api/tasks', {
        warehouseId: warehouse.id, pickup: 'Recogida', destination: 'Entrega',
        pickupCell: { row: 1, column: 3 }, destinationCell: { row: 1, column: 5 }
    });

    const cell = column => page.getByText(`${robotId} · Fila 1, columna ${column}`, { exact: true });
    await cell(2).waitFor();
    const robotDll = path.join(root, 'src/Switchyard.Robot/bin/Release/net10.0/Switchyard.Robot.dll');
    const credential = await fetch(`${baseUrl}/api/robots/${robotId}/credential`, { method: 'POST' }).then(response => response.json());
    const worker = spawn('dotnet', [robotDll, '--auto', robotId, baseUrl], { env: { ...process.env, SWITCHYARD_ROBOT_TOKEN: credential.token }, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] });
    let clientError = ''; worker.stderr.on('data', data => { clientError += data; });
    const workerExit = once(worker, 'exit');
    t.after(async () => {
        if (worker.exitCode === null && worker.signalCode === null) worker.kill();
        await workerExit;
    });

    // The independent client claims the pending route itself.
    await cell(5).waitFor({ timeout: 12000 });
    const delivered = await page.request.get(`${baseUrl}/api/tasks/${task.id}`).then(response => response.json());
    assert.equal(delivered.status, 'completed');
    await cell(1).waitFor({ timeout: 14000 });
    const afterReturn = await page.request.get(`${baseUrl}/api/tasks/${task.id}`).then(response => response.json());
    assert.deepEqual(afterReturn, delivered);
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    page.once('dialog', dialog => dialog.accept());
    await page.getByText('Conexión externa', { exact: true }).click();
    await page.getByRole('button', { name: 'Revocar credencial', exact: true }).click();
    await page.getByText('Acceso externo revocado', { exact: true }).waitFor();
    const [exitCode] = await workerExit;
    assert.equal(exitCode, 1);
    assert.match(clientError, /credencial ha sido retirada/);
    assert.equal((await fetch(`${baseUrl}/api/robots/${robotId}`, { headers: { Authorization: `Bearer ${credential.token}` } })).status, 401);
});

test('the operational map is fixed, read-only and uses the warehouse heading in both themes', async t => {
    const { page, warehouse } = await fixture(t);
    await post(`/api/warehouses/${warehouse.id}/zones`, { name: 'Estantería', kind: 'shelf', startRow: 2, startColumn: 3, rows: 4, columns: 2 });
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    await page.locator('#live-map svg').waitFor();
    assert.equal(await page.locator('h1').textContent(), 'Centro de operaciones');
    assert.equal(await page.locator('#warehouse-name').textContent(), warehouse.name);
    assert.equal(await page.locator('#draw-mode').count(), 0);
    assert.equal(await page.locator('.section-nav').getByRole('link', { name: 'Almacenes', exact: true }).count(), 0);
    for (const width of [1440, 390]) for (const theme of ['dark', 'light']) {
        await page.setViewportSize({ width, height: 900 });
        await page.evaluate(value => { localStorage.setItem('switchyard.theme', value); document.documentElement.dataset.theme = value; }, theme);
        assert.equal(await page.locator('#live-map').evaluate(element => element.scrollWidth > element.clientWidth || element.scrollHeight > element.clientHeight), false);
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
        await page.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
        assert.deepEqual(await page.evaluate(async () => (await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa'] } })).violations.map(v => v.id)), []);
    }
});

test('marks actual route targets, changes from pickup to delivery and keeps robot colours aligned', async t => {
    const { page, warehouse } = await fixture(t);
    const longName = 'Robot-' + 'N'.repeat(54);
    await post('/api/robots', { name: longName, warehouseId: warehouse.id });
    await post(`/api/warehouses/${warehouse.id}/zones`, {
        name: 'Bahía de recepción', kind: 'dock', startRow: 1, startColumn: 3, rows: 1, columns: 2
    });
    const addRoute = async (id, row) => {
        await post('/api/robots', { id, warehouseId: warehouse.id });
        const position = await page.request.put(`${baseUrl}/api/robots/${id}/position`, { data: { row, column: 1 } });
        assert.equal(position.status(), 200);
        const task = await post('/api/tasks', { warehouseId: warehouse.id, pickup: 'Inicio', destination: 'Fin',
            pickupCell: { row, column: 3 }, destinationCell: { row, column: 4 } });
        const assigned = await page.request.put(`${baseUrl}/api/tasks/${task.id}/assignment`, { data: { robotId: id } });
        assert.equal(assigned.status(), 200);
        return task;
    };
    const firstTask = await addRoute('ROUTE-A', 1);
    await addRoute('ROUTE-B', 3);

    const activity = `${baseUrl}/api/warehouses/${warehouse.id}/activity`;
    const received = page.waitForResponse(response => response.url() === activity);
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    const data = await (await received).json();
    assert.equal(data.parallel, true);
    assert.equal(data.routes.length, 2);
    await page.getByText('2 rutas previstas · cálculo paralelo.', { exact: true }).waitFor();
    assert.deepEqual(await page.locator('#live-map .route').evaluateAll(lines => lines.map(line => line.getAttribute('points'))),
        ['18,18 54,18 90,18', '18,90 54,90 90,90']);

    assert.equal(await page.locator('#live-map .route-target').count(), 2);
    const labelBounds = await page.locator('#live-map .zone-icon').first().boundingBox();
    const targetBounds = await page.locator('#live-map .route-target').first().boundingBox();
    assert.ok(labelBounds.x >= targetBounds.x + targetBounds.width, 'The dock label uses the cell beside the route target');
    assert.deepEqual(await page.locator('#live-map .route-arrow').evaluateAll(arrows => arrows.map(arrow => arrow.getAttribute('transform'))),
        ['translate(90 18) rotate(0)', 'translate(90 90) rotate(0)']);
    // One robot has no position: its absence from the map must not shift other robots' colours.
    for (const theme of ['light', 'dark']) for (const width of [1440, 390]) {
        await page.setViewportSize({ width, height: 900 });
        await page.evaluate(value => { localStorage.setItem('switchyard.theme', value); document.documentElement.dataset.theme = value; }, theme);
        const colours = await page.evaluate(() => {
            const styles = selector => [...document.querySelectorAll(selector)].map(node => getComputedStyle(node));
            return { lines: styles('.route').map(style => style.stroke), targets: styles('.route-target').map(style => style.stroke),
                robots: styles('.robot-outline').map(style => style.stroke), cards: styles('.activity-robot').slice(1).map(style => style.borderLeftColor) };
        });
        assert.deepEqual(colours.lines, colours.targets);
        assert.deepEqual(colours.lines, colours.robots);
        assert.deepEqual(colours.lines, colours.cards);
        assert.equal(await page.locator('.activity-robot strong').first().textContent(), longName);
        assert.equal(await page.locator('.activity-robot').evaluateAll(cards => cards.every(card => {
            const style = getComputedStyle(card), bounds = card.getBoundingClientRect(), parent = card.parentElement.getBoundingClientRect();
            return card.scrollWidth <= card.clientWidth && bounds.left >= parent.left && bounds.right <= parent.right + 1
                && parseFloat(style.borderLeftWidth) > 0 && style.borderLeftStyle === 'solid';
        })), true);
        assert.equal(await page.evaluate(() => document.documentElement.scrollWidth > innerWidth), false);
    }
    for (const step of [1, 2]) {
        assert.equal((await page.request.put(`${baseUrl}/api/robots/ROUTE-A/tasks/${firstTask.id}/steps/${step}`)).status(), 200);
    }
    await page.waitForFunction(() => document.querySelector('.route-destination title')?.textContent === 'ROUTE-A · Entrega: Fin');
    assert.equal(await page.locator('.route-arrow').first().getAttribute('transform'), 'translate(126 18) rotate(0)');
    assert.equal(await page.locator('.route-target').first().getAttribute('x'), '110');
    // A blocked route still identifies its target but must not invent a line or an arrow.
    await post('/api/robots', { id: 'ROUTE-BLOCKER', warehouseId: warehouse.id });
    assert.equal((await page.request.put(`${baseUrl}/api/robots/ROUTE-BLOCKER/position`, { data: { row: 1, column: 4 } })).status(), 200);
    await page.getByText('1 ruta prevista · cálculo paralelo.', { exact: true }).waitFor();
    assert.equal(await page.locator('.route-arrow').count(), 1);
    assert.equal(await page.locator('.route-target').count(), 2);
});

test('an employee signs in, sees only assigned warehouses and creates a task without management controls', async t => {
    const { page, context, warehouse } = await fixture(t);
    const email = `employee-${warehouse.id}@switchyard.local`;
    const response = await fetch(`${baseUrl}/api/users`, { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, name: 'Empleado de prueba', role: 'employee', password: 'Browser.Employee-2026!', warehouseIds: [warehouse.id] }) });
    assert.equal(response.status, 200);
    await context.clearCookies();
    await context.setExtraHTTPHeaders({});
    await page.goto(`${baseUrl}/login.html`);
    await page.getByLabel('Correo electrónico').fill(email);
    await page.getByLabel('Contraseña', { exact: true }).fill('Browser.Employee-2026!');
    await page.getByRole('button', { name: 'Entrar', exact: true }).click();
    await page.waitForURL(baseUrl + '/');
    await page.locator('.warehouse-card').waitFor();
    assert.equal(await page.locator('.warehouse-card').count(), 1);
    assert.equal(await page.locator('#warehouse-form').isVisible(), false);
    await page.getByRole('link', { name: 'Abrir almacén', exact: true }).click();
    await page.getByRole('link', { name: 'Tareas', exact: true }).click();
    assert.equal(await page.getByLabel('Método de asignación').isVisible(), false);
    await chooseCell(page, 'pickup', 1, 1); await chooseCell(page, 'destination', 1, 2);
    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    assert.equal(await page.getByRole('button', { name: 'Editar', exact: true }).isVisible(), false);
    assert.equal(await page.locator('#assignment-form').isVisible(), false);
    assert.equal(await page.getByRole('link', { name: 'Diseño', exact: true }).count(), 0);
    await page.getByRole('link', { name: 'Robots', exact: true }).click();
    await page.waitForFunction(() => document.querySelector('#loading-state').hidden);
    assert.equal(await page.locator('.robot-actions:visible').count(), 0);
    assert.equal(await page.getByRole('button', { name: 'Colocar en el plano' }).count(), 0);
    await page.goto(`${baseUrl}/design.html?warehouse=${warehouse.id}`);
    await page.waitForURL(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    assert.equal(await page.getByRole('link', { name: 'Diseño', exact: true }).count(), 0);
    await page.getByRole('button', { name: 'Salir', exact: true }).click();
    await page.waitForURL('**/login.html');
});

test('sample data, warehouse connections and automatic startup work independently with real .NET clients', { timeout: 100000 }, async t => {
    const listener = net.createServer();
    await new Promise(resolve => listener.listen(0, '127.0.0.1', resolve));
    const port = listener.address().port;
    await new Promise(resolve => listener.close(resolve));
    const demoUrl = `http://127.0.0.1:${port}`;
    let demo, exited, output;
    async function startApi(seed, autoStart) {
        demo = spawn('dotnet', [path.join(root, 'src/Switchyard.Api/bin/Release/net10.0/Switchyard.Api.dll')], {
            cwd: path.join(root, 'src/Switchyard.Api'), env: { ...process.env, ASPNETCORE_URLS: demoUrl,
                ASPNETCORE_ENVIRONMENT: 'Development', Demo__Enabled: String(seed), LocalRobots__AutoStart: String(autoStart),
                Database__Path: path.join(directory, 'demo.db') }, stdio: ['ignore', 'pipe', 'pipe']
        });
        output = ''; demo.stdout.on('data', data => { output += data; }); demo.stderr.on('data', data => { output += data; });
        exited = once(demo, 'exit');
        for (let attempt = 0; attempt < 100; attempt++) {
            try { if ((await nativeFetch(`${demoUrl}/api/auth/csrf`)).ok) return; } catch { }
            if (attempt === 99 || demo.exitCode !== null) throw new Error(output);
            await new Promise(resolve => setTimeout(resolve, 100));
        }
    }
    t.after(() => stopTestApi(demo, exited));
    await startApi(true, false);
    const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
    t.after(() => context.close());
    await context.clearCookies();
    await context.setExtraHTTPHeaders({});
    const page = await context.newPage();
    const errors = []; page.on('pageerror', error => errors.push(error.message));
    await page.goto(`${demoUrl}/login.html`);
    await page.getByLabel('Correo electrónico').fill('admin@switchyard.local');
    await page.getByLabel('Contraseña', { exact: true }).fill('Demo.Admin-2026!');
    await page.getByRole('button', { name: 'Entrar', exact: true }).click();
    await page.waitForURL(demoUrl + '/');
    await page.getByRole('link', { name: 'Abrir almacén', exact: true }).click();
    await page.locator('#activity-summary').filter({ hasText: '3 robots · 0 conectados' }).waitFor();
    assert.doesNotMatch(output, /Cliente local iniciado para/);
    await page.getByRole('link', { name: 'Robots', exact: true }).click();
    await page.getByRole('button', { name: 'Conectar clientes locales', exact: true }).click();
    await page.locator('#connections-message').filter({ hasText: 'Conexiones solicitadas' }).waitFor();
    await page.getByRole('link', { name: 'Actividad', exact: true }).click();
    await page.locator('#activity-summary').filter({ hasText: '3 robots · 3 conectados' }).waitFor({ timeout: 15000 });
    assert.equal((output.match(/Cliente local iniciado para/g) ?? []).length, 3);
    await page.getByRole('link', { name: 'Tareas', exact: true }).click();
    await chooseCell(page, 'pickup', 2, 1); await chooseCell(page, 'destination', 2, 2);
    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    await page.getByRole('link', { name: 'Actividad', exact: true }).click();
    await page.locator('.toast').filter({ hasText: 'Entrega completada' }).waitFor({ timeout: 50000 });
    await page.getByRole('link', { name: 'Tareas', exact: true }).click();
    await page.waitForFunction(() => document.querySelector('#loading-state').hidden);
    assert.equal(await page.locator('.task-row').count(), 0);
    await page.getByRole('link', { name: 'Historial', exact: true }).click();
    await page.getByRole('heading', { name: /Tarea #1 · Completada/ }).waitFor();
    const warehouseId = new URL(page.url()).searchParams.get('warehouse');
    for (let attempt = 0; ; attempt++) {
        const robots = await page.request.get(`${demoUrl}/api/robots?warehouseId=${warehouseId}`).then(response => response.json());
        if (robots.every(robot => [[1, 1], [1, 12], [12, 12]].some(([row, column]) => robot.position.row === row && robot.position.column === column))) break;
        assert.ok(attempt < 30, 'Robots must return to charging before restarting the local clients');
        await new Promise(resolve => setTimeout(resolve, 500));
    }
    // An ordinary warehouse and robot must also participate in startup, without a demo registry.
    const ownWarehouseId = await page.evaluate(async () => {
        const { token } = await fetch('/api/auth/csrf').then(response => response.json());
        async function write(url, body, method = 'POST') {
            const response = await fetch(url, { method, headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token }, body: JSON.stringify(body) });
            if (!response.ok) throw new Error(await response.text());
            return response.json();
        }
        const own = await write('/api/warehouses', { name: 'Empresa independiente', rows: 4, columns: 4 });
        await write(`/api/warehouses/${own.id}/zones`, { name: 'Carga', kind: 'charging', startRow: 1, startColumn: 1, rows: 1, columns: 1 });
        const robot = await write('/api/robots', { name: 'Robot propio', warehouseId: own.id });
        await write(`/api/robots/${robot.id}/position`, { row: 1, column: 1 }, 'PUT');
        await write(`/api/robots/${robot.id}/connection`, null);
        return own.id;
    });
    await page.evaluate(async ({ demoId, ownId }) => {
        const { token } = await fetch('/api/auth/csrf').then(response => response.json());
        const robots = await fetch(`/api/robots?warehouseId=${demoId}`).then(response => response.json());
        const suspended = robots.find(robot => robot.name === 'Cometa');
        const stop = await fetch(`/api/robots/${suspended.id}/connection`, { method: 'DELETE', headers: { 'X-CSRF-TOKEN': token } });
        if (!stop.ok) throw new Error(await stop.text());
        const external = await fetch('/api/robots', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
            body: JSON.stringify({ name: 'Cliente de otro equipo', warehouseId: ownId }) });
        if (!external.ok) throw new Error(await external.text());
    }, { demoId: warehouseId, ownId: ownWarehouseId });
    await stopTestApi(demo, exited);
    // Forced shutdown cannot persist offline signals. Let the 15-second heartbeat window expire.
    if (process.platform === 'win32') await new Promise(resolve => setTimeout(resolve, 16000));
    await startApi(false, true);
    await page.goto(`${demoUrl}/warehouse.html?warehouse=${warehouseId}`);
    await page.locator('#activity-summary').filter({ hasText: '3 robots · 2 conectados' }).waitFor({ timeout: 15000 });
    await page.goto(`${demoUrl}/warehouse.html?warehouse=${ownWarehouseId}`);
    await page.locator('#activity-summary').filter({ hasText: '2 robots · 1 conectados' }).waitFor({ timeout: 15000 });
    assert.equal((output.match(/Cliente local iniciado para/g) ?? []).length, 3);
    assert.deepEqual(errors, []);
});

test('registers a friendly robot name and shows its generated machine identity', async t => {
    const { page, warehouse } = await fixture(t);
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    await page.getByLabel('Nombre del robot', { exact: true }).fill('Águila norte');
    await page.getByRole('button', { name: 'Registrar robot', exact: true }).click();
    await page.getByRole('heading', { name: 'Águila norte', exact: true }).waitFor();
    const [robot] = await page.request.get(`${baseUrl}/api/robots?warehouseId=${warehouse.id}`).then(response => response.json());
    assert.equal(robot.name, 'Águila norte');
    assert.match(robot.id, /^[A-F0-9]{32}$/);
    await page.getByText('Conexión externa', { exact: true }).click();
    await page.getByText(`ID: ${robot.id}`, { exact: true }).waitFor();
});


test('an open session refreshes role and warehouse access without signing in again', async t => {
    const warehouse = await post('/api/warehouses', { name: `Permisos ${++sequence}`, rows: 8, columns: 8 });
    const account = { email: `permissions-${warehouse.id}@switchyard.local`, name: 'Gestor activo', role: 'manager',
        password: 'Browser.Permissions-2026!', warehouseIds: [warehouse.id] };
    const created = await fetch(`${baseUrl}/api/users`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(account) });
    assert.equal(created.status, 200);
    const user = await created.json();
    const context = await browser.newContext();
    t.after(() => context.close());
    await context.clearCookies();
    await context.setExtraHTTPHeaders({});
    const page = await context.newPage();
    await page.goto(`${baseUrl}/login.html`);
    await page.getByLabel('Correo electrónico').fill(account.email);
    await page.getByLabel('Contraseña').fill(account.password);
    await page.getByRole('button', { name: 'Entrar', exact: true }).click();
    await page.waitForURL(baseUrl + '/');
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    await page.getByRole('link', { name: 'Diseño', exact: true }).waitFor();
    async function change(values) {
        const response = await fetch(`${baseUrl}/api/users/${user.id}`, { method: 'PUT',
            headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...account, password: null, ...values }) });
        assert.equal(response.status, 200);
        await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    }
    await change({ name: 'Empleado activo', role: 'employee' });
    await page.getByText('Empleado activo · Empleado', { exact: true }).waitFor();
    assert.equal(await page.getByRole('link', { name: 'Diseño', exact: true }).count(), 0);
    assert.match(page.url(), /warehouse.html/);
    await change({ role: 'employee', warehouseIds: [] });
    await page.waitForURL(baseUrl + '/');
    assert.equal(await page.getByRole('button', { name: 'Salir', exact: true }).isVisible(), true);
});

test('changes robot mode from the web and a real manual client executes the task chosen by the manager', { timeout: 45000 }, async t => {
    const { page, warehouse } = await fixture(t, { rows: 4, columns: 5 });
    const robot = await post('/api/robots', { name: 'Entrega manual', warehouseId: warehouse.id });
    let workerOutput = '';
    const captureWorker = data => { workerOutput += data.toString(); };
    server.stdout.on('data', captureWorker);
    t.after(() => server.stdout.off('data', captureWorker));
    const placed = await fetch(`${baseUrl}/api/robots/${robot.id}/position`, { method: 'PUT',
        headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ row: 1, column: 1 }) });
    assert.equal(placed.status, 200);
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    await page.getByRole('combobox', { name: 'Modo de Entrega manual' }).selectOption('manual');
    await page.locator('.robot-row .form-message[data-state="success"]').waitFor();
    await page.reload();
    await page.getByRole('heading', { name: 'Entrega manual', exact: true }).waitFor();
    assert.equal(await page.getByRole('combobox', { name: 'Modo de Entrega manual' }).inputValue(), 'manual');
    await page.getByRole('button', { name: 'Conectar robot', exact: true }).click();
    await page.locator('.robot-row .form-message[data-state="error"]').waitFor();
    assert.match(await page.locator('.robot-row .form-message').textContent(), /carga/i);
    await post(`/api/warehouses/${warehouse.id}/zones`, { name: 'Cargador', kind: 'charging', startRow: 1, startColumn: 1, rows: 1, columns: 1 });
    await page.getByRole('button', { name: 'Conectar robot', exact: true }).click();
    await page.locator('.robot-row .form-message[data-state="success"]').waitFor();
    // Repeated API requests must retain the existing process and its credential.
    for (let i = 0; i < 2; i++) assert.equal((await fetch(`${baseUrl}/api/robots/${robot.id}/connection`, { method: 'POST' })).status, 200);
    await page.goto(`${baseUrl}/tasks.html?warehouse=${warehouse.id}`);
    await page.locator('#assignment-guidance').waitFor();
    await chooseCell(page, 'pickup', 1, 2);
    await chooseCell(page, 'destination', 1, 3);
    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row').waitFor();
    await page.waitForTimeout(2500); // Let the real client poll: manual mode must leave the task pending.
    const [task] = await fetch(`${baseUrl}/api/tasks?warehouseId=${warehouse.id}`).then(response => response.json());
    assert.equal(task.status, 'pending');
    await page.locator('#assignment-task').selectOption(String(task.id));
    await page.locator('#assignment-robot').selectOption(robot.id);
    await page.getByRole('button', { name: 'Asignar tarea', exact: true }).click();
    await page.waitForFunction(() => document.querySelector('#assignment-message').textContent.includes('asignada a Entrega manual'));
    await page.locator('.task-row').waitFor({ state: 'detached', timeout: 20000 });
    const completed = await fetch(`${baseUrl}/api/tasks/${task.id}`).then(response => response.json());
    assert.equal(completed.status, 'completed');
    assert.equal(completed.robotId, robot.id);
    assert.equal(workerOutput.split(`Cliente local iniciado para ${robot.id}.`).length - 1, 1, 'Only one local client should start');
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    await page.getByRole('combobox', { name: 'Modo de Entrega manual' }).selectOption('automatic');
    await page.locator('.robot-row .form-message[data-state="success"]').waitFor();
    const current = await fetch(`${baseUrl}/api/robots/${robot.id}`).then(response => response.json());
    assert.equal(current.controlMode, 'automatic');
    assert.equal(current.isConnected, true);
});


test('local clients disconnect and restart in place without losing the assigned route', { timeout: 60000 }, async t => {
    const { page, warehouse } = await fixture(t, { rows: 5, columns: 6 });
    await post(`/api/warehouses/${warehouse.id}/zones`, { name: 'Carga inicial', kind: 'charging', startRow: 1, startColumn: 1, rows: 1, columns: 1 });
    const robot = await post('/api/robots', { name: 'Ciclo local', warehouseId: warehouse.id });
    assert.equal((await fetch(`${baseUrl}/api/robots/${robot.id}/position`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ row: 1, column: 1 }) })).status, 200);
    assert.equal((await fetch(`${baseUrl}/api/robots/${robot.id}/control-mode`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ controlMode: 'manual' }) })).status, 200);
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    const starts = await Promise.all(Array.from({ length: 5 }, () => fetch(`${baseUrl}/api/robots/${robot.id}/connection`, { method: 'POST' })));
    assert.ok(starts.every(response => response.status === 200));
    await page.getByText('En comunicación', { exact: true }).waitFor();
    assert.equal((await fetch(`${baseUrl}/api/robots/${robot.id}/credential`, { method: 'POST' })).status, 409);
    const removal = await page.request.delete(`${baseUrl}/api/robots/${robot.id}`);
    assert.equal(removal.status(), 409);
    assert.match(await removal.text(), /proceso local activo/);
    const task = await post('/api/tasks', { warehouseId: warehouse.id, pickup: 'Recogida', destination: 'Entrega',
        pickupCell: { row: 1, column: 2 }, destinationCell: { row: 4, column: 4 } });
    assert.equal((await fetch(`${baseUrl}/api/tasks/${task.id}/assignment`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ robotId: robot.id }) })).status, 200);
    async function readTask() { return fetch(`${baseUrl}/api/tasks/${task.id}`).then(response => response.json()); }
    async function waitForStep(step) {
        for (let attempt = 0; ; attempt++) {
            if ((await readTask()).step >= step) return;
            assert.ok(attempt < 40, 'The independent client should advance');
            await new Promise(resolve => setTimeout(resolve, 250));
        }
    }
    await waitForStep(1);
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Reiniciar cliente local', exact: true }).click();
    await page.locator('.robot-row .form-message').filter({ hasText: 'Cliente reiniciado' }).waitFor();
    await waitForStep(2);
    page.once('dialog', dialog => dialog.accept());
    await page.getByRole('button', { name: 'Desconectar robot', exact: true }).click();
    await page.getByText('Detenido por un gestor', { exact: true }).waitFor();
    const stopped = await readTask();
    assert.equal(stopped.status, 'assigned');
    const position = await fetch(`${baseUrl}/api/robots/${robot.id}`).then(response => response.json());
    assert.notDeepEqual(position.position, { row: 1, column: 1 });
    assert.equal(position.localProcessRunning, false);
    await new Promise(resolve => setTimeout(resolve, 2200));
    assert.deepEqual(await readTask(), stopped);
    await page.getByRole('button', { name: 'Conectar robot', exact: true }).click();
    await page.getByText('En comunicación', { exact: true }).waitFor();
    await waitForStep(stopped.step + 1);
    assert.equal((await readTask()).robotId, robot.id);
});

test('HTTP network requests and forged forwarded headers are rejected before login', async t => {
    const addresses = Object.values(require('node:os').networkInterfaces()).flat().filter(item => item && item.family === 'IPv4' && !item.internal);
    if (!addresses.length) { t.skip('No LAN interface is available on this runner'); return; }
    const lan = new URL(baseUrl); lan.hostname = addresses[0].address;
    const response = await nativeFetch(lan.origin + '/api/auth/csrf', { headers: { 'X-Forwarded-Proto': 'https', 'X-Forwarded-For': '127.0.0.1' } });
    assert.equal(response.status, 400);
    assert.match((await response.json()).title, /HTTPS/);
    assert.equal(response.headers.getSetCookie().length, 0);
});


test('minimap highlights stay rounded and green with keyboard, pointer and a saved selection', async t => {
    const { page, warehouse } = await fixture(t);
    const robot = await post('/api/robots', { name: 'Selección', warehouseId: warehouse.id });
    assert.equal((await page.request.put(`${baseUrl}/api/robots/${robot.id}/position`, { data: { row: 2, column: 2 } })).status(), 200);
    for (const section of ['robots', 'tasks']) {
        await page.goto(`${baseUrl}/${section}.html?warehouse=${warehouse.id}`);
        if (section === 'robots') await page.getByRole('button', { name: 'Colocar en el plano', exact: true }).click();
        else await page.locator('[data-location="pickup"]').click();
        const dialog = page.getByRole('dialog');
        const cell = dialog.locator('[data-row="2"][data-column="2"]');
        for (const theme of ['light', 'dark']) {
            await page.evaluate(value => { localStorage.setItem('switchyard.theme', value); document.documentElement.dataset.theme = value; }, theme);
            await cell.focus();
            await page.mouse.move(0, 0);
            const focus = await cell.locator('.cell-highlight').evaluate(node => {
                const style = getComputedStyle(node);
                return { rounded: Number(node.getAttribute('rx')) > 0, stroke: style.stroke, fill: style.fill,
                    accent: getComputedStyle(document.documentElement).getPropertyValue('--accent').trim() };
            });
            assert.equal(focus.rounded, true);
            assert.notEqual(focus.fill, 'transparent');
            const expected = await page.evaluate(accent => {
                const node = document.createElement('span'); node.style.color = accent; document.body.append(node);
                const colour = getComputedStyle(node).color; node.remove(); return colour;
            }, focus.accent);
            assert.equal(focus.stroke, expected);
            const next = dialog.locator('[data-row="2"][data-column="3"]');
            await cell.press('ArrowRight');
            assert.equal(await next.evaluate(node => node === document.activeElement), true);
            await cell.hover();
            assert.equal(await cell.locator('.cell-highlight').evaluate(node => getComputedStyle(node).stroke), expected);
        }
        if (section === 'robots') {
            assert.equal(await cell.getAttribute('aria-pressed'), 'true');
            assert.equal(await dialog.locator('.selection').getAttribute('rx'), await cell.locator('.cell-highlight').getAttribute('rx'));
        }
        await dialog.getByRole('button', { name: 'Cancelar', exact: true }).click();
    }
});

test('edits and confirms deletion of a robot and an empty warehouse from their panels', async t => {
    const { page, warehouse } = await fixture(t);
    const robot = await post('/api/robots', { name: 'Carretilla', warehouseId: warehouse.id });
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    await page.getByText('Gestión del registro', { exact: true }).click();
    await page.getByRole('button', { name: 'Editar robot' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Nombre').fill('Carretilla norte');
    await dialog.getByRole('button', { name: 'Guardar cambios' }).click();
    await page.getByRole('heading', { name: 'Carretilla norte' }).waitFor();
    await page.getByRole('button', { name: 'Eliminar robot' }).click();
    assert.match(await dialog.textContent(), new RegExp(robot.id));
    await dialog.getByRole('button', { name: 'Cancelar' }).click();
    await page.goto(baseUrl);
    const card = page.locator('.warehouse-card').filter({ has: page.getByRole('heading', { name: warehouse.name, exact: true }) });
    await card.getByRole('button', { name: 'Eliminar almacén' }).click();
    await dialog.getByRole('button', { name: 'Eliminar almacén' }).click();
    await dialog.getByText('El almacén tiene robots registrados.').waitFor();
    await dialog.getByRole('button', { name: 'Cancelar' }).click();
    await card.getByRole('button', { name: 'Editar almacén' }).click();
    await dialog.getByLabel('Nombre').fill('Nave revisada');
    await dialog.getByLabel('Filas').fill('7');
    await dialog.getByLabel('Columnas').fill('6');
    await dialog.getByRole('button', { name: 'Guardar cambios' }).click();
    const revised = page.locator('.warehouse-card').filter({ hasText: 'Nave revisada' });
    await revised.getByRole('link').click();
    await page.getByRole('link', { name: 'Robots', exact: true }).click();
    await page.getByText('Gestión del registro', { exact: true }).click();
    await page.getByRole('button', { name: 'Eliminar robot' }).click();
    await dialog.getByRole('button', { name: 'Eliminar robot' }).click();
    await page.locator('#empty-state').waitFor();
    await page.goto(baseUrl);
    await revised.getByRole('button', { name: 'Eliminar almacén' }).click();
    await dialog.getByRole('button', { name: 'Eliminar almacén' }).click();
    await revised.waitFor({ state: 'detached' });
});

test('creates a manual order directly, follows its robot and shows the actual completion in history', async t => {
    const { page, warehouse } = await fixture(t, { mobile: true });
    const robot = await post('/api/robots', { name: 'Manual de muelle', warehouseId: warehouse.id });
    await post('/api/robots', { name: 'Sin posición', warehouseId: warehouse.id });
    await page.request.put(`${baseUrl}/api/robots/${robot.id}/control-mode`, { data: { controlMode: 'manual' } });
    await page.request.put(`${baseUrl}/api/robots/${robot.id}/position`, { data: { row: 1, column: 1 } });
    await page.goto(`${baseUrl}/tasks.html?warehouse=${warehouse.id}`);
    await page.locator('#assignment-method option:checked').filter({ hasText: 'Asignación automática' }).waitFor({ state: 'attached' });
    await page.getByLabel('Método de asignación').selectOption('manual');
    await page.getByLabel('Robot manual', { exact: true }).selectOption(robot.id);
    assert.equal(await page.locator('#direct-robot option').count(), 2);
    await page.locator('#direct-guidance').filter({ hasText: 'recupere la conexión y la autorización' }).waitFor();
    await chooseCell(page, 'pickup', 1, 2); await chooseCell(page, 'destination', 1, 3);
    const writes = [];
    page.on('request', request => { if (request.method() === 'POST' || request.method() === 'PUT') writes.push(request.url()); });
    await page.getByRole('button', { name: 'Crear tarea', exact: true }).click();
    await page.locator('.task-row .task-status').filter({ hasText: 'Asignada' }).waitFor();
    assert.deepEqual(writes, [baseUrl + '/api/tasks']);
    await page.locator('#direct-guidance').filter({ hasText: 'No hay robots manuales disponibles' }).waitFor();
    await page.getByRole('link', { name: 'Actividad' }).click();
    const marker = page.locator(`#live-map [data-robot-id="${robot.id}"]`);
    await marker.tap();
    await page.locator('#selected-robot h3').filter({ hasText: 'Manual de muelle' }).waitFor();
    assert.equal(await page.locator('.selected-route .route').count(), 1);
    await marker.focus(); await marker.press('Space');
    await page.waitForResponse(response => response.url().endsWith('/activity'));
    await page.waitForFunction(id => document.activeElement?.dataset.robotId === id &&
        document.activeElement.getAttribute('aria-pressed') === 'true', robot.id);
    await page.getByRole('link', { name: 'Ver ficha en Robots' }).click();
    await page.waitForFunction(id => document.activeElement.id === 'robot-' + id, robot.id);
    await page.getByRole('link', { name: 'Actividad' }).click();
    const unplaced = page.locator('.activity-robot').filter({ hasText: 'Sin posición' });
    await unplaced.click();
    await page.locator('#selected-robot h3').filter({ hasText: 'Sin posición' }).waitFor();
    const unplacedId = await unplaced.getAttribute('data-robot-id');
    assert.equal((await page.request.delete(`${baseUrl}/api/robots/${unplacedId}`)).status(), 204);
    await page.locator('#selected-robot').waitFor({ state: 'hidden' });
    const [task] = await page.request.get(`${baseUrl}/api/tasks?warehouseId=${warehouse.id}`).then(response => response.json());
    for (const step of [1, 2])
        assert.equal((await page.request.put(`${baseUrl}/api/robots/${robot.id}/tasks/${task.id}/steps/${step}`)).status(), 200);
    await page.getByRole('link', { name: 'Historial' }).click();
    const row = page.locator('#history-list article');
    await row.waitFor();
    assert.match(await row.textContent(), /Completada.*Manual de muelle.*1, 2.*1, 3/s);
    const [entry] = await page.request.get(`${baseUrl}/api/warehouses/${warehouse.id}/history`).then(response => response.json());
    const date = await page.evaluate(value => new Intl.DateTimeFormat('es', { dateStyle: 'medium', timeStyle: 'medium' }).format(new Date(value)), entry.completedAt);
    assert.ok((await row.textContent()).includes(date));
});

test('fits the entire map on desktop and keeps polling in native and fallback expanded views', async t => {
    const { page, warehouse } = await fixture(t);
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    await page.locator('#live-map svg').waitFor();
    for (const [width, height] of [[1366, 768], [1440, 900], [1920, 1080]]) {
        await page.setViewportSize({ width, height });
        await page.waitForFunction(() => {
            const rect = document.querySelector('#live-map svg').getBoundingClientRect();
            return rect.top >= 0 && rect.bottom <= innerHeight && rect.height >= 300;
        });
    }
    for (const fallback of [false, true]) {
        if (fallback) await page.evaluate(() => { document.querySelector('#map-frame').requestFullscreen = undefined; });
        await page.getByRole('button', { name: 'Ampliar plano' }).click();
        await page.waitForFunction(useDialog => useDialog ? document.querySelector('#expanded-map').open
            : document.fullscreenElement?.id === 'map-frame', fallback);
        const robot = await post('/api/robots', { name: 'Robot ampliado', warehouseId: warehouse.id });
        await page.request.put(`${baseUrl}/api/robots/${robot.id}/position`, { data: { row: fallback ? 2 : 1, column: 1 } });
        const marker = page.locator(`#live-map [data-robot-id="${robot.id}"]`);
        await marker.press('Enter');
        await page.locator('#selected-robot h3').filter({ hasText: 'Robot ampliado' }).waitFor();
        await page.getByRole('button', { name: 'Salir de la vista ampliada' }).click();
        await page.getByRole('button', { name: 'Ampliar plano' }).waitFor();
    }
});

test('history shows the empty state and sorts by delivery when tasks finish in reverse creation order', async t => {
    const { page, warehouse } = await fixture(t);
    await page.goto(`${baseUrl}/history.html?warehouse=${warehouse.id}`);
    await page.getByText('Todavía no hay entregas completadas.', { exact: true }).waitFor();
    const robot = await post('/api/robots', { name: 'Entrega sur', warehouseId: warehouse.id });
    const create = () => post('/api/tasks', { pickup: 'Muelle norte', destination: 'Muelle sur', warehouseId: warehouse.id });
    const first = await create(), second = await create();
    for (const task of [second, first]) {
        assert.equal((await page.request.put(`${baseUrl}/api/tasks/${task.id}/assignment`, { data: { robotId: robot.id } })).status(), 200);
        assert.equal((await page.request.put(`${baseUrl}/api/robots/${robot.id}/tasks/${task.id}/completion`)).status(), 200);
    }
    await page.reload();
    await page.locator('#history-list h3').nth(1).waitFor();
    assert.deepEqual(await page.locator('#history-list h3').allTextContents(), [first, second].map(task => `Tarea #${task.id} · Completada`));
    assert.equal(await page.locator('#empty-state').isVisible(), false);
});

test('shows a newly issued credential once and can revoke and replace it in the external section', async t => {
    const { page, warehouse } = await fixture(t);
    const robot = await post('/api/robots', { name: 'Cliente remoto', warehouseId: warehouse.id });
    const path = `/api/robots/${robot.id}`;
    await page.goto(`${baseUrl}/robots.html?warehouse=${warehouse.id}`);
    await page.getByText('Conexión externa', { exact: true }).click();
    const revoke = page.getByRole('button', { name: 'Revocar credencial' });
    assert.equal(await revoke.isVisible(), false);
    async function issue() {
        page.once('dialog', dialog => dialog.accept());
        await page.getByRole('button', { name: 'Generar credencial' }).click();
        const dialog = page.getByRole('dialog', { name: 'Nueva credencial' });
        await dialog.waitFor();
        const token = await dialog.locator('pre').textContent();
        await dialog.getByRole('button', { name: 'Cerrar' }).click();
        await page.locator('dialog[aria-label="Nueva credencial"] pre').waitFor({ state: 'detached' });
        return token;
    }
    const authenticate = token => nativeFetch(baseUrl + path, { headers: { Authorization: `Bearer ${token}` } });
    const original = await issue();
    assert.equal((await authenticate(original)).status, 200);
    page.once('dialog', async dialog => {
        assert.match(dialog.message(), /programa puede seguir ejecutándose/);
        await dialog.accept();
    });
    await revoke.click();
    await revoke.waitFor({ state: 'hidden' });
    assert.equal((await authenticate(original)).status, 401);
    const replacement = await issue();
    assert.equal((await authenticate(replacement)).status, 200);
    assert.equal((await authenticate(original)).status, 401);
});

test('aligns the warehouse actions and keeps the same header and tabs across all five sections', async t => {
    const { page, warehouse } = await fixture(t);
    await page.goto(baseUrl);
    const actions = page.getByRole('navigation', { name: warehouse.name, exact: true }).locator('a, button');
    await actions.last().waitFor();
    assert.equal(await actions.count(), 3);
    const sizes = await actions.evaluateAll(nodes => nodes.map(node => {
        const { y, height } = node.getBoundingClientRect();
        const style = getComputedStyle(node);
        return [y, height, style.padding, style.borderRadius, style.fontWeight, style.fontSize];
    }));
    assert.deepEqual(sizes[1], sizes[0]);
    assert.deepEqual(sizes[2], sizes[0]);
    for (const width of [1366, 390, 320]) {
        await page.setViewportSize({ width, height: 768 });
        let previous;
        for (const section of ['warehouse', 'robots', 'tasks', 'history', 'design']) {
            await page.goto(`${baseUrl}/${section}.html?warehouse=${warehouse.id}`);
            await page.getByRole('button', { name: 'Salir', exact: true }).waitFor();
            await page.waitForFunction(() => document.querySelector('#loading-state').hidden);
            const layout = await page.evaluate(() => {
                const rect = selector => document.querySelector(selector).getBoundingClientRect();
                const nav = rect('.section-nav');
                const controls = ['.back-link', '.brand', '[data-users-link]', '.session-controls button', '#theme-toggle'].map(rect);
                return {
                    tabs: [nav.x, nav.y, nav.width, nav.height, getComputedStyle(document.querySelector('h1')).fontSize],
                    controls: controls.map(box => ({ x: box.x, right: box.right, centerY: box.y + box.height / 2 })),
                    active: document.querySelector('.section-nav a[aria-current="page"]').pathname,
                    overflows: document.documentElement.scrollWidth > innerWidth
                };
            });
            assert.ok(layout.controls.every((box, i) => box.right <= width && (!i || box.x >= layout.controls[i - 1].right)
                && Math.abs(box.centerY - layout.controls[0].centerY) < 1), section + ' header at ' + width + ': ' + JSON.stringify(layout.controls));
            assert.equal(layout.overflows, false, section + ' document at ' + width);
            assert.equal(layout.active, '/' + section + '.html');
            if (previous) assert.deepEqual(layout.tabs, previous, section + ' tabs at ' + width);
            previous = layout.tabs;
        }
    }
});

test('fits a rectangular plan and identifies narrow zones with their full names', async t => {
    const { page, warehouse } = await fixture(t, { rows: 8, columns: 12 });
    const name = 'Recepción de mercancía refrigerada del turno de tarde';
    await post(`/api/warehouses/${warehouse.id}/zones`, {
        name, kind: 'dock', startRow: 1, startColumn: 1, rows: 1, columns: 1
    });
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    const map = page.locator('#live-map svg');
    await map.waitFor();
    await page.getByText('Nombres de las zonas', { exact: true }).click();
    await page.locator('.plan-zone-key li').filter({ hasText: name }).waitFor();
    assert.deepEqual(await map.locator('.zone-labels text').allTextContents(), ['▣']);
    for (const width of [1440, 390]) {
        await page.setViewportSize({ width, height: 900 });
        const bounds = await map.boundingBox();
        const frame = await page.locator('#map-frame').boundingBox();
        assert.ok(Math.abs(bounds.width / bounds.height - 1.5) < .02);
        assert.ok(frame.width - bounds.width < 40, 'Panel padding should account for the difference');
    }
    await page.getByRole('link', { name: 'Diseño', exact: true }).click();
    const entry = page.locator('.zone-entry').filter({ hasText: name });
    await entry.click();
    assert.equal(await page.locator('#detail-name').textContent(), name);
    assert.equal(await entry.locator('strong').evaluate(node => node.scrollWidth <= node.clientWidth), true);
});

test('shows only icons in small zones and places full names above icons when space allows', async t => {
    const { page, warehouse } = await fixture(t);
    for (const [kind, name, startRow, rows, columns] of [
        ['dock', 'A', 1, 1, 1],
        ['charging', 'Cargador de emergencia', 2, 1, 2],
        ['shelf', 'Estantería central', 3, 3, 4],
        ['dock', 'Salida', 6, 1, 3],
        ['charging', 'Carga', 7, 4, 1]
    ]) await post(`/api/warehouses/${warehouse.id}/zones`, { name, kind, startRow, startColumn: 1, rows, columns });
    await page.goto(`${baseUrl}/warehouse.html?warehouse=${warehouse.id}`);
    const groups = page.locator('#live-map .zone-labels g');
    await groups.first().waitFor();
    for (const [kind, symbol] of [['dock', '▣'], ['charging', 'ϟ'], ['shelf', '▤']]) {
        const icons = await page.locator(`#live-map [data-kind="${kind}"] .zone-icon`).allTextContents();
        assert.ok(icons.length && icons.every(icon => icon === symbol));
    }
    for (const name of ['Estantería central', 'Salida', 'Carga']) {
        const group = groups.filter({ hasText: name });
        const [label, icon] = await group.locator('text').evaluateAll(nodes => nodes.map(node => {
            const box = node.getBoundingClientRect();
            return { center: box.y + box.height / 2, height: box.height };
        }));
        assert.ok(label.center + label.height / 2 < icon.center, name);
    }
    assert.equal(await groups.locator('text:not(.zone-icon)').count(), 3);
    assert.equal(await groups.locator('.zone-icon').count(), 5);
});
