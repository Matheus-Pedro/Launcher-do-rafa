// Painel do Launcher do Rafa: lê /api/resumo (com o cookie do login) e monta as abas. Os textos que vêm dos
// launchers (mensagens de erro, nomes de placa) entram sempre como texto (textContent), nunca como HTML.
"use strict";

const PORTS = [
  { key: "all", name: "Todos" },
  { key: "nvidia", name: "Victory NVIDIA", color: "var(--p-nvidia)" },
  { key: "amd", name: "RAZDA4A XEN", color: "var(--p-amd)" },
  { key: "sixmoon", name: "sixmoon", color: "var(--p-sixmoon)" },
  { key: "donnie", name: "Donnie", color: "var(--p-donnie)" },
  { key: "donnieamd", name: "Donnie AMD", color: "var(--p-donnieamd)" },
  { key: "darner", name: "Darner", color: "var(--p-darner)" },
  { key: "coolfox", name: "cool_fox", color: "var(--p-coolfox)" },
  { key: "foxhound", name: "foxhound", color: "var(--p-foxhound)" },
  { key: "vamd", name: "VIctory AMD", color: "var(--p-vamd)" },
  { key: "mandy", name: "mandy", color: "var(--p-mandy)" },
  { key: "jaxenv", name: "jaxe NVIDIA", color: "var(--p-jaxenv)" },
  { key: "scarlett", name: "ScarlettPort", color: "var(--p-scarlett)" },
  { key: "revictory", name: "ReVIctory", color: "var(--p-revictory)" },
  { key: "oldwolf", name: "Old Wolf", color: "var(--p-oldwolf)" },
  { key: "belobug", name: "Belobug", color: "var(--p-belobug)" },
  { key: "larp", name: "larp", color: "var(--p-larp)" },
  { key: "larpamd", name: "larp AMD", color: "var(--p-larpamd)" },
  { key: "sandbar", name: "SandBar", color: "var(--p-sandbar)" },
  { key: "minivi", name: "MiniVI", color: "var(--p-minivi)" },
  { key: "turing", name: "Turing", color: "var(--p-turing)" },
  { key: "leila", name: "Leila", color: "var(--p-leila)" },
  { key: "whipamd", name: "Whiplash AMD", color: "var(--p-whipamd)" },
  { key: "whipnv", name: "Whiplash NVIDIA", color: "var(--p-whipnv)" },
  { key: "xmem", name: "VIctory xmem", color: "var(--p-xmem)" },
];
const PORT = Object.fromEntries(PORTS.map(p => [p.key, p]));
const KNOWN = {
  sem_memoria: "falta de memória", larp_sombra: "larp: sombra enche a memória (driver NVIDIA)", larp_rdna2: "larp AMD na RX 6000 (RDNA 2)", sem_mesh_shaders: "placa sem mesh shaders", driver_caiu: "placa parou (device removed)", comando_invalido: "comando inválido do port (command list)",
  arquivo_faltando: "arquivo faltando", antivirus: "antivírus", fechou_cedo: "fechou cedo, sem erro",
  arquivos_jogo: "arquivos do jogo com defeito", sem_d3d12: "placa sem Direct3D 12", port_incompleto: "port incompleto (DLL do FSR)", port_placa: "o port não roda nessa placa",
  smart_app_control: "Controle Inteligente de Aplicativos", codigo_fonte: "arquivo .victory-root na pasta",
};

const store = {
  get(k, d) { try { return localStorage.getItem("painel." + k) ?? d; } catch { return d; } },
  set(k, v) { try { localStorage.setItem("painel." + k, v); } catch { /* sem armazenamento: só não lembra */ } },
};
// as seções do menu: o título da página e o grupo; quais filtros valem em cada uma (os outros somem, para não enganar)
const TABS = {
  mapa: { title: "Mapa ao vivo", group: "AO VIVO", port: true },
  geral: { title: "Visão geral", group: "DESEMPENHO", port: true },
  compat: { title: "Compatibilidade", group: "DESEMPENHO", port: true, search: true },
  configs: { title: "Configurações", group: "DESEMPENHO", port: true, search: true },
  versoes: { title: "Versões", group: "DESEMPENHO", port: true },
  reports: { title: "Reports", group: "PROBLEMAS", port: true },
  erros: { title: "Erros", group: "PROBLEMAS", port: true },
  modmenu: { title: "Mod menu", group: "MOD MENU", port: true },
  mural: { title: "Mural da caixinha", group: "COMUNIDADE" },
  videos: { title: "Vídeos dos ports", group: "COMUNIDADE" },
  extras: { title: "Extras", group: "FERRAMENTAS" },
  whiplash: { title: "Whiplash", group: "FERRAMENTAS" },
};
const tabFrom = h => { const t = String(h || "").replace(/^#/, ""); return TABS[t] ? t : null; };
const state = {
  days: Number(store.get("days", "7")),
  port: PORTS.some(p => p.key === store.get("port", "all")) ? store.get("port", "all") : "all",
  q: "",
  // a aba vem do endereço (#compat); sem ela, a última que estava aberta neste navegador
  tab: tabFrom(location.hash) || tabFrom(store.get("tab", "")) || "geral",
  data: null,
  sort: {},
  showKnown: store.get("showKnown", "1") === "1",
  mmLatest: store.get("mmLatest", "1") === "1",
  open: new Set(),
};

// ------------------------------------------------------------------ pequenas ajudas

function el(tag, props, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) {
    if (v == null || v === false) continue;
    if (k === "text") e.textContent = v;
    else if (k === "class") e.className = v;
    else if (k === "style") e.setAttribute("style", v);
    else if (k.startsWith("on")) e.addEventListener(k.slice(2), v);
    else e.setAttribute(k, v === true ? "" : v);
  }
  for (const c of kids.flat()) if (c != null && c !== false) e.append(c instanceof Node ? c : document.createTextNode(String(c)));
  return e;
}
const fmt = n => n == null ? "–" : Number(n).toLocaleString("pt-BR");
const pct = (a, b) => b ? Math.round(100 * a / b) : 0;
const norm = s => String(s || "").toLowerCase().replace(/nvidia|geforce|amd|radeon|\(tm\)|graphics/g, " ").replace(/\s+/g, " ").trim();
const inPort = r => state.port === "all" || r.port === state.port;
const matchGpu = r => !state.q || norm(r.gpu).includes(norm(state.q));
function ago(ts) {
  const s = Date.now() / 1000 - ts;
  if (s < 90) return "agora";
  if (s < 3600) return `há ${Math.round(s / 60)} min`;
  if (s < 86400) return `há ${Math.round(s / 3600)} h`;
  return `há ${Math.round(s / 86400)} d`;
}
function portCell(key) {
  const p = PORT[key] || { name: key, color: "#888" };
  return el("span", { class: "port" }, el("span", { class: "portdot", style: `background:${p.color}` }), p.name);
}
function rateClass(okRate) { return okRate >= 75 ? "rate-good" : okRate >= 50 ? "rate-warn" : "rate-bad"; }

// tooltip único (o mesmo para barras do gráfico e barras de status)
const tip = document.getElementById("tip");
function showTip(ev, nodes) {
  tip.replaceChildren(...nodes);
  tip.style.display = "block";
  const x = Math.min(ev.clientX + 14, innerWidth - tip.offsetWidth - 8), y = Math.min(ev.clientY + 14, innerHeight - tip.offsetHeight - 8);
  tip.style.left = x + "px"; tip.style.top = y + "px";
}
const hideTip = () => { tip.style.display = "none"; };

// barra 100% empilhada: jogou (3 min ou mais) / fechou cedo sem erro (cinza: não é falha) / caiu ou não abriu
function statusBar(ok, short, failed, label) {
  const total = ok + short + failed;
  const worked = ok + short; // abriu e rodou sem erro (fechar cedo é a pessoa fechando, não o jogo caindo)
  const bar = el("div", { class: "statusbar", role: "img", "aria-label": `${label}: ${pct(worked, total)}% funcionou (${pct(short, total)}% fechou cedo, sem erro), ${pct(failed, total)}% caiu ou não abriu` });
  for (const [n, color] of [[ok, "var(--good)"], [short, "var(--neutral)"], [failed, "var(--bad)"]])
    if (n > 0) bar.append(el("span", { style: `width:${100 * n / total}%;background:${color}` }));
  const tipNodes = () => [el("div", {}, el("b", { text: `${pct(worked, total)}%` }), " funcionou"),
    el("div", { class: "muted" }, `✓ ${fmt(ok)} jogou · ◦ ${fmt(short)} fechou cedo, sem erro · ✕ ${fmt(failed)} caiu ou não abriu`),
    el("div", { class: "muted small", text: label })];
  bar.addEventListener("pointermove", ev => showTip(ev, tipNodes()));
  bar.addEventListener("pointerleave", hideTip);
  return bar;
}
const statusLegend = () => el("div", { class: "legend" },
  el("span", {}, el("i", { style: "background:var(--good)" }), "✓ jogou (3 min ou mais)"),
  el("span", {}, el("i", { style: "background:var(--neutral)" }), "◦ fechou cedo, sem erro (não é falha)"),
  el("span", {}, el("i", { style: "background:var(--bad)" }), "✕ caiu ou não abriu (falha)"));

// tabela que ordena ao clicar no cabeçalho
function sortTable(id, columns, rows, defaultSort) {
  const s = state.sort[id] || defaultSort;
  const col = columns.find(c => c.key === s.key) || columns[0];
  const sorted = [...rows].sort((a, b) => {
    const va = col.value ? col.value(a) : a[col.key], vb = col.value ? col.value(b) : b[col.key];
    if (va == null && vb == null) return 0;
    if (va == null) return 1;
    if (vb == null) return -1;
    return (typeof va === "string" ? va.localeCompare(vb, "pt-BR") : va - vb) * (s.dir === "asc" ? 1 : -1);
  });
  const head = el("tr", {}, columns.map(c => {
    const active = c.key === s.key;
    return el("th", {
      class: (c.num ? "n " : "") + (c.sortable === false ? "" : "sort"), scope: "col",
      "aria-sort": active ? (s.dir === "asc" ? "ascending" : "descending") : null,
      tabindex: c.sortable === false ? null : 0,
      title: c.sortable === false ? null : "Clique para ordenar",
      onclick: c.sortable === false ? null : () => {
        state.sort[id] = { key: c.key, dir: active && s.dir === "desc" ? "asc" : "desc" };
        render();
      },
      onkeydown: c.sortable === false ? null : ev => { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); ev.currentTarget.click(); } },
    }, c.title, active ? el("span", { class: "arrow", text: s.dir === "asc" ? "▲" : "▼" }) : null);
  }));
  const body = el("tbody", {}, sorted.map(r => el("tr", {}, columns.map(c => el("td", { class: c.num ? "n" : null }, c.cell ? c.cell(r) : fmt(r[c.key]))))));
  return el("div", { class: "tablewrap" }, el("table", { class: "zebra" }, el("thead", {}, head), body));
}

// ------------------------------------------------------------------ dados

async function load() {
  const main = document.getElementById("main");
  main.classList.add("loading"); // mantém o que estava, mais apagado, enquanto recarrega
  document.getElementById("refresh").classList.add("spin");
  try {
    const r = await fetch(`/api/resumo?dias=${state.days}`, { credentials: "same-origin", cache: "no-store" });
    if (r.status === 403) { location.href = "/painel"; return; }
    state.data = await r.json();
    render();
    // os reports abertos, no contador da aba (mesmo sem abrir ela)
    fetch("/api/reportes", { credentials: "same-origin", cache: "no-store" }).then(x => x.json())
      .then(x => { document.getElementById("c-reports").textContent = x.abertos || ""; }).catch(() => {});
  } catch {
    document.getElementById("updated").textContent = "sem conexão com o servidor";
  } finally {
    main.classList.remove("loading");
    document.getElementById("refresh").classList.remove("spin");
  }
}

// online agora, ao vivo (o mesmo canal que os launchers ouvem)
function live() {
  const pill = document.getElementById("live"), text = document.getElementById("liveText");
  let es;
  const connect = () => {
    es = new EventSource("/stream");
    es.onmessage = ev => {
      try {
        const d = JSON.parse(ev.data);
        pill.classList.remove("off");
        text.textContent = `${fmt(d.online)} online · ${fmt(d.playing)} jogando`;
        pill.title = PORTS.slice(1).map(p => `${p.name}: ${fmt(d.ports?.[p.key]?.online ?? 0)} online, ${fmt(d.ports?.[p.key]?.playing ?? 0)} jogando`).join("\n");
      } catch { /* ignora */ }
    };
    es.onerror = () => { pill.classList.add("off"); text.textContent = "sem conexão ao vivo"; };
  };
  connect();
}

// ------------------------------------------------------------------ montar

function render() {
  const d = state.data;
  if (!d) return;
  renderShell();
  document.getElementById("updated").textContent = `atualizado ${ago(d.generated)}`;

  const compat = d.compat.filter(inPort).filter(matchGpu);
  const configs = (d.configs || []).filter(inPort).filter(matchGpu);
  const versions = (d.versions || []).filter(inPort);
  const errors = d.errors.filter(e => state.port === "all" || e.ports[state.port]).filter(e => state.showKnown || !e.known);
  document.getElementById("c-compat").textContent = compat.length;
  document.getElementById("c-configs").textContent = configs.length;
  document.getElementById("c-versoes").textContent = versions.length;
  document.getElementById("c-erros").textContent = errors.length;
  const mm = d.modmenu || { groups: [], faults: [] };
  const mmGroups = mm.groups.filter(inPort), mmFaults = mm.faults.filter(inPort);
  const mmExtra = { stages: (mm.stages || []).filter(inPort), notes: (mm.notes || []).filter(inPort), samePc: (mm.same_pc || []).filter(inPort),
                    pcs: state.port === "all" ? mm.pcs : mm.pcs_port?.[state.port] };
  document.getElementById("c-modmenu").textContent = mmGroups.reduce((a, g) => a + g.sessions, 0) || "";

  const views = { geral: () => viewGeral(d, versions, errors), compat: () => viewCompat(compat), configs: () => viewConfigs(configs),
                  versoes: () => [viewVersions(versions), viewCompare(versions)], erros: () => viewErrors(errors),
                  modmenu: () => viewModMenu(mmGroups, mmFaults, mmExtra), mural: () => [viewReceipts(), viewMural()], videos: () => viewVideos(), extras: () => viewExtras(),
                  reports: () => viewReports(), whiplash: () => viewWhiplash(), mapa: () => viewMapa() };
  document.getElementById("main").replaceChildren(...[].concat((views[state.tab] || views.geral)()));
}

