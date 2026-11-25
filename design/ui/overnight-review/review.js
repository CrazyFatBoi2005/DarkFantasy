"use strict";

const rootPath = "../../../";
const asset = key => rootPath + assets[key];
const parameters = new URLSearchParams(location.search);
const app = document.querySelector("#app");
const defaultKeys = {
  Map:"M", Back:"Esc", MapPan:"RMB", MapPing:"LMB", Take:"E", Throw:"Q", Inspect:"R",
  Equipment:"Tab", SkipHint:"X", Forward:"W", Left:"A", Backward:"S", Right:"D",
  Jump:"Space", Sprint:"Shift", Crouch:"Ctrl", AttachSkull:"E", Orb:"F", Dialogue:"F",
  VoteYes:"Enter", VoteNo:"Backspace", Microphone:"P", MenuPrevious:"↑", MenuNext:"↓",
  MenuConfirm:"Enter", MenuLeft:"←", MenuRight:"→"
};
const alternateKeys = { Map:"K", Take:"T", Inspect:"I", Jump:"J", Equipment:"B", SkipHint:"F8", MenuConfirm:"F6" };
const names = { Escape:"Esc", LeftMouse:"LMB", RightMouse:"RMB", MiddleMouse:"MMB",
  UpArrow:"↑", DownArrow:"↓", LeftArrow:"←", RightArrow:"→", LeftCtrl:"Ctrl", RightCtrl:"Ctrl",
  LeftShift:"Shift", RightShift:"Shift" };
const configuration = {...defaultKeys};
const state = {
  id:parameters.get("preview") || parameters.get("sheet") || parameters.get("screen") || "atlas",
  left:"A", right:"D", selected:Object.create(null), ping:null, alt:false, values:Object.create(null), equipmentOpen:false,
  experiment:"", sheet:parameters.has("sheet"), full:parameters.has("preview"),
  fullVariant:parameters.get("variant") || "A"
};
const valid = screens.some(screen => screen.id === state.id);
if (!valid) state.id = "atlas";
const screenById = () => screens.find(screen => screen.id === state.id);

