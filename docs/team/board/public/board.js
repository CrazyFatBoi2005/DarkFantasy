const byId = id => document.getElementById(id);
const escape = value => String(value).replace(/[&<>"']/g, char => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;',
})[char]);
const groups = [
  ['todo', 'В очереди', 'Нет задач, ожидающих начала.'],
  ['doing', 'В работе', 'Сейчас здесь нет задач.'],
  ['done', 'Выполнено', 'Завершённых задач пока нет.'],
];
let data;
const dateLabel = new Intl.DateTimeFormat('ru', { day: 'numeric', month: 'short', timeZone: 'UTC' });

async function request(url, options) {
  const response = await fetch(url, options);
  const result = await response.json();
  if (!response.ok) throw new Error(result.error);
  return result;
}

function setNotice(message, error = false) {
  byId('notice').textContent = message;
  byId('notice').classList.toggle('error', error);
}

async function updateGit() {
  const title = byId('sync-title');
  const detail = byId('sync-detail');
  const checkout = byId('checkout');
  byId('sync').dataset.state = '';
  title.textContent = 'Проверяем origin/main…';
  detail.textContent = '';
  try {
    const { branch, ahead, behind, fresh } = await request('/api/git', { method: 'POST' });
    checkout.hidden = false;
    checkout.textContent = branch || 'отдельный коммит';
    if (behind === null) {
      byId('sync').dataset.state = 'warn';
      title.textContent = 'Не удалось сравнить с origin/main';
      detail.textContent = 'Проверьте доступ к репозиторию и полноту истории Git.';
      return;
    }
    const count = 'Позади origin/main: ' + behind + ' · впереди: ' + ahead;
    title.textContent = fresh ? count : 'Нет связи с origin · ' + count;
    byId('sync').dataset.state = fresh && !behind && branch === 'main' ? 'good' : 'warn';
    detail.textContent = !fresh ? 'Показаны данные последней локальной проверки Git. Попробуйте обновить доску позже.'
      : branch !== 'main' ? 'Для актуальных карточек откройте доску из отдельного рабочего дерева main.'
        : behind && ahead ? 'Ветки разошлись. Согласуйте интеграцию, затем обновите доску.'
          : behind ? 'Перед работой стяните коммиты в main: git pull --ff-only origin main. Затем обновите доску.'
            : 'В этой копии есть все опубликованные коммиты main.';
  } catch {
    byId('sync').dataset.state = 'warn';
    title.textContent = 'Состояние Git недоступно';
    detail.textContent = 'Обновите доску или проверьте доступ к репозиторию.';
  }
}

function renderChart(tasks) {
  const completed = new Map();
  for (const { status, completed: date } of tasks) {
    if (status === 'done') completed.set(date, (completed.get(date) ?? 0) + 1);
  }
  const today = new Date(data.today + 'T00:00:00Z');
  const days = Array.from({ length: 14 }, (_, index) => {
    const date = new Date(today);
    date.setUTCDate(today.getUTCDate() - 13 + index);
    return { date, count: completed.get(date.toISOString().slice(0, 10)) ?? 0 };
  });
  const max = Math.max(1, ...days.map(day => day.count));
  byId('chart').innerHTML = days.map(({ date, count }, index) => {
    const label = dateLabel.format(date);
    const height = count / max * 100;
    return '<div class="day' + (index === 13 ? ' today' : '') + '" title="' + escape(label + ': ' + count)
      + '"><span class="count" aria-label="' + escape(label + ': ' + count) + '">' + count + '</span>'
      + '<svg viewBox="0 0 14 100" preserveAspectRatio="none" aria-hidden="true">'
      + '<rect x="0" y="' + (count ? 100 - height : 98) + '" width="14" height="' + (height || 2)
      + '"/></svg><span class="day-label" aria-hidden="true">' + date.getUTCDate() + '</span></div>';
  }).join('');
}

function card(task, expanded) {
  const id = escape(task.id);
  const owner = data.people.find(person => person.id === task.owner);
  return '<article class="card"><div class="card-top"><span class="owner">' + escape(owner.name) + '</span>'
    + (task.completed ? '<time datetime="' + task.completed + '">' + task.completed.split('-').reverse().join('.') + '</time>' : '')
    + '</div><h4>' + escape(task.title) + '</h4><p class="summary">' + escape(task.summary) + '</p>'
    + '<div class="branch"><span>Ветка</span> <code>' + escape(task.branch) + '</code></div>'
    + '<details data-id="' + id + '"' + (expanded.has(task.id) ? ' open' : '') + '>'
    + '<summary>Постановка и материалы</summary><div class="markdown">' + task.html
    + '<p class="task-path"><code>' + escape(task.path) + '</code></p></div></details>'
    + '<div class="actions"><button type="button" data-copy="' + id + '">Скопировать промпт</button>'
    + '<select id="status:' + id + '" data-status="' + id + '" aria-label="Статус: ' + escape(task.title) + '">'
    + groups.map(([status, label]) => '<option value="' + status + '"' + (task.status === status ? ' selected' : '') + '>'
      + label + '</option>').join('') + '</select></div></article>';
}