// o que fica em volta das abas: período, port escolhido, item do menu aceso, título da página, filtros que valem aqui
function renderShell() {
  if (!TABS[state.tab]) state.tab = "geral";
  const meta = TABS[state.tab];
  document.querySelectorAll("#period button").forEach(b => b.setAttribute("aria-pressed", String(Number(b.dataset.days) === state.days)));
  document.querySelectorAll("#ports button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.port === state.port)));
  document.querySelectorAll("#nav [data-tab]").forEach(b => {
    if (b.dataset.tab === state.tab) b.setAttribute("aria-current", "page"); else b.removeAttribute("aria-current");
  });
  document.getElementById("pageTitle").textContent = meta.title;
  document.getElementById("pageGroup").textContent = meta.group;
  document.title = `${meta.title} · Painel · Launcher do Rafa`;
  const p = PORT[state.port] || PORTS[0];
  const btn = document.getElementById("portBtn");
  btn.classList.toggle("on", state.port !== "all");
  btn.style.setProperty("--pc", p.color || "");
  btn.replaceChildren(el("span", { class: "sw" + (p.color ? "" : " all"), style: p.color ? `background:${p.color}` : null }),
    el("span", { class: "nm", text: state.port === "all" ? "Todos os ports" : p.name }), el("span", { class: "caret", "aria-hidden": "true", text: "▼" }));
  btn.setAttribute("aria-label", `Port: ${state.port === "all" ? "todos" : p.name} (trocar)`);
  document.getElementById("portPick").hidden = !meta.port;
  document.getElementById("search").hidden = !meta.search;
}

/**
 * Mapa ao vivo: de onde estão as pessoas com o launcher aberto agora (/api/mapa, a cada 10 s enquanto a aba está
 * aberta). O servidor manda só contas: por país, e por cidade quando ela tem 3 PCs ou mais. O mapa-múndi vem de
 * /painel/mundo.json (Natural Earth), em projeção equirretangular: x = (lon + 180) * k, y = (top - lat) * k.
 */
let mundo = null;
function viewMapa() {
  const kpis = el("div", { class: "grid kpis" });
  const mapBox = el("div", { class: "map-wrap" }, el("p", { class: "small muted", text: "Carregando o mapa…" }));
  const status = el("p", { class: "small muted" });
  const list = el("div", {});
  const cities = el("div", {});
  const legend = el("div", { class: "map-legend" },
    el("span", {}, "países:", el("span", { class: "map-scale" }), "mais gente online"),
    el("span", {}, el("i", { style: "background:rgba(255,42,109,.35);border:1px solid var(--pink)" }), "cidade (o tamanho é quantos online)"),
    el("span", {}, el("i", { style: "background:var(--orange)" }), "jogando agora"));
  const page = [kpis,
    el("section", { class: "card" }, el("h2", { text: "AGORA, NO MUNDO" }),
      el("p", { class: "sub", text: "Quem está com o launcher aberto neste momento, pela localização aproximada da internet de cada um. Atualiza sozinho a cada 10 segundos. Cidade só aparece com 3 PCs ou mais; com menos, a pessoa conta só no país." }),
      mapBox, legend, status),
    el("div", { class: "grid two", style: "margin-top:16px" },
      el("section", { class: "card" }, el("h2", { text: "PAÍSES" }), list),
      el("section", { class: "card" }, el("h2", { text: "CIDADES NO MAPA" }), cities))];
  const kpi = (v, l, extra, tone) => el("div", { class: "card kpi t-" + (tone || "plain") }, el("div", { class: "v", text: v }), el("div", { class: "l", text: l }), extra ? el("div", { class: "d muted", text: extra }) : null);
  const flag = cc => /^[A-Z]{2}$/.test(cc) ? String.fromCodePoint(...[...cc].map(c => 0x1F1A5 + c.charCodeAt(0))) : "🌐";
  const svgEl = (tag, attrs) => { const e = document.createElementNS("http://www.w3.org/2000/svg", tag); for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, v); return e; };
  const topPorts = ports => Object.entries(ports || {}).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([k, n]) => `${PORT[k]?.name || k} ${fmt(n)}`).join(" · ");

  function draw(d) {
    const online = d.paises.reduce((a, c) => a + c.online, 0), playing = d.paises.reduce((a, c) => a + c.jogando, 0);
    document.getElementById("c-mapa").textContent = d.paises.length || "";
    const fora = d.paises.filter(c => c.cc !== "BR").reduce((a, c) => a + c.online, 0);
    kpis.replaceChildren(
      kpi(fmt(online), "online no mapa", d.sem_local ? `+ ${fmt(d.sem_local)} sem local conhecido` : null, "brand"),
      kpi(fmt(playing), "jogando agora", null, "brand"),
      kpi(fmt(d.paises.length), "países", online ? `${pct(fora, online)}% fora do Brasil` : null),
      kpi(fmt(d.cidades.length), "cidades no mapa", d.cidades_escondidas ? `+ ${fmt(d.cidades_escondidas)} com menos de ${d.min_cidade} PCs (só no país)` : null));
    if (!d.pronto) status.textContent = d.erro ? `A base de localização ainda não está pronta: ${d.erro}` : "Preparando a base de localização (o servidor baixa uma vez, uns 60 MB)… o mapa enche sozinho quando ela chegar.";
    else status.textContent = `Localização por IP: ${d.fonte} (base de ${d.mes || "?"}). Mapa: Natural Earth. Nenhum IP sai do servidor nem é guardado.`;
    if (!mundo) return;
    const byCc = Object.fromEntries(d.paises.map(c => [c.cc, c]));
    const max = Math.max(1, ...d.paises.map(c => c.online));
    const svg = svgEl("svg", { viewBox: `0 0 ${mundo.w} ${mundo.h}`, role: "img", "aria-label": `Mapa: ${fmt(online)} online em ${d.paises.length} países` });
    for (const p of mundo.paises) {
      const c = byCc[p.cc];
      const path = svgEl("path", { d: p.d, class: "map-land" + (c ? " on" : "") });
      if (c) {
        const t = Math.log(1 + c.online) / Math.log(1 + max); // escala log: o Brasil não apaga os outros
        path.style.fill = `color-mix(in srgb, #ff2a6d ${Math.round(18 + 82 * t)}%, #2a1d40)`;
        path.addEventListener("pointermove", ev => showTip(ev, [el("div", {}, el("span", { class: "flag", text: flag(c.cc) }), el("b", { text: c.nome })),
          el("div", { text: `${fmt(c.online)} online · ${fmt(c.jogando)} jogando` }), el("div", { class: "muted small", text: topPorts(c.ports) })]));
        path.addEventListener("pointerleave", hideTip);
      }
      svg.append(path);
    }
    const maxCity = Math.max(1, ...d.cidades.map(t => t.online));
    for (const t of [...d.cidades].sort((a, b) => b.online - a.online)) { // as grandes por baixo, as pequenas por cima
      const x = (t.lon + 180) * mundo.k, y = (mundo.top - t.lat) * mundo.k;
      const r = 2.2 + 9 * Math.sqrt(t.online / maxCity);
      const g = svgEl("g", {});
      const dot = svgEl("circle", { cx: x, cy: y, r, class: "map-city" });
      g.append(dot);
      if (t.jogando > 0) {
        const rp = Math.max(1.4, r * Math.sqrt(t.jogando / t.online));
        g.append(svgEl("circle", { cx: x, cy: y, r: rp, class: "map-play" }), svgEl("circle", { cx: x, cy: y, r: rp, class: "map-pulse" }));
      }
      dot.addEventListener("pointermove", ev => showTip(ev, [el("div", {}, el("span", { class: "flag", text: flag(t.cc) }), el("b", { text: t.cidade })),
        el("div", { class: "muted small", text: t.estado || "" }), el("div", { text: `${fmt(t.online)} online · ${fmt(t.jogando)} jogando` })]));
      dot.addEventListener("pointerleave", hideTip);
      svg.append(g);
    }
    mapBox.replaceChildren(svg);
    list.replaceChildren(d.paises.length ? el("div", { class: "tablewrap" }, el("table", { class: "zebra" },
      el("thead", {}, el("tr", {}, el("th", { text: "PAÍS" }), el("th", { class: "n", text: "ONLINE" }), el("th", { class: "n", text: "JOGANDO" }), el("th", { text: "PORTS MAIS USADOS" }))),
      el("tbody", {}, d.paises.map(c => el("tr", {}, el("td", {}, el("span", { class: "flag", text: flag(c.cc) }), c.nome || c.cc),
        el("td", { class: "n", text: fmt(c.online) }), el("td", { class: "n", text: fmt(c.jogando) }), el("td", { class: "small muted", text: topPorts(c.ports) }))))))
      : el("p", { class: "small muted", text: "Ninguém online com local conhecido agora." }));
    cities.replaceChildren(d.cidades.length ? el("div", { class: "tablewrap" }, el("table", { class: "zebra" },
      el("thead", {}, el("tr", {}, el("th", { text: "CIDADE" }), el("th", { class: "n", text: "ONLINE" }), el("th", { class: "n", text: "JOGANDO" }))),
      el("tbody", {}, d.cidades.map(t => el("tr", {}, el("td", {}, el("span", { class: "flag", text: flag(t.cc) }), t.cidade, t.estado ? el("span", { class: "muted small", text: ` · ${t.estado}` }) : null),
        el("td", { class: "n", text: fmt(t.online) }), el("td", { class: "n", text: fmt(t.jogando) }))))))
      : el("p", { class: "small muted", text: `Nenhuma cidade com ${d.min_cidade || 3} PCs ou mais agora.` }));
  }

  let last = null;
  const refresh = async () => {
    try {
      if (!mundo) mundo = await fetch("/painel/mundo.json", { credentials: "same-origin" }).then(r => r.json());
      const port = state.port === "all" ? "" : state.port;
      const r = await fetch(`/api/mapa?port=${encodeURIComponent(port)}`, { credentials: "same-origin", cache: "no-store" });
      if (r.status === 403) { location.href = "/painel"; return; }
      last = await r.json();
      draw(last);
    } catch {
      status.textContent = "Não deu para carregar o mapa agora; tento de novo em 10 segundos.";
    }
  };
  refresh();
  const timer = setInterval(() => { if (state.tab !== "mapa" || !document.body.contains(mapBox)) clearInterval(timer); else if (!document.hidden) refresh(); }, 10000);
  return page;
}

