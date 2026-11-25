const offers = [
  ["Scholar’s Cap", 50, "common"], ["Jester’s Cap", 50, "uncommon"],
  ["Left Boot", 50, "common"], ["Right Boot", 50, "common"],
  ["Cursed Belt", 50, "rare"], ["Scribe’s Belt", 50, "uncommon"],
  ["Charisma Amulet", 90, "exceptional"],
];
const layouts = [
  ["A", "Suspended gifts"], ["B", "Cabinet"], ["C", "Procession"],
  ["D", "Specimens"], ["E", "Altar"],
];
const requested = new URLSearchParams(location.search).get("v")?.toUpperCase();
const shown = layouts.filter(([id]) => !requested || requested === id);
const navigation = document.querySelector("nav");
navigation.innerHTML = '<a href="./index.html">All layouts</a>' + layouts.map(([id, name]) =>
  `<a href="?v=${id}" ${id === requested ? 'aria-current="page"' : ''}>${id} <span>${name}</span></a>`).join("");

document.querySelector("main").innerHTML = (shown.length ? shown : layouts).map(([id, name]) => `
  <article>
    <a class="caption" href="?v=${id}">${id} · ${name}</a>
    <section class="shop ${id.toLowerCase()}" aria-label="${name}">
      <h1>GIFT FROM NECROMANCER</h1>
      <div class="offers" role="group" aria-label="Offers">
        ${offers.map(([item, price, rarity], index) => `
          <button type="button" class="offer ${rarity}" aria-pressed="${index === 0}">
            <span class="portrait"><img src="images/offer-${index + 1}.png" alt=""></span>
            <span class="name">${item}</span>
            <span class="price">${price} <span aria-hidden="true">◈</span></span>
          </button>`).join("")}
      </div>
    </section>
  </article>`).join("");

document.querySelectorAll(".offers").forEach(row => {
  const select = button => {
    row.querySelector('[aria-pressed="true"]').setAttribute("aria-pressed", "false");
    button.setAttribute("aria-pressed", "true");
  };
  row.addEventListener("click", event => {
    const button = event.target.closest("button");
    if (button) select(button);
  });
  row.addEventListener("keydown", event => {
    const step = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (!step) return;
    const buttons = [...row.querySelectorAll("button")];
    const button = buttons[(buttons.indexOf(event.target) + step + buttons.length) % buttons.length];
    event.preventDefault();
    button.focus();
    select(button);
  });
});
