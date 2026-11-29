import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { once } from 'node:events';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { createBoard } from './server.mjs';
import { localDay } from './tasks.mjs';

const git = (cwd, ...args) => execFileSync('git', args, { cwd, stdio: 'pipe' });
const commit = (cwd, title) => git(cwd, '-c', 'user.name=Fixture', '-c', 'user.email=fixture@example.test',
  'commit', '--allow-empty', '-m', title);

test('local task board reads Markdown, saves status safely and counts missing Git commits', async t => {
  const fixture = mkdtempSync(join(tmpdir(), 'darkfantasy-board-'));
  t.after(() => rmSync(fixture, { recursive: true, force: true }));
  const remote = join(fixture, 'origin');
  const repo = join(fixture, 'repo');
  mkdirSync(remote);
  git(remote, 'init', '-b', 'main');
  commit(remote, 'Initial');
  git(fixture, 'clone', remote, repo);
  commit(remote, 'New commit one');
  commit(remote, 'New commit two');

  const folder = join(repo, 'docs/team/tasks/crazyfatboi');
  mkdirSync(join(folder, 'media'), { recursive: true });
  writeFileSync(join(folder, '../people.json'), JSON.stringify([
    { id: 'crazyfatboi', name: 'Ставр', handle: 'crazyfatboi' },
    { id: 'nxvermind', name: 'Зак', handle: 'nxvermind' },
  ]));
  const taskFile = join(folder, 'check.md');
  const header = [
    '# Проверить сцену', '', '- Ветка: codex/check', '- Статус: todo', '- Завершено: —',
    '- Кратко: Проверить вход в сцену.', '',
  ].join('\r\n');
  const body = [
    '', '## Как проверить', '', '- Открыть **сцену**.', '', '<script>ignore()</script>', '',
    '![Кадр](media/ref.png) ![Видео](media/ref.mp4) ![Чужой](media/../outside.png)',
    '', '[Ссылка](https://example.test/context)', '',
  ].join('\r\n');
  writeFileSync(taskFile, header + body);
  writeFileSync(join(folder, 'broken.md'), '# Без полей\n');
  writeFileSync(join(folder, 'media/ref.mp4'), '0123456789');
  writeFileSync(join(fixture, 'outside.png'), 'private');
  try {
    symlinkSync(join(fixture, 'outside.png'), join(folder, 'media/link.png'));
  } catch (error) {
    if (process.platform !== 'win32' || error.code !== 'EPERM') throw error;
    t.diagnostic('Windows does not allow creating test symlinks.');
  }

  const server = createBoard(repo).listen(0, '127.0.0.1');
  t.after(() => new Promise(resolve => server.close(resolve)));
  await once(server, 'listening');
  const origin = 'http://127.0.0.1:' + server.address().port;
  const get = (path, options) => fetch(origin + path, options);
  const post = (path, body, from = origin) => get(path, {
    method: 'POST', headers: { Origin: from, 'Content-Type': 'application/json' }, body: JSON.stringify(body),
  });

  const board = await get('/');
  assert.equal(board.status, 200);
  assert.match(await board.text(), /Доска задач/);
  assert.match(board.headers.get('content-security-policy'), /frame-ancestors 'none'/);
  const { people, tasks: [task], errors } = await get('/api/tasks').then(r => r.json());
  assert.equal(people.length, 2);
  assert.deepEqual(errors.map(error => error.path), ['docs/team/tasks/crazyfatboi/broken.md']);
  assert.equal(task.path, 'docs/team/tasks/crazyfatboi/check.md');
  assert.equal(task.branch, 'codex/check');
  assert.equal(task.status, 'todo');
  assert.match(task.html, /<strong>сцену<\/strong>/);
  assert.match(task.html, /<img src="\/media\/crazyfatboi\/media\/ref.png"/);
  assert.match(task.html, /<video controls.*ref.mp4/);
  assert.match(task.html, /href="https:\/\/example.test\/context"/);
  assert.doesNotMatch(task.html, /<script>|<img[^>]*outside/);

  assert.equal((await get('/media/crazyfatboi/media/%2e%2e%2foutside.png')).status, 404);
  assert.equal((await get('/media/crazyfatboi/media/link.png')).status, 404);
  const partial = await get('/media/crazyfatboi/media/ref.mp4', { headers: { Range: 'bytes=2-4' } });
  assert.equal(partial.status, 206);
  assert.equal(partial.headers.get('content-range'), 'bytes 2-4/10');
  assert.equal(await partial.text(), '234');

  assert.deepEqual(await post('/api/git').then(r => r.json()),
    { branch: 'main', ahead: 0, behind: 2, fresh: true });
  assert.equal(git(repo, 'rev-list', '--count', 'HEAD').toString().trim(), '1');
  git(repo, 'remote', 'set-url', 'origin', join(fixture, 'missing'));
  assert.deepEqual(await post('/api/git').then(r => r.json()),
    { branch: 'main', ahead: 0, behind: 2, fresh: false });

  const status = (next, revision = task.revision, from) =>
    post('/api/status', { id: task.id, status: next, revision }, from);
  assert.equal((await status('done', task.revision, 'https://example.test')).status, 403);
  const doing = await status('doing').then(r => r.json());
  assert.equal(doing.status, 'doing');
  assert.equal(doing.completed, null);
  assert.equal((await status('done')).status, 409);
  const done = await status('done', doing.revision).then(r => r.json());
  assert.equal(done.status, 'done');
  assert.equal(done.completed, localDay());
  const saved = readFileSync(taskFile, 'utf8');
  assert.ok(saved.includes('- Статус: done\r\n- Завершено: ' + localDay() + '\r\n'));
  assert.ok(saved.endsWith(body));
  const reopened = await status('todo', done.revision).then(r => r.json());
  assert.equal(reopened.completed, null);
  assert.equal(readFileSync(taskFile, 'utf8'), header + body);
});