/** Whiplash: colar o magnet da build nova e compilar (o GitHub baixa, compila e publica), e o que já saiu. */
function viewWhiplash() {
  const card = el("section", { class: "card" }, el("h2", { text: "WHIPLASH" }),
    el("p", { class: "small muted", text: "O time do Whiplash publica cada build só como código-fonte, num torrent. Cole aqui o magnet da build nova (do Discord deles) e clique em COMPILAR E PUBLICAR: o GitHub baixa pelo torrent conferindo peça por peça, compila o AMD e o NVIDIA e publica as duas releases, com o código-fonte e o .torrent junto (o backup). Os launchers acham a versão nova sozinhos, como nos outros ports. Leva uns 30 a 60 minutos." }));
  const fonte = el("input", { type: "text", placeholder: "magnet:?xt=urn:btih:... (ou um link https de um .zip)" });
  const versao = el("input", { type: "text", placeholder: "ex.: 2026.12.05-b1" });
  const sha = el("input", { type: "text", placeholder: "só com link .zip: o SHA-256" });
  const forcar = el("input", { type: "checkbox" });
  const go = el("button", { type: "button", class: "copybtn", text: "COMPILAR E PUBLICAR" });
  const note = el("p", { class: "small muted" });
  // a versão a partir do nome do torrent ("Whiplash 2026 - 11 - 29 BUILD #1" vira 2026.11.29-b1)
  const suggest = () => {
    const dn = (fonte.value.match(/[?&]dn=([^&]+)/) || [])[1];
    if (!dn || versao.value.trim()) return;
    const t = decodeURIComponent(dn.replace(/\+/g, " "));
    const m = t.match(/(20\d\d)\D{0,3}(\d{1,2})\D{0,3}(\d{1,2}).*?(?:build|b)\s*#?\s*(\d+)/i);
    if (m) versao.value = `${m[1]}.${m[2].padStart(2, "0")}.${m[3].padStart(2, "0")}-b${m[4]}`;
  };
  fonte.addEventListener("input", suggest);
  card.append(el("div", { class: "wl-form" },
    el("div", {}, el("label", { text: "MAGNET (OU LINK .ZIP)" }), fonte),
    el("div", {}, el("label", { text: "VERSÃO" }), versao),
    el("div", {}, el("label", { text: "SHA-256 (SÓ COM LINK .ZIP)" }), sha),
    el("div", { style: "display:flex;align-items:flex-end;gap:8px" }, el("label", { style: "display:flex;gap:6px;align-items:center;margin:0 0 10px" }, forcar, "compilar de novo"))),
    go, note);
  const runs = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  const vers = el("div", {});
  card.append(el("h2", { text: "COMPILAÇÕES", style: "margin-top:16px" }), runs, el("h2", { text: "VERSÕES PUBLICADAS", style: "margin-top:16px" }), vers);
  const color = r => r.status !== "completed" ? "#ffd166" : r.conclusion === "success" ? "#3ddc97" : r.conclusion === "skipped" || r.conclusion === "cancelled" ? "#8a8399" : "#ff5a7a";
  const label = r => r.status !== "completed" ? "rodando" : r.conclusion === "success" ? "ok" : r.conclusion === "cancelled" ? "cancelada" : "falhou";
  const draw = d => {
    if (!d.token) {
      note.textContent = "O servidor está sem o GITHUB_TOKEN (fine-grained, só este repositório, Actions: leitura e escrita). Sem ele, rode pelo GitHub: Actions > Compilar o Whiplash.";
      go.disabled = true;
    }
    if (d.error) note.textContent = d.error;
    const busy = (d.runs || []).some(r => r.status !== "completed");
    document.getElementById("c-whiplash").textContent = busy ? "…" : "";
    runs.replaceChildren(...((d.runs || []).length ? d.runs.map(r => el("div", { class: "wl-run" },
      el("span", { class: "wl-dot", style: `background:${color(r)}` }),
      el("b", { text: r.title || "Whiplash" }),
      el("span", { class: "small muted", text: `${label(r)} · ${r.event === "push" ? "teste" : "painel/GitHub"} · ${ago(Date.parse(r.created) / 1000)}` }),
      el("a", { href: r.url, target: "_blank", rel: "noopener", class: "small", style: "margin-left:auto", text: "ABRIR NO GITHUB" })))
      : [el("p", { class: "small muted", text: "Nenhuma compilação ainda." })]));
    vers.replaceChildren(...((d.versions || []).length ? d.versions.map(v => el("div", { class: "wl-run" },
      el("b", { text: v.version }),
      ...["amd", "nvidia"].map(p => v.ports[p]
        ? el("a", { href: v.ports[p].url, target: "_blank", rel: "noopener", class: "small", text: `${p === "amd" ? "AMD" : "NVIDIA"} · ${v.ports[p].mb} MB${v.ports[p].torrent ? " · .torrent" : ""}` })
        : el("span", { class: "small muted", text: `${p === "amd" ? "AMD" : "NVIDIA"}: falta` })),
      el("span", { class: "small muted", style: "margin-left:auto", text: ago(Date.parse(v.published) / 1000) })))
      : [el("p", { class: "small muted", text: "Nenhuma versão publicada ainda." })]));
  };
  const refresh = () => fetch("/api/whiplash", { credentials: "same-origin", cache: "no-store" }).then(r => r.json()).then(draw)
    .catch(() => runs.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar." })));
  go.addEventListener("click", async () => {
    go.disabled = true; note.textContent = "Mandando para o GitHub…";
    try {
      const r = await fetch("/api/whiplash/compilar", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ fonte: fonte.value.trim(), versao: versao.value.trim(), sha256: sha.value.trim(), forcar: forcar.checked }) });
      const d = await r.json().catch(() => ({}));
      note.textContent = r.ok ? `✓ Compilação da ${d.versao} começou. Acompanhe aqui embaixo (leva uns 30 a 60 minutos).` : (d.erro || "Não deu.");
      if (r.ok) { fonte.value = ""; versao.value = ""; sha.value = ""; forcar.checked = false; setTimeout(refresh, 4000); }
    } finally { go.disabled = false; }
  });
  refresh();
  const timer = setInterval(() => { if (state.tab !== "whiplash") clearInterval(timer); else refresh(); }, 30000);
  return card;
}

/** Reports do launcher (REPORTAR UM PROBLEMA): o texto, os prints, o PC, o contexto e o log; responder e resolver. */
function viewReports() {
  const card = el("section", { class: "card" }, el("h2", { text: "REPORTS" }),
    el("p", { class: "small muted", text: "O que as pessoas mandam pelo botão REPORTAR UM PROBLEMA do launcher, com prints, o PC, as configurações, as últimas partidas e o fim do log. A resposta aparece no launcher da pessoa (MEUS REPORTS). Contra spam: texto mínimo, sem repetir o mesmo report, 2 min entre envios, 3 por dia (1 para quem nunca jogou pelo launcher), no máximo 3 esperando resposta por PC, e BLOQUEAR PC para quem abusar." }));
  const filt = el("div", { style: "display:flex;gap:8px;margin:6px 0 4px" });
  const list = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  card.append(filt, list);
  state.repFilter = state.repFilter || "aberto";
  const call = async (url, opts) => {
    const r = await fetch(url, { credentials: "same-origin", ...opts });
    const d = await r.json().catch(() => ({}));
    if (!r.ok) alert(d.erro || "Não deu.");
    return r.ok;
  };
  const kv = o => Object.entries(o || {}).filter(([, v]) => v != null && v !== "").map(([k, v]) => `${k}: ${typeof v === "object" ? JSON.stringify(v) : v}`).join("\n");
  const draw = d => {
    // o port escolhido no alto do painel (Todos = todos): os reports de outros ports saem da lista
    const reps = (d.reportes || []).filter(r => state.port === "all" || r.port === state.port);
    const open = reps.filter(r => r.status === "aberto").length;
    document.getElementById("c-reports").textContent = d.abertos || "";
    filt.replaceChildren(...[["aberto", `ABERTOS (${open})`], ["resolvido", `RESOLVIDOS (${reps.length - open})`], ["todos", `TODOS (${reps.length})`]].map(([k, label]) => {
      const b = el("button", { type: "button", class: "copybtn", style: state.repFilter === k ? "" : "background:#3a3550", text: label });
      b.addEventListener("click", () => { state.repFilter = k; draw(d); });
      return b;
    }));
    const shown = reps.filter(r => state.repFilter === "todos" || r.status === state.repFilter);
    list.replaceChildren(...(shown.length ? shown.map(r => {
      const pc = r.pc || {};
      const box = el("div", { class: "rep" + (r.lido ? "" : " novo") });
      box.append(el("div", {}, el("b", { text: `#${r.id} · ${r.port_name} ${r.version || ""}` }),
        el("span", { class: "tag " + r.status, text: r.status === "aberto" ? "ABERTO" : "RESOLVIDO" }),
        r.lido ? null : el("span", { class: "tag aberto", text: "NOVO" }),
        r.bloqueado ? el("span", { class: "tag aberto", text: "PC BLOQUEADO" }) : null,
        el("div", { class: "small muted", text: `${ago(r.ts)} · launcher v${r.launcher || "?"} · PC ${r.pc_id}` + (r.do_pc_7d > 1 ? ` (${r.do_pc_7d} reports em 7 dias)` : "") + (r.contato ? ` · contato: ${r.contato}` : "") })));
      box.append(el("div", { class: "texto", text: r.texto }));
      box.append(el("div", { class: "small", text: [pc.gpu, pc.cpu, pc.ram ? `${pc.ram} GB RAM` : "", pc.vram ? `${pc.vram} GB de vídeo` : "", pc.os, pc.gpu_full ? `driver: ${pc.gpu_full}` : ""].filter(Boolean).join(" · ") }));
      if (r.prints.length) box.append(el("div", { class: "prints" }, r.prints.map(n => {
        const src = `/api/reportes/print?id=${r.id}&n=${n}`;
        return el("a", { href: src, target: "_blank", rel: "noopener" }, el("img", { src, alt: `print ${n + 1}`, loading: "lazy" }));
      })));
      const ctx = r.contexto || {};
      const det = el("details", {}, el("summary", { text: "Contexto (configurações, partidas, mod menu)" }), el("pre", { text: kv(ctx) || "(nada)" }));
      box.append(det);
      if (r.log) box.append(el("a", { href: `/api/reportes/log?id=${r.id}`, target: "_blank", rel: "noopener", class: "small", text: "VER O LOG" }));
      if (r.resposta) box.append(el("div", { class: "resp", text: `Sua resposta (${ago(r.resposta_ts)}): ${r.resposta}` }));
      const ta = el("textarea", { placeholder: r.resposta ? "Mudar a resposta…" : "Responder (aparece no launcher da pessoa)…" });
      const btns = el("div", { style: "display:flex;gap:8px;flex-wrap:wrap;margin-top:6px" });
      const mk = (label, fn, alt) => { const b = el("button", { type: "button", class: "copybtn", style: alt ? "background:#3a3550" : "", text: label }); b.addEventListener("click", fn); return b; };
      const answer = async resolver => {
        if (!ta.value.trim() && !resolver) return;
        if (await call("/api/reportes/responder", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ id: r.id, texto: ta.value.trim() || r.resposta, resolver }) })) refresh();
      };
      // .filter(Boolean): o MARCAR LIDO de um report já lido é null, e o append escrevia "null" na tela
      btns.append(...[mk("RESPONDER", () => answer(false)), mk("RESPONDER E RESOLVER", () => answer(true)),
        mk(r.status === "aberto" ? "MARCAR RESOLVIDO" : "REABRIR", async () => { if (await call(`/api/reportes/status?id=${r.id}&status=${r.status === "aberto" ? "resolvido" : "aberto"}`)) refresh(); }, true),
        r.lido ? null : mk("MARCAR LIDO", async () => { if (await call(`/api/reportes/lido?id=${r.id}`)) refresh(); }, true),
        mk(r.bloqueado ? "DESBLOQUEAR PC" : "BLOQUEAR PC", async () => {
          if (r.bloqueado) { if (await call(`/api/reportes/bloquear?id=${r.id}&on=0`)) refresh(); return; }
          if (confirm(`Bloquear o PC ${r.pc_id}? Os próximos reports dele são recusados, e os abertos sem resposta dele somem.`)
              && await call(`/api/reportes/bloquear?id=${r.id}&on=1`)) refresh();
        }, true),
        mk("APAGAR", async () => { if (confirm(`Apagar o report #${r.id} (com os prints e o log)?`) && await call(`/api/reportes/apagar?id=${r.id}`)) refresh(); }, true)].filter(Boolean));
      box.append(ta, btns);
      return box;
    }) : [el("p", { class: "small muted", text: (state.repFilter === "aberto" ? "Nenhum report aberto" : "Nada aqui") +
      (state.port === "all" ? "" : ` no ${PORTS.find(p => p.key === state.port)?.name || state.port}`) + (state.repFilter === "aberto" ? ". 🎉" : ".") })]));
    if ((d.bloqueados || []).length) list.append(el("details", { style: "margin-top:14px" },
      el("summary", { class: "small", text: `PCs bloqueados (${d.bloqueados.length})` }),
      ...d.bloqueados.map(b => {
        const free = el("button", { type: "button", class: "copybtn", style: "background:#3a3550;margin-left:8px", text: "LIBERAR" });
        free.addEventListener("click", async () => { if (await call(`/api/reportes/liberar?pc=${b.pc_id}`)) refresh(); });
        return el("div", { class: "small", style: "margin:6px 0" }, `PC ${b.pc_id} · bloqueado ${ago(b.ts)}`, free);
      })));
  };
  const refresh = () => fetch("/api/reportes", { credentials: "same-origin", cache: "no-store" }).then(r => r.json()).then(draw)
    .catch(() => list.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar os reports." })));
  refresh();
  return card;
}

