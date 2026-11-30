const byId = id => document.getElementById(id);
const escape = value => String(value).replace(/[&<>"']/g, ch => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;',
})[ch]);
const notice = byId('notice');
const grid = byId('assets');
let entries = [];

function render() {
  const query = byId('asset-search').value.trim().toLocaleLowerCase();
  const category = byId('asset-category').value;
  const shown = entries.filter(item => (!category || item.category === category)
    && [item.name, item.label, item.category, item.path, item.license].join(' ').toLocaleLowerCase().includes(query));
  byId('asset-count').textContent = shown.length + ' / ' + entries.length;
  grid.innerHTML = shown.map(({ id, name, label, path, preview, audio, license, source }) => {
    const image = audio
      ? '<div class="asset-thumb"><audio aria-label="' + escape(name) + '" controls preload="none" src="' + escape(preview) + '"></audio></div>'
      : preview ? '<a class="asset-thumb" href="' + escape(preview) + '" target="_blank" rel="noreferrer"><img src="'
        + escape(preview) + '" loading="lazy" alt="' + escape(name) + '"></a>'
      : '<div class="asset-thumb">Нет превью</div>';
    return '<article class="card asset-card">' + image + '<div class="asset-content"><p class="asset-label">'
      + escape(label) + '</p><h2>' + escape(name) + '</h2>'
      + (license ? '<p class="asset-license">' + escape(license) + '</p>' : '')
      + (source ? '<a target="_blank" rel="noreferrer" href="' + escape(source) + '">Исходный ассет-пак</a>' : '')
      + (path ? '<code>' + escape(path) + '</code><button type="button" data-copy="'
        + escape(id) + '">Скопировать путь</button>' : '<p class="asset-label">Локального файла пока нет</p>')
      + '</div></article>';
  }).join('');
  notice.textContent = !entries.length ? 'Каталог пока пуст. Добавьте записи в локальный catalog.json.'
    : !shown.length ? 'По этому запросу ничего не найдено.' : '';
}

grid.addEventListener('click', async event => {
  const button = event.target.closest('button[data-copy]');
  if (!button) return;
  const entry = entries.find(item => item.id === button.dataset.copy);
  if (!entry) return;
  try {
    await navigator.clipboard.writeText(entry.path);
    notice.textContent = 'Путь скопирован: ' + entry.name;
    button.textContent = 'Скопировано ✓';
    setTimeout(() => { button.textContent = 'Скопировать путь'; }, 1500);
  } catch {
    const text = byId('asset-copy-text');
    text.value = entry.path;
    byId('asset-copy').showModal();
    text.select();
  }
});
byId('asset-copy').querySelector('button').addEventListener('click', () => byId('asset-copy').close());
byId('asset-search').addEventListener('input', render);
byId('asset-category').addEventListener('change', render);

try {
  const response = await fetch('/api/assets');
  if (!response.ok) throw new Error();
  entries = await response.json();
  for (const category of [...new Set(entries.map(item => item.category).filter(Boolean))].sort((a, b) => a.localeCompare(b, 'ru'))) {
    byId('asset-category').add(new Option(category, category));
  }
  render();
} catch {
  notice.textContent = 'Не удалось прочитать каталог ассетов.';
  notice.classList.add('error');
}
