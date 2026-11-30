import { execFileSync } from 'node:child_process';
import { readFileSync, realpathSync, statSync } from 'node:fs';
import { dirname, extname, isAbsolute, relative, resolve, sep } from 'node:path';
import { failure, mediaTypes } from './tasks.mjs';

export function assetsRoot(repo) {
  if (process.env.BOARD_ASSETS_DIR) return resolve(repo, process.env.BOARD_ASSETS_DIR);
  // Herdr worktrees read the same local intake folder as the primary checkout.
  try {
    const common = execFileSync('git', ['rev-parse', '--path-format=absolute', '--git-common-dir'],
      { cwd: repo, encoding: 'utf8', timeout: 3000, windowsHide: true, stdio: ['ignore', 'pipe', 'ignore'] }).trim();
    return resolve(dirname(common), 'output/itch-assets');
  } catch {
    return resolve(repo, 'output/itch-assets');
  }
}

export function assetStore(directory) {
  function entryPath(root, path) {
    if (typeof path !== 'string' || !path || isAbsolute(path)
      || path.split('/').some(part => !part || part.startsWith('.') || /[\\:\u0000-\u001f]/.test(part))) return null;
    try {
      const file = realpathSync(resolve(root, path));
      const fromRoot = relative(root, file);
      return fromRoot && fromRoot !== '..' && !fromRoot.startsWith('..' + sep) && !isAbsolute(fromRoot) ? file : null;
    } catch {
      return null;
    }
  }

  function entries() {
    let root;
    try { root = realpathSync(directory); }
    catch (error) { if (error.code === 'ENOENT') return []; throw error; }
    const catalog = entryPath(root, 'catalog.json');
    if (!catalog) return [];
    const rows = JSON.parse(readFileSync(catalog, 'utf8'));
    if (!Array.isArray(rows)) throw failure(422, 'Каталог Assets должен быть списком.');
    const items = new Map();
    for (const row of rows) {
      if (!row || typeof row.id !== 'string' || !/^[a-z0-9][a-z0-9-]*$/.test(row.id)
        || typeof row.name !== 'string' || !row.name.trim() || items.has(row.id)) continue;
      const source = typeof row.source === 'string' && /^https:\/\//i.test(row.source) ? row.source : '';
      const file = entryPath(root, row.path);
      if (!file && !(row.path === null && source)) continue;
      const preview = entryPath(root, row.preview);
      const type = preview && mediaTypes[extname(preview).toLowerCase()];
      items.set(row.id, {
        id: row.id, name: row.name, label: typeof row.label === 'string' ? row.label : '',
        path: file, license: typeof row.license === 'string' ? row.license : '',
        source, category: typeof row.category === 'string' ? row.category : '',
        preview: type && /^(image|audio)\//.test(type) && statSync(preview).isFile() ? { file: preview, type } : null,
      });
    }
    return [...items.values()];
  }

  return {
    list: () => entries().map(({ preview, ...entry }) => ({
      ...entry, preview: preview ? '/asset-preview/' + entry.id : null,
      audio: Boolean(preview?.type.startsWith('audio/')),
    })),
    preview(id) {
      const item = entries().find(item => item.id === id);
      if (!item?.preview) throw failure(404, 'Превью не найдено.');
      return item.preview;
    },
  };
}