const brl = n => n == null ? "–" : "R$ " + Number(n).toLocaleString("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const ORIGEM = { caixinha: "Caixinha", video: "Vídeo", paypal: "PayPal" };
const VIDEO_STATUS = { pendente: "esperando aprovação", aprovado: "aprovado", recusado: "recusado", substituido: "trocado", removido: "tirado do ar" };

/**
 * Recebimentos: cada Pix pago (caixinha de Natal e vídeos dos ports), com o valor doado, o que chegou na conta depois
 * da taxa do Mercado Pago e a hora da aprovação (/api/doacoes). Nada de quem pagou.
 */
function viewReceipts() {
  const card = el("section", { class: "card" }, el("h2", { text: "RECEBIMENTOS" }),
    el("p", { class: "sub", text: "Os Pix pagos da caixinha e dos vídeos, e as doações pelo PayPal (em dólar, convertidas para reais). Doado é o que a pessoa mandou; recebido é o que chegou na conta, depois da taxa do Mercado Pago ou do PayPal. O launcher mostra no MURAL o total doado, somado na meta." }));
  const body = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  card.append(body);
  fetch("/api/doacoes", { credentials: "same-origin", cache: "no-store" }).then(r => r.json()).then(d => {
    const kpi = (label, value, sub, tone) => el("div", { class: "card kpi t-" + (tone || "plain") },
      el("div", { class: "l", text: label }), el("div", { class: "v", text: value }), sub ? el("div", { class: "d muted", text: sub }) : null);
    const by = d.por_origem || {};
    const part = o => by[o] ? `${ORIGEM[o]}: ${brl(by[o].recebido)} em ${fmt(by[o].pix)} ${o === "paypal" ? "doações" : "Pix"}` : null;
    const kpis = el("div", { class: "grid kpis", style: "margin-bottom:14px" },
      kpi("RECEBIDO", brl(d.recebido), [part("caixinha"), part("paypal"), part("video")].filter(Boolean).join(" · ") || "ainda nenhum Pix", "good"),
      kpi("DOADO", brl(d.arrecadado), `${fmt(d.doacoes)} ${d.doacoes === 1 ? "doação paga" : "doações pagas"} (Pix e PayPal)`),
      kpi("TAXAS", brl(d.taxas), "o que o Mercado Pago e o PayPal ficaram"));
    const lista = d.lista || [];
    const rows = lista.map(r => el("tr", {},
      el("td", { text: new Date(r.ts * 1000).toLocaleString("pt-BR", { dateStyle: "short", timeStyle: "short" }) }),
      el("td", {}, el("span", { class: "tag", text: ORIGEM[r.origem] || r.origem }), r.recado ? el("span", { class: "small muted", text: " · deixou recado" }) : null,
        r.origem !== "video" ? null : r.video_id
          ? el("span", { class: "small muted", text: ` · vídeo #${r.video_id} (${VIDEO_STATUS[r.video_status] || r.video_status})` })
          : el("span", { class: "small", style: "color:var(--pink)", title: "A pessoa pagou, mas o vídeo não chegou ao servidor (o envio falhou ou o launcher fechou antes). Com o launcher novo (depois desta correção), o Pix fica guardado e o próximo envio usa ele sem cobrar de novo.", text: " · sem vídeo: o envio não chegou" })),
      el("td", { class: "n", text: brl(r.valor) + (r.moeda && r.moeda !== "BRL" && r.valor_original != null ? ` (${r.moeda} ${Number(r.valor_original).toFixed(2)})` : "") }),
      el("td", { class: "n", text: r.liquido == null ? "–" : brl(r.liquido) })));
    body.replaceChildren(kpis, lista.length
      ? el("div", { class: "tablewrap" }, el("table", {},
          el("thead", {}, el("tr", {}, el("th", { text: "QUANDO" }), el("th", { text: "DE ONDE" }), el("th", { class: "n", text: "DOADO" }), el("th", { class: "n", text: "RECEBIDO" }))),
          el("tbody", {}, rows)))
      : el("p", { class: "small muted", text: "Nenhuma doação paga registrada ainda. O servidor confere o Mercado Pago e o PayPal a cada 10 minutos." }));
  }).catch(() => body.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar os recebimentos." })));
  return card;
}

/** O mural da caixinha de Natal: as mensagens de quem fez o Pix, com o botão de esconder (moderação). */
function viewMural() {
  const card = el("section", { class: "card" }, el("h2", { text: "MURAL DA CAIXINHA" }),
    el("p", { class: "small muted", text: "Mensagens de quem fez um Pix pela caixinha (só Pix pago, uma por Pix; links e palavrões já saem). Escondida = some do launcher." }));
  const list = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  card.append(list);
  fetch("/api/mural", { credentials: "same-origin" }).then(r => r.json()).then(d => {
    const msgs = d.mensagens || [];
    list.replaceChildren(...(msgs.length ? msgs.map(m => {
      const btn = el("button", { type: "button", class: "copybtn", style: m.hidden ? "background:#3a3550" : "",
        text: m.hidden ? "MOSTRAR" : "ESCONDER" });
      btn.addEventListener("click", async () => {
        await fetch(`/api/mural/ocultar?pid=${encodeURIComponent(m.pid)}&oculto=${m.hidden ? 0 : 1}`, { credentials: "same-origin" });
        render();
      });
      return el("div", { class: "err-item", style: `display:flex;gap:12px;align-items:center;padding:8px 0;${m.hidden ? "opacity:.45" : ""}` },
        el("div", { style: "flex:1" }, el("b", { text: m.nick }), " ", el("span", { class: "small muted", text: ago(m.ts) }),
          el("div", { text: m.msg })), btn);
    }) : [el("p", { class: "small muted", text: "Nenhuma mensagem ainda." })]));
  }).catch(() => list.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar o mural." })));
  return card;
}

const mb = n => n >= 1048576 ? `${(n / 1048576).toLocaleString("pt-BR", { maximumFractionDigits: 1 })} MB` : `${Math.max(1, Math.round(n / 1024))} KB`;

/**
 * Extras: sobe os arquivos (com o caminho dentro da pasta do jogo) para o rascunho, que nenhum launcher vê; PUBLICAR
 * manda o rascunho para os launchers (baixam ao abrir). .torrent e magnet.txt viram o download do presente.
 */
function viewExtras() {
  const card = el("section", { class: "card" }, el("h2", { text: "EXTRAS" }),
    el("p", { class: "small muted", text: "Os arquivos que o launcher põe na pasta do jogo, sem lançar launcher novo. Suba aqui (fica no rascunho, quietinho) e, quando estiver tudo certo, PUBLICAR: cada launcher baixa o que falta ou mudou na próxima vez que abrir. Um .torrent ou um magnet.txt vira o download do presente, como os extras de dentro do .exe." }));
  const body = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  card.append(body);

  const folder = el("input", { class: "search", type: "text", placeholder: "Pasta dentro do jogo (vazio = a pasta do jogo)", style: "flex:1;min-width:220px" });
  const files = el("input", { type: "file", multiple: "", style: "flex:1;min-width:220px;color:#ccc" });
  const send = el("button", { type: "button", class: "copybtn", text: "SUBIR PARA O RASCUNHO" });
  const progress = el("div", { class: "small muted" });
  const upload = el("div", { style: "display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:12px 0 4px" }, folder, files, send);

  const put = (file, path) => new Promise(resolve => {
    const xhr = new XMLHttpRequest();
    xhr.open("POST", `/api/extras/enviar?caminho=${encodeURIComponent(path)}`);
    xhr.withCredentials = true;
    xhr.upload.onprogress = ev => { if (ev.lengthComputable) progress.textContent = `Subindo ${path}: ${pct(ev.loaded, ev.total)}% de ${mb(ev.total)}`; };
    xhr.onload = () => { let d = {}; try { d = JSON.parse(xhr.responseText); } catch { /* sem corpo */ } resolve({ ok: xhr.status === 200, erro: d.erro }); };
    xhr.onerror = () => resolve({ ok: false, erro: "a conexão caiu" });
    xhr.send(file);
  });
  send.addEventListener("click", async () => {
    if (!files.files.length) { alert("Escolha um ou mais arquivos."); return; }
    const base = folder.value.trim().replace(/\\/g, "/").replace(/^\/+|\/+$/g, "");
    send.disabled = true;
    const fails = [];
    for (const f of files.files) {
      const path = base ? `${base}/${f.name}` : f.name;
      const r = await put(f, path);
      if (!r.ok) fails.push(`${path}: ${r.erro || "não deu"}`);
    }
    send.disabled = false;
    progress.textContent = fails.length ? `Não subiram: ${fails.join(" · ")}` : "Pronto: está no rascunho (ainda não publicado).";
    files.value = "";
    refresh();
  });

  const act = async (url, ask) => {
    if (ask && !confirm(ask)) return;
    const r = await fetch(url, { credentials: "same-origin" });
    const d = await r.json().catch(() => ({}));
    if (!r.ok) alert(d.erro || "Não deu.");
    refresh();
  };

  const row = (x, removable) => {
    const kind = x.receita ? el("span", { class: "pill", text: "TORRENT DO PRESENTE" }) : el("span", { class: "small muted", text: "arquivo" });
    const kids = [el("div", { style: "flex:1;min-width:0" }, el("b", { text: x.caminho, style: "word-break:break-all" }), " ",
      el("span", { class: "small muted", text: `${mb(x.tamanho)} · ${ago(x.ts)}` })), kind];
    if (removable) {
      const rm = el("button", { type: "button", class: "copybtn", style: "background:#3a3550", text: "TIRAR" });
      rm.addEventListener("click", () => act(`/api/extras/remover?caminho=${encodeURIComponent(x.caminho)}`));
      kids.push(rm);
    }
    return el("div", { class: "err-item", style: "display:flex;gap:12px;align-items:center;padding:8px 0" }, ...kids);
  };

  function refresh() {
    fetch("/api/extras", { credentials: "same-origin", cache: "no-store" }).then(r => r.json()).then(d => {
      const ch = d.mudancas, pub = d.publicado;
      const pending = ch.novos.length + ch.trocados.length + ch.saem.length;
      document.getElementById("c-extras").textContent = pending || "";
      const summary = pending
        ? [ch.novos.length && `${ch.novos.length} novo(s)`, ch.trocados.length && `${ch.trocados.length} trocado(s)`, ch.saem.length && `${ch.saem.length} sai(em)`].filter(Boolean).join(" · ")
        : "o rascunho é igual ao publicado";
      const publishBtn = el("button", { type: "button", class: "copybtn", text: `PUBLICAR (versão ${pub.versao + 1})` });
      publishBtn.disabled = !pending;
      publishBtn.addEventListener("click", () => act("/api/extras/publicar",
        `Publicar para todos os launchers?\n\n${summary}\n\nCada launcher baixa na próxima vez que abrir.`));
      const unpublishBtn = el("button", { type: "button", class: "copybtn", style: "background:#3a3550", text: "DESPUBLICAR TUDO" });
      unpublishBtn.disabled = !pub.arquivos.length;
      unpublishBtn.addEventListener("click", () => act("/api/extras/despublicar",
        "Tirar todos os extras do ar? Os launchers param de baixar (o que já baixaram fica). O rascunho continua aqui."));
      body.replaceChildren(
        upload, progress,
        el("h3", { text: `RASCUNHO · ${d.rascunho.length} arquivo(s)`, style: "margin-top:18px" }),
        el("p", { class: "small muted", text: `Até ${fmt(d.max_mb)} MB por arquivo. Mudanças: ${summary}.` }),
        ...(d.rascunho.length ? d.rascunho.map(x => row(x, true)) : [el("p", { class: "small muted", text: "Vazio. Suba os arquivos acima." })]),
        el("div", { style: "display:flex;gap:8px;margin:12px 0 18px" }, publishBtn, unpublishBtn),
        el("h3", { text: pub.versao ? `NO AR · versão ${pub.versao} · ${ago(pub.ts)}` : "NO AR · nada publicado ainda" }),
        ...(pub.arquivos.length ? pub.arquivos.map(x => row(x, false)) : [el("p", { class: "small muted", text: "Nenhum extra no ar." })]));
    }).catch(() => body.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar os extras." })));
  }
  refresh();
  return card;
}

/** Vídeos dos ports: os que esperam aprovação (com o player) e os aprovados de cada port. */
function viewVideos() {
  const card = el("section", { class: "card" }, el("h2", { text: "VÍDEOS DOS PORTS" }),
    el("p", { class: "small muted", text: "Quem joga manda um vídeo (até 300 MB, com Pix de R$ 1) e ele aparece na página do port, com as especificações do PC. Até 3 aprovados por port; o dono pode trocar quando quiser (o novo volta para cá)." }));
  const list = el("div", {}, el("p", { class: "small muted", text: "Carregando…" }));
  card.append(list);
  const act = async (url) => {
    const r = await fetch(url, { credentials: "same-origin" });
    const d = await r.json().catch(() => ({}));
    if (!r.ok) alert(d.erro || "Não deu.");
    render();
  };
  fetch("/api/videos", { credentials: "same-origin" }).then(r => r.json()).then(d => {
    const vids = d.videos || [];
    const pend = vids.filter(v => v.status === "pendente").length;
    document.getElementById("c-videos").textContent = pend || "";
    list.replaceChildren(...(vids.length ? vids.map(v => {
      const specs = Object.entries(v.specs || {}).map(([k, x]) => `${k}: ${x}`).join(" · ");
      const head = el("div", {}, el("b", { text: `${v.nick} · ${v.port}` }), " ",
        el("span", { class: "small muted", text: `${ago(v.ts)} · ${v.mb} MB · ${v.status === "pendente" ? "ESPERANDO APROVAÇÃO" : "no ar"}` }),
        el("div", { class: "small", text: specs || "(sem especificações)" }));
      const box = el("div", { class: "err-item", style: "padding:10px 0" }, head);
      if (v.status === "pendente") {
        const player = el("video", { controls: "", preload: "metadata", style: "width:100%;max-width:640px;margin-top:8px;border-radius:8px;background:#000" });
        player.src = `/api/videos/arquivo?id=${v.id}`;
        const ok = el("button", { type: "button", class: "copybtn", text: "APROVAR" });
        const no = el("button", { type: "button", class: "copybtn", style: "background:#3a3550", text: "RECUSAR" });
        ok.addEventListener("click", () => act(`/api/videos/decidir?id=${v.id}&ok=1`));
        no.addEventListener("click", () => { if (confirm("Recusar e apagar este vídeo?")) act(`/api/videos/decidir?id=${v.id}&ok=0`); });
        box.append(player, el("div", { style: "display:flex;gap:8px;margin-top:6px" }, ok, no));
      } else {
        const ver = el("a", { href: `/videos/arquivo/${v.id}`, target: "_blank", rel: "noopener", class: "small", text: "ASSISTIR" });
        const off = el("button", { type: "button", class: "copybtn", style: "background:#3a3550", text: "TIRAR DO AR" });
        off.addEventListener("click", () => { if (confirm("Tirar do ar e apagar este vídeo? A vaga do port abre.")) act(`/api/videos/remover?id=${v.id}`); });
        box.append(el("div", { style: "display:flex;gap:12px;align-items:center;margin-top:6px" }, ver, off));
      }
      return box;
    }) : [el("p", { class: "small muted", text: "Nenhum vídeo ainda." })]));
  }).catch(() => list.replaceChildren(el("p", { class: "small muted", text: "Não deu para carregar os vídeos." })));
  return card;
}

function totalsOf(versions) {
  const t = { sessions: 0, ok: 0, short: 0, crashed: 0, failed: 0 };
  for (const v of versions) for (const k in t) t[k] += v[k] || 0;
  return t;
}

function viewGeral(d, versions, errors) {
  const t = totalsOf(versions);
  const pcs = state.port === "all" ? d.totals.pcs : d.compat.filter(inPort).reduce((a, r) => a + r.pcs, 0);
  const sessions = state.port === "all" ? d.totals.sessions : t.sessions;
  const okRate = pct(t.ok + t.short, t.sessions); // funcionou = abriu e rodou sem erro
  // tom da faixa no alto do cartão (o texto sempre traz o ícone ✓ ◦ ✕ junto)
  const kpi = (v, l, extra, cls, tone) => el("div", { class: "card kpi t-" + (tone || "plain") }, el("div", { class: "v " + (cls || ""), text: v }), el("div", { class: "l", text: l }), extra ? el("div", { class: "d muted", text: extra }) : null);
  const okTone = { "rate-good": "good", "rate-warn": "warn", "rate-bad": "bad" }[rateClass(okRate)];
  const kpis = el("div", { class: "grid kpis" },
    kpi(fmt(pcs), "PCs", null, null, "brand"),
    kpi(fmt(sessions), "partidas", null, null, "brand"),
    kpi(`${okRate}%`, "funcionaram", `✓ abriram e rodaram sem erro (${fmt(t.ok)} jogaram 3 min ou mais)`, rateClass(okRate), okTone),
    kpi(fmt(t.short), "fecharam cedo", "◦ menos de 3 min, sem erro: não conta como falha", null, "neutral"),
    kpi(fmt(t.crashed), "caíram", "✕ no meio da partida", null, t.crashed ? "bad" : "plain"),
    kpi(fmt(t.failed), "não abriram", "✕ o jogo não apareceu", null, t.failed ? "bad" : "plain"));

  // saúde por port
  const byPort = PORTS.slice(1).map(p => ({ p, t: totalsOf((d.versions || []).filter(v => v.port === p.key)) })).filter(x => x.t.sessions && (state.port === "all" || x.p.key === state.port));
  const health = el("div", { class: "card" }, el("h2", { text: "SAÚDE POR PORT" }), el("p", { class: "sub", text: "Como terminaram as partidas de cada port no período." }), statusLegend(),
    byPort.length ? el("div", { class: "tablewrap" }, el("table", {}, el("tbody", {}, byPort.map(({ p, t }) => el("tr", {},
      el("td", {}, portCell(p.key)),
      el("td", { style: "width:45%" }, statusBar(t.ok, t.short, t.crashed + t.failed, p.name)),
      el("td", { class: "n " + rateClass(pct(t.ok + t.short, t.sessions)), text: `${pct(t.ok + t.short, t.sessions)}%` }),
      el("td", { class: "n muted", text: `${fmt(t.sessions)} partidas` })))))) : el("div", { class: "empty", text: "Sem partidas no período." }));

  // versões que mais falham
  const worst = versions.filter(v => v.sessions >= 5).map(v => ({ ...v, bad: (v.crashed + v.failed) / v.sessions }))
    .filter(v => v.bad > 0).sort((a, b) => b.bad - a.bad).slice(0, 6);
  const worstCard = el("div", { class: "card" }, el("h2", { text: "VERSÕES QUE MAIS FALHAM" }),
    el("p", { class: "sub", text: "Com 5 partidas ou mais; falha é cair ou não abrir. Uma versão com muito vermelho: avise para usar uma anterior em VERSÕES." }),
    worst.length ? el("div", { class: "tablewrap" }, el("table", {}, el("tbody", {}, worst.map(v => el("tr", {},
      el("td", {}, portCell(v.port), el("div", { class: "small muted", text: v.version })),
      el("td", { style: "width:40%" }, statusBar(v.ok, v.short, v.crashed + v.failed, `${PORT[v.port]?.name} ${v.version}`)),
      el("td", { class: "n " + rateClass(100 - 100 * v.bad), text: `${Math.round(100 * v.bad)}% falha` })))))) : el("div", { class: "empty", text: "Nenhuma versão com quedas (com 5 partidas ou mais). 🎉" }));

  // por dia
  const daily = d.hourly
    ? el("div", { class: "card" }, el("h2", { text: "HOJE, HORA A HORA" }),
        el("p", { class: "sub", text: "PCs diferentes que jogaram em cada hora de hoje, desde a meia-noite (horário de Brasília), de todos os ports. Passe o mouse ou clique numa barra para ver partidas, quedas e os ports daquela hora." }),
        hourlyChart(d.hourly, d.now_hour ?? 23))
    : el("div", { class: "card" }, el("h2", { text: "PCS POR DIA" }),
        el("p", { class: "sub", text: state.port === "all" ? "PCs diferentes que jogaram em cada dia (horário de Brasília). Clique numa barra para ver os detalhes." : "PCs por dia, de todos os ports (o filtro de port não vale aqui)." }),
        dailyChart(d.daily || []));

  // erros mais comuns
  const topErr = errors.filter(e => !e.known).slice(0, 5);
  const errCard = el("div", { class: "card" }, el("h2", { text: "ERROS MAIS COMUNS" }), el("p", { class: "sub", text: "Os que o launcher ainda não reconhece. Todos na aba ERROS." }),
    topErr.length ? topErr.map(e => el("div", { class: "err" }, el("div", { class: "err-head", role: "button", tabindex: 0, onclick: () => { state.open.add(e.sig); goTab("erros"); },
      onkeydown: ev => { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); state.open.add(e.sig); goTab("erros"); } } },
      el("div", { class: "err-count" }, el("b", { text: fmt(e.recent) }), el("span", { class: "small muted", text: `${fmt(e.pcs)} PCs` })),
      el("div", { class: "err-main" }, el("div", { class: "err-kind", text: e.kind }), el("div", { class: "err-msg", text: firstLine(e.message) }))))) : el("div", { class: "empty", text: "Nenhum erro desconhecido no período. 🎉" }));

  return [kpis, el("div", { class: "grid two" }, el("div", { class: "grid" }, health, daily), el("div", { class: "grid" }, worstCard, errCard))];
}

// gráfico de barras (PCs): um item por dia, ou por hora no "Hoje". Passar o mouse mostra a dica; clicar (ou tocar)
// deixa os detalhes daquela barra fixos embaixo do gráfico.
function barChart(items, aria, empty) {
  if (!items.length) return el("div", { class: "empty", text: empty });
  // no celular, um desenho mais estreito: o mesmo gráfico com letras e barras em tamanho de ler
  const narrow = window.innerWidth < 600;
  const W = narrow ? 360 : 640, H = narrow ? 220 : 200, padL = 34, padB = 22, padT = 8;
  const max = Math.max(...items.map(d => d.value), 1);
  const step = niceStep(max), top = Math.ceil(max / step) * step;
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", `0 0 ${W} ${H}`);
  svg.setAttribute("role", "img");
  svg.setAttribute("aria-label", aria);
  const s = (tag, attrs) => { const e = document.createElementNS(ns, tag); for (const k in attrs) e.setAttribute(k, attrs[k]); return e; };
  const y = v => padT + (H - padT - padB) * (1 - v / top);
  for (let v = 0; v <= top; v += step) {
    svg.append(s("line", { x1: padL, x2: W, y1: y(v), y2: y(v), stroke: v === 0 ? "rgba(255,255,255,.22)" : "var(--grid)", "stroke-width": 1 }));
    const t = s("text", { x: padL - 6, y: y(v) + 4, "text-anchor": "end", "font-size": 11, fill: "var(--text-2)" });
    t.textContent = fmt(v);
    svg.append(t);
  }
  const detail = el("div", { class: "chart-detail muted small", text: "Clique numa barra para ver os detalhes." });
  const bars = [];
  const slot = (W - padL) / items.length, bw = Math.max(3, Math.min(34, slot - 2)); // 2px de vão entre as barras
  const every = Math.ceil(items.length / (narrow ? 6 : items.length > 12 ? 12 : 10));
  items.forEach((d, i) => {
    const x = padL + i * slot + (slot - bw) / 2, h = y(0) - y(d.value);
    // barra com a ponta arredondada (4px) presa na base
    const r = Math.min(4, bw / 2, h);
    const path = `M${x},${y(0)} V${y(d.value) + r} Q${x},${y(d.value)} ${x + r},${y(d.value)} H${x + bw - r} Q${x + bw},${y(d.value)} ${x + bw},${y(d.value) + r} V${y(0)} Z`;
    const bar = s("path", { d: h > 0 ? path : `M${x},${y(0)} h${bw}`, class: "bar" + (d.future ? " future" : "") });
    bars.push(bar);
    svg.append(bar);
    const hit = s("rect", { x: padL + i * slot, y: padT, width: slot, height: H - padT - padB, fill: "transparent", tabindex: 0, style: "cursor:pointer" });
    const show = ev => showTip(ev, d.tip());
    const pin = () => {
      bars.forEach(b => b.classList.toggle("dim", b !== bar));
      detail.className = "chart-detail";
      detail.replaceChildren(...d.tip());
    };
    hit.addEventListener("pointermove", show);
    hit.addEventListener("click", pin);
    hit.addEventListener("keydown", ev => { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); pin(); } });
    hit.addEventListener("focus", () => { const b = hit.getBoundingClientRect(); show({ clientX: b.left + b.width / 2, clientY: b.top }); });
    hit.addEventListener("pointerleave", hideTip);
    hit.addEventListener("blur", hideTip);
    svg.append(hit);
    if (i % every === 0) {
      const t = s("text", { x: padL + i * slot + slot / 2, y: H - 6, "text-anchor": "middle", "font-size": 11, fill: "var(--text-2)" });
      t.textContent = d.label;
      svg.append(t);
    }
  });
  return el("div", {}, el("div", { class: "chart" }, svg), detail);
}