function render() {
  const columns = byId('columns');
  const expanded = new Set([...columns.querySelectorAll('details[open]')].map(element => element.dataset.id));
  const person = byId('person').value;
  const tasks = data.tasks.filter(task => !person || person === task.owner);
  const groupTasks = status => tasks.filter(task => task.status === status).sort((a, b) =>
    (b.completed ?? '').localeCompare(a.completed ?? '') || a.title.localeCompare(b.title, 'ru'));
  byId('totals').innerHTML = groups.map(([status, label]) => '<div class="total ' + status + '"><span>'
    + label + '</span><strong>' + groupTasks(status).length + '</strong></div>').join('');
  renderChart(tasks);
  const warnings = byId('warnings');
  warnings.hidden = !data.errors.length;
  warnings.innerHTML = data.errors.length ? '<strong>Некоторые файлы не попали на доску</strong><ul>'
    + data.errors.map(error => '<li><code>' + escape(error.path) + '</code> — ' + escape(error.message) + '</li>').join('')
    + '</ul>' : '';
  columns.innerHTML = groups.map(([status, label, empty]) => {
    const entries = groupTasks(status);
    return '<section class="column ' + status + '"><h3><span>' + label + '</span><span class="badge">'
      + entries.length + '</span></h3>'
      + (entries.length ? entries.map(task => card(task, expanded)).join('') : '<p class="empty">' + empty + '</p>')
      + '</section>';
  }).join('');
  if (!data.tasks.length && !data.errors.length) {
    columns.insertAdjacentHTML('afterbegin', '<p class="onboarding">Чтобы добавить первую карточку, скопируйте шаблон '
      + '<code>docs/team/tasks/template.md</code> в папку исполнителя и нажмите «Обновить доску».</p>');
  }
}

async function loadTasks() {
  data = await request('/api/tasks');
  const select = byId('person');
  const selected = select.value || new URL(location.href).searchParams.get('person') || '';
  select.innerHTML = '<option value="">Вся команда</option>' + data.people.map(person => '<option value="'
    + escape(person.id) + '">' + escape(person.name + ' · ' + person.handle) + '</option>').join('');
  if (data.people.some(person => person.id === selected)) select.value = selected;
  render();
}

async function refresh() {
  const button = byId('refresh');
  button.disabled = true;
  setNotice('');
  const checks = await Promise.allSettled([updateGit(), loadTasks()]);
  if (checks[1].status === 'rejected') {
    if (!data) byId('columns').textContent = '';
    setNotice('Не удалось перечитать задачи. ' + checks[1].reason.message, true);
  }
  button.disabled = false;
}

byId('person').addEventListener('change', event => {
  const url = new URL(location.href);
  if (event.target.value) url.searchParams.set('person', event.target.value);
  else url.searchParams.delete('person');
  history.replaceState(null, '', url);
  if (data) render();
});
byId('refresh').addEventListener('click', refresh);
byId('close-copy').addEventListener('click', () => byId('manual-copy').close());

byId('columns').addEventListener('click', async event => {
  const button = event.target.closest('button[data-copy]');
  if (!button) return;
  const task = data.tasks.find(item => item.id === button.dataset.copy);
  const prompt = [
    'Помоги мне выполнить задачу «' + task.title + '» в DarkFantasy.',
    'Файл задачи: ' + task.path + ' (актуальная версия в main).',
    'Рабочая ветка: ' + task.branch + '.',
    '',
    'Сначала прочитай AGENTS.md и этот Markdown в копии main. Изучи описанный контекст, материалы и критерии готовности.',
    'Проверь рабочую ветку и используй правила проекта для рабочего дерева. Если каких-то исходников или ветки нет, сообщи мне.',
    'Коротко перескажи, как понял задачу, и обсуди со мной — человеком, который запустил эту задачу, — подход и открытые вопросы. После разговора приступи к работе в указанной ветке.',
  ].join('\n');
  try {
    await navigator.clipboard.writeText(prompt);
    setNotice('Промпт скопирован: ' + task.title);
    button.textContent = 'Скопировано ✓';
    setTimeout(() => { button.textContent = 'Скопировать промпт'; }, 1800);
  } catch {
    const text = byId('prompt-text');
    text.value = prompt;
    byId('manual-copy').showModal();
    text.select();
  }
});

byId('columns').addEventListener('change', async event => {
  const select = event.target.closest('select[data-status]');
  if (!select) return;
  const task = data.tasks.find(item => item.id === select.dataset.status);
  const status = select.value;
  select.disabled = true;
  try {
    const updated = await request('/api/status', { method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ id: task.id, revision: task.revision, status }) });
    data.tasks = data.tasks.map(item => item.id === updated.id ? updated : item);
    render();
    byId('status:' + task.id)?.focus({ preventScroll: true });
    setNotice('Статус сохранён в Markdown. Чтобы коллеги увидели его, опубликуйте изменение в main.');
  } catch (error) {
    await loadTasks().catch(() => { select.value = task.status; });
    setNotice(error.message, true);
  } finally {
    select.disabled = false;
  }
});

refresh();
