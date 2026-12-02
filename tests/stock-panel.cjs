const assert = require('node:assert/strict');
const { readFile } = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require('playwright');

const port = Number(process.argv[2]);
assert(Number.isInteger(port) && port !== 8765 && port > 1024 && port <= 65535, 'Use an isolated stock agent port.');
const origin = `http://127.0.0.1:${port}`;
const native = process.argv[3] === 'native';
const action = (id, name, category, tap, extra = {}) => ({ id, name, category, tap, favoriteTap: tap + 300, ...extra });
const ambush = action('ROGUE:Ambush', 'Ambush', 'form', 1002, { forms: [30], icon: 'fixture_ambush' });
const leave = action('EXIT:ROGUE:30', 'Leave Stealth', 'form', 1003,
  { forms: [30], formExit: true, favoriteTap: 0, icon: 'fixture_leave' });
const pets = Array.from({ length: 10 }, (_, i) =>
  action(`COMPANION:${i}`, `Pet ${i + 1}`, 'pet', 1100 + i, { icon: i % 2 ? 'fixture_pet_gold' : 'fixture_pet_green' }));
const fixture = {
  character: 'Fixture', className: 'Rogue', classId: 'ROGUE', level: 27, forms: { 30: 'Stealth Spells' }, gameIcons: true,
  pages: { journey: 1, spell: 2, pet: 12, profession: 14, form: 15 },
  folderIcons: { journey: 'fixture_adventure_png' },
  buttons: [action('ROGUE:Stealth', 'Stealth', 'spell', 1001, { opensForm: 30 }),
    action('ROGUE:Cooking', 'Cooking', 'profession', 1004), ambush, leave, ...pets], favorites: [],
};

async function publish(overrides) {
  const response = await fetch(`${origin}/api/push/phonebox-wow?ttl=20`, {
    method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...fixture, ...overrides }),
  });
  assert(response.ok, `Push API returned ${response.status}`);
}