function dailyChart(days) {
  return barChart(days.map(d => {
    const label = d.day.slice(8, 10) + "/" + d.day.slice(5, 7);
    return { value: d.pcs, label, tip: () => [el("div", {}, el("b", { text: fmt(d.pcs) }), " PCs"),
      el("div", { class: "muted", text: `${fmt(d.sessions)} partidas · ${fmt(d.failed)} caíram ou não abriram` }), el("div", { class: "muted small", text: label })] };
  }), "PCs por dia", "Sem partidas no período.");
}

// Hoje: as 24 horas (as que ainda não chegaram ficam vazias), com os ports de cada hora
function hourlyChart(hours, nowHour) {
  const by = new Map(hours.map(h => [h.hour, h]));
  const items = [];
  for (let hr = 0; hr < 24; hr++) {
    const h = by.get(hr) || { hour: hr, pcs: 0, sessions: 0, crashed: 0, failed: 0, minutes: 0, ports: {} };
    const label = `${String(hr).padStart(2, "0")}h`;
    items.push({ value: h.pcs, label, future: hr > nowHour, tip: () => {
      const ports = Object.entries(h.ports || {}).sort((a, b) => b[1] - a[1]);
      return [el("div", {}, el("b", { text: fmt(h.pcs) }), ` PCs · ${label} às ${String((hr + 1) % 24).padStart(2, "0")}h`),
        hr > nowHour ? el("div", { class: "muted", text: "Essa hora ainda não chegou." })
          : el("div", { class: "muted", text: `${fmt(h.sessions)} partidas · ${fmt(h.crashed)} caíram · ${fmt(h.failed)} não abriram · ${fmt(Math.round((h.minutes || 0) / 60))} h de jogo` }),
        ...ports.map(([p, n]) => el("div", { class: "small" }, el("span", { class: "dot", style: `background:${PORT[p]?.color || "var(--text-2)"}` }), ` ${PORT[p]?.name || p}: ${fmt(n)} ${n === 1 ? "PC" : "PCs"}`))];
    } });
  }
  return barChart(items, "PCs por hora, hoje", "Ainda sem partidas hoje.");
}
function niceStep(max) {
  const raw = max / 4, mag = Math.pow(10, Math.floor(Math.log10(raw)));
  const n = raw / mag;
  return Math.max(1, (n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10) * mag);
}
const firstLine = m => String(m || "").split("\n").find(l => l.trim() && !/^\d{4}-\d\d-\d\dT/.test(l.trim()) && !/^Launcher v/.test(l)) || String(m || "");

function viewCompat(rows) {
  const maxFps = Math.max(...rows.map(r => r.fps || 0), 1);
  const card = el("div", { class: "card" }, el("h2", { text: "COMPATIBILIDADE POR PLACA" }),
    el("p", { class: "sub", text: "FPS em jogo: medido só com a pessoa jogando de verdade (depois dos 3 primeiros minutos, janela do jogo na frente, mexendo, fora de menus e telas de carregamento), com pelo menos 3 minutos medidos por partida; média por PC. COM FRAME GEN: o FPS na tela de quem jogou com a geração de quadros ligada (o FPS EM JOGO é sempre o do jogo, sem os quadros gerados). O RAZDA4A XEN não mostra FPS no título da janela, então fica sem." }));
  if (!rows.length) { card.append(el("div", { class: "empty", text: "Nenhuma placa com esse filtro." })); return card; }
  card.append(sortTable("compat", [
    { key: "gpu", title: "PLACA", cell: r => el("span", { class: "gpu", text: r.gpu || "?" }) },
    { key: "port", title: "PORT", cell: r => portCell(r.port) },
    { key: "pcs", title: "PCS", num: true },
    { key: "pcs_ok", title: "RODARAM", num: true, cell: r => el("span", { class: r.pcs_ok ? "rate-good" : "muted", text: fmt(r.pcs_ok) }) },
    { key: "pcs_fail", title: "NÃO ABRIRAM", num: true, cell: r => el("span", { class: r.pcs_fail ? "rate-bad" : "muted", text: fmt(r.pcs_fail) }) },
    { key: "crashes", title: "CAÍRAM", num: true, cell: r => el("span", { class: r.crashes ? "rate-warn" : "muted", text: fmt(r.crashes) }) },
    { key: "fps", title: "FPS EM JOGO", num: true, cell: r => r.fps == null ? el("span", { class: "muted", text: "–" }) :
        el("div", {}, el("b", { text: fmt(Math.round(r.fps)) }), el("div", { class: "fpsbar" }, el("span", { style: `width:${100 * r.fps / maxFps}%` }))) },
    { key: "fps_low", title: "FPS MÍNIMO", num: true, cell: r => fmt(r.fps_low == null ? null : Math.round(r.fps_low)) },
    { key: "fps_fg", title: "COM FRAME GEN", num: true, cell: fgCell },
    { key: "minutes", title: "MIN JOGANDO", num: true },
    { key: "vram", title: "VRAM", num: true, cell: r => r.vram ? `${r.vram} GB` : "–" },
    { key: "ram", title: "RAM", num: true, cell: r => r.ram ? `${r.ram} GB` : "–" },
    { key: "vram_game", title: "VRAM USADA", num: true, cell: r => gbCell(r.vram_game, r.vram) },
    { key: "ram_game", title: "RAM DO JOGO", num: true, cell: r => gbCell(r.ram_game, r.ram) },
    { key: "commit_game", title: "RESERVADA", num: true, cell: r => gbCell(r.commit_game) },
    { key: "ram_free_min", title: "RAM LIVRE (MÍN)", num: true, cell: r => freeCell(r.ram_free_min) },
    { key: "commit_free_min", title: "VIRTUAL LIVRE (MÍN)", num: true, cell: r => freeCell(r.commit_free_min) },
  ], rows, { key: "pcs", dir: "desc" }));
  card.lastChild.classList.add("sticky-col"); // a placa fica à vista ao rolar a tabela para o lado
  return card;
}

