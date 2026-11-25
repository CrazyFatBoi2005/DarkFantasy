const offers = [
  { name: "Scholar’s Cap", slot: "Head", price: 50, rarity: "common", effects: ["Intelligence +1", "Reading checks +2"] },
  { name: "Jester’s Cap", slot: "Head", price: 50, rarity: "uncommon", effects: ["Charisma +2"] },
  { name: "Left Boot", slot: "Left foot", price: 50, rarity: "common", effects: ["Constitution +1", "Dexterity −1"] },
  { name: "Right Boot", slot: "Right foot", price: 50, rarity: "common", effects: ["Dexterity +1"] },
  { name: "Cursed Belt", slot: "Waist", price: 50, rarity: "rare", effects: ["Intelligence +2", "Reading disadvantage · use the lower roll"] },
  { name: "Scribe’s Belt", slot: "Waist", price: 50, rarity: "uncommon", effects: ["Reading advantage · use the higher roll"] },
  { name: "Charisma Amulet", slot: "Amulet", price: 90, rarity: "exceptional", effects: ["Doubles your vote weight in group dialogue", "Copies do not stack"] },
];

const query = new URLSearchParams(location.search);
const initialFavor = Number(query.get("favor") ?? 80);
let favor = Number.isSafeInteger(initialFavor) && initialFavor >= 0 ? initialFavor : 80;
const owned = new Set();
const requested = Number(query.get("item") ?? 1) - 1;
let selected = offers[requested] ? requested : 0;
let pending = null;

const $ = id => document.getElementById(id);
const row = document.querySelector(".offers");
const dialog = document.querySelector("dialog");
const buy = $("buy");
row.innerHTML = offers.map((offer, index) => `
  <button type="button" class="offer ${offer.rarity}" aria-pressed="false">
    <span class="portrait"><img src="images/offer-${index + 1}.png" alt=""></span>
    <span class="name">${offer.name}</span>
    <span class="price"></span>
  </button>`).join("");
const buttons = [...row.querySelectorAll("button")];

function canBuy(index) {
  return !owned.has(index) && favor >= offers[index].price;
}

function render(receipt = "") {
  const offer = offers[selected];
  const focused = buttons[selected].getBoundingClientRect();
  document.body.style.setProperty("--focus", ((focused.left + focused.width / 2) / innerWidth * 100) + "%");
  $("balance").textContent = favor;
  buttons.forEach((button, index) => {
    button.setAttribute("aria-pressed", String(index === selected));
    button.querySelector(".price").textContent = owned.has(index) ? "Owned" : `◈ ${offers[index].price}`;
    button.classList.toggle("unaffordable", !canBuy(index) && !owned.has(index));
  });
  $("item-name").textContent = offer.name;
  $("item-name").className = offer.rarity;
  $("item-slot").textContent = offer.slot;
  $("effects").replaceChildren(...offer.effects.map(effect => {
    const line = document.createElement("li");
    line.textContent = effect;
    if (effect.includes("−") || effect.includes("disadvantage")) line.className = "tradeoff";
    return line;
  }));
  buy.disabled = !canBuy(selected);
  buy.querySelector("span").textContent = owned.has(selected) ? "Owned" : `Buy · ${offer.price} Favor`;
  $("message").textContent = receipt || (favor < offer.price && !owned.has(selected) ? `${offer.price - favor} more Favor needed` : "");
}

function select(index) {
  selected = index;
  render();
}

function openConfirmation() {
  if (dialog.open || !canBuy(selected)) return;
  pending = selected;
  const offer = offers[pending];
  $("confirm-item").textContent = offer.name;
  $("confirm-item").className = offer.rarity;
  $("confirm-image").src = `images/offer-${pending + 1}.png`;
  $("confirm-cost").textContent = `−${offer.price} Favor`;
  $("confirm-left").textContent = `${favor - offer.price} Favor`;
  dialog.returnValue = "cancel";
  dialog.showModal();
}

buttons.forEach((button, index) => {
  const choose = () => { if (!dialog.open && index !== selected) select(index); };
  button.addEventListener("pointermove", event => {
    if (!event.buttons && (event.pointerType === "mouse" || event.pointerType === "pen")) choose();
  });
  button.addEventListener("focus", choose);
  button.addEventListener("click", choose);
});
buy.addEventListener("click", openConfirmation);

dialog.addEventListener("close", () => {
  if (dialog.returnValue === "buy" && pending !== null && canBuy(pending)) {
    const offer = offers[pending];
    favor -= offer.price;
    owned.add(pending);
    render(`${offer.name} added to your equipment.`);
    buttons[selected].focus();
  }
  pending = null;
});

document.addEventListener("keydown", event => {
  if (dialog.open) {
    if (event.key === "Escape") {
      event.preventDefault();
      dialog.close("cancel");
      return;
    }
    if (event.key === "Enter" && document.activeElement !== dialog.querySelector(".back")) {
      event.preventDefault();
      if (!event.repeat) dialog.close("buy");
    }
    return;
  }
  const direction = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[event.key];
  if (direction) {
    event.preventDefault();
    select((selected + direction + offers.length) % offers.length);
    buttons[selected].focus();
  } else if (event.key === "Enter") {
    event.preventDefault();
    if (!event.repeat) openConfirmation();
  }
});

render();
