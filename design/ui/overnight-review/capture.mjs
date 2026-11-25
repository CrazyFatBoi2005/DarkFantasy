import { spawn } from "node:child_process";
import { mkdir, mkdtemp, readFile, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import vm from "node:vm";
import "./embed-font.mjs";

const root = new URL("../../../", import.meta.url);
const source = new URL("index.html", import.meta.url);
const output = new URL("output/ui-overnight/", root);
await mkdir(output, {recursive:true});
const catalog = vm.runInNewContext((await readFile(new URL("screens.js",import.meta.url),"utf8")) + "\nscreens;");
const selected = process.argv.slice(2);
const inventory = selected.length ? catalog.filter(screen => selected.includes(screen.id)) : catalog;
const profile = await mkdtemp(join(tmpdir(),"darkfantasy-ui-review-"));
const chromePath = process.env.DARKFANTASY_CHROME || "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
const chrome = spawn(chromePath, ["--headless=new","--disable-gpu","--no-first-run","--no-default-browser-check",
  "--disable-background-networking","--disable-component-update","--remote-debugging-port=0",
  "--user-data-dir="+profile,"about:blank"], {stdio:"ignore"});
const delay = ms => new Promise(resolve => setTimeout(resolve,ms));

function connect(url) {
  const socket = new WebSocket(url);
  const pending = new Map();
  let sequence = 0;
  socket.addEventListener("message", event => {
    const payload = JSON.parse(event.data);
    if (!payload.id || !pending.has(payload.id)) return;
    const [resolve,reject] = pending.get(payload.id);
    pending.delete(payload.id);
    if (payload.error) reject(new Error(payload.error.message)); else resolve(payload.result);
  });
  return new Promise((resolve,reject) => {
    socket.addEventListener("error",reject,{once:true});
    socket.addEventListener("open",() => resolve({
      call(method,params={}) {
        const id=++sequence;
        return new Promise((ok,fail) => {
          pending.set(id,[ok,fail]); socket.send(JSON.stringify({id,method,params}));
          setTimeout(() => { if (pending.delete(id)) fail(new Error(method + " timed out")); },15000).unref();
        });
      },
      close:() => socket.close()
    }),{once:true});
  });
}
async function targetPort() {
  for (let i=0;i<100;i++) {
    try { return (await readFile(join(profile,"DevToolsActivePort"),"utf8")).split("\n")[0]; }
    catch { await delay(100); }
  }
  throw new Error("Chrome debug port did not start");
}
function evaluate(page, expression) {
  return page.call("Runtime.evaluate",{expression,returnByValue:true,awaitPromise:true}).then(reply => {
    if (reply.exceptionDetails) throw new Error(reply.exceptionDetails.exception?.description || reply.exceptionDetails.text);
    return reply.result.value;
  });
}
async function navigate(page,query) {
  const address=source.href+"?"+query;
  await page.call("Page.navigate",{url:address});
  for (let i=0;i<100;i++) {
    const ready=await evaluate(page,`location.href === ${JSON.stringify(address)} && document.documentElement.dataset.ready === "true"`);
    if (ready) {
      const departure = await evaluate(page,`document.fonts.load('22px Departure', 'Dark Fantasy').then(
        fonts => fonts.some(face => face.family === 'Departure' && face.status === 'loaded')
      )`);
      if (!departure) throw new Error("Departure Mono failed to load for " + query);
      await evaluate(page,"document.fonts.ready.then(() => true)");
      await evaluate(page,"Promise.all([...document.images].map(image => image.decode().catch(() => false))).then(() => true)");
      await delay(100);
      return;
    }
    await delay(70);
  }
  throw new Error("Gallery did not render: " + query);
}

try {
  const port=await targetPort();
  const tabs=await (await fetch("http://127.0.0.1:"+port+"/json/list")).json();
  const page=await connect(tabs.find(tab=>tab.type==="page").webSocketDebuggerUrl);
  await page.call("Page.enable");
  await page.call("DOM.enable");
  await page.call("CSS.enable");
  await page.call("Emulation.setDeviceMetricsOverride",{width:1460,height:1370,deviceScaleFactor:1,mobile:false});
  const result=[];
  for (const screen of inventory) {
    await navigate(page,"sheet="+screen.id);
    const {root:documentNode}=await page.call("DOM.getDocument");
    const {nodeId}=await page.call("DOM.querySelector",{nodeId:documentNode.nodeId,selector:".stage .primary h3, .stage .primary .line"});
    const {fonts}=await page.call("CSS.getPlatformFontsForNode",{nodeId});
    if (!fonts.some(font => font.isCustomFont && /Departure/i.test(font.familyName+" "+font.postScriptName)))
      throw new Error("Preview title did not render in Departure Mono: " + screen.id);
    const report=await evaluate(page,`(() => {
      const stages=[...document.querySelectorAll(".stage")];
      const broken=[...document.images].filter(image=>!image.naturalWidth).map(image=>image.getAttribute("src"));
      const cropped=[];
      for (const stage of stages) {
        const box=stage.getBoundingClientRect();
        for (const el of stage.querySelectorAll(".row,.footer,.primary,.subject-image,.slots,.detail,.line")) {
          if (!el.getClientRects().length) continue;
          const item=el.getBoundingClientRect();
          if (item.top<box.top-1 || item.bottom>box.bottom+1 || item.left<box.left-1 || item.right>box.right+1)
            cropped.push(stage.parentElement.dataset.candidate + ":" + el.className);
        }
      }
      return {number:stages.length,broken,cropped};
    })()`);
    if (report.number!==5 || report.broken.length) throw new Error(screen.id+": "+JSON.stringify(report));
    result.push([screen.id,{...report,font:fonts.filter(font=>font.isCustomFont).map(font=>font.familyName)}]);
    const {data}=await page.call("Page.captureScreenshot",{format:"png",fromSurface:true,captureBeyondViewport:true});
    await writeFile(new URL(screen.id+".png",output),Buffer.from(data,"base64"));
    console.log(screen.id,report.cropped.length ? report.cropped.join(", ") : "5 captures");
  }

  await navigate(page,"screen=atlas");
  const interactions=await evaluate(page,`(() => {
    const raw=() => [...document.querySelectorAll(".stage")];
    const initial = raw().length===2 && raw().every(stage=>stage.textContent.includes("Farm"));
    const pick=raw()[0].querySelector('[data-pick="1"]'); pick.click();
    const sharedFloor = raw().every(stage=>stage.querySelector(".map-body img").src.includes("intake"));
    const hit=raw()[0].querySelector(".map-hit"), rect=hit.getBoundingClientRect();
    hit.dispatchEvent(new MouseEvent("click",{bubbles:true,clientX:rect.x+rect.width*.40,clientY:rect.y+rect.height*.48}));
    const sharedPing=raw().every(stage=>stage.querySelector(".map-ping"));
    const selector=document.querySelector("#bindings"); selector.value="alternate";
    selector.dispatchEvent(new Event("change",{bubbles:true}));
    const keys=raw().every(stage=>stage.querySelector('kbd[data-action="Map"]').textContent==="K");
    document.dispatchEvent(new KeyboardEvent("keydown",{key:"k",bubbles:true}));
    const keyRecognized=document.querySelector("#simulation").textContent.includes("Распознано K");
    document.querySelector('[data-screen-id="equipment"]').click();
    const slots=raw().every(stage=>stage.querySelectorAll(".slots button").length===7);
    raw()[0].querySelector('[data-pick="5"]').focus();
    document.activeElement.dispatchEvent(new KeyboardEvent("keydown",{key:"ArrowUp",bubbles:true}));
    const focusRetained=document.activeElement.dataset.pick==="4";
    document.querySelector('[data-screen-id="launch"]').click();
    const entry=raw()[0].querySelector(".field input");
    entry.value="preview-code";
    entry.dispatchEvent(new Event("input",{bubbles:true}));
    raw()[0].querySelector('[data-pick="1"]').click();
    const typedData=raw().every(stage=>stage.querySelector(".field input").value==="preview-code");
    document.querySelector('[data-screen-id="defeat"]').click();
    const noRetry=raw().every(stage=>!stage.querySelector("button"));
    return {initial,sharedFloor,sharedPing,keys,keyRecognized,slots,focusRetained,typedData,noRetry};
  })()`);
  if (Object.values(interactions).includes(false)) throw new Error(JSON.stringify(interactions));
  await navigate(page,"preview=atlas&variant=C");
  const fullPreview = await evaluate(page,"document.querySelectorAll('.stage').length===1 && document.querySelector('.stage').classList.contains('split')");
  if (!fullPreview) throw new Error("Full-size preview did not show the requested candidate");
  await page.call("Page.navigate",{url:new URL("results.html",import.meta.url).href});
  for (let attempt=0;attempt<50;attempt++) {
    const table=await evaluate(page,"document.querySelectorAll('#grade-table tbody tr').length");
    if (table===catalog.length) break;
    if (attempt===49) throw new Error("Review table did not contain all screens");
    await delay(70);
  }
  interactions.fullPreview = fullPreview;
  interactions.resultsTable = true;
  await writeFile(new URL("browser-checks.json",output),JSON.stringify({screens:result,interactions},null,2));
  page.close();
} finally { chrome.kill("SIGTERM"); }