// o pico que o jogo usou (GB), em vermelho quando passa de 90% do que o PC tem; "–" nas partidas do launcher antigo
const gbCell = (v, total) => v == null ? el("span", { class: "muted", text: "–" })
  : el("span", { class: total && v >= total * 0.9 ? "rate-bad" : "", text: `${v} GB` });
// o mínimo que sobrou no Windows (GB): vermelho abaixo de 1 GB, amarelo abaixo de 2
const freeCell = v => v == null ? el("span", { class: "muted", text: "–" })
  : el("span", { class: v < 1 ? "rate-bad" : v < 2 ? "rate-warn" : "", text: `${v} GB` });

// o FPS na tela com a geração de quadros (o "FPS EM JOGO" é sempre o do jogo, sem os quadros gerados)
const fgCell = r => r.fps_fg == null ? el("span", { class: "muted", text: "–" }) : el("span", { class: "fg", text: fmt(Math.round(r.fps_fg)) });

function viewConfigs(rows) {
  const card = el("div", { class: "card" }, el("h2", { text: "CONFIGURAÇÕES POR PLACA" }),
    el("p", { class: "sub", text: "O FPS em jogo de cada configuração (as opções principais do port na partida), por placa. A melhor de cada placa vem primeiro." }));
  if (!rows.length) { card.append(el("div", { class: "empty", text: "Ainda sem configurações com FPS em jogo nesse filtro (só partidas da versão nova do launcher, com 3 minutos ou mais medidos jogando)." })); return card; }
  const groups = new Map();
  for (const r of rows) {
    const k = r.gpu_key + "|" + r.port;
    if (!groups.has(k)) groups.set(k, []);
    groups.get(k).push(r);
  }
  const sorted = [...groups.values()].sort((a, b) => b.reduce((s, r) => s + r.pcs, 0) - a.reduce((s, r) => s + r.pcs, 0));
  const maxFps = Math.max(...rows.map(r => r.fps || 0), 1);
  const body = el("tbody", {});
  for (const g of sorted) {
    g.sort((a, b) => (b.fps || 0) - (a.fps || 0));
    body.append(el("tr", { class: "grp" }, el("td", { colspan: 7, style: "padding-top:12px" }, el("span", { class: "gpu", text: g[0].gpu || "?" }), "  ", portCell(g[0].port))));
    g.forEach((r, i) => body.append(el("tr", {},
      el("td", { style: "padding-left:18px" }, i === 0 && g.length > 1 ? el("span", { class: "tag known", text: "melhor" }) : null, " ",
        ...r.config.split(" · ").map(part => el("span", { class: "tag", style: "margin:2px 4px 2px 0", text: part }))),
      el("td", { class: "n", text: fmt(r.pcs) }), el("td", { class: "n muted", text: fmt(r.sessions) }),
      el("td", { class: "n" }, el("b", { text: fmt(r.fps == null ? null : Math.round(r.fps)) }), el("div", { class: "fpsbar" }, el("span", { style: `width:${100 * (r.fps || 0) / maxFps}%` }))),
      el("td", { class: "n", text: fmt(r.fps_low == null ? null : Math.round(r.fps_low)) }),
      el("td", { class: "n" }, fgCell(r)),
      el("td", { class: "n muted", text: fmt(r.minutes) }))));
  }
  card.append(el("div", { class: "tablewrap" }, el("table", {},
    el("thead", {}, el("tr", {}, ["CONFIGURAÇÃO", "PCS", "PARTIDAS", "FPS EM JOGO", "FPS MÍNIMO", "COM FRAME GEN", "MIN JOGANDO"].map((t, i) => el("th", { class: i ? "n" : null, text: t })))), body)));
  return card;
}

function viewVersions(rows) {
  const card = el("div", { class: "card" }, el("h2", { text: "SAÚDE DE CADA VERSÃO" }),
    el("p", { class: "sub", text: "Como terminaram as partidas em cada versão de cada port. Use para saber qual versão indicar (botão VERSÕES do launcher). Fechar cedo sem erro não é falha, mas fica à vista: uma versão com muito mais cinza que as outras pode estar caindo sem deixar erro." }), statusLegend());
  if (!rows.length) { card.append(el("div", { class: "empty", text: "Sem partidas nesse filtro." })); return card; }
  card.append(sortTable("versions", [
    { key: "port", title: "PORT", cell: r => portCell(r.port) },
    { key: "version", title: "VERSÃO", cell: r => el("span", { class: "gpu", text: r.version }) },
    { key: "pcs", title: "PCS", num: true },
    { key: "sessions", title: "PARTIDAS", num: true },
    { key: "bar", title: "COMO TERMINARAM", sortable: false, cell: r => statusBar(r.ok, r.short, r.crashed + r.failed, `${PORT[r.port]?.name} ${r.version}`) },
    { key: "okrate", title: "FUNCIONOU", num: true, value: r => (r.ok + r.short) / r.sessions, cell: r => el("span", { class: rateClass(pct(r.ok + r.short, r.sessions)), text: `${pct(r.ok + r.short, r.sessions)}%` }) },
    { key: "short", title: "FECHOU CEDO", num: true, cell: r => el("span", { class: "muted", text: fmt(r.short) }) },
    { key: "crashed", title: "CAIU", num: true },
    { key: "failed", title: "NÃO ABRIU", num: true },
    { key: "long10", title: "10 MIN OU MAIS", num: true, value: r => r.long10 / r.sessions, cell: r => el("span", { title: "Partidas que duraram 10 minutos ou mais. Não depende de como a versão registra as quedas: uma queda encurta a partida em qualquer versão.", text: r.long10 == null ? "–" : `${pct(r.long10, r.sessions)}%` }) },
    { key: "fps", title: "FPS EM JOGO", num: true, cell: r => r.fps == null ? el("span", { class: "muted", text: "–" }) : el("b", { text: fmt(Math.round(r.fps)) }) },
    { key: "fps_fg", title: "COM FRAME GEN", num: true, cell: fgCell },
    { key: "minutes", title: "MIN JOGANDO", num: true },
    { key: "ram_game", title: "RAM DO JOGO", num: true, cell: r => gbCell(r.ram_game) },
    { key: "vram_game", title: "VRAM USADA", num: true, cell: r => gbCell(r.vram_game) },
    { key: "last", title: "ÚLTIMA", num: true, cell: r => el("span", { class: "muted", text: ago(r.last) }) },
  ], rows, { key: "sessions", dir: "desc" }));
  return card;
}

/**
 * Duas versões do mesmo port nos MESMOS PCs (/api/comparar): sem a diferença de quem joga cada uma, que engana nas
 * outras tabelas (quem fica numa versão velha costuma ter outro PC).
 */
function viewCompare(rows) {
  const card = el("section", { class: "card" }, el("h2", { text: "COMPARAR DUAS VERSÕES NO MESMO PC" }),
    el("p", { class: "sub", text: "Só os PCs que jogaram as duas versões nos últimos 30 dias. \"10 min ou mais\" não depende de como cada versão registra as quedas." }));
  const ports = [...new Set(rows.map(r => r.port))];
  if (!ports.length) { card.append(el("div", { class: "empty", text: "Sem versões nesse filtro." })); return card; }
  const portSel = el("select", { class: "search", style: "max-width:200px" }, ports.map(p => el("option", { value: p, text: PORT[p]?.name || p })));
  const aSel = el("select", { class: "search", style: "max-width:200px" }), bSel = el("select", { class: "search", style: "max-width:200px" });
  const fill = () => {
    const vs = rows.filter(r => r.port === portSel.value).sort((x, y) => y.sessions - x.sessions).map(r => r.version);
    aSel.replaceChildren(...vs.map(v => el("option", { value: v, text: v })));
    bSel.replaceChildren(...vs.map(v => el("option", { value: v, text: v })));
    if (vs.length > 1) bSel.value = vs[1];
  };
  portSel.addEventListener("change", fill);
  if (state.port && state.port !== "all" && ports.includes(state.port)) portSel.value = state.port;
  fill();
  const out = el("div", {});
  const go = el("button", { type: "button", class: "copybtn", text: "COMPARAR" });
  go.addEventListener("click", async () => {
    out.replaceChildren(el("p", { class: "small muted", text: "Carregando…" }));
    try {
      const q = new URLSearchParams({ port: portSel.value, a: aSel.value, b: bSel.value });
      const d = await (await fetch(`/api/comparar?${q}`, { credentials: "same-origin", cache: "no-store" })).json();
      if (!d.pcs) { out.replaceChildren(el("p", { class: "small muted", text: "Nenhum PC jogou as duas versões nos últimos 30 dias." })); return; }
      const p100 = v => v == null ? "–" : `${Math.round(v * 1000) / 10}%`;
      const n1 = v => v == null ? "–" : fmt(Math.round(v * 10) / 10);
      const line = (label, f) => el("tr", {}, el("td", { text: label }), el("td", { class: "n", text: f(d.va) }), el("td", { class: "n", text: f(d.vb) }));
      out.replaceChildren(
        el("p", { class: "small", text: `${fmt(d.pcs)} PCs jogaram as duas.` }),
        el("div", { class: "tablewrap" }, el("table", {},
          el("thead", {}, el("tr", {}, el("th", { text: "" }), el("th", { class: "n", text: d.a }), el("th", { class: "n", text: d.b }))),
          el("tbody", {},
            line("Partidas", v => fmt(v.sessions)),
            line("Caíram", v => p100(v.crashed)),
            line("Não abriram", v => p100(v.failed)),
            line("10 min ou mais", v => p100(v.long10)),
            line("Minutos por partida", v => n1(v.minutes)),
            line("FPS em jogo", v => v.fps == null ? "–" : `${n1(v.fps)} (${fmt(v.fps_pcs)} PCs)`),
            line("FPS com geração de quadros", v => n1(v.fps_fg)),
            line("RAM do jogo (GB)", v => n1(v.ram_game)),
            line("VRAM usada (GB)", v => n1(v.vram_game))))));
    } catch { out.replaceChildren(el("p", { class: "small muted", text: "Não deu para comparar agora." })); }
  });
  card.append(el("div", { style: "display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-bottom:10px" }, portSel, aSel, el("span", { class: "muted", text: "contra" }), bSel, go), out);
  return card;
}

// O mod menu (em teste): quem abriu o jogo pelo botão MOD MENU, se o menu ligou e abriu, e as opções que deram erro.
// onde o mod menu parou, quando não ligou (o que o launcher leu do rafa_loader.log e do shvi.log)
const MM_STAGES = {
  nao_rodou: ["O carregador não rodou", "O port abriu sem o Carregador do Rafa (o d3dcompiler_47.dll do mod menu não foi usado). Pode ser outro arquivo no lugar dele, antivírus ou o port mudou."],
  sem_import: ["Port não serve", "Esta versão do port não carrega o jogo do jeito que o carregador espera."],
  esperando: ["Fechou antes do jogo", "O carregador esperou, mas o jogo não chegou a ser carregado (fechou antes, ou o port mudou o jeito de carregar)."],
  core_falhou: ["ScriptHook VI não carregou", "O shvi_core.dll não abriu (arquivo faltando ou bloqueado)."],
  "shvi:inerte": ["Mod parado (versão do jogo)", "Entrou no jogo, mas ficou parado: versão do jogo diferente ou funções não encontradas (veja os motivos)."],
  "shvi:recusado": ["Mod recusou", "A checagem antes de começar recusou, ou o Z-ROX não conseguiu se ligar (veja os motivos)."],
  "shvi:pronto": ["Não chegou ao modo história", "O ScriptHook VI ficou pronto, mas o jogo não chegou ao modo história (fechou no menu, ou online)."],
  "shvi:comecou": ["ScriptHook VI começou e parou", "Começou e não terminou de ligar."],
  "shvi:nao_rodou": ["Sem log do ScriptHook VI", "O carregador ligou, mas não há shvi.log desta partida."],
  "shvi:ligado": ["Ligou, mas o mod não rodou", "No LDR Menu e no Z-ROX: a DLL ligou o mod, mas não há zrox.log desta partida ao lado do .exe (o jogo não chegou a chamar o mod, ou fechou antes)."],
  "overlay:falhou": ["Menu invisível: desenho falhou", "Ligou (F5 a F9 funcionam), mas o desenho do menu na tela (overlay D3D12) desligou. O motivo está embaixo."],
  "overlay:outra_tela": ["Menu invisível: outra tela", "Ligou, mas o jogo mostra a imagem por outra tela (geração de quadros ou um overlay por cima) e o menu ficou na que não aparece."],
  "overlay:nao_ligou": ["Menu invisível: desenho não começou", "Ligou, mas o desenho do menu na tela nunca se prendeu à imagem do jogo."],
};
const mmStage = k => MM_STAGES[k] || (k.startsWith("recusou_") ? [`ScriptHook VI recusou (${k.slice(8)})`, "O ScriptHook VI recusou o jogo com esse código."] : [k, ""]);

