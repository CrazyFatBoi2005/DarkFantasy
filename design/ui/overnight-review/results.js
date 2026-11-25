"use strict";

const records = window.reviewNotes || {};
const components = ["visual","function","game-design"];
const roles = ["Визуал","Функция","Геймдизайн"];
const letters = layouts.map(layout => layout.id);
const table = document.createElement("table");
const heading = table.createTHead().insertRow();
for (const title of ["Экран", ...letters, "Выбор оценщиков"]) {
  const th = document.createElement("th");
  th.scope = "col"; th.textContent = title; heading.append(th);
}
const data = table.createTBody();
for (const screen of screens) {
  const row = data.insertRow();
  const first = row.insertCell();
  const link = document.createElement("a");
  link.href = "index.html?sheet=" + screen.id; link.textContent = screen.name; first.append(link);
  const scores = window.evaluations?.[screen.id] || {};
  const sum = letter => (scores[letter] || []).reduce((a,b)=>a+b,0);
  const highest = Math.max(...letters.map(sum));
  for (const letter of letters) {
    const cell = row.insertCell();
    cell.textContent = scores[letter]?.join(" / ") || "—";
    if (highest > 0 && highest === sum(letter)) cell.className = "highest";
  }
  row.insertCell().textContent = components.map(role => records[role]?.[screen.id]?.pick || "—").join(" / ");
}
document.querySelector("#grade-table").append(table);
for (const screen of screens) {
  const details=document.createElement("details");
  const title=document.createElement("summary");
  title.textContent=screen.name;
  details.append(title);
  const list=document.createElement("ul");
  components.forEach((role,i) => {
    const item=document.createElement("li");
    item.textContent=roles[i] + " · " + (records[role]?.[screen.id]?.note || "Оценка ожидается");
    list.append(item);
  });
  details.append(list);
  document.querySelector("#comments").append(details);
}
