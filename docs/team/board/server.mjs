import { execFile } from 'node:child_process';
import { createReadStream, readFileSync, realpathSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';
import { failure, taskStore } from './tasks.mjs';
import { assetsRoot, assetStore } from './assets.mjs';

const exec = promisify(execFile);
const base = 'refs/remotes/origin/main';
const staticFiles = new Map([
  ['/', ['index.html', 'text/html; charset=utf-8']],
  ['/assets', ['assets.html', 'text/html; charset=utf-8']],
  ['/assets.js', ['assets.js', 'text/javascript; charset=utf-8']],
  ['/board.js', ['board.js', 'text/javascript; charset=utf-8']],
  ['/board.css', ['board.css', 'text/css; charset=utf-8']],
]);

function gitReader(repo) {
  let pending;
  const git = async (...args) => (await exec('git', args, {
    cwd: repo, timeout: 12000, windowsHide: true,
    env: { ...process.env, GIT_TERMINAL_PROMPT: '0', GCM_INTERACTIVE: 'Never' },
  })).stdout.trim();

  return () => {
    pending ??= (async () => {
      const fresh = await git('fetch', '--no-tags', 'origin', '+refs/heads/main:' + base)
        .then(() => true, () => false);
      const [branch, counts] = await Promise.all([
        git('branch', '--show-current').catch(() => ''),
        git('rev-list', '--left-right', '--count', 'HEAD...' + base).catch(() => ''),
      ]);
      const [ahead, behind] = counts ? counts.split(/\s+/).map(Number) : [null, null];
      return { branch, ahead, behind, fresh };
    })().finally(() => { pending = undefined; });
    return pending;
  };
}

function json(res, status, data) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8' });
  res.end(JSON.stringify(data));
}

async function readJson(req) {
  if (req.headers['content-type'] !== 'application/json') throw failure(415, 'Ожидался JSON.');
  let body = '';
  for await (const chunk of req.setEncoding('utf8').iterator({ destroyOnReturn: false })) {
    body += chunk;
    if (body.length > 4096) throw failure(413, 'Запрос слишком большой.');
  }
  try { return JSON.parse(body); } catch { throw failure(400, 'Некорректный JSON.'); }
}

function sendMedia(req, res, { file, type }) {
  const stat = statSync(file);
  if (!stat.isFile()) throw failure(404, 'Вложение не найдено.');
  const size = stat.size;
  let start = 0;
  let end = size - 1;
  const range = req.headers.range;
  if (range) {
    const match = /^bytes=(\d*)-(\d*)$/.exec(range);
    if (match && (match[1] || match[2])) {
      start = match[1] ? Number(match[1]) : Math.max(0, size - Number(match[2]));
      if (match[1] && match[2]) end = Math.min(end, Number(match[2]));
    }
    if (!match || (!match[1] && !match[2]) || start > end) {
      res.writeHead(416, { 'Content-Range': 'bytes */' + size }).end();
      return;
    }
    res.setHeader('Content-Range', 'bytes ' + start + '-' + end + '/' + size);
  }
  res.writeHead(range ? 206 : 200, {
    'Content-Type': type, 'Accept-Ranges': 'bytes', 'Content-Length': end - start + 1,
  });
  if (req.method === 'HEAD' || !size) return res.end();
  const stream = createReadStream(file, { start, end });
  stream.on('error', () => res.destroy());
  res.on('close', () => stream.destroy());
  stream.pipe(res);
}

export function createBoard(repo, assetDirectory = assetsRoot(repo)) {
  const assets = assetStore(assetDirectory);
  const store = taskStore(realpathSync(repo));
  const gitStatus = gitReader(repo);
  return createServer(async (req, res) => {
    res.setHeader('Cache-Control', 'no-store');
    res.setHeader('X-Content-Type-Options', 'nosniff');
    res.setHeader('Content-Security-Policy',
      "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'");
    const host = '127.0.0.1:' + req.socket.localPort;
    try {
      if (req.headers.host !== host
        || (req.method === 'POST' && req.headers.origin !== 'http://' + host)) {
        throw failure(403, 'Доска доступна только с локального адреса запуска.');
      }
      const path = new URL(req.url, 'http://' + host).pathname;
      if (req.method === 'GET') {
        if (path === '/api/tasks') return json(res, 200, store.list());
        if (path === '/api/assets') return json(res, 200, assets.list());
        if (staticFiles.has(path)) {
          const [file, type] = staticFiles.get(path);
          res.writeHead(200, { 'Content-Type': type });
          return res.end(readFileSync(new URL('public/' + file, import.meta.url)));
        }
      }
      if ((req.method === 'GET' || req.method === 'HEAD') && path.startsWith('/asset-preview/')) {
        return sendMedia(req, res, assets.preview(path.slice('/asset-preview/'.length)));
      }
      if ((req.method === 'GET' || req.method === 'HEAD') && path.startsWith('/media/')) {
        let parts;
        try { parts = path.slice(7).split('/').map(decodeURIComponent); }
        catch { throw failure(404, 'Вложение не найдено.'); }
        return sendMedia(req, res, store.media(parts));
      }
      if (req.method === 'POST') {
        if (path === '/api/git') return json(res, 200, await gitStatus());
        if (path === '/api/status') {
          const body = await readJson(req);
          if (!body || typeof body !== 'object') throw failure(400, 'Некорректная задача.');
          return json(res, 200, store.update(body));
        }
      }
      throw failure(404, 'Страница не найдена.');
    } catch (error) {
      if (res.headersSent) return res.destroy();
      const code = error.status ?? (error.code === 'ENOENT' ? 404 : 500);
      if (code === 500) console.error(error);
      json(res, code, { error: code === 500 ? 'Не удалось прочитать или сохранить файлы доски.'
        : code === 404 ? 'Страница, задача или вложение не найдены.' : error.message });
    }
  });
}

if (process.argv[1] && fileURLToPath(import.meta.url) === resolve(process.argv[1])) {
  const port = Number(process.env.BOARD_PORT || 4317);
  createBoard(fileURLToPath(new URL('../../../', import.meta.url))).listen(port, '127.0.0.1', function () {
    console.log('Доска DarkFantasy: http://127.0.0.1:' + this.address().port);
  });
}