function viewModMenu(groups, faults, extra) {
  // erros e "por que não ligou" só da versão mais nova do menu (os das antigas já foram corrigidos e misturavam a lista)
  const latest = groups.map(g => String(g.tag)).filter(x => x.startsWith("modmenu-")).sort().pop();
  const onlyLatest = state.mmLatest && latest;
  const verCol = { key: "tag", title: "VERSÃO DO MENU", cell: r => el("span", { class: "gpu", text: String(r.tag || "?").replace(/^modmenu-/, "") }) };
  const latestToggle = () => el("label", { class: "small muted", style: "display:inline-flex;gap:6px;align-items:center;cursor:pointer;margin-bottom:8px" },
    el("input", { type: "checkbox", checked: state.mmLatest, onchange: ev => { state.mmLatest = ev.target.checked; store.set("mmLatest", state.mmLatest ? "1" : "0"); render(); } }),
    `só a versão mais nova do menu${latest ? ` (${latest.replace(/^modmenu-/, "")})` : ""}`);
  if (onlyLatest) {
    faults = faults.filter(f => f.tag === latest);
    extra = { ...extra, stages: extra.stages.filter(x => x.tag === latest) };
  }
  const t = groups.reduce((a, g) => ({ sessions: a.sessions + g.sessions, started: a.started + g.started, opened: a.opened + g.opened,
    crashed: a.crashed + g.crashed, diag: a.diag + g.diag, long: a.long + (g.long || 0), startedLong: a.startedLong + (g.started_long || 0) }),
    { sessions: 0, started: 0, opened: 0, crashed: 0, diag: 0, long: 0, startedLong: 0 });
  t.pcs = extra.pcs ?? 0;
  const kpi = (label, value, sub, tone) => el("div", { class: "card kpi t-" + (tone || "plain") }, el("div", { class: "v", text: value }), el("div", { class: "l", text: label }), sub ? el("div", { class: "d muted", text: sub }) : null);
  const top = el("div", { class: "card" }, el("h2", { text: "MOD MENU (EM TESTE)" }),
    el("p", { class: "sub", text: "Partidas abertas pelo botão MOD MENU do launcher, com o LDR Menu (o nosso, no SDK do Z-ROX), o Menu do Rafa (ScriptHook VI) ou o Z-ROX. LIGOU: o mod entrou no jogo. ABRIU O MENU: a pessoa abriu o menu pelo menos uma vez. COM ERRO: alguma opção falhou dentro do jogo (lista embaixo). DIAGNÓSTICO: rodaram o teste automático do menu." }));
  if (!groups.length) { top.append(el("div", { class: "empty", text: "Ninguém jogou com o mod menu nesse filtro ainda (só partidas da versão nova do launcher)." })); return top; }
  const kpis = el("div", { class: "grid kpis" },
    kpi("partidas com o mod menu", fmt(t.sessions), `${fmt(t.pcs)} PCs`, "brand"),
    kpi("ligou no jogo", `${pct(t.started, t.sessions)}%`, `${fmt(t.started)} de ${fmt(t.sessions)}` +
      (t.long ? ` · ${pct(t.startedLong, t.long)}% nas de 3 min ou mais` : "")),
    kpi("abriram o menu", `${pct(t.opened, t.sessions)}%`, `${fmt(t.opened)} partidas`),
    kpi("caíram", `${pct(t.crashed, t.sessions)}%`, `✕ ${fmt(t.crashed)} partidas`, t.crashed ? "bad" : "plain"),
    kpi("rodaram o diagnóstico", fmt(t.diag)));
  // LDR Menu x Menu do Rafa x Z-ROX: o mesmo filtro, lado a lado (para decidir com o tempo qual fica como o padrão)
  const ENGINE = { lrafa: "LDR MENU", shvi: "MENU DO RAFA", zrox: "Z-ROX" };
  const byEngine = {};
  for (const g of groups) {
    const e = byEngine[g.engine || "shvi"] ||= { sessions: 0, started: 0, opened: 0, crashed: 0, failed: 0, used: 0, invisible: 0, with_faults: 0 };
    for (const k in e) e[k] += g[k] || 0;
  }
  const cmp = el("div", { class: "grid kpis", style: "margin:4px 0 14px" }, ...Object.entries(ENGINE).map(([k, name]) => {
    const e = byEngine[k];
    if (!e) return kpi(name, "–", "ninguém jogou com ele nesse filtro");
    return kpi(name, `${pct(e.opened, e.sessions)}% abriram`,
      `${fmt(e.sessions)} partidas · ligou ${pct(e.started, e.sessions)}% · caiu ${pct(e.crashed, e.sessions)}%` +
      (e.invisible ? ` · menu invisível ${fmt(e.invisible)}` : "") + ` · ${fmt(e.used)} opções usadas`);
  }));
  top.append(el("h2", { text: "LDR MENU x MENU DO RAFA x Z-ROX", style: "margin-top:12px" }), cmp);
  top.append(sortTable("modmenu", [
    { key: "port", title: "PORT", cell: r => portCell(r.port) },
    { key: "engine", title: "MOD MENU", cell: r => el("b", { text: ENGINE[r.engine] || "MENU DO RAFA" }) },
    { key: "tag", title: "VERSÃO DO MENU", cell: r => el("span", { class: "gpu", text: String(r.tag).replace(/^modmenu-/, "") }) },
    { key: "pcs", title: "PCS", num: true },
    { key: "sessions", title: "PARTIDAS", num: true },
    { key: "started", title: "LIGOU", num: true, value: r => r.started / r.sessions, cell: r => el("span", { class: rateClass(pct(r.started, r.sessions)), text: `${pct(r.started, r.sessions)}%` }) },
    { key: "world_med", title: "ATÉ O MUNDO", num: true, value: r => r.world_med ?? -1,
      cell: r => el("span", { class: "muted", text: r.world_med == null ? "—" : `${String(r.world_med).replace(".", ",")} min` }) },
    { key: "before_world", title: "SAIU ANTES DO MUNDO", num: true, value: r => r.before_world ?? -1,
      cell: r => el("span", { class: "muted", text: r.before_world == null ? "—" : fmt(r.before_world) }) },
    { key: "missed", title: "NO MUNDO E NÃO COMEÇOU", num: true, value: r => r.missed ?? -1,
      cell: r => el("span", { class: r.missed ? "rate-bad" : "muted", text: r.missed == null ? "—" : fmt(r.missed) }) },
    { key: "opened", title: "ABRIU O MENU", num: true, value: r => r.opened / r.sessions, cell: r => `${pct(r.opened, r.sessions)}%` },
    { key: "tried", title: "TENTOU ABRIR", num: true, cell: r => el("span", { class: "muted", text: fmt(r.tried || 0) }) },
    { key: "invisible", title: "MENU INVISÍVEL", num: true, cell: r => el("span", { class: r.invisible ? "rate-bad" : "muted", text: fmt(r.invisible || 0) }) },
    { key: "used", title: "OPÇÕES USADAS", num: true },
    { key: "with_faults", title: "COM ERRO", num: true, cell: r => el("span", { class: r.with_faults ? "rate-warn" : "muted", text: fmt(r.with_faults) }) },
    { key: "crashed", title: "CAIU", num: true, cell: r => el("span", { class: r.crashed ? "rate-bad" : "muted", text: fmt(r.crashed) }) },
    { key: "failed", title: "NÃO ABRIU", num: true, cell: r => el("span", { class: r.failed ? "rate-bad" : "muted", text: fmt(r.failed) }) },
    { key: "diag", title: "DIAGNÓSTICO", num: true },
  ], groups, { key: "sessions", dir: "desc" }));
  const bad = el("div", { class: "card" }, el("h2", { text: "OPÇÕES QUE DERAM ERRO NO JOGO" }),
    el("p", { class: "sub", text: "A opção do menu usada logo antes de uma função do jogo falhar. As que aparecem em vários PCs (ou com o jogo caindo depois) são as primeiras a bloquear ou consertar." }), latestToggle());
  if (!faults.length) bad.append(el("div", { class: "empty", text: "Nenhuma opção deu erro nesse filtro." }));
  else bad.append(sortTable("modmenufaults", [
    { key: "port", title: "PORT", cell: r => portCell(r.port) },
    { key: "engine", title: "MOD MENU", cell: r => ENGINE[r.engine] || "MENU DO RAFA" },
    verCol,
    { key: "option", title: "OPÇÃO", cell: r => el("span", { class: "gpu", text: r.option || "?" }) },
    { key: "native", title: "FUNÇÃO DO JOGO", cell: r => el("span", { class: "muted", text: r.native }) },
    { key: "pcs", title: "PCS", num: true },
    { key: "count", title: "VEZES", num: true },
    { key: "crashed", title: "O JOGO CAIU", num: true, cell: r => el("span", { class: r.crashed ? "rate-bad" : "muted", text: fmt(r.crashed) }) },
  ], faults, { key: "pcs", dir: "desc" }));
  // por que não ligou (só das partidas com o launcher novo, que manda até onde chegou)
  const why = el("div", { class: "card" }, el("h2", { text: "POR QUE NÃO LIGOU" }),
    el("p", { class: "sub", text: "Nas partidas em que o mod menu não ligou: até onde o Carregador do Rafa e o ScriptHook VI chegaram. CURTAS: menos de 3 minutos (muitas vezes a pessoa só fechou antes do jogo carregar)." }), latestToggle());
  if (!extra.stages.length) why.append(el("div", { class: "empty", text: "Ainda sem esse dado (chega com a versão nova do launcher)." }));
  else {
    why.append(sortTable("modmenustages", [
      { key: "port", title: "PORT", cell: r => portCell(r.port) },
      { key: "engine", title: "MOD MENU", cell: r => ENGINE[r.engine] || "MENU DO RAFA" },
      verCol,
      { key: "stage", title: "ONDE PAROU", cell: r => el("div", {}, el("b", { text: mmStage(r.stage)[0] }), el("div", { class: "small muted", text: mmStage(r.stage)[1] })) },
      { key: "count", title: "PARTIDAS", num: true },
      { key: "short", title: "CURTAS", num: true, cell: r => el("span", { class: "muted", text: fmt(r.short) }) },
    ], extra.stages, { key: "count", dir: "desc" }));
    if (extra.notes.length) why.append(el("h2", { text: "MOTIVOS QUE O SCRIPTHOOK VI ESCREVEU", style: "margin-top:16px" }),
      sortTable("modmenunotes", [
        { key: "port", title: "PORT", cell: r => portCell(r.port) },
        { key: "note", title: "MOTIVO", cell: r => el("span", { class: "gpu", text: r.note }) },
        { key: "count", title: "PARTIDAS", num: true },
      ], extra.notes, { key: "count", dir: "desc" }));
  }
  return [kpis, top, viewMenuSamePc(extra.samePc || []), why, bad];
}

// O mod menu pesa no jogo? Os mesmos PCs com o menu ligado e sem o menu (mesmo port, mesmo período).
function viewMenuSamePc(rows) {
  const card = el("div", { class: "card" }, el("h2", { text: "COM E SEM O MOD MENU, NO MESMO PC" }),
    el("p", { class: "sub", text: "Só os PCs que jogaram o port com o mod menu ligado e também sem ele no período. Tira a diferença de PC; ainda mistura versões do port e do launcher. PARTIDAS DE 10 MIN não depende de como cada versão conta as quedas." }));
  if (!rows.length) { card.append(el("div", { class: "empty", text: "Ainda sem PCs que jogaram dos dois jeitos nesse filtro." })); return card; }
  const p = v => v == null ? "–" : `${Math.round(v * 1000) / 10}%`;
  const diff = (a, b, worseIfHigher) => {
    if (a == null || b == null) return el("span", { class: "muted", text: "–" });
    const d = Math.round((a - b) * 1000) / 10;
    const bad = worseIfHigher ? d >= 2 : d <= -2, good = worseIfHigher ? d <= -2 : d >= 2;
    return el("span", { class: bad ? "rate-bad" : good ? "rate-good" : "muted", text: `${d > 0 ? "+" : ""}${d}` });
  };
  card.append(sortTable("modmenusamepc", [
    { key: "port", title: "PORT", cell: r => portCell(r.port) },
    { key: "pcs", title: "PCS", num: true },
    { key: "ws", title: "PARTIDAS COM / SEM", num: true, value: r => r.with.sessions, cell: r => `${fmt(r.with.sessions)} / ${fmt(r.without.sessions)}` },
    { key: "wc", title: "CAIU COM", num: true, value: r => r.with.crashed, cell: r => p(r.with.crashed) },
    { key: "nc", title: "CAIU SEM", num: true, value: r => r.without.crashed, cell: r => p(r.without.crashed) },
    { key: "dc", title: "DIFERENÇA", num: true, value: r => (r.with.crashed ?? 0) - (r.without.crashed ?? 0), cell: r => diff(r.with.crashed, r.without.crashed, true) },
    { key: "wl", title: "10 MIN COM", num: true, value: r => r.with.long10, cell: r => p(r.with.long10) },
    { key: "nl", title: "10 MIN SEM", num: true, value: r => r.without.long10, cell: r => p(r.without.long10) },
    { key: "dl", title: "DIFERENÇA", num: true, value: r => (r.with.long10 ?? 0) - (r.without.long10 ?? 0), cell: r => diff(r.with.long10, r.without.long10, false) },
  ], rows, { key: "pcs", dir: "desc" }));
  return card;
}