(async () => {
  const browser = await chromium.launch();
  try {
    const standalone = await browser.newPage();
    const errors = [];
    standalone.on('pageerror', error => errors.push(error));
    await standalone.setContent(await readFile(path.join(__dirname, '../src/widget.html'), 'utf8'));
    await standalone.getByText('SpellBox companion isn’t connected. Open SpellBox on your PC.').waitFor();
    assert.deepEqual(errors, []);
    await standalone.close();
    const page = await browser.newPage({ viewport: { width: 780, height: 360 } });
    page.setDefaultTimeout(8000);
    const dispatched = [];
    let settingsSave = false;
    await page.route('**/api/run/phonebox-wow-action?*', async route => {
      const value = Number(new URL(route.request().url()).searchParams.get('value'));
      if (value < 0 && settingsSave) return route.continue();
      if (value > 0) dispatched.push(value);
      await route.fulfill({ json: { ok: true } }); // the live game receives no input from this test
    });
    const rogueButtons = fixture.buttons.map(a => a.id === 'ROGUE:Stealth' ? { ...a, icon: 'fixture_stealth_jpeg' } : a);
    await publish({ stealth: false, buttons: rogueButtons });
    await page.goto(`${origin}/panel/`);
    await page.waitForFunction(async () => (await import('/panel/main.js')).pages.some(p => p.id === 'phonebox-wow'));
    await page.evaluate(async () => {
      const panel = await import('/panel/main.js');
      panel.goPage(panel.pages.findIndex(p => p.id === 'phonebox-wow'), true);
    });
    const frame = page.frameLocator(native ? '.w-spellbox iframe' : '.w-html iframe');
    const button = (name) => frame.getByRole('button', { name, exact: true });
    const capture = async name => {
      if (!native && process.env.SPELLBOX_CAPTURE_DIR) {
        await page.locator('#toast.on').waitFor({ state: 'hidden' });
        await page.locator('.w-html iframe').screenshot({ path: path.join(process.env.SPELLBOX_CAPTURE_DIR, name) });
      }
    };
    await frame.getByText('Fixture · Rogue · Lv. 27').waitFor();
    if (!native) {
      await publish({ stealth: false, buttons: rogueButtons, availableUpdate: '1.2.25-beta.8' });
      const notice = frame.locator('#updateNotice');
      await frame.getByText('SpellBox 1.2.25-beta.8 is available. Open SpellBox Settings on your PC.', { exact: true }).waitFor();
      await button('Spells').click();
      await notice.waitFor({ state: 'hidden' });
      await button('Home').click();
      await notice.waitFor();
      await publish({ stealth: false, buttons: rogueButtons });
      await notice.waitFor({ state: 'hidden' });
    }
    if (!native) {
      const spellbookArt = button('Spells').locator('img');
      await spellbookArt.waitFor();
      const size = await spellbookArt.evaluate(img => [img.naturalWidth, img.naturalHeight]);
      assert.deepEqual(size, [112, 112], 'The Spells folder uses the included square artwork');
    }
    assert.equal(await button('Edit page').isVisible(), false);
    assert.equal(await button('WoW icons').count(), 0);
    assert.equal(await frame.locator('#queuePanel').isVisible(), false);
    assert.equal(await frame.locator('#nav').isVisible(), false);
    const sendArt = async (icons) => {
      const response = await fetch(`${origin}/api/push/phonebox-wow-icons-0?ttl=20`, {
        method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(icons),
      });
      assert(response.ok);
    };
    const sampleArt = await page.evaluate(() => {
      const canvas = document.createElement('canvas');
      canvas.width = canvas.height = 56;
      const ctx = canvas.getContext('2d');
      const icon = (color, symbol) => {
        ctx.fillStyle = '#172237';
        ctx.fillRect(0, 0, 56, 56);
        ctx.fillStyle = color;
        ctx.font = '36px serif';
        ctx.textBaseline = 'middle';
        ctx.textAlign = 'center';
        ctx.fillText(symbol, 28, 28);
        return canvas.toDataURL('image/png').split(',')[1];
      };
      return {
        fixture_adventure_png: icon('#7fdfd0', '✦'),
        fixture_ambush: icon('#eae0ff', '◆'),
        fixture_leave: icon('#ffce92', '☼'),
        fixture_pet_gold: icon('#ffd092', '●'),
        fixture_pet_green: icon('#98e3b4', '✿'),
      };
    });
    await sendArt(sampleArt);
    if (!native) {
      const partyActions = [
        ['NEXT_ENEMY', 'Next Enemy'], ['READY_CHECK', 'Ready Check'], ['GROUP_FINDER', 'Group Finder'],
        ['MARK_SKULL', 'Skull Marker'], ['MARK_CROSS', 'Cross Marker'], ['CLEAR_MARKER', 'Clear Marker'],
      ].map(([id, name], i) => action(`PARTY:${id}`, name, 'addon', 1010 + i));
      const missing = action('ADDON:OTHER', 'Other add-on action', 'addon', 1016, { icon: 'texture-999' });
      await sendArt({ ...sampleArt, unknown: sampleArt.fixture_ambush });
      await publish({ stealth: false, buttons: [...rogueButtons, ...partyActions, missing], unknownIcon: 'unknown' });
      await button('Party & Raid').click();
      const shapes = [];
      for (const { name } of partyActions) {
        const svg = button(name).locator('svg');
        await svg.waitFor();
        shapes.push(await svg.locator('path').getAttribute('d'));
      }
      assert.equal(new Set(shapes).size, partyActions.length, 'Each Party & Raid action has distinct artwork');
      assert.equal(await button('Cross Marker').locator('path').getAttribute('stroke'), '#ff6268');
      assert.equal(await button('Skull Marker').locator('path').getAttribute('stroke'), '#ffffff');
      assert.equal(await button(missing.name).locator('svg, img').count(), 0, 'Missing game artwork uses the label');
      await publish({ stealth: false, buttons: [...rogueButtons, ...partyActions, missing], gameIcons: false });
      await button('Skull Marker').locator('svg').waitFor();
      await button('Home').click();
      await publish({ stealth: false, buttons: rogueButtons });
      await button('Party & Raid').waitFor({ state: 'hidden' });
      await sendArt(sampleArt);
    }
    if (!native) {
      const fontSize = () => frame.locator('#fontExample .action').evaluate(node => parseFloat(getComputedStyle(node).fontSize));
      for (const name of ['Spells', 'Adventure']) {
        const settings = frame.getByRole('region', { name: 'SpellBox settings' });
        if (name === 'Spells') {
          const held = await button(name).boundingBox();
          assert(held, 'The Spells tile is displayed before holding');
          await page.mouse.move(held.x + held.width / 2, held.y + held.height / 2);
          await page.mouse.down();
          await publish({ stealth: false, buttons: rogueButtons, availableUpdate: '1.2.25-beta.8' });
          await settings.waitFor();
          await page.mouse.up();
          await publish({ stealth: false, buttons: rogueButtons });
        } else {
          await button(name).click({ delay: 750 });
          await settings.waitFor();
        }
        assert.equal(await button(name).isVisible(), false, 'Holding a tile opens settings without activating it');
        const scale = frame.getByRole('slider', { name: 'Text size', exact: false });
        assert.equal(await frame.getByRole('checkbox', { name: 'Show game icons' }).count(), 0);
        const initial = await fontSize();
        await scale.fill('140');
        assert(await fontSize() > initial, 'The action preview grows as the slider moves');
        await button('Next settings tab').click();
        await frame.getByRole('combobox', { name: 'Navigation side' }).waitFor();
        await button('Next settings tab').click();
        await frame.getByText('Show configured launcher tiles').waitFor();
        await button('Next settings tab').click();
        await scale.waitFor();
        if (name === 'Adventure') {
          const iconSize = frame.getByRole('slider', { name: 'Icon size', exact: false });
          const sample = frame.locator('#sampleActionIcon');
          await sample.waitFor();
          await iconSize.fill('50');
          const small = (await sample.boundingBox()).width;
          await iconSize.fill('125');
          assert((await sample.boundingBox()).width > small, 'The in-widget image preview grows with icon size');
          settingsSave = true;
          await button('Save').click();
          await frame.getByText('Saved on this PC.').waitFor();
          settingsSave = false;
        }
        await button('Cancel').click();
        await button(name).waitFor();
        const actual = await frame.locator('#deck').evaluate(node => node.style.getPropertyValue('--text-scale'));
        assert.equal(actual, name === 'Adventure' ? '1.4' : '1');
      }
      await publish({ character: null, buttons: [], status: 'WoW isn’t running. Start WoW to use SpellBox.',
        gameRunning: false, textScale: 140 });
      await frame.getByText('WoW isn’t running. Start WoW to use SpellBox.').waitFor();
      await button('Launcher setup').click();
      await frame.locator('#launcherHelp').waitFor();
      await publish({ stealth: false, buttons: rogueButtons, textScale: 140 });
      await button('Adventure').waitFor();
    }
    const adventureIcon = button('Adventure').locator('img');
    await adventureIcon.waitFor({ state: 'visible' });
    assert((await adventureIcon.getAttribute('src')).startsWith('data:image/png;base64,'));
    if (!native && process.env.SPELLBOX_CAPTURE_DIR) {
      await publish({ stealth: false, buttons: [...rogueButtons,
        action('BAR:1:1', 'Sinister Strike', 'bar', 1601, { barPage: 1 }),
        action('MACRO:Camp', 'Make Camp', 'macro', 1602),
        action('ADDON:Marker', 'Mark Target', 'addon', 1603)] });
      await button('Action Bar').waitFor();
      await capture('landscape-home.png');
      await publish({ stealth: false, buttons: rogueButtons });
      await button('Action Bar').waitFor({ state: 'hidden' });
    }
    assert.equal(await button('Stealth Spells').count(), 0);
    await button('Adventure').click();
    await button('Home').waitFor();
    await button('Back').waitFor();
    const first = await frame.locator('#cards .action').first().boundingBox();
    const container = await frame.locator('#cards').boundingBox();
    assert(first && container && first.height > container.height * .85, 'A single row fills the widget height');
    await button('Pet Journal').click();
    await button('Pet 8').waitFor();
    assert.equal(await button('Pet 9').count(), 0);
    await button('Next page').click();
    await button('Pet 9').waitFor();
    await capture('landscape-pet-journal.png');
    const arrow = await button('Previous page').boundingBox();
    assert(arrow && arrow.height >= 46, 'Page arrow has a touch-sized target');
    const bounds = await button('Pet 9').boundingBox();
    assert(bounds && bounds.width >= 30 && bounds.height >= 35, 'Pet tile is usable in landscape');
    await button('Home').click();
    const bars = [...rogueButtons, action('BAR:1:3', 'Sinister Strike', 'bar', 1603, { barPage: 1 })];
    await publish({ buttons: bars, barCount: 6, activeBar: 3 });
    await button('Action Bar').click();
    await button('Sinister Strike').waitFor();
    assert.equal(await frame.locator('#cards button').count(), 1);
    await button('Next page').waitFor({ state: 'hidden' });
    await publish({ buttons: [...bars, action('BAR:6:4', 'Healing Potion', 'bar', 1616, { barPage: 6 })], barCount: 6, activeBar: 1 });
    await frame.getByText('Bar 1 / 6', { exact: true }).waitFor();
    await button('Previous page').click();
    await frame.getByText('Bar 6 / 6', { exact: true }).waitFor();
    await button('Next page').click();
    await frame.getByText('Bar 1 / 6', { exact: true }).waitFor();
    await button('Next page').click();
    await button('Healing Potion').waitFor();
    await frame.getByText('Bar 6 / 6', { exact: true }).waitFor();
    assert.equal(await frame.locator('#cards button').count(), 1);
    assert.deepEqual(dispatched, []);
    await Promise.all([page.waitForResponse('**/api/run/phonebox-wow-action?*'), button('Healing Potion').click()]);
    assert.deepEqual(dispatched, [1616]);
    await button('Previous page').click();
    await button('Sinister Strike').waitFor();
    await publish({ buttons: [], barCount: 6, activeBar: 1 });
    await frame.getByText('No actions on the action bars.', { exact: true }).waitFor();
    await button('Next page').waitFor({ state: 'hidden' });
    await publish({ buttons: rogueButtons });

    await button('Home').click();
    await page.setViewportSize({ width: 360, height: 780 });
    await button('Adventure').waitFor();
    assert.equal(await frame.locator('#queuePanel').isVisible(), false);
    assert.equal(await frame.locator('#nav').isVisible(), false);
    assert.deepEqual(dispatched, [1616], 'Rotation sends no game input');
    await publish({ stealth: true });
    await button('Leave Stealth').waitFor();
    await button('Ambush').waitFor();
    const portraitButton = await button('Ambush').boundingBox();
    assert(portraitButton && portraitButton.height <= portraitButton.width * 1.1 && portraitButton.height <= 150,
      'A pair of portrait actions never stretches into tall buttons');
    if (!native) {
      await sendArt(sampleArt);
      await button('Ambush').locator('img').waitFor();
      await button('Leave Stealth').locator('img').waitFor();
      const [one, two] = await Promise.all([
        button('Ambush').locator('img').boundingBox(), button('Leave Stealth').locator('img').boundingBox(),
      ]);
      assert(one && two && one.width === one.height && one.width === two.width && two.width === two.height,
        'Photo icons share a square size');
      const font = () => button('Ambush').evaluate(el => parseFloat(getComputedStyle(el).fontSize));
      const normalSize = await font();
      await publish({ stealth: true, textScale: 130 });
      await frame.locator('#deck[style*="1.3"]').waitFor();
      assert((await font()) >= normalSize * 1.29);
      await publish({ stealth: true, textScale: 100, gameIcons: false });
      await button('Ambush').locator('img').waitFor({ state: 'detached' });
      await publish({ stealth: true, textScale: 100 });
      await sendArt(sampleArt);
      await button('Ambush').locator('img').waitFor();
    }
    await capture('portrait-stealth.png');
    assert.equal(await button('Leave Stealth').isVisible(), true);
    await publish({ stealth: false });
    await button('Adventure').waitFor();
    assert.equal(await button('Ambush').count(), 0);
    await button('Adventure').click();
    await button('Edit page').click();
    assert.equal(await button('New submenu').isVisible(), true);
    await frame.getByRole('combobox', { name: 'Action category' }).selectOption('spell');
    await publish({ stealth: false, buttons: rogueButtons });
    const jpeg = await page.evaluate(() => document.createElement('canvas').toDataURL('image/jpeg').split(',')[1]);
    await sendArt({ fixture_stealth_jpeg: jpeg });
    await button('Stealth').locator('img').waitFor({ state: 'visible' });
    await button('Done').click();
    await publish({ stealth: false, menus: [{ id: 100, parent: 1, name: 'Crafting' }], placements: [[100, 304, 1]] });
    await button('Crafting').click();
    await button('Cooking').waitFor();
    await button('Edit page').click();
    await frame.getByRole('button', { name: 'Cooking', pressed: true }).waitFor();
    await button('Rename menu').click();
    await frame.getByRole('textbox', { name: 'Menu name' }).fill('Crafting bench');
    await button('Cancel').click();
    await button('Delete menu').click();
    await frame.getByText('Delete “Crafting” and its submenus?').waitFor();
    await button('Cancel').click();
    const druidButtons = [
      action('DRUID:Cat', 'Cat Form', 'spell', 2001, { opensForm: 1 }),
      action('DRUID:Prowl', 'Prowl', 'form', 2002, { forms: [1], opensForm: 30 }),
      action('DRUID:Ravage', 'Ravage', 'form', 2003, { forms: [1, 30] }),
      action('EXIT:DRUID:30', 'Leave Prowl', 'form', 2004, { forms: [30], opensForm: 1, formExit: true }),
      action('DRUID:Bear', 'Bear Form', 'spell', 2005, { opensForm: 5 }),
      action('DRUID:Swipe', 'Swipe', 'form', 2006, { forms: [5] }),
      action('EXIT:DRUID:caster', 'Return to caster form', 'form', 2007,
        { forms: [1, 5], formExit: true, icon: 'fixture_ambush' }),
    ];
    const druid = { character: 'Druid fixture', className: 'Druid', classId: 'DRUID',
      forms: { 1: 'Cat Form', 5: 'Bear Form', 30: 'Stealth Spells' }, buttons: druidButtons };
    await button('Done').click();
    await publish({ ...druid, stealth: false, activeForm: 0 });
    await button('Forms').click();
    await button('Cat Form').click();
    await frame.getByText('Cat Form', { exact: true }).first().waitFor();
    assert.equal(await button('Prowl').count(), 0);
    await publish({ ...druid, stealth: false, activeForm: 1 });
    await button('Prowl').waitFor();
    assert.equal(await button('Ravage').count(), 0);
    await publish({ ...druid, stealth: true, activeForm: 1 });
    await button('Ravage').waitFor();
    await button('Leave Prowl').waitFor();
    assert.equal(await button('Prowl').count(), 0);
    await publish({ ...druid, stealth: false, activeForm: 1 });
    await button('Prowl').waitFor();
    await button('Ravage').waitFor({ state: 'detached' });
    await publish({ ...druid, stealth: false, activeForm: 5 });
    await button('Swipe').waitFor();
    await button('Return to caster form').waitFor();
    if (!native) {
      await button('Return to caster form').locator('svg').waitFor();
      assert.equal(await button('Return to caster form').locator('img').count(), 0);
    }
    assert.equal(await button('Prowl').count(), 0);
    await publish({ ...druid, stealth: false, activeForm: 0 });
    await frame.getByText('Forms', { exact: true }).waitFor();
    await button('Swipe').waitFor({ state: 'detached' });
    for (const [classId, id, name, spell] of [
      ['WARRIOR', 18, 'Defensive Stance', 'Taunt'],
      ['PRIEST', 28, 'Shadowform', 'Shadow spell'],
      ['SHAMAN', 16, 'Ghost Wolf', 'Spirit ability'],
      ['WARLOCK', 22, 'Metamorphosis', 'Demon ability'],
    ]) {
      const state = { character: classId, classId, forms: { [id]: name }, buttons: [
        action(classId + ':form', name, 'spell', 2201, { opensForm: id }),
        action(classId + ':action', spell, 'form', 2202, { forms: [id] }),
      ] };
      await publish({ ...state, activeForm: id });
      await button(spell).waitFor();
      await publish({ ...state, activeForm: 0 });
      await button(spell).waitFor({ state: 'detached' });
    }
    await publish({ character: null, className: null, level: null, buttons: [],
      launchers: [{ name: 'WoW Forever', tap: 1970 }, { name: 'Steam WoW', tap: 1971 }] });
    await button('WoW Forever').waitFor();
    await Promise.all([page.waitForResponse('**/api/run/phonebox-wow-action?*'), button('WoW Forever').click()]);
    assert.equal(await button('WoW Forever').isDisabled(), true);
    assert.equal(await button('Steam WoW').isDisabled(), true);
    assert.match(await button('Steam WoW').getAttribute('data-seconds'), /^(10|9)$/);
    assert.equal(dispatched.at(-1), 1970);
    if (!native) {
      const editor = await browser.newPage({ viewport: { width: 1280, height: 900 } });
      await editor.goto(`${origin}/#pages`);
      await editor.locator('#pageTabs').getByText('SpellBox', { exact: true }).click();
      await editor.locator('#stageSeg').getByRole('button', { name: 'Layout', exact: true }).click();
      const handle = await editor.locator('#canvas .wb .rz').boundingBox();
      const grid = await editor.locator('#canvas').boundingBox();
      assert(handle && grid, 'The stock layout editor shows a resize handle');
      await editor.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2);
      await editor.mouse.down();
      await editor.mouse.move(handle.x - grid.width / 6, handle.y - grid.height / 6, { steps: 8 });
      await editor.mouse.up();
      const saved = editor.waitForResponse(response => response.url().endsWith('/api/settings') && response.request().method() === 'PUT');
      await editor.locator('#save').click();
      assert.equal((await saved).ok(), true);
      const config = await (await editor.request.get(`${origin}/api/settings`)).json();
      const tile = config.pages.find(p => p.id === 'phonebox-wow').widgets.find(w => w.id === 'phonebox-wow-deck');
      assert.equal(tile.type, 'html');
      assert(tile.w < 12 && tile.h < 6, 'The editor saves changes in both dimensions');
      await editor.locator('#screenSeg').getByRole('button', { name: 'Upright' }).click();
      await editor.locator('#canvas .wb').click();
      await editor.locator('#inspector').getByText('Custom HTML', { exact: true }).waitFor();
    } else {
      if (process.env.SPELLBOX_CAPTURE_DIR)
        await page.screenshot({ path: path.join(process.env.SPELLBOX_CAPTURE_DIR, 'spellbox-launch-cooldown.png') });
      const editor = await browser.newPage({ viewport: { width: 1280, height: 900 } });
      await editor.goto(`${origin}/#pages`);
      await editor.locator('#pageTabs').getByText('SpellBox', { exact: true }).click();
      await editor.locator('#canvas .wb').click();
      const inspector = editor.locator('#inspector');
      for (const label of ['Allow game input', 'Use WoW icons', 'Show launch buttons', 'Launch entries', 'Navigation side'])
        await inspector.getByText(label, { exact: true }).waitFor();
      const launchSection = inspector.getByText('Launch entries', { exact: true });
      await launchSection.click();
      const launchPath = inspector.getByLabel('Windows executable or Steam shortcut path');
      for (const preset of ['WoW Retail', 'WoW Classic', 'WoW Forever'])
        await inspector.getByRole('group', { name: preset }).waitFor();
      assert.equal(await launchPath.last().inputValue(), 'C:\\Fixture\\wow.exe');
      await inspector.getByRole('button', { name: 'Add launcher' }).click();
      await inspector.getByLabel('Display name').last().fill('Steam fixture');
      await launchPath.last().fill('"C:\\Fixture\\Steam.exe"');
      await inspector.getByText('Steam and custom client options').last().click();
      await inspector.getByLabel('Launch arguments (one per line)').last().fill('steam://rungameid/123\n-extra');
      const customArtwork = inspector.getByText('Launcher artwork', { exact: true }).last();
      await customArtwork.click();
      const artwork = Buffer.from(await editor.evaluate(() => {
        const canvas = document.createElement('canvas');
        canvas.width = canvas.height = 32;
        const ctx = canvas.getContext('2d');
        ctx.fillStyle = '#a82934'; ctx.fillRect(0, 0, 32, 32);
        return canvas.toDataURL().split(',')[1];
      }), 'base64');
      await inspector.getByLabel('Custom background').last().setInputFiles({ name: 'test.png', mimeType: 'image/png', buffer: artwork });
      await inspector.locator('img[src^="data:image/jpeg"]').last().waitFor();
      const saved = editor.waitForResponse(response => response.url().endsWith('/api/settings') && response.request().method() === 'PUT');
      await editor.locator('#save').click();
      assert.equal((await saved).ok(), true);
      const settings = await (await editor.request.get(`${origin}/api/settings`)).json();
      const widget = settings.pages.find(page => page.id === 'phonebox-wow').widgets.find(widget => widget.type === 'spellbox');
      const entries = JSON.parse(widget.options.spellBoxLaunchers);
      assert.match(entries[1].cover, /^data:image\/jpeg;base64,/);
      delete entries[1].cover;
      assert.deepEqual(entries, [
        { name: 'Fixture', path: 'C:\\Fixture\\wow.exe' },
        { name: 'Steam fixture', path: 'C:\\Fixture\\Steam.exe', arguments: ['steam://rungameid/123', '-extra'] },
      ]);
      const published = await (await editor.request.get(`${origin}/api/config`)).json();
      const publicWidget = published.config.pages.find(page => page.id === 'phonebox-wow').widgets.find(widget => widget.type === 'spellbox');
      assert.equal(publicWidget.options.spellBoxLaunchers, undefined);
      if (process.env.SPELLBOX_CAPTURE_DIR)
        await editor.locator('#inspector').screenshot({ path: path.join(process.env.SPELLBOX_CAPTURE_DIR, 'spellbox-editor.png') });
    }
    console.log(`PASS: ${native ? 'native catalog and editor' : 'stock widget'}, two orientations, artwork, pets, hidden queue, forms, and shared launcher countdown`);
  } finally { await browser.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; });
