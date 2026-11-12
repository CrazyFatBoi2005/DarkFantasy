import { createHash, randomUUID } from 'node:crypto';
import { readFileSync, readdirSync, realpathSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { extname, join, resolve } from 'node:path';
import MarkdownIt from 'markdown-it';

export const statuses = ['todo', 'doing', 'done'];
const slug = /^[a-z0-9][a-z0-9-]*$/;
const taskName = /^[a-z0-9][a-z0-9-]*\.md$/;
const header = /^(?:\uFEFF)?# ([^\r\n]+)\r?\n\r?\n- Ветка: ([^\r\n]+)\r?\n- Статус: (todo|doing|done)\r?\n- Завершено: (—|\d{4}-\d{2}-\d{2})\r?\n- Кратко: ([^\r\n]+)\r?\n\r?\n/;
const branchName = /^(?!-)(?!.*(?:\.\.|\/\.|\/\/|\.lock(?:\/|$)))[a-zA-Z0-9_][a-zA-Z0-9_./-]*[a-zA-Z0-9_-]$|^[a-zA-Z0-9_]$/;

export const mediaTypes = {
  '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.webp': 'image/webp',
  '.gif': 'image/gif', '.mp4': 'video/mp4', '.webm': 'video/webm',
  '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg', '.wav': 'audio/wav',
};

export function failure(status, message) {
  return Object.assign(new Error(message), { status });
}

function mediaPath(parts) {
  return parts.length >= 3 && slug.test(parts[0]) && parts[1] === 'media'
    && parts.slice(2).every(part => part && !part.startsWith('.') && !/[\\/:\u0000-\u001f]/.test(part))
    && Object.hasOwn(mediaTypes, extname(parts.at(-1)).toLowerCase());
}

const md = new MarkdownIt({ html: false });
const renderImage = md.renderer.rules.image;
md.renderer.rules.image = (tokens, index, options, env, self) => {
  const token = tokens[index];
  let parts;
  try {
    parts = [env.owner, ...token.attrGet('src').replace(/^\.\//, '').split('/').map(decodeURIComponent)];
  } catch {
    parts = [];
  }
  if (!mediaPath(parts)) return md.utils.escapeHtml(token.content);
  const url = '/media/' + parts.map(encodeURIComponent).join('/');
  const kind = mediaTypes[extname(parts.at(-1)).toLowerCase()].split('/')[0];
  if (kind === 'video' || kind === 'audio') {
    return '<' + kind + ' controls preload="metadata" src="' + url + '" aria-label="'
      + md.utils.escapeHtml(token.content) + '"></' + kind + '>';
  }
  token.attrSet('src', url);
  token.attrSet('loading', 'lazy');
  return renderImage(tokens, index, options, env, self);
};

const renderLink = md.renderer.rules.link_open;
md.renderer.rules.link_open = (tokens, index, options, env, self) => {
  const token = tokens[index];
  // Only web links leave the board. Attachments use image syntax so they can be previewed.
  if (/^https?:\/\//i.test(token.attrGet('href'))) {
    token.attrSet('rel', 'noreferrer');
    token.attrSet('target', '_blank');
  } else {
    token.attrs = token.attrs.filter(([name]) => name !== 'href');
  }
  return renderLink ? renderLink(tokens, index, options, env, self) : self.renderToken(tokens, index, options);
};

export function localDay(now = new Date()) {
  const part = number => String(number).padStart(2, '0');
  return [now.getFullYear(), part(now.getMonth() + 1), part(now.getDate())].join('-');
}

function parse(source, id) {
  const match = header.exec(source);
  if (!match) throw failure(422, 'Проверьте заголовок и четыре поля по шаблону.');
  const [prefix, title, branch, status, date, summary] = match;
  const validDate = date !== '—' && Number.isFinite(Date.parse(date))
    && new Date(date).toISOString().slice(0, 10) === date;
  if (!branchName.test(branch) || (status === 'done' ? !validDate : date !== '—')) {
    throw failure(422, 'Проверьте имя ветки и дату завершения.');
  }
  const body = source.slice(prefix.length).trim();
  if (!title.trim() || !summary.trim() || !body) throw failure(422, 'Добавьте название, описание и постановку.');
  const owner = id.split('/')[0];
  return {
    id, owner, title: title.trim(), branch, status, completed: date === '—' ? null : date,
    summary: summary.trim(), html: md.render(body, { owner }), path: 'docs/team/tasks/' + id,
    revision: createHash('sha256').update(source).digest('hex'),
  };
}

export function taskStore(repo) {
  const root = resolve(repo, 'docs/team/tasks');
  function exact(...parts) {
    const file = join(root, ...parts);
    if (realpathSync(file) !== file) throw failure(404, 'Файл задачи или вложение не найдены.');
    return file;
  }
  function list() {
    const people = JSON.parse(readFileSync(exact('people.json'), 'utf8'));
    const tasks = [];
    const errors = [];
    for (const person of people) {
      if (!slug.test(person.id)) throw new Error('Недопустимый идентификатор в people.json');
      let entries;
      try {
        entries = readdirSync(exact(person.id), { withFileTypes: true });
      } catch (error) {
        if (error.code === 'ENOENT') continue;
        errors.push({ path: 'docs/team/tasks/' + person.id, message: 'Не удалось открыть папку исполнителя.' });
        continue;
      }
      for (const entry of entries.sort((a, b) => a.name.localeCompare(b.name))) {
        if (!entry.isFile() || !entry.name.endsWith('.md')) continue;
        const id = person.id + '/' + entry.name;
        try {
          if (!taskName.test(entry.name)) throw failure(422, 'Имя файла: латиница, цифры и дефисы.');
          tasks.push(parse(readFileSync(exact(person.id, entry.name), 'utf8'), id));
        } catch (error) {
          errors.push({ path: 'docs/team/tasks/' + id, message: error.status ? error.message : 'Не удалось прочитать файл.' });
        }
      }
    }
    return { people, tasks, errors, today: localDay() };
  }

  function update({ id, status, revision } = {}) {
    const parts = typeof id === 'string' ? id.split('/') : [];
    if (parts.length !== 2 || !slug.test(parts[0]) || !taskName.test(parts[1])
        || !statuses.includes(status) || typeof revision !== 'string') {
      throw failure(400, 'Некорректная задача или статус.');
    }
    const people = JSON.parse(readFileSync(exact('people.json'), 'utf8'));
    if (!people.some(person => person.id === parts[0])) throw failure(404, 'Исполнитель не найден.');
    const file = exact(...parts);
    const source = readFileSync(file, 'utf8');
    const task = parse(source, id);
    if (task.revision !== revision) throw failure(409, 'Файл изменился. Доска перечитала его; проверьте карточку и повторите.');
    if (task.status === status) return task;
    const updated = source.replace(header, prefix => prefix
      .replace(/^- Статус: .+$/m, '- Статус: ' + status)
      .replace(/^- Завершено: .+$/m, '- Завершено: ' + (status === 'done' ? localDay() : '—')));
    const temporary = file + '.' + randomUUID() + '.tmp';
    try {
      writeFileSync(temporary, updated, { flag: 'wx' });
      renameSync(temporary, file);
    } finally {
      rmSync(temporary, { force: true });
    }
    return parse(updated, id);
  }

  function media(parts) {
    if (!mediaPath(parts)) throw failure(404, 'Вложение не найдено.');
    const file = exact(...parts);
    return { file, type: mediaTypes[extname(file).toLowerCase()] };
  }
  return { list, update, media };
}