function viewErrors(rows) {
  const toggle = el("label", { class: "small muted", style: "display:inline-flex;gap:6px;align-items:center;cursor:pointer" },
    el("input", { type: "checkbox", checked: state.showKnown, onchange: ev => { state.showKnown = ev.target.checked; store.set("showKnown", state.showKnown ? "1" : "0"); render(); } }),
    "mostrar os que o launcher já reconhece (e já explica para a pessoa)");
  // com um port escolhido, os "fechou cedo" e os motivos só dele (o servidor novo manda por port)
  const byPort = state.data.closed_early_by_port || null;
  const mine = state.port !== "all" && byPort ? byPort[state.port] || { total: 0, reasons: {} } : null;
  const early = mine ? mine.total : state.data.closed_early_reports || 0;
  const reasons = Object.entries(mine ? mine.reasons : state.data.closed_early_reasons || {}).sort((a, b) => b[1] - a[1]);
  const portsLine = !mine && byPort
    ? Object.entries(byPort).sort((a, b) => b[1].total - a[1].total).slice(0, 8)
        .map(([p, x]) => `${PORT[p]?.name || p} ${fmt(x.total)}` + (Object.keys(x.reasons).length ? ` (${Object.entries(x.reasons).sort((a, b) => b[1] - a[1]).map(([r, n]) => `${r} ${fmt(n)}`).join(", ")})` : "")).join(" · ")
    : "";
  const card = el("div", { class: "card" }, el("h2", { text: "ERROS" }),
    el("p", { class: "sub", text: "Iguais viram uma linha só. Clique para ver a mensagem inteira e os logs de exemplo." +
      (early ? ` (${fmt(early)} avisos de "fechou logo depois de abrir" não aparecem aqui: sem erro no log, não é erro.)` : "") }),
    reasons.length ? el("p", { class: "sub", text: "Por que fecharam cedo (o que as pessoas responderam): " + reasons.map(([r, n]) => `${r} ${fmt(n)}`).join(" · ") }) : "",
    portsLine ? el("p", { class: "sub", text: "Fechou cedo por port: " + portsLine }) : "",
    toggle);
  if (!rows.length) { card.append(el("div", { class: "empty", text: "Nenhum erro nesse filtro." })); return card; }
  for (const e of rows) {
    const item = el("div", { class: "err" + (state.open.has(e.sig) ? " open" : "") });
    const body = el("div", { class: "err-body" });
    const head = el("div", { class: "err-head", role: "button", tabindex: 0, "aria-expanded": String(state.open.has(e.sig)) },
      el("div", { class: "err-count" }, el("b", { text: fmt(e.recent) }), el("span", { class: "small muted", text: `${fmt(e.pcs)} PCs` })),
      el("div", { class: "err-main" },
        el("div", {}, el("span", { class: "err-kind", text: e.kind }), " ",
          e.known ? el("span", { class: "tag known", text: "✓ conhecido: " + (KNOWN[e.known] || e.known) }) : null, " ",
          Date.now() / 1000 - e.first < 86400 ? el("span", { class: "tag new", text: "novo" }) : null),
        el("div", { class: "err-msg", text: firstLine(e.message) }),
        el("div", { class: "err-meta" },
          ...Object.entries(e.ports).map(([p, n]) => el("span", { class: "tag" }, el("span", { class: "portdot", style: `background:${PORT[p]?.color || "#888"}` }), `${PORT[p]?.name || p}: ${n}`)),
          ...Object.entries(e.versions).slice(0, 3).map(([v, n]) => el("span", { class: "tag", text: `${v || "?"}: ${n}` })),
          el("span", { class: "tag", text: `último ${ago(e.last)}` }))));
    const toggleOpen = () => {
      const open = !state.open.has(e.sig);
      open ? state.open.add(e.sig) : state.open.delete(e.sig);
      item.classList.toggle("open", open);
      head.setAttribute("aria-expanded", String(open));
      if (open && !body.dataset.loaded) fillError(body, e);
    };
    head.addEventListener("click", toggleOpen);
    head.addEventListener("keydown", ev => { if (ev.key === "Enter" || ev.key === " ") { ev.preventDefault(); toggleOpen(); } });
    if (state.open.has(e.sig)) fillError(body, e);
    item.append(head, body);
    card.append(item);
  }
  return card;
}

const HAGS = v => v === true ? "ligado" : v === false ? "desligado" : "?";
/** "Microsoft Windows NT 10.0.22631.0" -> "Windows 11 (build 22631)". */
const winName = os => { const m = /10\.0\.(\d+)/.exec(os || ""); return m ? `Windows ${+m[1] >= 22000 ? 11 : 10} (build ${m[1]})` : os; };
const tops = list => (list || []).map(x => `${x.name} (${x.count})`).join(" · ") || "?";

/** O texto pronto para colar numa issue do port: sem nada da pessoa, só o que ajuda a achar a causa. */
function issueText(e, data) {
  const s = data.summary || {}, l = (data.logs || [])[0] || {}, x = l.extra || {};
  const port = PORT[l.port]?.name || l.port || Object.keys(e.ports)[0] || "?";
  const settings = Object.entries(x.settings || {}).map(([k, v]) => `${k}=${v}`).join(", ");
  const tail = (l.log || "").split("\n").slice(-60).join("\n");
  return [
    `## ${e.kind}: ${firstLine(e.message)}`, "",
    `Relatado pelo Launcher do Rafa (jogadores com o launcher, últimos 30 dias): **${fmt(s.count || e.recent)} vezes em ${fmt(s.pcs || e.pcs)} PCs**.`, "",
    "### Onde acontece",
    `- Versões do port: ${tops(s.versions)}`,
    `- Placas: ${tops(s.gpus)}`,
    `- Drivers: ${tops(s.drivers)}`, "",
    "### Exemplo mais recente",
    `- Port: ${port} ${l.version || ""}`,
    `- Placa: ${l.gpu || "?"}${x.driver ? " · driver " + x.driver : ""}${x.vram ? ` · ${x.vram} GB de VRAM` : ""}`,
    `- Processador: ${x.cpu || "?"} · RAM: ${x.ram ? x.ram + " GB" : "?"} · Memória total (RAM + virtual): ${x.commit_gb ? x.commit_gb + " GB" : "?"}`,
    `- Windows: ${winName(x.os) || "?"} · Agendamento de GPU (HAGS): ${HAGS(x.hags)}`,
    x.minutes != null ? `- Caiu depois de ${Math.round(x.minutes)} min de jogo · Mod menu: ${x.mod_menu ? "ligado" : "desligado"}` : null,
    settings ? `- Opções: ${settings}` : null, "",
    "### Mensagem", "```", (e.message || "").slice(0, 3000), "```",
    tail ? "### Fim do log\n```\n" + tail + "\n```" : null,
  ].filter(v => v !== null).join("\n");
}

function sysBlock(x) {
  if (!x || !Object.keys(x).length) return null;
  const kv = (k, v) => v === undefined || v === null || v === "" ? null : el("span", { class: "tag" }, el("b", { text: k + " " }), String(v));
  return el("div", { class: "err-meta", style: "margin:4px 0" },
    kv("driver", x.driver), kv("VRAM", x.vram && x.vram + " GB"), kv("RAM", x.ram && x.ram + " GB"), kv("memória total", x.commit_gb && x.commit_gb + " GB"),
    kv("CPU", x.cpu), kv("Windows", winName(x.os)), kv("HAGS", x.hags === undefined ? null : HAGS(x.hags)), kv("launcher", x.launcher),
    kv("mod menu", x.mod_menu === undefined ? null : x.mod_menu ? "ligado" : "desligado"), kv("caiu com", x.minutes != null && Math.round(x.minutes) + " min"),
    ...Object.entries(x.settings || {}).slice(0, 12).map(([k, v]) => kv(k, v)));
}

async function fillError(body, e) {
  body.dataset.loaded = "1";
  body.replaceChildren(
    el("pre", { text: e.message }),
    el("div", { class: "small muted", text: "Carregando os detalhes…" }));
  try {
    const r = await fetch(`/api/logs?sig=${encodeURIComponent(e.sig)}`, { credentials: "same-origin" });
    const data = await r.json();
    const logs = Array.isArray(data) ? data : data.logs || [];
    const s = data.summary;
    body.lastChild.remove();
    if (s) body.append(el("div", { class: "small", style: "margin:6px 0" },
      el("div", {}, el("b", { text: "Drivers: " }), tops(s.drivers)),
      el("div", {}, el("b", { text: "Placas (30 dias): " }), tops(s.gpus)),
      el("div", {}, el("b", { text: "Versões: " }), tops(s.versions))));
    const copy = el("button", { type: "button", class: "copybtn", text: "📋 COPIAR PARA O AUTOR DO PORT" });
    copy.addEventListener("click", async ev => {
      ev.stopPropagation();
      try { await navigator.clipboard.writeText(issueText(e, data)); copy.textContent = "✓ Copiado: é só colar na issue do port"; }
      catch { copy.textContent = "Não deu para copiar"; }
      setTimeout(() => { copy.textContent = "📋 COPIAR PARA O AUTOR DO PORT"; }, 3000);
    });
    body.append(copy);
    if (!logs.length) body.append(el("div", { class: "small muted", text: "Sem log guardado (erro conhecido, ou sem log naquela partida)." }));
    for (const l of logs) {
      const det = el("details", {}, el("summary", { class: "small", style: "cursor:pointer;margin-top:6px" },
        `${PORT[l.port]?.name || l.port} ${l.version || ""} · ${l.gpu || "?"}${l.extra?.driver ? " · driver " + l.extra.driver : ""} · ${ago(l.ts)}`),
        sysBlock(l.extra), el("pre", { text: l.log || "(sem log)" }));
      body.append(det);
    }
  } catch {
    body.lastChild.textContent = "Não deu para carregar os detalhes.";
  }
}

// ------------------------------------------------------------------ começo

// filtro de port: um botão que abre a lista (com a cor de cada port)
const portBtn = document.getElementById("portBtn"), portList = document.getElementById("ports");
const setPortsOpen = open => {
  portList.hidden = !open;
  portBtn.setAttribute("aria-expanded", String(open));
  if (open) (portList.querySelector('[aria-pressed="true"]') || portList.firstChild)?.focus();
};
portList.append(...PORTS.map(p => el("button", { type: "button", "data-port": p.key, onclick: () => {
  state.port = p.key; store.set("port", p.key); setPortsOpen(false); portBtn.focus(); render();
} }, el("span", { class: "sw" + (p.color ? "" : " all"), style: p.color ? `background:${p.color}` : null }), p.key === "all" ? "Todos os ports" : p.name)));
portBtn.addEventListener("click", () => setPortsOpen(portList.hidden));
portList.addEventListener("keydown", ev => {
  const items = [...portList.children], i = items.indexOf(document.activeElement);
  const go = n => { ev.preventDefault(); items[(i + n + items.length) % items.length].focus(); };
  if (ev.key === "ArrowDown") go(1); else if (ev.key === "ArrowUp") go(-1);
  else if (ev.key === "ArrowRight") go(i === 0 ? 1 : 2); else if (ev.key === "ArrowLeft") go(-2);
});
document.addEventListener("click", ev => { if (!portList.hidden && !document.getElementById("portPick").contains(ev.target)) setPortsOpen(false); });

// menu de seções: no computador fica do lado; no celular e no tablet vira uma gaveta (botão ☰ no topo)
const navToggle = document.getElementById("navToggle");
const setNavOpen = open => {
  document.body.classList.toggle("nav-open", open);
  navToggle.setAttribute("aria-expanded", String(open));
  if (open) document.querySelector('#nav [aria-current="page"]')?.focus();
};
navToggle.addEventListener("click", () => setNavOpen(!document.body.classList.contains("nav-open")));
document.getElementById("navShade").addEventListener("click", () => setNavOpen(false));
addEventListener("keydown", ev => {
  if (ev.key !== "Escape") return;
  if (!portList.hidden) { setPortsOpen(false); portBtn.focus(); }
  else if (document.body.classList.contains("nav-open")) { setNavOpen(false); navToggle.focus(); }
});
const goTab = tab => {
  const changed = tab !== state.tab;
  state.tab = tab; store.set("tab", tab);
  history.replaceState(null, "", "#" + tab);
  setNavOpen(false);
  hideTip();
  if (changed) scrollTo(0, 0);
  if (state.data) render(); else renderShell();
};
document.querySelectorAll("#nav [data-tab]").forEach(b => b.addEventListener("click", () => goTab(b.dataset.tab)));

// no celular o período sai do topo (não cabe) e vai para a linha dos filtros; volta ao alargar
const period = document.getElementById("period"), narrowQ = matchMedia("(max-width: 640px)");
const placePeriod = () => {
  if (narrowQ.matches) document.getElementById("tools").prepend(period);
  else document.getElementById("refresh").before(period);
};
narrowQ.addEventListener("change", placePeriod);
placePeriod();
period.querySelectorAll("button").forEach(b => b.addEventListener("click", () => { state.days = Number(b.dataset.days); store.set("days", String(state.days)); renderShell(); load(); }));

// voltar ao topo (aparece depois de descer um pouco)
const toTop = document.getElementById("toTop");
let scrollQueued = false;
addEventListener("scroll", () => {
  if (scrollQueued) return;
  scrollQueued = true;
  requestAnimationFrame(() => { scrollQueued = false; toTop.classList.toggle("show", scrollY > 700); });
}, { passive: true });
toTop.addEventListener("click", () => {
  scrollTo({ top: 0, behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
  document.getElementById("pageTitle").focus({ preventScroll: true });
});
document.getElementById("pageTitle").setAttribute("tabindex", "-1");

let typing;
document.getElementById("search").addEventListener("input", ev => { clearTimeout(typing); typing = setTimeout(() => { state.q = ev.target.value; render(); }, 150); });
document.getElementById("refresh").addEventListener("click", load);
addEventListener("hashchange", () => { const t = tabFrom(location.hash); if (t) { state.tab = t; store.set("tab", t); render(); } });
if (location.hash.slice(1) !== state.tab) history.replaceState(null, "", "#" + state.tab);
setInterval(load, 60000); // a cada minuto, sozinho
setInterval(() => { if (state.data) document.getElementById("updated").textContent = `atualizado ${ago(state.data.generated)}`; }, 15000);
renderShell();
live();
load();