function esc(value = "") {
  return String(value).replace(/[&<>"']/g, char => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[char]));
}
function key(action) {
  return (state.alt && alternateKeys[action]) || configuration[action] || action;
}
function tokenValue(text) {
  return esc(text).replace(/@([A-Za-z]+)/g, (_, action) => cap(action));
}
function cap(action) { return `<kbd data-action="${esc(action)}">${esc(key(action))}</kbd>`; }
function hintMarkup(hints) {
  return hints.map(([action, label]) => `<span class="hint">${cap(action)} ${esc(label)}</span>`).join("");
}
async function loadBindings() {
  // Browsers usually deny file: fetch. Supported project defaults still make the file preview usable.
  if (location.protocol === "file:") return;
  try {
    const response = await fetch(rootPath + "Assets/Game/Resources/Input/ControlBindings.json");
    if (!response.ok) return;
    const {bindings} = await response.json();
    bindings.forEach(({action, control}) => { configuration[action] = names[control] || control; });
  } catch (error) { console.warn("Control fixture could not load project JSON", error); }
}
function current(screen) {
  return state.selected[screen.id] ?? (screen.id === "equipment" ? 5 : 0);
}
function rowMarkup(screen, row, index, selection) {
  const editable = !["world","cinematic","reading","controls","wheel","voice"].includes(screen.id)
    && !["party"].includes(screen.family);
  const text = `<span class="label">${esc(row[0])}</span><span class="value">${tokenValue(row[1])}</span>`;
  if (!editable) return `<div class="row">${text}</div>`;
  return `<button class="row" type="button" aria-pressed="${selection === index}" data-pick="${index}">${text}</button>`;
}
function heading(screen, title = screen.title) {
  return `<h3>${esc(title)}</h3>`;
}
function detailMarkup(title, value) {
  if (!title && !value) return "";
  return `<aside class="detail"><b>${esc(title)}</b><span>${tokenValue(value)}</span></aside>`;
}
function itemImage(screen) {
  if (!screen.hero) return "";
  if (screen.hero === "watch")
    return `<div class="subject-image portrait" aria-label="Watcher" role="img" style="background-image:url('${asset("watch")}')"></div>`;
  return `<img class="subject-image item" src="${asset(screen.hero)}" alt="">`;
}
function renderEquipment(screen, selection) {
  function slot([name, value], index) {
    const icon = index === 5 ? `<img src="${asset("lantern")}" alt="Ring lantern">` : "";
    return `<button type="button" data-pick="${index}" aria-label="${esc(name || "Empty reserve")}" aria-pressed="${selection===index}">
        ${icon}${esc(name)}</button>`;
  }
  const slots = screen.rows.map(slot);
  const detail = selection === 5 ? ["Ring lantern","Known · Hand · compatible"] : [screen.rows[selection][0] || "Reserve","No item equipped"];
  const drawer = state.equipmentOpen ? `<aside class="drawer"><p>Compatible items</p>${selection === 5 ?
    '<div class="row"><span>Ring lantern</span><span class="value">Equipped</span></div>' : '<p>No compatible items owned.</p>'}</aside>` : "";
  return `<div class="primary">${heading(screen)}</div>${drawer}<div class="equipment-grid">
    <div class="slots">${slots.slice(0,4).join("")}</div>
    <div class="portrait" role="img" aria-label="Watcher" style="background-image:url('${asset("watch")}')"></div>
    <div class="slots">${slots.slice(4).join("")}</div>
    </div>${detailMarkup(...detail)}`;
}
function renderAtlas(screen, selection) {
  const map = selection === 0 ? "mapFarm" : "mapIntake";
  const ping = state.ping ? `<span class="map-ping" style="left:${state.ping.x}%;top:${state.ping.y}%">◇</span>` : "";
  const player = selection === 0 ? [24,55] : [40,29];
  const landmarks = selection === 0 ? '<span class="map-mark" style="top:25%">Lift</span><span class="map-mark" style="top:72%">Portal</span>' : "";
  return `<div class="map-body"><img class="${selection === 0 ? 'farm-reveal' : 'intake-reveal'}" src="${asset(map)}" alt="Conveyor level plan">
      <button type="button" class="map-hit" aria-label="Place preview ping"></button>
      <span class="map-you" style="left:${player[0]}%;top:${player[1]}%"><span>▲</span> You</span>${ping}
      ${landmarks}<span class="map-north">N ↑</span></div>
    <div class="primary">${heading(screen)}<div class="rows">${screen.rows.map((row,i)=>rowMarkup(screen,row,i,selection)).join("")}</div></div>
    ${detailMarkup(selection === 0 ? "Frank’s farm" : "Intake","▲ You  ·  ◇ Ping")}`;
}
function renderHud(screen, selection) {
  if (screen.id === "quiet") {
    return `<div class="primary quiet-note">${heading(screen)}<p>${esc(screen.rows[selection][0])}</p>
      <div class="inline-hints">${hintMarkup(screen.keys)}</div></div>`;
  }
  if (selection === 3) return '<span class="hud-reticle" aria-label="Crosshair">+</span>';
  const held = selection === 2;
  const name = screen.rows[selection][0];
  const reticle = held ? "+" : `<img src="${asset("hand")}" alt="Pickup">`;
  const hints = held ? [["Take","Put down"]] : screen.keys;
  return `<span class="hud-reticle" aria-label="Aiming point">${reticle}</span>
    <div class="primary">${heading(screen,name)}<div class="inline-hints">${hintMarkup(hints)}</div></div>`;
}
function renderWorld(screen) {
  return `<span class="world-mark">${cap("Jump")} Jump</span>
    <div class="primary"><h3>NECROMANCER</h3><p class="line">${esc(screen.line)}</p></div>`;
}
function renderDefeat(screen, selection) {
  return `<span class="eyemark"></span><div class="primary"><p class="line">${esc(screen.rows[selection][0])}</p></div>`;
}
function renderDefault(screen, selection) {
  let selected = screen.rows[selection] || screen.rows[0];
  const line = screen.line ? `<p class="line">${esc(screen.line)}</p>` : "";
  const note = screen.note ? `<p class="status">${esc(screen.note)}</p>` : "";
  const field = screen.field ? `<label class="field">${esc(screen.field[0])}
    <input type="text" autocomplete="off" aria-label="${esc(screen.field[0])}" value="${esc(state.values[screen.id] || "")}" placeholder="${esc(screen.field[1])}"></label>` : "";
  const list = screen.rows.map((row,i) => rowMarkup(screen,row,i,selection)).join("");
  const dial = screen.family === "wheel" ? '<div class="dial" role="img" aria-label="Weighted votes of 2, 1 and 1"><span>1</span><span>2</span><span>3</span></div>' : "";
  let detail = selected[1] ? detailMarkup(selected[0], selected[1]) : "";
  if (screen.id === "vote") detail = detailMarkup("YOUR VOTE","Not sent");
  return `<div class="primary">${heading(screen)}${line}${field}<div class="rows">${list}</div>${note}</div>
    ${itemImage(screen)}${dial}${detail}`;
}
const renderByFamily = { equipment:renderEquipment, atlas:renderAtlas, hud:renderHud, world:renderWorld, cinematic:renderDefeat };

function preview(screen, layout) {
  let selection = current(screen);
  const content = (renderByFamily[screen.family] || renderDefault)(screen,selection);
  const footer = screen.family === "hud" || !screen.keys.length ? "" : `<footer class="footer">${hintMarkup(screen.keys)}</footer>`;
  const scores = window.evaluations?.[screen.id]?.[layout.id];
  return `<figure class="candidate" data-candidate="${layout.id}">
    <figcaption><a href="?preview=${screen.id}&amp;variant=${layout.id}"><b>${layout.id} · ${esc(layout.title)}</b></a> · ${esc(layout.idea)}</figcaption>
    <div class="stage ${screen.family} ${layout.css}${screen.id==="equipment" && state.equipmentOpen?" equipment-open":""}" lang="en" data-screen="${screen.id}" style="--cloth:url('${asset("cloth")}')">
      <div class="scene" style="background-image:url('${asset(screen.bg)}')"></div><div class="shade"></div>
      ${content}${footer}
    </div>${scores ? `<p class="scoreline">Визуал ${scores[0]} / 10 · Функция ${scores[1]} / 10 · Геймдизайн ${scores[2]} / 10</p>` : ""}
    </figure>`;
}

function selectLayout(id, selection) {
  return `<label>${id === "left" ? "Слева" : "Справа"}<select id="${id}">
    ${layouts.map(layout => `<option value="${layout.id}" ${selection===layout.id?"selected":""}>${layout.id} · ${esc(layout.title)}</option>`).join("")}</select></label>`;
}
function render() {
  const screen = screenById();
  if (state.full) {
    const layout = layouts.find(option => option.id === state.fullVariant) || layouts[0];
    app.innerHTML = `<article class="sheet full-preview"><h1>${esc(screen.name)}</h1>
      <p class="small"><a href="?sheet=${screen.id}">Все пять</a> · <a href="?screen=${screen.id}">Сравнить пару</a></p>
      ${preview(screen,layout)}</article>`;
    return;
  }
  if (state.sheet) {
    document.body.className = "sheet-mode";
    app.innerHTML = `<article class="sheet"><h1>${esc(screen.name)}</h1>
      <p class="small">${esc(screen.ask)} · один снимок состояния · пять макетов</p>
      <div class="sheet-grid">${layouts.map(layout => preview(screen, layout)).join("")}</div></article>`;
    return;
  }
  const groups = [...new Set(screens.map(x => x.group))];
  const navigation = groups.map(group => `<h2>${esc(group)}</h2>${screens.filter(x=>x.group===group).map(x=>
    `<button type="button" data-screen-id="${x.id}" ${x.id===screen.id?'aria-current="page"':''}>${esc(x.name)}</button>`).join("")}`).join("");
  const stateSelect = ["hud","quiet","defeat"].includes(screen.id)
    ? `<label>Состояние<select id="fixture">${screen.rows.map((row,i)=>
      `<option value="${i}" ${i===current(screen)?"selected":""}>${esc(row[0])}</option>`).join("")}</select></label>` : "";
  const contenders = [state.left,state.right].map(id=>layouts.find(layout=>layout.id===id));
  app.innerHTML = `<header class="review-top"><div><h1>DarkFantasy · разбор UI</h1>
    <p>${screens.length} экранов · ${screens.length * layouts.length} вариантов · режим сравнения</p></div>
    <a href="results.html">Оценки и проверка</a></header>
    <section class="workspace"><nav class="screen-list" aria-label="Экраны">${navigation}</nav>
    <section class="compare"><header class="description"><h2>${esc(screen.name)}</h2>
      <p class="small">${esc(screen.ask)}</p></header>
      <div class="review-controls">${selectLayout("left",state.left)}${selectLayout("right",state.right)}
      ${stateSelect}<label>Ввод<select id="bindings"><option value="default" ${!state.alt?"selected":""}>Из проекта</option>
      <option value="alternate" ${state.alt?"selected":""}>Подстановка для проверки</option></select></label>
      <a href="?sheet=${esc(screen.id)}" class="small">Все пять</a></div>
      <div class="pair">${contenders.map(layout=>preview(screen,layout)).join("")}</div>
      <div class="assessment"><p>${esc(screen.detail)}</p><p aria-live="polite" id="simulation">${esc(state.experiment)}</p>
      <p>Данные контрольного состояния общие для обоих кадров. Кнопки и клавиши меняют состояние макета.</p></div>
    </section></section>`;
}
function setState(screen, index) {
  if (!Number.isInteger(index) || index < 0 || index >= screen.rows.length) return;
  const previous = document.activeElement?.closest(".candidate")?.dataset.candidate;
  state.selected[screen.id] = index;
  state.ping = null;
  state.experiment = "Выбрано: " + (screen.rows[index][0] || "пустой резерв");
  render();
  if (previous) document.querySelector(`[data-candidate="${previous}"] [data-pick="${index}"]`)?.focus();
}
function pressedKey(event) {
  const lookup = {Escape:"Esc",ArrowUp:"↑",ArrowDown:"↓",ArrowLeft:"←",ArrowRight:"→"," ":"Space"};
  return lookup[event.key] || (event.key.length===1 ? event.key.toUpperCase() : event.key);
}

app.addEventListener("click", event => {
  if (state.sheet) return;
  const nav = event.target.closest("[data-screen-id]");
  if (nav) {
    state.id = nav.dataset.screenId; state.ping = null; state.experiment = "";
    history.replaceState(null,"","?screen="+state.id); render(); return;
  }
  const row = event.target.closest("[data-pick]");
  if (row) { setState(screenById(), Number(row.dataset.pick)); return; }
  const map = event.target.closest(".map-hit");
  if (map) {
    const bounds = map.getBoundingClientRect();
    state.ping = {x:(event.clientX-bounds.x)/bounds.width*100,y:(event.clientY-bounds.y)/bounds.height*100};
    state.experiment = "Пинг записан в контрольном состоянии. Видимость карты прежняя.";
    render();
  }
});
app.addEventListener("change", event => {
  if (["left","right"].includes(event.target.id)) { state[event.target.id]=event.target.value; render(); }
  if (event.target.id==="bindings") { state.alt = event.target.value==="alternate"; render(); }
  if (event.target.id==="fixture") setState(screenById(),Number(event.target.value));
});
app.addEventListener("input", event => {
  if (!event.target.matches(".field input")) return;
  const screen = screenById();
  state.values[screen.id] = event.target.value;
  for (const input of document.querySelectorAll(".field input"))
    if (input !== event.target) input.value = event.target.value;
});
document.addEventListener("keydown", event => {
  if (state.sheet || ["SELECT","INPUT"].includes(event.target.tagName)) return;
  const screen = screenById();
  const pressed = pressedKey(event);
  if (pressed === key("MenuPrevious") || pressed === key("MenuNext")) {
    const delta = pressed === key("MenuPrevious") ? -1 : 1;
    setState(screen,(current(screen)+screen.rows.length+delta)%screen.rows.length);
    event.preventDefault();
    return;
  }
  const matching = screen.keys.find(([action]) => key(action)===pressed);
  if (!matching) return;
  event.preventDefault();
  if (screen.id === "equipment" && matching[0] === "MenuConfirm") state.equipmentOpen = !state.equipmentOpen;
  state.experiment = `Распознано ${pressed} · ${matching[1]} в макете.`;
  render();
});

render();
loadBindings().then(render).finally(() => { document.documentElement.dataset.ready = "true"; });