test('Assets lists local catalog entries and only serves registered, in-scope image and audio previews', async t => {
  const repo = mkdtempSync(join(tmpdir(), 'darkfantasy-assets-'));
  t.after(() => rmSync(repo, { recursive: true, force: true }));
  const library = join(repo, 'intake');
  mkdirSync(library);
  const model = join(library, 'Chair.fbx');
  writeFileSync(model, 'model');
  writeFileSync(join(library, 'Chair.png'), 'preview');
  writeFileSync(join(library, 'Theme.ogg'), 'audio preview');
  writeFileSync(join(repo, 'private.png'), 'private');
  try { symlinkSync(join(repo, 'private.png'), join(library, 'escape.png')); }
  catch (error) { if (process.platform !== 'win32' || error.code !== 'EPERM') throw error; }
  const server = createBoard(repo, library).listen(0, '127.0.0.1');
  t.after(() => new Promise(resolve => server.close(resolve)));
  await once(server, 'listening');
  const get = (path, options) => fetch('http://127.0.0.1:' + server.address().port + path, options);
  assert.deepEqual(await get('/api/assets').then(r => r.json()), []);
  writeFileSync(join(library, 'catalog.json'), JSON.stringify([
    { id: 'chair', name: 'Стул', label: 'Мебель', path: 'Chair.fbx', preview: 'Chair.png', license: 'CC0', source: 'https://example.test/' },
    { id: 'theme', name: 'Тема', path: 'Theme.ogg', preview: 'Theme.ogg', source: 'javascript:void(0)' },
    { id: 'reference', name: 'Ссылка', path: null, source: 'https://example.test/model', category: 'Персонажи' },
    { id: 'outside', name: 'Outside', path: '../private.png', preview: 'Chair.png' },
    { id: 'invalid-preview', name: 'Private', path: 'Chair.fbx', preview: 'escape.png' },
    { id: 'unsuitable-type', name: 'Model', path: 'Chair.fbx', preview: 'Chair.fbx' },
  ]));
  assert.match(await get('/assets').then(r => r.text()), /<h1>Assets<\/h1>/);
  assert.deepEqual(await get('/api/assets').then(r => r.json()), [
    { id: 'chair', name: 'Стул', label: 'Мебель', path: realpathSync(model), license: 'CC0', source: 'https://example.test/', category: '', preview: '/asset-preview/chair', audio: false },
    { id: 'theme', name: 'Тема', label: '', path: realpathSync(join(library, 'Theme.ogg')), license: '', source: '', category: '', preview: '/asset-preview/theme', audio: true },
    { id: 'reference', name: 'Ссылка', label: '', path: null, license: '', source: 'https://example.test/model', category: 'Персонажи', preview: null, audio: false },
    { id: 'invalid-preview', name: 'Private', label: '', path: realpathSync(model), license: '', source: '', category: '', preview: null, audio: false },
    { id: 'unsuitable-type', name: 'Model', label: '', path: realpathSync(model), license: '', source: '', category: '', preview: null, audio: false },
  ]);
  const preview = await get('/asset-preview/chair');
  assert.equal(preview.headers.get('content-type'), 'image/png');
  assert.equal(await preview.text(), 'preview');
  const audio = await get('/asset-preview/theme', { headers: { Range: 'bytes=0-4' } });
  assert.equal(audio.headers.get('content-type'), 'audio/ogg');
  assert.equal(audio.status, 206);
  assert.equal(await audio.text(), 'audio');
  assert.equal((await get('/asset-preview/invalid-preview')).status, 404);
  assert.equal((await get('/asset-preview/unsuitable-type')).status, 404);
  assert.equal((await get('/asset-preview/Chair.fbx')).status, 404);
});
