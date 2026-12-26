'use strict';

(() => {
  const SVGNS = 'http://www.w3.org/2000/svg';
  const $ = (sel, el = document) => el.querySelector(sel);
  const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const pct = (v) => Math.round((v || 0) * 100) + '%';
  const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
  const dayKey = (d) => `${d.getFullYear()}-${d.getMonth()}-${d.getDate()}`;

  const UI_LANGS = ['de', 'en', 'ru', 'fr', 'es', 'it', 'pl', 'cs', 'tr', 'ja', 'ko', 'zh'];
  let lang = 'en', dict = {}, fallbackDict = {}, locale = 'en-GB';
  let pluralRules = new Intl.PluralRules('en');

  function t(key, params) {
    let s = dict[key] ?? fallbackDict[key] ?? key;
    if (s && typeof s === 'object') s = s[pluralRules.select(params?.n ?? 0)] ?? s.other ?? '';
    return params ? s.replace(/\{(\w+)\}/g, (m, k) => (params[k] ?? m)) : s;
  }
  const tr = t;

  async function loadDict(code) {
    try {
      const res = await fetch(`lang/${code}.json`);
      return res.ok ? await res.json() : {};
    } catch {
      return {};
    }
  }

  async function setLanguage(code) {
    const [d, f] = await Promise.all([loadDict(code), code === 'en' ? null : loadDict('en')]);
    lang = code;
    dict = d;
    fallbackDict = f || d;
    locale = dict._locale || code;
    pluralRules = new Intl.PluralRules(locale);
    document.documentElement.lang = code;
    applyStatic();
  }

  function applyStatic() {
    document.querySelectorAll('[data-i18n]').forEach((el) => { el.textContent = t(el.dataset.i18n); });
    document.querySelectorAll('[data-i18n-tip]').forEach((el) => { el.dataset.tip = t(el.dataset.i18nTip); });
    document.querySelectorAll('[data-i18n-aria]').forEach((el) => el.setAttribute('aria-label', t(el.dataset.i18nAria)));
    document.querySelectorAll('[data-i18n-ph]').forEach((el) => { el.placeholder = t(el.dataset.i18nPh); });
    document.querySelectorAll('[data-i18n-title]').forEach((el) => { el.dataset.title = t(el.dataset.i18nTitle); });
    const open = document.querySelector('#drawer section[data-panel]:not([hidden])');
    if (open) $('#drawerTitle').textContent = open.dataset.title;
  }

  const fmtRub = (n) => (n ? Math.round(n).toLocaleString(locale) + ' ₽' : '–');
  const fmtTime = (iso) => new Date(iso).toLocaleTimeString(locale, { hour: '2-digit', minute: '2-digit' });
  const fmtDate = (iso) => new Date(iso).toLocaleDateString(locale, { day: '2-digit', month: '2-digit' });
  const fmtCompact = (n) => new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 1 }).format(n);
  function fmtHours(sec) {
    const h = Math.floor(sec / 3600), m = Math.round((sec % 3600) / 60);
    return h ? t('time.hm', { h, m }) : t('time.min', { n: m });
  }
  function fmtDur(sec) {
    sec = Math.max(0, Math.floor(sec));
    const h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
    return (h ? `${h}:${String(m).padStart(2, '0')}` : `${m}`) + ':' + String(s).padStart(2, '0');
  }

  const store = {
    get(key, fallback) {
      try { const v = localStorage.getItem('tlm.' + key); return v == null ? fallback : JSON.parse(v); } catch { return fallback; }
    },
    set(key, value) {
      try { localStorage.setItem('tlm.' + key, JSON.stringify(value)); } catch { }
    },
  };

  const C = {
    pmc: '#00e599', scav: '#ff7800', shared: '#00e4e5', transit: '#c58cff',
    sp_pmc: '#36d17a', sp_scav: '#f0a03c', sp_sniper: '#e8604c', sp_boss: '#ff3b5c',
    lock: '#f2c94c', lever: '#ffe066', weapon: '#9aa4b2', btr: '#3fc1c9',
    hazard: '#ff4d4d', artillery: '#ff9f43', quest: '#ffd166', accent: '#ffd84d',
  };

  const ICON = {
    key: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10.5" fill="#1b212a" stroke="#f2c94c" stroke-width="2"/><circle cx="8.8" cy="12" r="2.8" fill="none" stroke="#f2c94c" stroke-width="2"/><path d="M11.6 12h6.4v2.6M15.4 12v2" fill="none" stroke="#f2c94c" stroke-width="2" stroke-linecap="round"/></svg>',
    lever: '<svg viewBox="0 0 24 24"><rect x="2.5" y="2.5" width="19" height="19" rx="5" fill="#1b212a" stroke="#ffe066" stroke-width="2"/><path d="M13.2 5.5 7.5 13h4l-1 5.5 5.8-7.6h-4z" fill="#ffe066"/></svg>',
    quest: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10" fill="#ffd166" stroke="#14171c" stroke-width="1.6"/><rect x="10.8" y="5.8" width="2.4" height="8.4" rx="1.2" fill="#14171c"/><circle cx="12" cy="17.4" r="1.5" fill="#14171c"/></svg>',
    transit: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10.5" fill="#1b212a" stroke="#c58cff" stroke-width="2"/><path d="M7 12h9m-3.5-4 4 4-4 4" fill="none" stroke="#c58cff" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    spawn: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10" fill="#14171c" stroke="#ffd84d" stroke-width="2"/><path d="M9 18V6.5M9 7h7.5l-2 2.8 2 2.8H9" fill="#ffd84d" stroke="#ffd84d" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    arrow: '<svg viewBox="0 0 32 32"><path d="M16 2 25 26 16 20.5 7 26Z" fill="#ffd84d" stroke="#14171c" stroke-width="2" stroke-linejoin="round"/></svg>',
  };

  const LAYER_GROUPS = [
    { id: 'player', items: [
      { id: 'player', def: true, sym: 'arrow' },
      { id: 'trail', def: true, sym: 'trail' },
    ] },
    { id: 'extracts', items: [
      { id: 'ex_pmc', def: true, color: C.pmc, sym: 'diamond' },
      { id: 'ex_shared', def: true, color: C.shared, sym: 'diamond' },
      { id: 'ex_scav', def: false, color: C.scav, sym: 'diamond' },
      { id: 'transit', def: true, sym: 'transit' },
      { id: 'ex_names', def: true, sym: 'text' },
    ] },
    { id: 'spawns', items: [
      { id: 'sp_pmc', def: false, color: C.sp_pmc, sym: 'badge', glyph: 'person' },
      { id: 'sp_scav', def: false, color: C.sp_scav, sym: 'badge', glyph: 'person' },
      { id: 'sp_sniper', def: false, color: C.sp_sniper, sym: 'badge', glyph: 'crosshair' },
      { id: 'sp_boss', def: true, color: C.sp_boss, sym: 'badge', glyph: 'crown' },
    ] },
    { id: 'loot', items: [
      { id: 'containers', def: false, color: '#b8895a', sym: 'badge', glyph: 'crate', square: true, panel: 'containerPanel' },
      { id: 'loose', def: false, color: '#c58cff', sym: 'badge', glyph: 'gem', panel: 'loosePanel' },
    ] },
    { id: 'places', items: [
      { id: 'locks', def: true, sym: 'key' },
      { id: 'switches', def: true, sym: 'lever' },
      { id: 'btr', def: true, color: C.btr, sym: 'badge', glyph: 'bus' },
      { id: 'weapons', def: false, color: C.weapon, sym: 'badge', glyph: 'rifle' },
      { id: 'hazards', def: true, color: C.hazard, sym: 'hazard' },
      { id: 'artillery', def: false, color: C.artillery, sym: 'zoneDashed' },
      { id: 'quests', def: false, sym: 'quest', panel: 'questPanel' },
      { id: 'labels', def: true, sym: 'text' },
    ] },
  ];
  const ALL_ITEMS = LAYER_GROUPS.flatMap((g) => g.items);

  const enabled = { ...Object.fromEntries(ALL_ITEMS.map((i) => [i.id, i.def])), ...store.get('layers', {}) };
  const filters = {
    minValue: 0, lootSearch: '', lootCats: {}, containerTypes: {}, questMode: 'open', questSearch: '',
    ...store.get('filters', {}),
  };
  const settings = {
    autoMap: true, autoFloor: true, follow: true, style: 'svg', lang: 'auto', sound: true, questView: 'active',
    sceneMap: true, sceneTime: 'auto', sceneWeather: 'auto',
    ...store.get('settings', {}),
  };
  settings.eventCats = { raid: true, time: true, quest: true, flea: true, group: true, ...(settings.eventCats || {}) };
  settings.animSound ??= settings.sound && settings.eventCats.raid !== false;
  const saveFilters = () => store.set('filters', filters);
  const saveSettings = () => store.set('settings', settings);

  const FACTION_COLOR = { pmc: C.pmc, scav: C.scav, shared: C.shared };
  const SPAWN_COLOR = { pmc: C.sp_pmc, scav: C.sp_scav, sniper: C.sp_sniper, boss: C.sp_boss };
  const floorName = (name) => dict['floor.name.' + name] ?? fallbackDict['floor.name.' + name] ?? name;
  const floorShort = (name) => dict['floor.short.' + name] ?? fallbackDict['floor.short.' + name]
    ?? (/^(\d+)/.exec(name)?.[1]) ?? name;
  const VALUE_STEPS = [0, 10000, 25000, 50000, 100000, 200000, 500000];

  let live = null;
  let serverOffset = 0;
  let mapList = [];
  let currentKey = null, loadingKey = null, loadToken = 0;
  let data = null, cfg = null, lmap = null, canvas = null;
  let baseLayer = null, floorLayer = null, svgGroups = [], floor = 'all';
  let playerLayer = null;
  let fitZoom = 0;
  let lastFeedId = null;
  let manualMapFor = null;
  let view = 'map';
  let lobbyDismissedFor = null;
  let raids = null, raidsFor = null, playFor = null;
  let shotHintFor = null, shotHintUntil = 0;
  const timeWarnings = new Set();
  const groups = {};

  function rotate(latLng, deg) {
    if (!latLng.lng && !latLng.lat) return L.latLng(0, 0);
    if (!deg) return latLng;
    const a = (deg * Math.PI) / 180, cos = Math.cos(a), sin = Math.sin(a);
    const x = latLng.lng, y = latLng.lat;
    return L.latLng(x * sin + y * cos, x * cos - y * sin);
  }

  function getCRS(c) {
    const t = c.transform || [1, 0, 1, 0];
    return L.extend({}, L.CRS.Simple, {
      transformation: new L.Transformation(t[0], t[1], t[2] * -1, t[3]),
      projection: L.extend({}, L.Projection.LonLat, {
        project: (ll) => L.Projection.LonLat.project(rotate(ll, c.coordinateRotation)),
        unproject: (pt) => rotate(L.Projection.LonLat.unproject(pt), -(c.coordinateRotation || 0)),
      }),
    });
  }

  const toBounds = (b) => L.latLngBounds([b[0][1], b[0][0]], [b[1][1], b[1][0]]);
  function scaledBounds(b, factor) {
    const cx = (b[0][0] + b[1][0]) / 2, cy = (b[0][1] + b[1][1]) / 2;
    const w = (b[1][0] - b[0][0]) * factor, h = (b[1][1] - b[0][1]) * factor;
    return [[cy - h / 2, cx - w / 2], [cy + h / 2, cx + w / 2]];
  }
  const ll = (p) => [p[2], p[0]];
  const outlineLL = (o) => o.map((v) => [v[1], v[0]]);
  const meta = (p, top, bottom) => ({ x: p[0], y: p[1], z: p[2], top: top ?? undefined, bottom: bottom ?? undefined });

  function popup(title, lines = [], img) {
    return (img ? `<img class="pop-img" src="${esc(img)}" alt="">` : '')
      + `<div class="pop-title">${esc(title)}</div>`
      + lines.filter(Boolean).map((l) => `<div class="pop-sub">${esc(l)}</div>`).join('');
  }

  function dot(p, color, radius, content) {
    const m = L.circleMarker(ll(p), {
      renderer: canvas, radius, color: '#0b0d10', weight: 1, opacity: 0.9,
      fillColor: color, fillOpacity: 0.9, meta: meta(p), base: [0.9, 0.9],
    });
    if (content) m.bindPopup(content, { maxWidth: 320 });
    return m;
  }

  function icon(p, html, cls, size, content, opts = {}) {
    const m = L.marker(ll(p), {
      icon: L.divIcon({ className: `tlm-icon ${cls}`, html, iconSize: [size, size], iconAnchor: [size / 2, size / 2], popupAnchor: [0, -size / 2] }),
      meta: meta(p, opts.top, opts.bottom), zIndexOffset: opts.z || 0, riseOnHover: true, keyboard: false,
    });
    if (content) m.bindPopup(content, { maxWidth: 320 });
    return m;
  }

  function zone(outline, color, content, m, dashed) {
    const pg = L.polygon(outlineLL(outline), {
      color, weight: 1.5, opacity: 0.85, fillColor: color, fillOpacity: 0.12,
      dashArray: dashed ? '5 5' : null, meta: m, base: [0.85, 0.12],
    });
    if (content) pg.bindPopup(content, { maxWidth: 320 });
    return pg;
  }

  const GLYPH = {
    person: '<circle cx="12" cy="8.5" r="3"/><path d="M6 18.5c.7-3.4 3.1-5 6-5s5.3 1.6 6 5"/>',
    crosshair: '<circle cx="12" cy="12" r="5"/><path d="M12 4.5v4M12 15.5v4M4.5 12h4M15.5 12h4"/>',
    crown: '<path d="M5.5 16.5h13l1-8.5-4.5 3.5L12 6l-3 5.5L4.5 8z"/>',
    gem: '<path d="M7.5 6.5h9l3 3.5-7.5 8.5L4.5 10z"/><path d="M4.5 10h15"/>',
    crate: '<rect x="5.5" y="6.5" width="13" height="11" rx="1"/><path d="m5.5 6.5 13 11m0-11-13 11"/>',
    rifle: '<path d="M3.5 10.5h14l3-2v3.5h-5.5l-1.5 3.5h-3l1.5-3.5H3.5z"/>',
    ammo: '<path d="M7 18v-7l1.5-3.5L10 11v7zM11 18v-7l1.5-3.5L14 11v7zM15 18v-7l1.5-3.5L18 11v7z"/>',
    grenade: '<circle cx="11" cy="14" r="4.5"/><path d="M11 9.5V7h3l3-2"/>',
    cross: '<path d="M12 6.5v11M6.5 12h11"/>',
    chip: '<rect x="7.5" y="7.5" width="9" height="9" rx="1"/><path d="M10 4.5v3M14 4.5v3M10 16.5v3M14 16.5v3M4.5 10h3M4.5 14h3M16.5 10h3M16.5 14h3"/>',
    safe: '<rect x="5.5" y="5.5" width="13" height="13" rx="2"/><circle cx="12" cy="12" r="2.8"/>',
    coins: '<ellipse cx="12" cy="8" rx="5.5" ry="2.2"/><path d="M6.5 8v8c0 1.2 2.5 2.2 5.5 2.2s5.5-1 5.5-2.2V8M6.5 12c0 1.2 2.5 2.2 5.5 2.2s5.5-1 5.5-2.2"/>',
    bag: '<rect x="5.5" y="9" width="13" height="9.5" rx="2"/><path d="M9.5 9V7.5a2.5 2.5 0 0 1 5 0V9"/>',
    jacket: '<path d="M9.5 5.5 12 8l2.5-2.5 4 3-1.8 3-1.2-1v8.5h-7v-8.5l-1.2 1-1.8-3z"/>',
    drawer: '<rect x="5.5" y="5.5" width="13" height="13" rx="1"/><path d="M5.5 12h13M10.5 8.8h3M10.5 15.2h3"/>',
    wrench: '<path d="M14.5 5.5a4 4 0 0 0-5 5l-5 5 2 2 5-5a4 4 0 0 0 5-5L14 9l-1.5-1.5z"/>',
    can: '<ellipse cx="12" cy="7.5" rx="5.5" ry="2"/><path d="M6.5 7.5v9c0 1.1 2.5 2 5.5 2s5.5-.9 5.5-2v-9"/>',
    stash: '<circle cx="12" cy="12" r="6.5"/><path d="m9 9 6 6m0-6-6 6"/>',
    skull: '<path d="M7 11a5 5 0 0 1 10 0v2.5l-1.5 1V17h-7v-2.5L7 13.5z"/><path d="M10 11.5h.01M14 11.5h.01"/>',
    bus: '<rect x="4.5" y="7" width="15" height="9" rx="2"/><path d="M4.5 11h15"/><circle cx="8.5" cy="17.5" r="1.3"/><circle cx="15.5" cy="17.5" r="1.3"/>',
    mine: '<circle cx="12" cy="13.5" r="4"/><path d="M12 5.5v3.5M6.6 8.3l2.2 2.2M17.4 8.3l-2.2 2.2M5 13.5h3M16 13.5h3"/>',
    warn: '<path d="M12 5.5 19 18H5z"/><path d="M12 10.5v3.2M12 16h.01"/>',
  };

  const CONTAINER_STYLE = {
    'weapon-box': ['rifle', '#d4a63c'], 'wooden-ammo-box': ['ammo', '#d4a63c'], 'grenade-box': ['grenade', '#9db35e'],
    'wooden-crate': ['crate', '#b8895a'],
    'medcase': ['cross', '#ff6f86'], 'medbag': ['cross', '#ff6f86'], 'medical-supply-crate': ['cross', '#ff6f86'],
    'pc-block': ['chip', '#5cc8ff'], 'technical-supply-crate': ['chip', '#5cc8ff'],
    'safe': ['safe', '#ffd84d'], 'bank-safe': ['safe', '#ffd84d'],
    'cash-register': ['coins', '#ffd84d'], 'bank-cash-register': ['coins', '#ffd84d'],
    'duffle-bag': ['bag', '#9fb86e'], 'plastic-suitcase': ['bag', '#9fb86e'],
    'jacket': ['jacket', '#c4996b'], 'drawer': ['drawer', '#b3a48f'], 'toolbox': ['wrench', '#ff9f43'],
    'ration-supply-crate': ['can', '#7bd389'],
    'buried-barrel-cache': ['stash', '#c58cff'], 'ground-cache': ['stash', '#c58cff'], 'shturmans-stash': ['stash', '#c58cff'],
    'civilian-body': ['skull', '#a7b0bd'], 'dead-scav': ['skull', '#a7b0bd'], 'scav-body': ['skull', '#a7b0bd'],
    'pmc-body': ['skull', '#a7b0bd'], 'lab-technician-body': ['skull', '#a7b0bd'],
  };
  const containerStyle = (t) => CONTAINER_STYLE[t] || ['crate', '#8fb3ff'];

  function badgeSvg(glyph, color, round) {
    const shape = round
      ? `<circle cx="12" cy="12" r="10.5" fill="${color}" stroke="#0b0d10" stroke-width="1.5"/>`
      : `<rect x="1.75" y="1.75" width="20.5" height="20.5" rx="5.5" fill="${color}" stroke="#0b0d10" stroke-width="1.5"/>`;
    return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">${shape}`
      + `<g fill="none" stroke="#0b0d10" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">${GLYPH[glyph]}</g></svg>`;
  }

  const iconCache = new Map();
  function symIcon(glyph, color, round, size) {
    const key = `${glyph}|${color}|${round}|${size}`;
    if (!iconCache.has(key)) {
      iconCache.set(key, L.icon({
        iconUrl: 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(badgeSvg(glyph, color, round)),
        iconSize: [size, size], iconAnchor: [size / 2, size / 2], popupAnchor: [0, -size / 2], className: 'tlm-sym',
      }));
    }
    return iconCache.get(key);
  }

  function sym(p, glyph, color, round, size, content, opts = {}) {
    const m = L.marker(ll(p), {
      icon: symIcon(glyph, color, round, size), meta: meta(p, opts.top, opts.bottom),
      zIndexOffset: opts.z || 0, riseOnHover: true, keyboard: false,
    });
    if (content) m.bindPopup(content, { maxWidth: opts.maxWidth || 320 });
    return m;
  }

  function valueColor(p) {
    if (p >= 500000) return '#ff4d6d';
    if (p >= 200000) return '#ffb020';
    if (p >= 100000) return '#c58cff';
    if (p >= 50000) return '#4da3ff';
    if (p >= 20000) return '#3ddc84';
    return '#8b95a5';
  }

  function extractLayer(faction) {
    const g = L.layerGroup();
    const color = FACTION_COLOR[faction];
    for (const ex of data.extracts) {
      if (ex.faction !== faction) continue;
      const content = popup(ex.name, [
        t('pop.extract', { faction: t('faction.' + faction) }),
        ex.switches?.length ? t('pop.requires', { list: ex.switches.join(', ') }) : null,
        ex.transferItem ? t('pop.cost', { v: ex.transferItem }) : null,
      ]);
      if (ex.outline) zone(ex.outline, color, content, meta(ex.pos, ex.top, ex.bottom), true).addTo(g);
      icon(ex.pos, `<span class="ex-mark" style="--c:${color}"></span><span class="ex-name" style="--c:${color}">${esc(ex.name)}</span>`,
        'tlm-ex', 14, content, { z: 600, top: ex.top, bottom: ex.bottom }).addTo(g);
    }
    return g;
  }

  function transitLayer() {
    const g = L.layerGroup();
    for (const t of data.transits) {
      const content = popup(t.name || 'Transit', [tr('pop.transit')]);
      if (t.outline) zone(t.outline, C.transit, content, meta(t.pos, t.top, t.bottom), true).addTo(g);
      icon(t.pos, ICON.transit, 'tlm-transit', 20, content, { z: 550, top: t.top, bottom: t.bottom }).addTo(g);
    }
    return g;
  }

  const SPAWN_GLYPH = { pmc: 'person', scav: 'person', sniper: 'crosshair', boss: 'crown' };
  const SPAWN_RADIUS = 10;

  function spawnClusters(type) {
    const clusters = [];
    for (const s of data.spawns) {
      if (s.type !== type) continue;
      const key = (s.bosses || []).join('|');
      let c = clusters.find((k) => k.key === key && Math.hypot(k.x - s.pos[0], k.z - s.pos[2]) <= SPAWN_RADIUS);
      if (!c) {
        c = { key, bosses: s.bosses, n: 0, sx: 0, sy: 0, sz: 0, x: 0, z: 0, ymin: Infinity, ymax: -Infinity, zones: new Set() };
        clusters.push(c);
      }
      c.n++;
      c.sx += s.pos[0];
      c.sy += s.pos[1];
      c.sz += s.pos[2];
      c.x = c.sx / c.n;
      c.z = c.sz / c.n;
      c.ymin = Math.min(c.ymin, s.pos[1]);
      c.ymax = Math.max(c.ymax, s.pos[1]);
      if (s.zone) c.zones.add(s.zone);
    }
    return clusters.map((c) => ({ ...c, pos: [c.x, c.sy / c.n, c.z] }));
  }

  function spawnLayer(type) {
    const g = L.layerGroup();
    const label = t('spawn.' + type), color = SPAWN_COLOR[type];
    for (const c of spawnClusters(type)) {
      const title = c.bosses?.length ? c.bosses.join(', ') : label;
      const lines = [c.bosses?.length ? label : null, c.n > 1 ? t('pop.spawnPoints', { n: c.n }) : null, [...c.zones].join(', ')];
      sym(c.pos, SPAWN_GLYPH[type], color, true, type === 'boss' ? 22 : 18, popup(title, lines),
        { top: c.ymax, bottom: c.ymin, z: type === 'boss' ? 100 : 0 }).addTo(g);
    }
    return g;
  }

  function containerLayer() {
    const g = L.layerGroup();
    for (const c of data.containers) {
      if (filters.containerTypes[c.t] === false) continue;
      const [glyph, color] = containerStyle(c.t);
      sym(c.pos, glyph, color, false, 16, popup(data.containerTypes[c.t] || c.t, [t('pop.container')])).addTo(g);
    }
    return g;
  }

  function looseLayer() {
    const g = L.layerGroup();
    const q = filters.lootSearch.trim().toLowerCase();
    const min = +filters.minValue || 0;
    for (const spot of data.loose) {
      const items = [];
      for (const id of spot.items) {
        const it = data.items[id];
        if (it && filters.lootCats[it.c] !== false) items.push({ id, ...it });
      }
      if (!items.length) continue;
      const max = items.reduce((m, i) => Math.max(m, i.p || 0), 0);
      if (max < min) continue;
      let hits = null;
      if (q) {
        hits = items.filter((i) => `${i.n} ${i.s}`.toLowerCase().includes(q));
        if (!hits.length) continue;
      }
      const m = sym(spot.pos, 'gem', hits ? C.accent : valueColor(max), true, hits ? 20 : 15, null, { z: hits ? 200 : 0 });
      m.bindPopup(() => lootPopup(items, hits), { maxWidth: 340 });
      m.addTo(g);
    }
    return g;
  }

  function lootPopup(items, hits) {
    const hitIds = new Set((hits || []).map((i) => i.id));
    const sorted = [...items].sort((a, b) => (hitIds.has(b.id) - hitIds.has(a.id)) || ((b.p || 0) - (a.p || 0))).slice(0, 30);
    return `<div class="pop-title">${esc(t('ly.loose'))}</div>`
      + `<div class="pop-sub">${esc(t('pop.lootItems', { n: items.length }) + (items.length > 30 ? t('pop.lootTop') : ''))}</div>`
      + `<ul class="loot-list">${sorted.map((i) => `<li class="${hitIds.has(i.id) ? 'hit' : ''}">`
        + (i.i ? `<img src="${esc(i.i)}" alt="" loading="lazy">` : '')
        + `<span>${esc(i.n)}</span><span class="price">${fmtRub(i.p)}</span></li>`).join('')}</ul>`;
  }

  function lockLayer() {
    const g = L.layerGroup();
    for (const l of data.locks) {
      const k = data.items[l.key];
      const content = popup(k?.n || t('pop.unknownKey'), [
        l.type ? t('lock.' + l.type) : null,
        k?.p ? t('pop.value', { v: fmtRub(k.p) }) : null,
        l.power ? t('pop.power') : null,
      ], k?.i);
      const stop = keyStops().find((s) => s.locks.includes(l));
      icon(l.pos, ICON.key, 'tlm-lock', 18, () => content + (stop ? keyButton(stop.id) : ''), { z: 300 }).addTo(g);
    }
    return g;
  }

  const SAME_STOP = 15;
  const REACHED = 8;
  const FLOOR_COST = 3;
  const CHECK = '<svg viewBox="0 0 24 24"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>';
  const CROSS = '<svg viewBox="0 0 24 24"><path d="M6 6l12 12M18 6 6 18"/></svg>';
  const stopCache = new WeakMap(), gridCache = new WeakMap();
  let routeLayer = null, routeToken = 0, routeSignature = '', route = null;

  function keyStops() {
    if (stopCache.has(data)) return stopCache.get(data);
    const stops = [];
    for (const l of data.locks) {
      if (!l.key) continue;
      const near = stops.find((s) => s.key === l.key && Math.hypot(s.pos[0] - l.pos[0], s.pos[2] - l.pos[2]) <= SAME_STOP);
      if (near) near.locks.push(l);
      else stops.push({ id: `${l.key}@${Math.round(l.pos[0])},${Math.round(l.pos[2])}`, key: l.key, pos: l.pos, locks: [l] });
    }
    for (const s of stops) {
      const k = data.items[s.key];
      s.name = k?.n || t('pop.unknownKey');
      s.short = k?.s || '';
      s.icon = k?.i;
      let best = 150;
      for (const lb of cfg.labels || []) {
        const d = Math.hypot(lb.position[0] - s.pos[0], lb.position[1] - s.pos[2]);
        if (d < best) {
          best = d;
          s.place = lb.text;
        }
      }
    }
    stops.sort((a, b) => a.name.localeCompare(b.name, locale) || (a.place || '').localeCompare(b.place || '', locale));
    stopCache.set(data, stops);
    return stops;
  }

  function chosenStops() {
    if (!data) return [];
    const ids = new Set(live?.keys?.[data.layout] || []);
    return keyStops().filter((s) => ids.has(s.id));
  }

  const raidTrail = () => (live?.phase === 'raid' ? (live.trail || []).filter((p) => p.mapKey === currentKey) : []);

  function doneStops(stops) {
    const manual = new Set(live?.keysDone || []), trail = raidTrail();
    return new Set(stops.filter((s) => manual.has(s.id) || s.locks.some((l) => trail.some((p) =>
      Math.abs(p.y - l.pos[1]) < 4 && Math.hypot(p.x - l.pos[0], p.z - l.pos[2]) <= REACHED))).map((s) => s.id));
  }

  function keyButton(id) {
    const on = (live?.keys?.[data.layout] || []).includes(id);
    return `<button class="pop-btn ${on ? 'on' : ''}" type="button" data-stop="${esc(id)}">${esc(t(on ? 'keys.remove' : 'keys.add'))}</button>`;
  }

  async function savePlan(ids) {
    if (!live || !data) return;
    const layout = data.layout;
    live.keys = { ...(live.keys || {}), [layout]: ids };
    renderKeys();
    try {
      const res = await post(`/api/keys/plan/${encodeURIComponent(layout)}`, ids);
      if (!res.ok) throw new Error(String(res.status));
    } catch {
      toast(t('err.settings'));
    }
  }

  function toggleStop(id) {
    const ids = live?.keys?.[data.layout] || [];
    savePlan(ids.includes(id) ? ids.filter((i) => i !== id) : [...ids, id]);
  }

  async function markStop(id, done) {
    const set = new Set(live.keysDone || []);
    if (done) set.add(id);
    else set.delete(id);
    live.keysDone = [...set];
    renderKeys();
    try {
      const res = await post('/api/keys/done', { stop: id, done });
      if (!res.ok) throw new Error(String(res.status));
    } catch {
      toast(t('err.settings'));
    }
  }

  function mapFrame() {
    const crs = lmap.options.crs, tf = crs.transformation, b = toBounds(cfg.svgBounds || cfg.bounds);
    const box = L.bounds(crs.latLngToPoint(b.getNorthWest(), 0), crs.latLngToPoint(b.getSouthEast(), 0));
    const ax = Math.abs(tf._a), ay = Math.abs(tf._c), size = box.getSize();
    return {
      width: size.x / ax, height: size.y / ay,
      to: (x, z) => {
        const p = crs.latLngToPoint(L.latLng(z, x), 0);
        return [(p.x - box.min.x) / ax, (p.y - box.min.y) / ay];
      },
      from: ([x, y]) => crs.pointToLatLng(L.point(x * ax + box.min.x, y * ay + box.min.y), 0),
    };
  }

  function walkGrid() {
    if (gridCache.has(data)) return gridCache.get(data);
    const frame = mapFrame(), config = cfg, key = currentKey;
    const hazards = data.hazards.flatMap((h) => h.rings.map((ring) => ring.map(([x, z]) => frame.to(x, z))));
    const job = (async () => {
      let grid = null;
      if (config.svgPath) {
        try {
          const res = await fetch(`/api/svg/${encodeURIComponent(key)}`);
          if (res.ok) grid = await ShturmanRoute.mapGrid(await res.text(), config.svgLayer, frame.width, frame.height, hazards);
        } catch { }
      }
      return { frame, grid: grid || ShturmanRoute.uniformGrid(frame.width, frame.height), fields: new Map() };
    })();
    gridCache.set(data, job);
    return job;
  }

  async function planRoute(from, stops, current) {
    const { frame, grid, fields } = await walkGrid();
    if (!current()) return null;
    const cellOf = (p) => ShturmanRoute.cellAt(grid, ...frame.to(p[0], p[2]));
    const cells = stops.map((s) => cellOf(s.pos)), climb = (a, b) => Math.abs(a[1] - b[1]) * FLOOR_COST;
    const all = keyStops().map((s) => cellOf(s.pos));
    for (const c of cells) {
      if (fields.has(c)) continue;
      fields.set(c, ShturmanRoute.field(grid, c, all));
      await sleep(0);
      if (!current()) return null;
    }
    const first = ShturmanRoute.field(grid, cellOf(from), cells);
    const start = stops.map((s, i) => first.dist[cells[i]] + climb(from, s.pos));
    const between = stops.map((a, i) => stops.map((b, j) => fields.get(cells[i]).dist[cells[j]] + climb(a.pos, b.pos)));
    const seq = ShturmanRoute.order(start, between);
    const legs = seq.map((to, i) => {
      const line = ShturmanRoute.path(grid, i ? fields.get(cells[seq[i - 1]]) : first, cells[to]);
      line[0] = frame.to(...(i ? [stops[seq[i - 1]].pos[0], stops[seq[i - 1]].pos[2]] : [from[0], from[2]]));
      const end = frame.to(stops[to].pos[0], stops[to].pos[2]);
      if (line.length > 1) line[line.length - 1] = end;
      else line.push(end);
      return line;
    });
    const metres = legs.reduce((sum, l) => sum + l.slice(1).reduce((s, p, i) => s + Math.hypot(p[0] - l[i][0], p[1] - l[i][1]), 0), 0);
    const risky = new Set(seq.filter((_, i) => ShturmanRoute.danger(grid, legs[i]) > 2).map((i) => stops[i].id));
    return { risky, ids: seq.map((i) => stops[i].id), legs: legs.map((l) => l.map(frame.from)), metres, walkable: grid.walkable };
  }

  function drawRoute(stops, done) {
    if (routeLayer) routeLayer.remove();
    routeLayer = null;
    if (view !== 'map' || !lmap || !stops.length) return;
    routeLayer = L.layerGroup().addTo(lmap);
    const color = getComputedStyle(document.documentElement).getPropertyValue('--route').trim();
    (route?.legs || []).forEach((leg, i) => {
      L.polyline(leg, { color: '#14171c', weight: i ? 6 : 8, opacity: 0.75, interactive: false }).addTo(routeLayer);
      L.polyline(leg, { color, weight: i ? 3 : 4.5, opacity: i ? 0.75 : 1, dashArray: i ? '9 7' : null, interactive: false }).addTo(routeLayer);
    });
    for (const s of stops) {
      if (done.has(s.id)) continue;
      const n = route ? route.ids.indexOf(s.id) + 1 : 0;
      L.marker(ll(s.pos), {
        icon: L.divIcon({ className: 'tlm-icon key-stop', html: `<span class="key-num">${n || '•'}</span>`, iconSize: [26, 26], iconAnchor: [13, 13], popupAnchor: [0, -13] }),
        zIndexOffset: 2500 - n, keyboard: false,
      }).bindPopup(() => popup(s.name, [s.place ? t('keys.near', { v: s.place }) : null], s.icon) + keyButton(s.id)).addTo(routeLayer);
    }
  }

  function keyRow(s, extra, action) {
    return `<li data-stop="${esc(s.id)}" class="${extra}">${action.before || ''}`
      + (s.icon ? `<img src="${esc(s.icon)}" alt="" loading="lazy">` : '')
      + `<div class="k-text"><div class="k-name">${esc(s.name)}</div>`
      + (route?.risky.has(s.id) ? `<div class="k-sub k-risk">${esc(t('keys.danger'))}</div>` : '')
      + `<div class="k-sub">${esc([s.place ? t('keys.near', { v: s.place }) : null, s.locks.length > 1 ? t('keys.doors', { n: s.locks.length }) : null].filter(Boolean).join(' · '))}</div></div>`
      + `${action.after}</li>`;
  }

  function renderKeyPanel(stops, done) {
    const open = stops.filter((s) => !done.has(s.id));
    $('#keyBadge').textContent = open.length;
    $('#keyBadge').hidden = !open.length;
    $('#keyClear').hidden = !stops.length;
    if (openPanelName !== 'keys') return;
    const rank = (s) => (done.has(s.id) ? 1000 : route ? route.ids.indexOf(s.id) : 0);
    $('#keyRoute').innerHTML = [...stops].sort((a, b) => rank(a) - rank(b)).map((s) => {
      const isDone = done.has(s.id), n = route && !isDone ? route.ids.indexOf(s.id) + 1 : 0;
      return keyRow(s, isDone ? 'done' : '', {
        before: `<span class="key-num ${n ? '' : 'off'}">${isDone ? '✓' : n || '•'}</span>`,
        after: `<button type="button" data-done="${isDone ? 0 : 1}" class="${isDone ? 'on' : ''}" aria-label="${esc(t('keys.done'))}" data-tip="${esc(t('keys.done'))}">${CHECK}</button>`
          + `<button type="button" data-remove aria-label="${esc(t('keys.remove'))}" data-tip="${esc(t('keys.remove'))}">${CROSS}</button>`,
      });
    }).join('');
    const q = $('#keySearch').value.trim().toLowerCase(), chosen = new Set(stops.map((s) => s.id));
    const rest = keyStops().filter((s) => !chosen.has(s.id) && (!q || `${s.name} ${s.short} ${s.place || ''}`.toLowerCase().includes(q)));
    $('#keyList').innerHTML = rest.map((s) => keyRow(s, '', { after: '<span class="k-add">+</span>' })).join('');
    $('#keySearch').hidden = !keyStops().length;
    const note = !keyStops().length ? t('keys.none')
      : !stops.length ? t('keys.pick')
      : !open.length ? t('keys.allDone')
      : !route ? t(raidTrail().length ? 'keys.planning' : 'keys.waiting')
      : t('keys.route', { n: open.length, d: Math.round(route.metres / 10) * 10 }) + (route.walkable ? '' : `\n${t('keys.straight')}`);
    $('#keyNote').textContent = note;
  }

  async function renderKeys() {
    if (!data || !lmap) return;
    const stops = chosenStops(), done = doneStops(stops), trail = raidTrail(), last = trail[trail.length - 1];
    const open = stops.filter((s) => !done.has(s.id));
    const signature = JSON.stringify([currentKey, view, open.map((s) => s.id), last && [last.x, last.y, last.z]]);
    if (signature !== routeSignature) {
      routeSignature = signature;
      const token = ++routeToken, current = () => token === routeToken && !!lmap;
      route = null;
      drawRoute(stops, done);
      if (last && open.length && view === 'map') {
        renderKeyPanel(stops, done);
        let planned = null;
        try {
          planned = await planRoute([last.x, last.y, last.z], open, current);
        } catch (e) {
          console.error(e);
        }
        if (!current() || !planned) return;
        route = planned;
        drawRoute(stops, done);
      }
    }
    renderKeyPanel(stops, done);
  }

  function bindKeys() {
    const onRow = (e) => {
      const li = e.target.closest('[data-stop]'), btn = e.target.closest('button');
      if (!li) return;
      const stop = keyStops().find((s) => s.id === li.dataset.stop);
      if (btn?.dataset.done != null) markStop(li.dataset.stop, btn.dataset.done === '1');
      else if (btn || li.parentElement.id === 'keyList') toggleStop(li.dataset.stop);
      else if (stop) lmap.flyTo(ll(stop.pos), Math.max(lmap.getZoom(), fitZoom + 2), { duration: 0.5 });
    };
    $('#keyRoute').onclick = onRow;
    $('#keyList').onclick = onRow;
    $('#keyClear').onclick = () => savePlan([]);
    $('#keySearch').oninput = () => renderKeyPanel(chosenStops(), doneStops(chosenStops()));
    $('#map').addEventListener('click', (e) => {
      const btn = e.target.closest?.('.pop-btn');
      if (!btn) return;
      toggleStop(btn.dataset.stop);
      lmap.closePopup();
    });
  }

  function switchLayer() {
    const g = L.layerGroup();
    for (const s of data.switches) {
      const content = popup(s.name || t('pop.switch'), [s.activates?.length ? t('pop.activates', { list: s.activates.join(', ') }) : null]);
      icon(s.pos, ICON.lever, 'tlm-switch', 16, content, { z: 200 }).addTo(g);
    }
    return g;
  }

  function weaponLayer() {
    const g = L.layerGroup();
    for (const w of data.weapons) sym(w.pos, 'rifle', C.weapon, true, 18, popup(w.name || t('pop.weapon'), [t('pop.weapon')])).addTo(g);
    return g;
  }

  function btrLayer() {
    const g = L.layerGroup();
    for (const b of data.btrStops) sym(b.pos, 'bus', C.btr, true, 20, popup(t('pop.btrStop'), [b.name]), { z: 300 }).addTo(g);
    return g;
  }

  const HAZARD_ICON_RADIUS = 40;

  function hazardLayer() {
    const g = L.layerGroup();
    const icons = [];
    for (const a of data.hazards) {
      const mine = a.type === 'minefield';
      const known = ['minefield', 'sniper', 'hazard'].includes(a.type);
      const content = popup(t('hazard.' + (known ? a.type : 'hazard')));
      if (a.rings.length) {
        const fill = mine ? 0.6 : 0.07;
        L.polygon(a.rings.map(outlineLL), {
          color: C.hazard, weight: mine ? 1.5 : 1.8, opacity: 0.9, dashArray: mine ? null : '6 5',
          fillColor: C.hazard, fillOpacity: fill, className: mine ? 'hz-mine' : 'hz-zone',
          meta: meta(a.label, a.top, a.bottom), base: [0.9, fill],
        }).bindPopup(content, { maxWidth: 320 }).addTo(g);
      }
      const near = icons.find((i) => i.type === a.type && Math.hypot(i.pos[0] - a.label[0], i.pos[2] - a.label[2]) <= HAZARD_ICON_RADIUS);
      if (!near) icons.push({ type: a.type, pos: a.label, top: a.top, bottom: a.bottom, content, glyph: mine ? 'mine' : 'warn' });
    }
    for (const i of icons) sym(i.pos, i.glyph, C.hazard, true, 18, i.content, { top: i.top, bottom: i.bottom, z: 150 }).addTo(g);
    return g;
  }

  function artilleryLayer() {
    const g = L.layerGroup();
    for (const a of data.artillery) {
      if (a.outline) zone(a.outline, C.artillery, popup(t('pop.artillery'), [t('pop.shelling')]), meta(a.pos), true).addTo(g);
    }
    return g;
  }

  function questLayer() {
    const g = L.layerGroup();
    const q = filters.questSearch.trim().toLowerCase();
    const status = live?.quests || {};
    for (const t of data.quests) {
      const st = status[t.id]?.status;
      if (filters.questMode === 'open' && st === 'completed') continue;
      if (filters.questMode === 'active' && st !== 'started') continue;
      if (filters.questMode === 'kappa' && !t.kappa) continue;
      if (q && !(t.name || '').toLowerCase().includes(q)) continue;
      for (const o of t.objectives) {
        const content = questPopup(t, o, st);
        for (const z of o.zones) {
          if (z.outline) zone(z.outline, C.quest, content, meta(z.pos, z.top, z.bottom)).addTo(g);
          icon(z.pos, ICON.quest, 'tlm-quest', 18, content, { z: 400, top: z.top, bottom: z.bottom }).addTo(g);
        }
        for (const p of o.points) icon(p, ICON.quest, 'tlm-quest', 14, content, { z: 400 }).addTo(g);
      }
    }
    return g;
  }

  function questPopup(t, o, st) {
    const q = t;
    const info = [q.trader, q.level ? tr('quest.level', { n: q.level }) : null, q.kappa ? 'Kappa' : null,
      st ? tr('quest.status', { s: tr('qstatus.' + st) }) : null];
    return `<div class="pop-title">${esc(q.name)}</div>`
      + `<div class="pop-sub">${esc(info.filter(Boolean).join(' · '))}</div>`
      + `<div style="margin-top:6px">${esc(o.desc)}${o.optional ? ` <span class="muted">${esc(tr('common.optional'))}</span>` : ''}</div>`
      + (o.item ? `<div class="pop-sub">${esc(tr('quest.item', { v: o.item }))}</div>` : '')
      + (q.keys?.length ? `<div class="q-keys">${esc(tr('quest.keys', { list: q.keys.join(', ') }))}</div>` : '')
      + bringHtml(q)
      + (q.wiki ? `<div style="margin-top:6px"><a href="${esc(q.wiki)}" target="_blank" rel="noopener">Wiki</a></div>` : '');
  }

  function labelLayer() {
    const g = L.layerGroup();
    for (const lb of cfg.labels || []) {
      const scale = (lb.size || 100) / 100;
      L.marker([lb.position[1], lb.position[0]], {
        icon: L.divIcon({
          className: 'tlm-icon',
          html: `<div class="tlm-label" style="--s:${scale};transform:translate(-50%,-50%) rotate(${lb.rotation || 0}deg)">${esc(lb.text)}</div>`,
          iconSize: [0, 0],
        }),
        interactive: false, keyboard: false,
      }).addTo(g);
    }
    return g;
  }

  const builders = {
    ex_pmc: () => extractLayer('pmc'),
    ex_shared: () => extractLayer('shared'),
    ex_scav: () => extractLayer('scav'),
    transit: transitLayer,
    sp_pmc: () => spawnLayer('pmc'),
    sp_scav: () => spawnLayer('scav'),
    sp_sniper: () => spawnLayer('sniper'),
    sp_boss: () => spawnLayer('boss'),
    containers: containerLayer,
    loose: looseLayer,
    locks: lockLayer,
    switches: switchLayer,
    weapons: weaponLayer,
    btr: btrLayer,
    hazards: hazardLayer,
    artillery: artilleryLayer,
    quests: questLayer,
    labels: labelLayer,
  };

  function rebuild(id) {
    if (!lmap) return;
    if (groups[id]) {
      lmap.removeLayer(groups[id]);
      groups[id] = null;
    }
    if (!enabled[id] || !builders[id] || !data) return;
    const g = builders[id]();
    groups[id] = g;
    g.addTo(lmap);
    applyFloorTo(g);
  }

  function onToggle(id) {
    if (!lmap) return;
    if (id === 'ex_names') lmap.getContainer().classList.toggle('hide-ex-names', !enabled.ex_names);
    else if (id === 'player' || id === 'trail') renderPlayer();
    else if (id !== 'follow') rebuild(id);
    if (id === 'hazards') lmap.getContainer().classList.toggle('hz-off', !enabled.hazards);
  }

  function inRect(b, m) {
    const x1 = Math.min(b[0][0], b[1][0]), x2 = Math.max(b[0][0], b[1][0]);
    const z1 = Math.min(b[0][1], b[1][1]), z2 = Math.max(b[0][1], b[1][1]);
    return m.x >= x1 && m.x <= x2 && m.z >= z1 && m.z <= z2;
  }

  function onExtents(m, extents) {
    const top = m.top ?? m.y, bottom = m.bottom ?? m.y;
    return extents.some((e) => top >= e.height[0] && bottom < e.height[1] && (!e.bounds || e.bounds.some((b) => inRect(b, m))));
  }

  function visibleOnFloor(m) {
    if (floor === 'all' || !m) return true;
    const layers = cfg.layers || [];
    if (floor === 'base') {
      if (layers.some((l) => l.extents && onExtents(m, l.extents))) return false;
      return !cfg.heightRange || onExtents(m, [{ height: cfg.heightRange }]);
    }
    const layer = layers[+floor];
    return !layer?.extents || onExtents(m, layer.extents);
  }

  function applyFloorTo(layer) {
    if (!layer) return;
    if (layer instanceof L.LayerGroup) {
      layer.eachLayer(applyFloorTo);
      return;
    }
    const m = layer.options?.meta;
    if (!m) return;
    const on = visibleOnFloor(m);
    if (layer instanceof L.Marker) {
      layer.setOpacity(on ? 1 : 0.2);
    } else if (layer.setStyle) {
      const [o, f] = layer.options.base || [1, 0.2];
      layer.setStyle({ opacity: on ? o : o * 0.2, fillOpacity: on ? f : f * 0.2 });
    }
  }

  function detectFloor(m) {
    const layers = cfg.layers || [];
    for (let i = 0; i < layers.length; i++) {
      if (layers[i].extents && onExtents(m, layers[i].extents)) return String(i);
    }
    return 'base';
  }

  function setFloor(value) {
    floor = value;
    markFloorBar();
    applyFloor();
  }

  function buildFloorBar() {
    const layers = cfg.layers || [];
    const bar = $('#floorBar');
    bar.hidden = layers.length === 0;
    bar.innerHTML = `<button class="auto" data-floor="auto" data-tip="${esc(t('floor.autoTip'))}">${esc(t('floor.auto'))}</button><hr>`
      + `<button data-floor="all" data-tip="${esc(t('floor.allTip'))}">${esc(t('floor.all'))}</button>`
      + `<button data-floor="base" data-tip="${esc(t('floor.baseTip'))}">${esc(t('floor.base'))}</button>`
      + layers.map((l, i) => `<button data-floor="${i}" data-tip="${esc(floorName(l.name))}">${esc(floorShort(l.name))}</button>`).join('');
    floor = 'all';
    markFloorBar();
  }

  function markFloorBar() {
    const bar = $('#floorBar');
    bar.querySelectorAll('[data-floor]').forEach((b) => {
      if (b.dataset.floor === 'auto') b.classList.toggle('on', settings.autoFloor);
      else b.classList.toggle('active', b.dataset.floor === floor);
    });
  }

  function applyFloor() {
    if (!lmap) return;
    const layers = cfg.layers || [];
    const selected = floor === 'all' || floor === 'base' ? null : layers[+floor];
    for (const g of svgGroups) {
      const isBase = g.id === cfg.svgLayer || g.dataset?.keepWithGroup === cfg.svgLayer;
      g.classList.toggle('hidden-layer', !isBase && !(selected && g.id === selected.svgLayer));
      g.classList.toggle('dim-layer', isBase && !!selected);
    }
    if (floorLayer) {
      lmap.removeLayer(floorLayer);
      floorLayer = null;
    }
    if (baseLayer instanceof L.TileLayer) {
      baseLayer.setOpacity(selected ? 0.35 : 1);
      if (selected?.tilePath) floorLayer = L.tileLayer(selected.tilePath, tileOptions(toBounds(cfg.bounds))).addTo(lmap);
    }
    for (const id in groups) applyFloorTo(groups[id]);
    applyFloorTo(playerLayer);
  }

  const tileOptions = (bounds) => ({ tileSize: cfg.tileSize || 256, bounds, maxZoom: lmap.getMaxZoom(), maxNativeZoom: cfg.maxZoom, noWrap: true });

  function createBaseLayer(bounds) {
    const hasSvg = !!cfg.svgPath, hasTiles = !!cfg.tilePath;
    const style = hasSvg && (!hasTiles || settings.style !== 'tile') ? 'svg' : 'tile';
    $('#styleRow').hidden = !(hasSvg && hasTiles);
    document.querySelectorAll('input[name=style]').forEach((r) => { r.checked = r.value === style; });
    if (style === 'tile') {
      baseLayer = L.tileLayer(cfg.tilePath, tileOptions(bounds)).addTo(lmap);
      return;
    }
    const svgEl = document.createElementNS(SVGNS, 'svg');
    svgEl.setAttribute('xmlns', SVGNS);
    baseLayer = L.svgOverlay(svgEl, cfg.svgBounds ? toBounds(cfg.svgBounds) : bounds, { interactive: false, pane: 'basemap' }).addTo(lmap);
    const key = currentKey;
    fetch(`/api/svg/${encodeURIComponent(key)}`)
      .then((r) => (r.ok ? r.text() : Promise.reject(new Error(String(r.status)))))
      .then((text) => {
        if (key !== currentKey) return;
        svgEl.innerHTML = text;
        const inner = svgEl.children[0];
        if (!inner) return;
        if (inner.getAttribute('viewBox')) svgEl.setAttribute('viewBox', inner.getAttribute('viewBox'));
        svgGroups = [...inner.children].filter((c) => c.nodeName === 'g' && c.id);
        svgEl.querySelectorAll('g[id]').forEach((el) => {
          if (/^(mines?(-\d+)?|minefield|sniper|danger)$/i.test(el.id)) el.classList.add('basemap-hazard');
        });
        applyFloor();
      })
      .catch(() => toast(t('err.svg')));
  }

  function updateLabelScale() {
    if (!lmap) return;
    const z = lmap.getZoom() - (cfg.minZoom ?? 1);
    const px = Math.max(8, Math.min(30, 9 * Math.pow(1.45, z)));
    lmap.getContainer().style.setProperty('--label-scale', px + 'px');
    lmap.getContainer().classList.toggle('zoom-far', lmap.getZoom() < fitZoom + 1);
  }

  function createMap() {
    if (lmap) {
      lmap.remove();
      lmap = null;
    }
    for (const k of Object.keys(groups)) delete groups[k];
    playerLayer = null;
    floorLayer = null;
    svgGroups = [];
    const bounds = toBounds(cfg.bounds);
    lmap = L.map('map', {
      crs: getCRS(cfg),
      minZoom: cfg.minZoom ?? 1,
      maxZoom: Math.max(7, cfg.maxZoom || 6),
      zoomControl: false,
      zoomSnap: 0.25,
      zoomDelta: 0.5,
      wheelPxPerZoomLevel: 90,
      maxBounds: scaledBounds(cfg.bounds, 1.5),
      maxBoundsViscosity: 0.7,
    });
    L.control.zoom({ position: 'bottomright', zoomInTitle: t('map.zoomIn'), zoomOutTitle: t('map.zoomOut') }).addTo(lmap);
    lmap.attributionControl.addAttribution(`<a href="https://tarkov.dev" target="_blank" rel="noopener">tarkov.dev</a>${cfg.author ? ' · ' + esc(t('map.author', { v: cfg.author })) : ''}`);
    canvas = L.canvas({ padding: 0.4 });
    lmap.createPane('basemap').style.zIndex = 250;
    routeLayer = null;
    routeSignature = '';
    createBaseLayer(bounds);
    lmap.fitBounds(bounds);
    fitZoom = lmap.getZoom();
    lmap.getContainer().classList.toggle('hide-ex-names', !enabled.ex_names);
    lmap.getContainer().classList.toggle('hz-off', !enabled.hazards);
    lmap.on('zoomend', updateLabelScale);
    updateLabelScale();
  }

  function renderAll() {
    createMap();
    buildFloorBar();
    updateCounts();
    buildContainerPanel();
    buildLoosePanel();
    buildQuestPanel();
    renderBosses();
    renderMapQuests();
    for (const id of Object.keys(builders)) rebuild(id);
    renderPlayer();
    renderLobby();
    renderKeys();
  }

  const mode = () => live?.gameMode || 'regular';

  async function errorText(res) {
    try {
      const body = await res.json();
      return body.detail || body.title || res.statusText;
    } catch {
      return `${res.status} ${res.statusText}`;
    }
  }

  async function loadMapList() {
    showLoading(t('load.maps'));
    for (let attempt = 1; ; attempt++) {
      try {
        const res = await fetch(`/api/maps?lang=${encodeURIComponent(settings.lang)}&mode=${mode()}`);
        if (!res.ok) throw new Error(await errorText(res));
        mapList = await res.json();
        break;
      } catch (e) {
        toast(t('err.mapsRetry', { msg: e.message }));
        await sleep(Math.min(30000, 3000 * attempt));
      }
    }
    $('#mapPicker').innerHTML = mapList.map((m) => `<option value="${esc(m.key)}">${esc(m.name)}</option>`).join('');
    if (currentKey) $('#mapPicker').value = currentKey;
    hideLoading();
  }

  async function loadMap(key) {
    if (!key) return;
    const token = ++loadToken;
    loadingKey = key;
    showLoading(t('load.map', { name: mapList.find((m) => m.key === key)?.name || t('common.map') }));
    try {
      const res = await fetch(`/api/map/${encodeURIComponent(key)}?lang=${encodeURIComponent(settings.lang)}&mode=${mode()}`);
      if (!res.ok) throw new Error(await errorText(res));
      const json = await res.json();
      if (token !== loadToken) return;
      data = json;
      cfg = json.config;
      currentKey = key;
      store.set('map', key);
      $('#mapPicker').value = key;
      renderAll();
      renderScene();
    } catch (e) {
      if (token === loadToken) toast(t('err.map', { msg: e.message }));
    } finally {
      if (token === loadToken) {
        hideLoading();
        loadingKey = null;
      }
    }
  }

  async function reloadAll() {
    await loadMapList();
    await loadMap(currentKey || store.get('map', 'customs'));
  }

  const subLabel = (panel, open) => `${t('sub.' + panel)} ${open ? '▴' : '▾'}`;

  function legendSymbol(it) {
    switch (it.sym) {
      case 'diamond': return `<i class="sym-diamond" style="--c:${it.color}"></i>`;
      case 'badge': return badgeSvg(it.glyph, it.color, !it.square);
      case 'zone': return `<i class="sym-zone" style="--c:${it.color}"></i>`;
      case 'hazard': return `<i class="sym-zone hatched" style="--c:${it.color}"></i>`;
      case 'zoneDashed': return `<i class="sym-zone dashed" style="--c:${it.color}"></i>`;
      case 'trail': return '<i class="sym-trail"></i>';
      case 'text': return '<i class="sym-text">Aa</i>';
      case 'arrow': return ICON.arrow;
      case 'transit': return ICON.transit;
      case 'key': return ICON.key;
      case 'lever': return ICON.lever;
      case 'quest': return ICON.quest;
      default: return '';
    }
  }

  function renderLayerPanel() {
    $('#layers').innerHTML = LAYER_GROUPS.map((g) => {
      const subs = g.items.filter((it) => it.panel);
      return `<div class="layer-group"><h3>${esc(t('lg.' + g.id))}</h3><div class="legend">${g.items.map((it) => `
          <label class="lg-row">
            <input type="checkbox" data-layer="${it.id}" ${enabled[it.id] ? 'checked' : ''}>
            <span class="lg-sym">${legendSymbol(it)}</span>
            <span class="lg-name">${esc(t('ly.' + it.id))}</span><span class="count" data-count="${it.id}"></span>
          </label>`).join('')}</div>
        ${subs.map((it) => `<button class="link-btn sub-toggle" data-sub="${it.panel}" ${enabled[it.id] ? '' : 'hidden'}>${esc(subLabel(it.panel, false))}</button>
          <div class="sub" id="${it.panel}" hidden></div>`).join('')}</div>`;
    }).join('');
  }

  function renderMapPanels() {
    if (!data) return;
    updateCounts();
    buildContainerPanel();
    buildLoosePanel();
    buildQuestPanel();
  }

  function buildLayerPanel() {
    const root = $('#layers');
    renderLayerPanel();
    root.addEventListener('change', (e) => {
      const id = e.target.dataset?.layer;
      if (!id) return;
      enabled[id] = e.target.checked;
      store.set('layers', enabled);
      const item = ALL_ITEMS.find((i) => i.id === id);
      if (item?.panel) {
        root.querySelector(`[data-sub="${item.panel}"]`).hidden = !enabled[id];
        if (!enabled[id]) $('#' + item.panel).hidden = true;
      }
      onToggle(id);
    });
    root.addEventListener('click', (e) => {
      const btn = e.target.closest('[data-sub]');
      if (!btn) return;
      const sub = $('#' + btn.dataset.sub);
      sub.hidden = !sub.hidden;
      btn.textContent = subLabel(btn.dataset.sub, !sub.hidden);
    });
  }

  function updateCounts() {
    const byFaction = (f) => data.extracts.filter((e) => e.faction === f).length;
    const bySpawn = (t) => spawnClusters(t).length;
    const counts = {
      ex_pmc: byFaction('pmc'), ex_shared: byFaction('shared'), ex_scav: byFaction('scav'), transit: data.transits.length,
      sp_pmc: bySpawn('pmc'), sp_scav: bySpawn('scav'), sp_sniper: bySpawn('sniper'), sp_boss: bySpawn('boss'),
      containers: data.containers.length, loose: data.loose.length, locks: data.locks.length,
      switches: data.switches.length, weapons: data.weapons.length, btr: data.btrStops.length,
      hazards: data.hazards.length, artillery: data.artillery.length, quests: data.quests.length,
      labels: (cfg.labels || []).length,
    };
    document.querySelectorAll('[data-count]').forEach((el) => {
      const n = counts[el.dataset.count];
      el.textContent = n == null ? '' : n;
      el.closest('.lg-row').classList.toggle('empty', n === 0);
    });
  }

  function buildContainerPanel() {
    const el = $('#containerPanel');
    const counts = {};
    for (const c of data.containers) counts[c.t] = (counts[c.t] || 0) + 1;
    const types = Object.keys(counts).sort((a, b) => (data.containerTypes[a] || a).localeCompare(data.containerTypes[b] || b, locale));
    el.innerHTML = `<div class="sub-actions"><button class="text-btn" data-all="1">${esc(t('common.all'))}</button>`
      + `<button class="text-btn" data-all="0">${esc(t('common.none'))}</button></div>`
      + `<div class="sub-list">${types.map((t) => `<label><input type="checkbox" data-ctype="${esc(t)}" ${filters.containerTypes[t] === false ? '' : 'checked'}>`
        + `<span class="sub-sym">${badgeSvg(...containerStyle(t), false)}</span>`
        + `${esc(data.containerTypes[t] || t)}<span class="count">${counts[t]}</span></label>`).join('')}</div>`;
    el.onchange = (e) => {
      const t = e.target.dataset?.ctype;
      if (!t) return;
      filters.containerTypes[t] = e.target.checked;
      saveFilters();
      rebuild('containers');
    };
    el.onclick = (e) => {
      const all = e.target.dataset?.all;
      if (all == null) return;
      for (const t of types) filters.containerTypes[t] = all === '1';
      saveFilters();
      buildContainerPanel();
      rebuild('containers');
    };
  }

  function buildLoosePanel() {
    const el = $('#loosePanel');
    const catCounts = {};
    for (const spot of data.loose) {
      const seen = new Set();
      for (const id of spot.items) {
        const c = data.items[id]?.c;
        if (c && !seen.has(c)) {
          seen.add(c);
          catCounts[c] = (catCounts[c] || 0) + 1;
        }
      }
    }
    const cats = Object.keys(catCounts).sort((a, b) => catCounts[b] - catCounts[a]);
    el.innerHTML = `
      <label class="field"><span>${esc(t('loot.search'))}</span>
        <input type="search" id="lootSearch" placeholder="${esc(t('loot.searchPh'))}" value="${esc(filters.lootSearch)}"></label>
      <label class="field"><span>${esc(t('loot.minValue'))}</span>
        <select id="minValue">${VALUE_STEPS.map((v) => `<option value="${v}" ${+filters.minValue === v ? 'selected' : ''}>${esc(v ? t('loot.from', { v: fmtRub(v) }) : t('loot.any'))}</option>`).join('')}</select></label>
      <div class="sub-actions"><button class="text-btn" data-all="1">${esc(t('loot.allCats'))}</button><button class="text-btn" data-all="0">${esc(t('common.none'))}</button></div>
      <div class="sub-list">${cats.map((c) => `<label><input type="checkbox" data-cat="${esc(c)}" ${filters.lootCats[c] === false ? '' : 'checked'}>`
        + `${esc(data.lootCategories[c] || c)}<span class="count">${catCounts[c]}</span></label>`).join('')}</div>
      <div class="sub-note">${esc(t('loot.note'))}</div>`;
    let timer;
    $('#lootSearch', el).oninput = (e) => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        filters.lootSearch = e.target.value;
        saveFilters();
        rebuild('loose');
      }, 250);
    };
    $('#minValue', el).onchange = (e) => {
      filters.minValue = +e.target.value;
      saveFilters();
      rebuild('loose');
    };
    el.onchange = (e) => {
      const c = e.target.dataset?.cat;
      if (!c) return;
      filters.lootCats[c] = e.target.checked;
      saveFilters();
      rebuild('loose');
    };
    el.onclick = (e) => {
      const all = e.target.dataset?.all;
      if (all == null) return;
      for (const c of cats) filters.lootCats[c] = all === '1';
      saveFilters();
      buildLoosePanel();
      rebuild('loose');
    };
  }

  function buildQuestPanel() {
    const el = $('#questPanel');
    const known = Object.values(live?.quests || {});
    const active = known.filter((q) => q.status === 'started').length;
    const done = known.filter((q) => q.status === 'completed').length;
    el.innerHTML = `
      <label class="field"><span>${esc(t('qp.show'))}</span>
        <select id="questMode">${['all', 'open', 'active', 'kappa'].map((m) => `<option value="${m}">${esc(t('qp.' + m))}</option>`).join('')}</select></label>
      <label class="field"><span>${esc(t('qp.search'))}</span>
        <input type="search" id="questSearch" value="${esc(filters.questSearch)}" placeholder="${esc(t('qp.searchPh'))}"></label>
      <div class="sub-note">${esc(t('qp.note', { active, done }))}</div>`;
    const modeSel = $('#questMode', el);
    modeSel.value = filters.questMode;
    modeSel.onchange = () => {
      filters.questMode = modeSel.value;
      saveFilters();
      rebuild('quests');
    };
    let timer;
    $('#questSearch', el).oninput = (e) => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        filters.questSearch = e.target.value;
        saveFilters();
        rebuild('quests');
      }, 250);
    };
  }

  function renderBosses() {
    const merged = new Map();
    for (const b of data.bosses || []) {
      const cur = merged.get(b.id) || { name: b.name, chance: 0, locations: new Map(), escorts: b.escorts || [] };
      cur.chance = Math.max(cur.chance, b.chance || 0);
      for (const l of b.locations || []) {
        if (l.name) cur.locations.set(l.name, Math.max(cur.locations.get(l.name) || 0, l.chance || 0));
      }
      merged.set(b.id, cur);
    }
    const list = [...merged.values()].sort((a, b) => b.chance - a.chance);
    $('#bossList').innerHTML = (list.length
      ? list.map((b) => `<li><b>${esc(b.name)}</b><span class="pct">${pct(b.chance)}</span><div class="muted">`
        + [...b.locations].map(([n, c]) => esc(n) + (c && c < 1 ? ` (${pct(c)})` : '')).join(' · ')
        + (b.escorts.length ? '<br>' + esc(t('boss.escorts', { list: b.escorts.map((e) => e.name + (e.amount ? ' ×' + e.amount : '')).join(', ') })) : '')
        + '</div></li>').join('')
      : `<li class="muted">${esc(t('boss.none'))}</li>`);
  }

  function questsForMap(onlyActive) {
    if (!data) return [];
    const status = live?.quests || {};
    return data.quests.filter((t) => {
      const st = status[t.id]?.status;
      return onlyActive ? st === 'started' : st !== 'completed';
    });
  }

  function bringHtml(q) {
    if (!q.bring?.length) return '';
    return `<div class="q-bring"><span class="q-bring-label">${esc(t('bring.label'))}</span>${q.bring.map((n) => {
      const tip = `${n.options.map((o) => o.name).join(t('bring.or'))} · ${t('bring.' + n.kind)}${n.count > 1 ? ` · ${n.count}×` : ''}`;
      const shown = n.options.slice(0, 3);
      return `<span class="bring" data-tip="${esc(tip)}">`
        + shown.map((o) => (o.icon ? `<img src="${esc(o.icon)}" alt="" loading="lazy">` : `<i>${esc((o.name || '?').slice(0, 2))}</i>`)).join('')
        + (n.options.length > shown.length ? `<b>+${n.options.length - shown.length}</b>` : '')
        + (n.count > 1 ? `<b>${n.count}×</b>` : '')
        + '</span>';
    }).join('')}</div>`;
  }

  function objectiveText(o) {
    let text = o.desc || o.type;
    if (o.count > 1 && !/\d/.test(text)) text += ` (${o.count}×)`;
    if (o.fir) text += ' · FiR';
    return text;
  }

  function renderMapQuests() {
    const list = $('#mapQuests');
    if (!data) {
      list.innerHTML = '';
      return;
    }
    const onlyActive = settings.questView === 'active';
    const quests = questsForMap(onlyActive);
    $('#questCount').textContent = quests.length ? `(${quests.length})` : '';
    const activeCount = onlyActive ? quests.length : questsForMap(true).length;
    $('#questBadge').textContent = activeCount;
    $('#questBadge').hidden = activeCount === 0;
    const note = live?.unknownQuests ? `<li class="q-note">${esc(t('mq.unknown', { n: live.unknownQuests }))}</li>` : '';
    if (!quests.length) {
      list.innerHTML = `<li class="q-empty">${esc(t(onlyActive ? 'mq.noneActive' : 'mq.noneOpen'))}</li>${note}`;
      return;
    }
    list.innerHTML = note + quests.map((q) => `<li>
        <div class="q-name">${esc(q.name)}</div>
        <div class="q-info">${esc([q.trader, q.level ? t('quest.level', { n: q.level }) : null, q.kappa ? 'Kappa' : null].filter(Boolean).join(' · '))}</div>
        ${q.keys?.length ? `<div class="q-keys">${esc(t('quest.keys', { list: q.keys.join(', ') }))}</div>` : ''}
        ${bringHtml(q)}
        <ul class="q-obj">${q.objectives.map((o, i) => {
          const hasLoc = o.zones.length || o.points.length;
          return `<li class="${hasLoc ? 'loc' : ''}" ${hasLoc ? `data-q="${esc(q.id)}" data-o="${i}" title="${esc(t('mq.showOnMap'))}"` : ''}>`
            + `${esc(objectiveText(o))}${o.optional ? ` <span class="opt">${esc(t('common.optional'))}</span>` : ''}</li>`;
        }).join('')}</ul>
      </li>`).join('');
  }

  function focusObjective(questId, index) {
    const t = data?.quests.find((q) => q.id === questId);
    const o = t?.objectives[index];
    if (!o || !lmap) return;
    const latlngs = [];
    for (const z of o.zones) {
      if (z.outline) latlngs.push(...outlineLL(z.outline));
      else latlngs.push(ll(z.pos));
    }
    for (const p of o.points) latlngs.push(ll(p));
    if (!latlngs.length) return;
    if (!enabled.quests) {
      enabled.quests = true;
      store.set('layers', enabled);
      document.querySelector('[data-layer=quests]').checked = true;
      document.querySelector('[data-sub=questPanel]').hidden = false;
      rebuild('quests');
    }
    const bounds = L.latLngBounds(latlngs);
    lmap.flyToBounds(bounds.pad(0.6), { maxZoom: Math.min(lmap.getMaxZoom(), (cfg.maxZoom || 5) + 1), duration: 0.6 });
    const ring = L.layerGroup(latlngs.slice(0, 40).map((p) => L.circleMarker(p, { radius: 14, className: 'focus-ring', interactive: false }))).addTo(lmap);
    setTimeout(() => lmap && lmap.removeLayer(ring), 5000);
    if (isMobile()) openPanel(null);
  }

  let squad = [], squadKey = '', lobbyGroupHtml = '';

  const gearTile = (i, cls = '') => {
    const title = [i.name || i.shortName, i.armorClass ? t('squad.class', { n: i.armorClass }) : null, i.ammo ? `${i.rounds} × ${i.ammo}` : null].filter(Boolean).join(' · ');
    const src = cls ? i.image || i.icon : i.icon;
    return `<span class="gear-tile ${cls}" title="${esc(title)}">${src ? `<img src="${esc(src)}" alt="" loading="lazy">` : ''}<i>${esc(i.shortName || '?')}</i>`
      + (i.armorClass ? `<b class="g-class">${i.armorClass}</b>` : '')
      + (i.count > 1 ? `<b>${esc(i.count >= 10000 ? fmtCompact(i.count) : i.count)}</b>` : '') + '</span>';
  };

  const gearItems = (items) => items.map((i) => i.items
    ? `<span class="gear-case">${gearTile(i)}${gearItems(i.items)}</span>` : gearTile(i)).join('');

  function gearHtml(g, name) {
    const bags = g.bags.filter((b) => b.items.length);
    return `${g.warnings.length ? `<div class="gear-warn">${g.warnings.map((w) => `<span>${esc(t('squad.warn.' + w))}</span>`).join('')}</div>` : ''}
      <div class="gear-weapons">${g.weapons.map((i) => gearTile(i, i.slot === 'Scabbard' ? 'melee' : 'wide')).join('')}</div>
      <div class="gear-worn">${g.worn.map((i) => gearTile(i, 'worn')).join('')}</div>
      ${g.ammo.length ? `<div class="gear-ammo">${g.ammo.map((a) => `<span title="${esc(`${a.name} · ${t('squad.pen', { n: a.penetration })}`)}">${a.icon ? `<img src="${esc(a.icon)}" alt="" loading="lazy">` : ''}<b>${a.count}</b> ${esc(a.shortName || a.name || '?')}</span>`).join('')}</div>` : ''}
      ${bags.length ? `<details class="gear-bags" data-member="${esc(name)}"><summary>${esc(t('squad.contents'))}</summary>${bags.map((b) => `<h4>${esc(t('squad.bag.' + b.slot))}</h4><div class="gear-items">${gearItems(b.items)}</div>`).join('')}</details>` : ''}`;
  }

  const memberHtml = (m) => `<div class="member${m.gear ? ' has-gear' : ''}">
      <div class="m-head"><div><div class="m-name">${m.leader ? '★ ' : ''}${esc(m.name || t('common.unknown'))}</div>
        <div class="m-info">${esc([m.level ? t('lobby.level', { n: m.level }) : null, m.side ? m.side.toUpperCase() : null].filter(Boolean).join(' · '))}</div></div>
        ${m.gear ? `<div class="m-value" title="${esc(t('squad.valueTip'))}">${esc(fmtCompact(m.gear.value))} ₽</div>` : ''}</div>
      <div class="m-ready ${m.ready ? 'yes' : 'no'}">${esc(t(m.ready ? 'lobby.ready' : 'lobby.notReady'))}${m.gear ? `<span class="muted"> · ${esc(t('squad.asOf', { time: fmtTime(m.gear.time) }))}</span>` : ''}</div>
      ${m.gear ? gearHtml(m.gear, m.name) : `<div class="m-info">${esc(t('squad.wait'))}</div>`}
    </div>`;

  async function loadSquad() {
    const members = live?.group?.members || [];
    const key = JSON.stringify([members.map((m) => [m.name, m.gear]), live?.dataStatus, settings.lang, live?.gameLanguage]);
    if (key === squadKey) return;
    squadKey = key;
    if (!members.some((m) => m.gear)) {
      squad = [];
      return;
    }
    try {
      const list = await (await fetch(`/api/squad?lang=${encodeURIComponent(settings.lang)}`)).json();
      if (key !== squadKey) return;
      squad = list;
      renderLobby();
    } catch {
      squadKey = '';
    }
  }

  document.addEventListener('error', (e) => {
    if (e.target.tagName === 'IMG' && e.target.closest?.('.gear-tile, .gear-ammo')) e.target.remove();
  }, true);

  function renderLobby() {
    renderDebrief();
    const el = $('#lobby');
    const searching = live && (live.phase === 'matching' || live.phase === 'starting');
    if (!searching || lobbyDismissedFor === raidKey() || view !== 'map') {
      el.hidden = true;
      return;
    }
    el.hidden = false;
    const g = live.group || {};
    const mapKey = live.mapKey || g.mapKey;
    const mapName = live.mapName || mapList.find((m) => m.key === mapKey)?.name || t('lobby.mapUnknown');
    $('#lobbyPhase').textContent = t(live.phase === 'matching' ? 'lobby.searching' : 'lobby.loading');
    $('#lobbyMap').textContent = mapName;

    const meta = [];
    const side = live.raidSide || (g.side ? (g.side.toLowerCase() === 'savage' ? 'scav' : 'pmc') : null);
    if (side) meta.push([t('lobby.side'), side === 'scav' ? 'Scav' : 'PMC']);
    if (live.gameMode) meta.push([t('lobby.mode'), live.gameMode === 'pve' ? 'PvE' : 'PvP']);
    if (g.estimateSeconds) meta.push([t('lobby.estimate'), fmtDur(g.estimateSeconds)]);
    if (live.queueSeconds != null) meta.push([t('lobby.queue'), fmtDur(live.queueSeconds)]);
    if (live.server) meta.push([t('lobby.server'), live.server]);
    const raidMinutes = mapList.find((m) => m.key === mapKey)?.raidDuration;
    if (raidMinutes) meta.push([t('lobby.raidDuration'), t('time.min', { n: raidMinutes })]);
    $('#lobbyMeta').innerHTML = meta.map(([k, v]) => `<span>${esc(k)}: <b>${esc(v)}</b></span>`).join('');

    const members = g.members || [];
    const role = g.selfLeader ? 'lobby.leader' : members.length ? 'lobby.member' : 'common.solo';
    const self = `<div class="member self"><div class="m-name">${esc(t('lobby.you'))}</div><div class="m-info">${esc(t(role))}</div></div>`;
    const groupHtml = self + members.map((m, i) => memberHtml(squad[i]?.name === m.name ? { ...m, gear: squad[i].gear } : { ...m, gear: null })).join('');
    if (lobbyGroupHtml !== groupHtml) {
      const box = $('#lobbyGroup');
      const opened = new Set([...box.querySelectorAll('.gear-bags[open]')].map((d) => d.dataset.member));
      box.innerHTML = lobbyGroupHtml = groupHtml;
      box.querySelectorAll('.gear-bags').forEach((d) => { d.open = opened.has(d.dataset.member); });
    }

    const mapData = data && data.key === mapKey ? data : null;
    if (mapData) {
      const bosses = new Map();
      for (const b of mapData.bosses) bosses.set(b.id, { name: b.name, chance: Math.max(bosses.get(b.id)?.chance || 0, b.chance || 0) });
      const bossList = [...bosses.values()].sort((a, b) => b.chance - a.chance).slice(0, 6);
      $('#lobbyBosses').innerHTML = bossList.length
        ? bossList.map((b) => `<li>${esc(b.name)} <span class="muted">${pct(b.chance)}</span></li>`).join('')
        : `<li class="muted">${esc(t('lobby.noBosses'))}</li>`;
      const quests = questsForMap(true);
      $('#lobbyQuests').innerHTML = quests.length
        ? quests.slice(0, 8).map((q) => `<li>${esc(q.name)}${q.keys?.length ? `<div class="muted">${esc(t('quest.keys', { list: q.keys.join(', ') }))}</div>` : ''}${bringHtml(q)}</li>`).join('')
        : `<li class="muted">${esc(t('lobby.noQuests'))}</li>`;
    } else {
      $('#lobbyBosses').innerHTML = `<li class="muted">${esc(t('lobby.waitMap'))}</li>`;
      $('#lobbyQuests').innerHTML = '';
    }
    tickLobby();
  }

  const PLAY_WITHIN = 10 * 60000;
  const OFFLINE_FOR = 60 * 60000;
  const sinceRaid = () => Date.now() + serverOffset - Date.parse(live.lastRaid.end);

  function debriefWanted() {
    const r = live?.lastRaid;
    if (!r || view !== 'map' || live.game === 'arena' || store.get('debriefDone', null) === r.end) return false;
    return live.phase === 'menu' || (live.phase === 'offline' && sinceRaid() < OFFLINE_FOR);
  }

  function closeDebrief() {
    if (!live?.lastRaid) return;
    store.set('debriefDone', live.lastRaid.end);
    renderDebrief();
    renderScene();
  }

  const WEATHER_BLOCK = 3 * 3600000;
  const dayPart = (h) => (h < 5 || h >= 21.5 ? 'night' : h < 7 || h >= 19 ? 'dusk' : 'day');

  function tarkovHour(ms, variant) {
    return (((variant === 'PAST' ? 15 : 3) * 3600000 + ms * 7) % 86400000) / 3600000;
  }

  function autoWeather(map, ms) {
    let h = Math.floor(ms / WEATHER_BLOCK);
    for (const c of map || '') h = (Math.imul(h, 31) + c.charCodeAt(0)) | 0;
    h = Math.imul(h ^ (h >>> 15), 0x2c1b3c6d);
    const roll = ((h ^ (h >>> 13)) >>> 0) / 4294967296, winter = [11, 0, 1].includes(new Date(ms).getMonth());
    if (winter) return roll < 0.5 ? 'snow' : roll < 0.65 ? 'rain' : 'clear';
    return roll < 0.3 ? 'rain' : 'clear';
  }

  function sceneView(ended = false) {
    const now = Date.now() + serverOffset, r = live?.lastRaid, inRaid = !ended && raidPhase();
    let map = (inRaid && (live.mapKey || live.group?.mapKey)) || currentKey || store.get('map', null), time = dayPart(new Date().getHours()), since = now;
    if (inRaid) {
      const variant = live.group?.timeVariant;
      time = variant ? dayPart(tarkovHour(now, variant)) : 'day';
      if (live.raidStart) since = Date.parse(live.raidStart);
    } else if (r && (ended || (sinceRaid() < OFFLINE_FOR && store.get('debriefDone', null) !== r.end))) {
      const end = Date.parse(r.end);
      map = r.mapKey || map;
      time = r.timeVariant ? dayPart(tarkovHour(end, r.timeVariant)) : 'day';
      since = end - (r.duration || 0) * 1000;
    }
    return {
      map: settings.sceneMap ? map : null,
      time: settings.sceneTime === 'auto' ? time : settings.sceneTime,
      weather: settings.sceneWeather === 'auto' ? autoWeather(map, since) : settings.sceneWeather,
    };
  }

  const renderScene = () => ShturmanRaidEnd.backdrop($('#scene'), sceneView());
  const prepareScene = () => ShturmanRaidEnd.prepare(sceneView());

  const INTRO_WITHIN = 20000;
  const calmMotion = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
  const animAudio = () => (settings.animSound ? audio() : null);

  function playRaidStart(prev) {
    if (!prev || prev.phase === 'raid' || live.phase !== 'raid' || live.game === 'arena') return;
    if (document.hidden || view !== 'map' || calmMotion()) return;
    if (!live.raidStart || Date.now() + serverOffset - Date.parse(live.raidStart) > INTRO_WITHIN) return;
    const m = mapList.find((x) => x.key === live.mapKey);
    ShturmanRaidEnd.play({
      kind: 'start', view: sceneView(), label: t('debrief.started'), map: live.mapName || t('unknown.map'), skip: t('debrief.skip'),
      time: m?.raidDuration ? t('time.min', { n: m.raidDuration }) : '',
      details: [live.raidSide ? (live.raidSide === 'scav' ? 'SCAV' : 'PMC') : null, live.server, fmtTime(live.raidStart)].filter(Boolean).join('  ·  '),
      audio: animAudio(), onClosed: () => setTimeout(prepareScene, 1500),
    });
  }

  function playRaidEnd() {
    if (!playFor || document.hidden || view !== 'map') return;
    const r = live?.lastRaid;
    const fits = r && r.end === playFor && live.phase === 'menu' && live.game !== 'arena' && sinceRaid() < PLAY_WITHIN;
    playFor = null;
    if (!fits || calmMotion()) return;
    ShturmanRaidEnd.play({
      kind: 'end', view: sceneView(true), label: t('debrief.ended'), map: r.mapName || t('unknown.map'), time: r.duration == null ? '' : fmtDur(r.duration), skip: t('debrief.skip'),
      details: [r.side ? (r.side === 'scav' ? 'SCAV' : 'PMC') : null, r.server, fmtTime(r.end)].filter(Boolean).join('  ·  '),
      audio: animAudio(), onClosed: renderDebrief,
    });
    renderDebrief();
  }

  async function loadRaids(key) {
    raidsFor = key;
    try {
      raids = await fetchJson(`/api/history?lang=${encodeURIComponent(settings.lang)}`);
    } catch {
      raidsFor = null;
      return;
    }
    renderDebrief();
  }

  function renderDebrief() {
    const el = $('#debrief');
    el.hidden = !debriefWanted() || (ShturmanRaidEnd.playing() && !document.querySelector('.raid-end.hit'));
    if (el.hidden) return;
    const r = live.lastRaid, key = `${r.end}|${settings.lang}`;
    if (raidsFor !== key) loadRaids(key);
    const meta = [];
    if (r.side) meta.push([t('lobby.side'), r.side === 'scav' ? 'Scav' : 'PMC']);
    if (r.mode) meta.push([t('lobby.mode'), r.mode === 'pve' ? 'PvE' : 'PvP']);
    if (r.server) meta.push([t('lobby.server'), r.server]);
    if (r.queueSeconds != null) meta.push([t('lobby.queue'), fmtDur(r.queueSeconds)]);
    if (r.groupSize > 1) meta.push([t('lobby.group'), String(r.groupSize)]);
    const list = raids || [], today = dayKey(new Date());
    const timed = (items) => items.filter((x) => x.duration != null), sum = (items) => timed(items).reduce((s, x) => s + x.duration, 0);
    const todays = list.filter((x) => dayKey(new Date(x.start)) === today), here = list.filter((x) => x.mapKey === r.mapKey);
    const tile = (label, value, sub = '') => `<div class="tile"><div class="t-label">${esc(label)}</div><div class="t-value">${esc(value)}</div><div class="t-sub">${esc(sub)}</div></div>`;
    const since = (live.feed || []).filter((f) => ['quest', 'flea', 'income'].includes(f.kind) && Date.parse(f.time) >= Date.parse(r.end)).slice(0, 6);
    $('#debriefBody').innerHTML = `<div class="lobby-head"><div>
        <div class="lobby-phase">${esc(t('debrief.last'))} · ${esc(fmtTime(r.end))}</div>
        <h2 class="lobby-map">${esc(r.mapName || t('unknown.map'))}</h2></div>
        <div class="lobby-timer">${r.duration != null ? esc(fmtDur(r.duration)) : ''}</div></div>
      <div class="lobby-meta">${meta.map(([k, v]) => `<span>${esc(k)}: <b>${esc(v)}</b></span>`).join('')}</div>
      <div class="tiles">${tile(t('debrief.today'), raids ? String(todays.length) : '–', raids ? fmtHours(sum(todays)) : '')
        + tile(t('debrief.average'), timed(here).length ? fmtDur(sum(here) / timed(here).length) : '–', raids ? t('hist.raidCount', { n: here.length }) : '')
        + tile(t('debrief.quests'), String(Object.values(live.quests || {}).filter((q) => q.status === 'started').length))}</div>
      <div class="lobby-cols"><div><h3>${esc(t('hist.recent'))}</h3><ul class="lobby-list debrief-raids">${[...list].sort((a, b) => Date.parse(b.start) - Date.parse(a.start)).slice(0, 5)
        .map((x) => `<li><span>${esc(x.mapName)}</span><span class="muted">${esc(fmtTime(x.start))}</span><b>${x.duration != null ? esc(fmtDur(x.duration)) : '–'}</b></li>`).join('')}</ul></div>
        <div><h3>${esc(t('debrief.since'))}</h3><ul class="lobby-list">${since.length
        ? since.map((f) => `<li>${esc(feedText(f))}</li>`).join('') : `<li class="muted">${esc(t('debrief.nothing'))}</li>`}</ul></div></div>
      <button id="debriefClose" class="btn" type="button">${esc(t('lobby.showMap'))}</button>`;
    $('#debriefClose').onclick = closeDebrief;
  }

  function tickLobby() {
    if ($('#lobby').hidden || !live) return;
    const now = Date.now() + serverOffset;
    $('#lobbyTimer').textContent = live.phase === 'matching' && live.queueStart
      ? fmtDur((now - Date.parse(live.queueStart)) / 1000)
      : '';
  }

  function renderPlayer(pan = false) {
    if (!lmap) return;
    if (playerLayer) lmap.removeLayer(playerLayer);
    playerLayer = null;
    playerLayer = L.layerGroup().addTo(lmap);
    const pts = (live?.trail || []).filter((p) => !p.mapKey || p.mapKey === currentKey);
    if (!pts.length) return;
    if (enabled.trail && pts.length > 1) {
      L.polyline(pts.map((p) => [p.z, p.x]), { color: C.accent, weight: 2.5, opacity: 0.75, dashArray: '1 7', lineCap: 'round', interactive: false }).addTo(playerLayer);
      for (const p of pts.slice(0, -1)) {
        L.circleMarker([p.z, p.x], { renderer: canvas, radius: 2.5, stroke: false, fillColor: C.accent, fillOpacity: 0.6, interactive: false }).addTo(playerLayer);
      }
    }
    const last = pts[pts.length - 1];
    const spawn = pts.find((p) => p.kind === 'spawn');
    if (enabled.player && spawn) {
      L.marker([spawn.z, spawn.x], {
        icon: L.divIcon({ className: 'tlm-icon', html: ICON.spawn, iconSize: [24, 24], iconAnchor: [12, 12], popupAnchor: [0, -12] }),
        zIndexOffset: 2900, keyboard: false, meta: { x: spawn.x, y: spawn.y, z: spawn.z },
      }).bindPopup(popup(t('player.spawn'), [t('player.spawnAt', { time: fmtTime(spawn.time) })])).addTo(playerLayer);
    }
    if (enabled.player && last !== spawn) {
      const rot = cfg.coordinateRotation || 0;
      const add = rot === 90 || rot === 270 ? rot + 180 : rot;
      const angle = (last.yaw ?? 0) + add;
      const marker = L.marker([last.z, last.x], {
        icon: L.divIcon({
          className: 'tlm-player',
          html: `<div class="pulse"></div><div class="arrow" style="transform:rotate(${angle}deg)">${ICON.arrow}</div>`,
          iconSize: [32, 32], iconAnchor: [16, 16],
        }),
        zIndexOffset: 3000,
        meta: { x: last.x, y: last.y, z: last.z },
      });
      marker.bindPopup(popup(t('player.title'), [
        t('player.shot', { time: fmtTime(last.time) }),
        `x ${last.x.toFixed(1)} · y ${last.y.toFixed(1)} · z ${last.z.toFixed(1)}`,
      ]));
      marker.addTo(playerLayer);
    }
    const playerFloor = settings.autoFloor && (cfg.layers || []).length ? detectFloor({ x: last.x, y: last.y, z: last.z }) : null;
    if (playerFloor && playerFloor !== floor) setFloor(playerFloor);
    else applyFloorTo(playerLayer);
    if (pan && settings.follow) lmap.panTo([last.z, last.x], { animate: true });
  }

  const raidPhase = () => ['matching', 'starting', 'raid'].includes(live?.phase);
  const raidKey = () => `${live?.mapKey}|${live?.queueStart}`;

  function maybeFollowRaidMap() {
    if (!settings.autoMap || !live?.mapKey || !raidPhase()) return;
    if (live.mapKey === currentKey || live.mapKey === loadingKey) return;
    if (manualMapFor === raidKey()) return;
    if (!mapList.some((m) => m.key === live.mapKey)) return;
    loadMap(live.mapKey);
  }

  function renderUpdate() {
    const u = isLocalPage ? live?.update : null;
    const box = $('#updateBox');
    box.hidden = !u;
    $('#updateDot').hidden = !u;
    if (!u) return;
    box.href = u.url;
    box.innerHTML = `<b>${esc(t('update.available', { v: u.version }))}</b><span>${esc(t('update.download'))} →</span>`;
    if (store.get('updateToast', null) !== u.version) {
      store.set('updateToast', u.version);
      toast(t('update.toast', { v: u.version }));
    }
  }

  function onState(s) {
    const prev = live;
    live = s;
    serverOffset = Date.parse(s.now) - Date.now();
    if (prev && s.lastRaid && s.lastRaid.end !== prev.lastRaid?.end) playFor = s.lastRaid.end;
    if (s.phase === 'starting' || s.phase === 'raid') {
      ShturmanRaidEnd.stop('end');
      setTimeout(prepareScene, 1500);
    }
    if (s.phase !== 'raid') ShturmanRaidEnd.stop('start');
    playRaidStart(prev);
    playRaidEnd();
    renderScene();
    renderStatus();
    renderFeed();
    renderUpdate();
    if (data && lmap) {
      if (JSON.stringify(prev?.quests || {}) !== JSON.stringify(s.quests || {}) || prev?.unknownQuests !== s.unknownQuests) {
        buildQuestPanel();
        rebuild('quests');
        renderMapQuests();
      }
      if ((prev?.trail?.length ?? -1) !== (s.trail?.length ?? 0)) renderPlayer();
    }
    if (prev?.phase === 'raid' && s.phase !== 'raid') timeWarnings.clear();
    let switched = false;
    if (prev && prev.game !== s.game) {
      if (s.game === 'arena' && view !== 'arena') {
        setView('arena');
        switched = true;
      } else if (prev.game === 'arena' && s.game === 'eft' && view === 'arena') setView('map');
    }
    if (view === 'arena' && !switched) {
      if (prev?.arena?.phase !== s.arena?.phase) renderArena(true);
      else if ($('#arenaLive')) $('#arenaLive').innerHTML = arenaLiveHtml();
    }
    maybeFollowRaidMap();
    renderKeys();
    loadSquad();
    renderLobby();
    if (prev && mapList.length && (prev.gameMode || 'regular') !== (s.gameMode || 'regular')) reloadAll();
    if (prev && prev.gameLanguage !== s.gameLanguage && settings.lang === 'auto' && mapList.length) {
      relocalize().then(reloadAll);
    }
  }

  function onPosition(p) {
    if (!live) return;
    live.trail = [...(live.trail || []), p];
    if (settings.autoMap && p.mapKey && p.mapKey !== currentKey && mapList.some((m) => m.key === p.mapKey)) {
      loadMap(p.mapKey);
      return;
    }
    renderPlayer(true);
    renderKeys();
  }

  function renderStatus() {
    if (!live) return;
    if (live.game === 'arena') {
      renderArenaStatus();
      return;
    }
    const pill = $('#status');
    pill.dataset.phase = live.phase;
    const label = t('phase.' + live.phase);
    $('#statusText').textContent = raidPhase() && live.mapName ? `${label.replace('…', '')} · ${live.mapName}` : label;

    const details = [];
    if (live.gameMode) details.push(t('status.mode', { v: live.gameMode === 'pve' ? 'PvE' : 'PvP' }));
    if (live.phase === 'starting' || live.phase === 'raid') {
      if (live.server) details.push(t('status.server', { v: live.server }));
      if (live.raidId) details.push(t('status.raidId', { v: live.raidId }));
      if (live.queueSeconds != null) details.push(t('status.queue', { v: fmtDur(live.queueSeconds) }));
    }
    if (raidPhase() && live.loadSeconds != null) details.push(t('status.load', { v: fmtDur(live.loadSeconds) }));
    pill.dataset.tip = details.join('\n');

    let hint = '';
    if (!live.logsDir) hint = t('hint.noLogs');
    else if (live.dataStatus === 'error') hint = `${t('hint.dataError')} ${esc(live.dataError || '')}`;
    else if (live.phase === 'raid' && !(live.trail || []).some((p) => p.kind !== 'spawn' && (!p.mapKey || p.mapKey === live.mapKey))) {
      if (shotHintFor !== live.raidStart) {
        shotHintFor = live.raidStart;
        shotHintUntil = Date.now() + 8000;
        setTimeout(renderStatus, 8100);
      }
      if (Date.now() < shotHintUntil) hint = t('hint.screenshot');
    }
    $('#hint').innerHTML = hint;
    $('#hint').hidden = !hint || view !== 'map';
    tick();
  }

  function renderArenaStatus() {
    const a = live.arena, pill = $('#status');
    pill.dataset.phase = a.phase === 'match' ? 'raid' : a.phase;
    const label = t('arena.phase.' + a.phase);
    const inMatch = a.phase === 'starting' || a.phase === 'match';
    $('#statusText').textContent = inMatch && a.mapName ? `${label.replace('…', '')} · ${a.mapName}` : label;
    const details = [];
    if (inMatch) {
      if (a.modeName) details.push(t('status.mode', { v: a.modeName }));
      if (a.server) details.push(t('status.server', { v: a.server }));
      if (a.matchId) details.push(t('arena.matchId', { v: a.matchId }));
      if (a.queueSeconds != null) details.push(t('status.queue', { v: fmtDur(a.queueSeconds) }));
      if (a.loadSeconds != null) details.push(t('status.load', { v: fmtDur(a.loadSeconds) }));
    }
    if (a.phase === 'match') details.push(t('arena.deathsNow', { n: a.deaths }));
    pill.dataset.tip = details.join('\n');
    $('#hint').hidden = true;
    tick();
  }

  function arenaElapsed(now) {
    const a = live?.arena;
    if (!a) return null;
    const since = a.phase === 'matching' ? a.queueStart : a.phase === 'match' ? a.matchStart : null;
    return since ? (now - Date.parse(since)) / 1000 : null;
  }

  function tick() {
    if (!live) return;
    const now = Date.now() + serverOffset;
    let timer = '';
    const arenaTimer = $('#arenaTimer');
    if (arenaTimer) arenaTimer.textContent = arenaElapsed(now) != null ? fmtDur(arenaElapsed(now)) : '';
    if (live.game === 'arena') {
      if (arenaElapsed(now) != null) timer = fmtDur(arenaElapsed(now));
    } else if (live.phase === 'matching' && live.queueStart) {
      timer = fmtDur((now - Date.parse(live.queueStart)) / 1000);
    } else if (live.phase === 'raid' && live.raidStart) {
      const elapsed = (now - Date.parse(live.raidStart)) / 1000;
      timer = fmtDur(elapsed);
      const minutes = mapList.find((m) => m.key === live.mapKey)?.raidDuration;
      const rest = live.raidEnd ? (Date.parse(live.raidEnd) - now) / 1000 : minutes ? minutes * 60 - elapsed : null;
      if (rest != null) {
        timer += ` · ${t('status.rest', { t: fmtDur(Math.max(0, rest)) })}`;
        for (const w of [600, 300, 60]) {
          const key = `${live.raidStart}|${w}`;
          if (rest <= w && rest > w - 20 && !timeWarnings.has(key)) {
            timeWarnings.add(key);
            if (settings.eventCats.time) beep(w === 60 ? [988, 988, 988] : [988, 988]);
          }
        }
      }
    }
    tickLobby();
    $('#statusTimer').textContent = timer;
  }

  function feedText(f) {
    const a = { ...(f.args || {}) };
    for (const k of ['map', 'quest', 'item', 'trader', 'name']) a[k] ??= t('unknown.' + k);
    if (a.queue != null) a.queue = fmtDur(a.queue);
    if (a.dur != null) a.dur = fmtDur(a.dur);
    let key = f.key;
    if (key === 'fleaSold') {
      key = 'flea' + (f.args?.price ? 'Price' : '') + (f.args?.buyer ? 'Buyer' : '');
      if (f.args?.price) a.price = fmtRub(f.args.price);
    }
    return t('feed.' + key, a);
  }

  function renderFeed() {
    const all = live?.feed || [];
    const items = all.filter((f) => settings.eventCats[TONE_CATEGORY[f.kind]] !== false);
    const fresh = lastFeedId == null ? [] : items.filter((f) => f.id > lastFeedId && f.live);
    $('#feed').innerHTML = items.length
      ? items.map((f) => `<li class="${fresh.includes(f) ? 'new' : ''}"><time>${fmtTime(f.time)}</time><span class="k-${esc(f.kind)}">${esc(feedText(f))}</span></li>`).join('')
      : `<li><span></span><span class="muted">${esc(t('feed.empty'))}</span></li>`;
    if (fresh.some((f) => f.kind === 'match')) flashTitle(t('feed.matchFlash'));
    const kind = TONE_PRIORITY.find((k) => fresh.some((f) => f.kind === k));
    const shown = (k) => (k === 'raidEnd' && ShturmanRaidEnd.playing('end')) || (k === 'raid' && ShturmanRaidEnd.playing('start'));
    if (kind && !(shown(kind) && settings.animSound)) beep(TONES[kind]);
    for (const f of [...fresh].reverse().slice(-3)) if (!shown(f.kind)) showEventToast(f);
    if (fresh.length && openPanelName !== 'events') $('#eventDot').hidden = false;
    lastFeedId = all.reduce((max, f) => Math.max(max, f.id), lastFeedId ?? 0);
  }

  const KIND_COLOR = {
    match: 'var(--ok)', raid: 'var(--ok)', raidEnd: 'var(--muted)', cancel: 'var(--muted)',
    quest: '#ffd166', flea: '#7cc4ff', income: '#7cc4ff', group: '#c58cff',
  };

  function showEventToast(f) {
    const box = $('#toasts');
    const el = document.createElement('div');
    el.style.setProperty('--c', KIND_COLOR[f.kind] || 'var(--accent)');
    el.textContent = feedText(f);
    box.prepend(el);
    while (box.children.length > 3) box.lastElementChild.remove();
    setTimeout(() => {
      el.classList.add('out');
      setTimeout(() => el.remove(), 350);
    }, 6000);
  }

  let openPanelName = null;
  const isMobile = () => window.matchMedia('(max-width: 760px)').matches;

  function openPanel(name) {
    if (name === 'phone' && !isLocalPage) name = null;
    if (![...document.querySelectorAll('#drawer section[data-panel]')].some((s) => s.dataset.panel === name)) name = null;
    openPanelName = name;
    $('#drawer').hidden = !name;
    document.querySelectorAll('#rail [data-panel]').forEach((b) => b.classList.toggle('active', b.dataset.panel === name));
    document.querySelectorAll('#drawer section[data-panel]').forEach((s) => {
      s.hidden = s.dataset.panel !== name;
      if (!s.hidden) $('#drawerTitle').textContent = s.dataset.title;
    });
    if (name === 'events') $('#eventDot').hidden = true;
    if (name === 'phone') renderPhone();
    if (name === 'keys') renderKeys();
    store.set('panel', name);
  }

  let audioCtx = null;
  function audio() {
    try {
      audioCtx = audioCtx || new (window.AudioContext || window.webkitAudioContext)();
    } catch { }
    return audioCtx;
  }

  function beep(freqs) {
    if (!settings.sound || !audio()) return;
    try {
      let t = audioCtx.currentTime;
      for (const f of freqs) {
        const osc = audioCtx.createOscillator(), gain = audioCtx.createGain();
        osc.frequency.value = f;
        gain.gain.setValueAtTime(0.0001, t);
        gain.gain.exponentialRampToValueAtTime(0.25, t + 0.02);
        gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.35);
        osc.connect(gain).connect(audioCtx.destination);
        osc.start(t);
        osc.stop(t + 0.4);
        t += 0.18;
      }
    } catch { }
  }

  const TONES = {
    match: [880, 1175],
    raid: [660],
    raidEnd: [587, 440],
    cancel: [440],
    quest: [784, 1046, 1318],
    group: [587, 880],
    flea: [1318, 1568],
    income: [1318, 1568],
  };
  const TONE_PRIORITY = ['match', 'raid', 'raidEnd', 'cancel', 'quest', 'group', 'flea', 'income'];
  const TONE_CATEGORY = { match: 'raid', raid: 'raid', raidEnd: 'raid', cancel: 'raid', quest: 'quest', flea: 'flea', income: 'flea', group: 'group' };

  let titleTimer = null;
  function flashTitle(message) {
    if (document.hasFocus()) return;
    let on = false;
    clearInterval(titleTimer);
    titleTimer = setInterval(() => { document.title = (on = !on) ? `● ${message}` : 'Shturman'; }, 900);
    window.addEventListener('focus', () => {
      clearInterval(titleTimer);
      document.title = 'Shturman';
    }, { once: true });
  }

  let toastTimer = null;
  function toast(message) {
    const t = $('#toast');
    t.textContent = message;
    t.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { t.hidden = true; }, 5000);
  }
  function showLoading(text) {
    $('#loadingText').textContent = text;
    $('#loading').hidden = false;
  }
  const hideLoading = () => { $('#loading').hidden = true; };
  const setConn = (on) => $('#conn').classList.toggle('on', on);

  function setView(v) {
    const onMap = v === 'map';
    view = v;
    document.querySelectorAll('.views button').forEach((b) => b.classList.toggle('active', b.dataset.view === v));
    $('#mapWrap').hidden = !onMap;
    $('#pageWrap').hidden = onMap;
    document.querySelector('.tb-left').hidden = !onMap;
    $('#rail').hidden = !onMap;
    $('#drawer').hidden = !onMap || !openPanelName;
    renderStatus();
    if (onMap) {
      lmap?.invalidateSize();
      renderKeys();
      playRaidEnd();
      maybeFollowRaidMap();
      renderLobby();
    } else if (v === 'history') {
      renderHistory();
    } else if (v === 'income') {
      renderIncome();
    } else if (v === 'arena') {
      renderArena();
    }
  }

  const RANGES = ['7', '30', 'all'];
  const rangeFilter = (items, key, range) => {
    if (range === 'all') return items;
    const from = Date.now() - (+range) * 86400000;
    return items.filter((x) => Date.parse(x[key]) >= from);
  };

  function rangeButtons(current) {
    return `<div class="seg">${RANGES.map((v) => `<label><input type="radio" name="range" value="${v}" ${v === current ? 'checked' : ''}><span>${esc(t('range.' + v))}</span></label>`).join('')}</div>`;
  }

  function dayColumns(items, timeKey, valueOf, days, fmt) {
    const buckets = [];
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    for (let i = days - 1; i >= 0; i--) {
      const d = new Date(today);
      d.setDate(d.getDate() - i);
      buckets.push({ d, key: dayKey(d), value: 0 });
    }
    const byKey = new Map(buckets.map((b) => [b.key, b]));
    for (const it of items) {
      const b = byKey.get(dayKey(new Date(it[timeKey])));
      if (b) b.value += valueOf(it);
    }
    const max = Math.max(1, ...buckets.map((b) => b.value));
    const maxIdx = buckets.findIndex((b) => b.value === max);
    return `<div class="cols">${buckets.map((b, i) => {
      const date = b.d.toLocaleDateString(locale, { weekday: 'short', day: '2-digit', month: '2-digit' });
      return `<div class="col" data-tip="${esc(`${date}: ${fmt(b.value)}`)}">`
        + (i === maxIdx && b.value > 0 ? `<span class="val">${esc(fmt(b.value))}</span>` : '')
        + `<div class="bar-v" style="height:${(b.value / max) * 100}%"></div></div>`;
    }).join('')}</div>`
      + `<div class="col-labels">${buckets.map((b, i) => `<span>${i % 2 === (days - 1) % 2 ? esc(b.d.toLocaleDateString(locale, { day: 'numeric' })) : ''}</span>`).join('')}</div>`;
  }

  function hbar(value, max, label, cls = '') {
    const w = max > 0 ? (value / max) * 100 : 0;
    return `<div class="hbar"><div class="track"><div class="fill ${cls}" style="width:${w}%"></div></div><span class="num">${esc(label)}</span></div>`;
  }

  async function fetchJson(url) {
    const res = await fetch(url);
    if (!res.ok) throw new Error(await errorText(res));
    return res.json();
  }

  async function renderHistory() {
    const el = $('#page');
    el.innerHTML = `<div class="empty-state">${esc(t('hist.loading'))}</div>`;
    let raids;
    try {
      raids = await fetchJson(`/api/history?lang=${encodeURIComponent(settings.lang)}`);
    } catch (e) {
      el.innerHTML = `<div class="empty-state">${esc(t('hist.error', { msg: e.message }))}</div>`;
      return;
    }
    if (view !== 'history') return;
    const range = store.get('historyRange', '30');
    const list = rangeFilter(raids, 'start', range);
    const done = list.filter((r) => r.duration != null);
    const totalTime = done.reduce((s, r) => s + r.duration, 0);
    const queues = list.filter((r) => r.queueSeconds != null);
    const avgQueue = queues.length ? queues.reduce((s, r) => s + r.queueSeconds, 0) / queues.length : null;

    const perMap = new Map();
    for (const r of list) {
      const m = perMap.get(r.mapKey) || { name: r.mapName, raids: 0, queue: [], dur: [], load: [] };
      m.raids++;
      if (r.queueSeconds != null) m.queue.push(r.queueSeconds);
      if (r.duration != null) m.dur.push(r.duration);
      if (r.loadSeconds != null) m.load.push(r.loadSeconds);
      perMap.set(r.mapKey, m);
    }
    const avg = (a) => (a.length ? a.reduce((s, v) => s + v, 0) / a.length : null);
    const maps = [...perMap.values()].sort((a, b) => b.raids - a.raids);
    const maxRaids = Math.max(0, ...maps.map((m) => m.raids));
    const maxQueue = Math.max(0, ...maps.map((m) => avg(m.queue) || 0));
    const days = range === '7' ? 7 : 14;

    const raidCount = (n) => t('hist.raidCount', { n });
    el.innerHTML = `
      <h1>${esc(t('hist.title'))}</h1>
      <p class="lede">${esc(t('hist.lede'))}</p>
      <div class="filters">${rangeButtons(range)}</div>
      ${list.length ? `
      <div class="tiles">
        <div class="tile"><div class="t-label">${esc(t('hist.raids'))}</div><div class="t-value">${list.length}</div>
          <div class="t-sub">${esc(t('hist.withEnd', { n: done.length }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('hist.time'))}</div><div class="t-value">${esc(fmtHours(totalTime))}</div>
          <div class="t-sub">${esc(t('hist.perRaid', { t: done.length ? fmtDur(totalTime / done.length) : '–' }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('hist.avgQueue'))}</div><div class="t-value">${avgQueue != null ? fmtDur(avgQueue) : '–'}</div>
          <div class="t-sub">${esc(t('hist.untilMatch'))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('hist.topMap'))}</div><div class="t-value">${esc(maps[0]?.name || '–')}</div>
          <div class="t-sub">${maps[0] ? esc(raidCount(maps[0].raids)) : ''}</div></div>
      </div>
      <div class="panel"><h2>${esc(t('hist.perDay', { n: days }))}</h2>${dayColumns(raids, 'start', () => 1, days, raidCount)}</div>
      <div class="panel"><h2>${esc(t('hist.perMap'))}</h2><div class="table-wrap"><table class="data">
        <thead><tr><th>${esc(t('col.map'))}</th><th>${esc(t('col.raids'))}</th><th>${esc(t('col.avgQueue'))}</th><th class="num">${esc(t('col.avgDur'))}</th><th class="num">${esc(t('col.avgLoad'))}</th></tr></thead>
        <tbody>${maps.map((m) => `<tr><td>${esc(m.name)}</td>
          <td>${hbar(m.raids, maxRaids, String(m.raids))}</td>
          <td>${avg(m.queue) != null ? hbar(avg(m.queue), maxQueue, fmtDur(avg(m.queue)), 's2') : '–'}</td>
          <td class="num">${avg(m.dur) != null ? fmtDur(avg(m.dur)) : '–'}</td>
          <td class="num">${avg(m.load) != null ? fmtDur(avg(m.load)) : '–'}</td></tr>`).join('')}</tbody>
      </table></div></div>
      <div class="panel"><h2>${esc(t('hist.recent'))}</h2><div class="table-wrap"><table class="data">
        <thead><tr><th>${esc(t('col.date'))}</th><th>${esc(t('col.map'))}</th><th class="num">${esc(t('col.dur'))}</th><th class="num">${esc(t('col.queue'))}</th>
          <th>${esc(t('col.server'))}</th><th class="num">${esc(t('col.group'))}</th><th>${esc(t('col.mode'))}</th></tr></thead>
        <tbody>${list.slice(0, 100).map((r) => `<tr>
          <td>${fmtDate(r.start)} ${fmtTime(r.start)}</td><td>${esc(r.mapName)}</td>
          <td class="num">${r.duration != null ? fmtDur(r.duration) : '?'}</td>
          <td class="num">${r.queueSeconds != null ? fmtDur(r.queueSeconds) : '–'}</td>
          <td>${esc(r.server || '–')}</td><td class="num">${r.groupSize > 1 ? r.groupSize : esc(t('common.solo'))}</td>
          <td>${r.mode === 'pve' ? 'PvE' : 'PvP'}</td></tr>`).join('')}</tbody>
      </table></div></div>` : `<div class="empty-state">${esc(t('hist.empty'))}</div>`}`;
    el.querySelectorAll('input[name=range]').forEach((r) => {
      r.onchange = () => {
        store.set('historyRange', r.value);
        renderHistory();
      };
    });
  }

  const INCOME_KINDS = ['flea', 'quest', 'insurance', 'other'];
  const incomeKind = (k) => t('inc.kind.' + (INCOME_KINDS.includes(k) ? k : 'other'));

  function incomeText(e) {
    const item = e.soldItem || t('unknown.item');
    switch (e.kind) {
      case 'flea': return e.buyer ? t('inc.fleaTo', { count: e.soldCount, item, buyer: e.buyer }) : t('inc.fleaText', { count: e.soldCount, item });
      case 'quest': return e.quest || (e.repeatable ? t('inc.repeatable', { trader: e.trader || t('unknown.trader') }) : t('unknown.quest'));
      case 'insurance': return t('inc.insurance');
      default: return t('inc.gift');
    }
  }

  async function renderIncome() {
    const el = $('#page');
    el.innerHTML = `<div class="empty-state">${esc(t('inc.loading'))}</div>`;
    let entries;
    try {
      entries = await fetchJson(`/api/income?lang=${encodeURIComponent(settings.lang)}`);
    } catch (e) {
      el.innerHTML = `<div class="empty-state">${esc(t('inc.error', { msg: e.message }))}</div>`;
      return;
    }
    if (view !== 'income') return;
    const range = store.get('incomeRange', '30');
    const list = rangeFilter(entries, 'time', range);
    const sum = (a) => a.reduce((s, e) => s + e.value, 0);
    const todayKey = dayKey(new Date());
    const today = entries.filter((e) => dayKey(new Date(e.time)) === todayKey);
    const byKind = INCOME_KINDS.map((k) => ({ kind: k, value: sum(list.filter((e) => e.kind === k)), n: list.filter((e) => e.kind === k).length }))
      .filter((k) => k.n > 0).sort((a, b) => b.value - a.value);
    const maxKind = Math.max(0, ...byKind.map((k) => k.value));
    const days = range === '7' ? 7 : 14;

    const rub = (v) => `${fmtCompact(v)} ₽`;
    const itemList = (e) => e.items.slice(0, 4).map((i) => `${i.count > 1 ? i.count + '× ' : ''}${esc(i.name || t('unknown.item'))}`).join(', ')
      + (e.items.length > 4 ? ' ' + esc(t('inc.more', { n: e.items.length - 4 })) : '');
    el.innerHTML = `
      <h1>${esc(t('view.income'))}</h1>
      <p class="lede">${esc(t('inc.lede'))}</p>
      <div class="filters">${rangeButtons(range)}</div>
      ${list.length || today.length ? `
      <div class="tiles">
        <div class="tile"><div class="t-label">${esc(t('inc.today'))}</div><div class="t-value">${esc(rub(sum(today)))}</div>
          <div class="t-sub">${esc(t('inc.entries', { n: today.length }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('inc.range'))}</div><div class="t-value">${esc(rub(sum(list)))}</div>
          <div class="t-sub">${esc(t('inc.entries', { n: list.length }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('inc.fleaSales'))}</div><div class="t-value">${list.filter((e) => e.kind === 'flea').length}</div>
          <div class="t-sub">${esc(rub(sum(list.filter((e) => e.kind === 'flea'))))}</div></div>
      </div>
      <div class="grid-2">
        <div class="panel"><h2>${esc(t('inc.perDay', { n: days }))}</h2>${dayColumns(entries, 'time', (e) => e.value, days, rub)}</div>
        <div class="panel"><h2>${esc(t('inc.bySource'))}</h2>${byKind.map((k) => `<div style="margin-bottom:10px">
            <div style="font-size:13px;margin-bottom:3px">${esc(incomeKind(k.kind))} <span class="muted">(${k.n})</span></div>
            ${hbar(k.value, maxKind, rub(k.value))}</div>`).join('') || '<div class="muted">–</div>'}</div>
      </div>
      <div class="panel"><h2>${esc(t('inc.entriesTitle'))}</h2><div class="table-wrap"><table class="data">
        <thead><tr><th>${esc(t('col.time'))}</th><th>${esc(t('col.source'))}</th><th>${esc(t('col.desc'))}</th><th class="num">${esc(t('col.value'))}</th></tr></thead>
        <tbody>${list.slice(0, 200).map((e) => `<tr>
          <td>${fmtDate(e.time)} ${fmtTime(e.time)}</td><td><span class="kind">${esc(incomeKind(e.kind))}</span></td>
          <td>${esc(incomeText(e))}${e.items.length ? `<div class="inc-items">${e.roubles ? `${fmtRub(e.roubles)} + ` : ''}${itemList(e)}</div>` : ''}</td>
          <td class="num">${fmtRub(e.value)}</td></tr>`).join('')}</tbody>
      </table></div></div>` : `<div class="empty-state">${esc(t('inc.empty'))}</div>`}`;
    el.querySelectorAll('input[name=range]').forEach((r) => {
      r.onchange = () => {
        store.set('incomeRange', r.value);
        renderIncome();
      };
    });
  }

  function arenaLiveHtml() {
    const a = live?.arena;
    if (!a?.running) return '';
    const inMatch = a.phase === 'starting' || a.phase === 'match';
    const meta = [];
    if (inMatch && a.mapName) meta.push([t('col.map'), a.mapName]);
    if (inMatch && a.modeName) meta.push([t('col.mode'), a.modeName]);
    meta.push([t('col.group'), a.partySize > 1 ? String(a.partySize) : t('common.solo')]);
    if (inMatch && a.queueSeconds != null) meta.push([t('col.queue'), fmtDur(a.queueSeconds)]);
    if (a.phase === 'match' && a.loadSeconds != null) meta.push([t('col.load'), fmtDur(a.loadSeconds)]);
    if (a.phase === 'match') meta.push([t('col.deaths'), String(a.deaths)]);
    if (a.phase === 'match' && a.rounds) meta.push([t('col.rounds'), String(a.rounds)]);
    if (inMatch && a.server) meta.push([t('col.server'), a.server]);
    return `<div class="panel arena-live" data-phase="${esc(a.phase)}">
        <div class="arena-live-head"><span class="status-dot"></span><b>${esc(t('arena.phase.' + a.phase))}</b><span id="arenaTimer" class="status-timer"></span></div>
        <div class="arena-meta">${meta.map(([k, v]) => `<span>${esc(k)}: <b>${esc(v)}</b></span>`).join('')}</div>
      </div>`;
  }

  async function renderArena(quiet = false) {
    const el = $('#page');
    if (!quiet) el.innerHTML = `<div class="empty-state">${esc(t('arena.loading'))}</div>`;
    let matches;
    try {
      matches = await fetchJson('/api/arena');
    } catch (e) {
      el.innerHTML = `<div class="empty-state">${esc(t('arena.error', { msg: e.message }))}</div>`;
      return;
    }
    if (view !== 'arena') return;
    const range = store.get('arenaRange', '30');
    const list = rangeFilter(matches, 'start', range);
    const avg = (a) => (a.length ? a.reduce((s, v) => s + v, 0) / a.length : null);
    const avgOf = (items, k) => avg(items.filter((m) => m[k] != null).map((m) => m[k]));
    const done = list.filter((m) => m.duration != null);
    const total = done.reduce((s, m) => s + m.duration, 0);
    const todayKey = dayKey(new Date());
    const today = matches.filter((m) => dayKey(new Date(m.start)) === todayKey);
    const groups = (key, nameKey) => {
      const g = new Map();
      for (const m of list) {
        const e = g.get(m[key] || '?') || { name: m[nameKey] || t('common.unknown'), items: [] };
        e.items.push(m);
        g.set(m[key] || '?', e);
      }
      return [...g.values()].sort((a, b) => b.items.length - a.items.length);
    };
    const maps = groups('map', 'mapName'), modes = groups('mode', 'modeName');
    const days = range === '7' ? 7 : 14;
    const count = (n) => t('arena.matchCount', { n });
    const avgQueue = avgOf(list, 'queueSeconds'), avgLoad = avgOf(list, 'loadSeconds');

    const groupTable = (rows, nameCol) => {
      const maxN = Math.max(0, ...rows.map((r) => r.items.length));
      const maxQ = Math.max(0, ...rows.map((r) => avgOf(r.items, 'queueSeconds') || 0));
      return `<div class="table-wrap"><table class="data">
        <thead><tr><th>${esc(t(nameCol))}</th><th>${esc(t('col.matches'))}</th><th>${esc(t('col.avgQueue'))}</th>
          <th class="num">${esc(t('col.avgDur'))}</th><th class="num">${esc(t('col.avgLoad'))}</th><th class="num">${esc(t('col.avgDeaths'))}</th></tr></thead>
        <tbody>${rows.map((r) => {
          const q = avgOf(r.items, 'queueSeconds'), d = avgOf(r.items, 'duration'), l = avgOf(r.items, 'loadSeconds');
          const deaths = avgOf(r.items.filter((m) => m.duration != null), 'deaths');
          return `<tr><td>${esc(r.name)}</td><td>${hbar(r.items.length, maxN, String(r.items.length))}</td>
            <td>${q != null ? hbar(q, maxQ, fmtDur(q), 's2') : '–'}</td>
            <td class="num">${d != null ? fmtDur(d) : '–'}</td><td class="num">${l != null ? fmtDur(l) : '–'}</td>
            <td class="num">${deaths != null ? deaths.toLocaleString(locale, { maximumFractionDigits: 1 }) : '–'}</td></tr>`;
        }).join('')}</tbody>
      </table></div>`;
    };

    const empty = !live?.arenaLogsDir ? t('arena.noInstall') : t('arena.empty');
    el.innerHTML = `
      <h1>${esc(t('view.arena'))}</h1>
      <p class="lede">${esc(t('arena.lede'))}</p>
      <div id="arenaLive">${arenaLiveHtml()}</div>
      <div class="filters">${rangeButtons(range)}</div>
      ${list.length || today.length ? `
      <div class="tiles">
        <div class="tile"><div class="t-label">${esc(t('arena.matches'))}</div><div class="t-value">${list.length}</div>
          <div class="t-sub">${esc(t('arena.today', { n: today.length }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('arena.playTime'))}</div><div class="t-value">${esc(fmtHours(total))}</div>
          <div class="t-sub">${esc(t('arena.perMatch', { t: done.length ? fmtDur(total / done.length) : '–' }))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('hist.avgQueue'))}</div><div class="t-value">${avgQueue != null ? fmtDur(avgQueue) : '–'}</div>
          <div class="t-sub">${esc(t('hist.untilMatch'))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('arena.avgLoad'))}</div><div class="t-value">${avgLoad != null ? fmtDur(avgLoad) : '–'}</div>
          <div class="t-sub">${esc(t('arena.untilStart'))}</div></div>
        <div class="tile"><div class="t-label">${esc(t('hist.topMap'))}</div><div class="t-value">${esc(maps[0]?.name || '–')}</div>
          <div class="t-sub">${maps[0] ? esc(count(maps[0].items.length)) : ''}</div></div>
      </div>
      <div class="grid-2">
        <div class="panel"><h2>${esc(t('arena.perDay', { n: days }))}</h2>${dayColumns(matches, 'start', () => 1, days, count)}</div>
        <div class="panel"><h2>${esc(t('arena.timePerDay', { n: days }))}</h2>${dayColumns(matches, 'start', (m) => m.duration || 0, days, fmtHours)}</div>
      </div>
      <div class="panel"><h2>${esc(t('hist.perMap'))}</h2>${groupTable(maps, 'col.map')}</div>
      <div class="panel"><h2>${esc(t('arena.perMode'))}</h2>${groupTable(modes, 'col.mode')}</div>
      <div class="panel"><h2>${esc(t('arena.recent'))}</h2><div class="table-wrap"><table class="data">
        <thead><tr><th>${esc(t('col.date'))}</th><th>${esc(t('col.map'))}</th><th>${esc(t('col.mode'))}</th><th class="num">${esc(t('col.dur'))}</th>
          <th class="num">${esc(t('col.queue'))}</th><th class="num">${esc(t('col.load'))}</th><th class="num">${esc(t('col.deaths'))}</th>
          <th class="num">${esc(t('col.group'))}</th><th>${esc(t('col.server'))}</th></tr></thead>
        <tbody>${list.slice(0, 100).map((m) => `<tr>
          <td>${fmtDate(m.start)} ${fmtTime(m.start)}</td><td>${esc(m.mapName || '–')}</td><td>${esc(m.modeName || '–')}</td>
          <td class="num">${m.duration != null ? fmtDur(m.duration) : '…'}${m.duration != null && !m.completed ? ` <span class="muted">${esc(t('arena.left'))}</span>` : ''}</td>
          <td class="num">${m.queueSeconds != null ? fmtDur(m.queueSeconds) : '–'}</td>
          <td class="num">${m.loadSeconds != null ? fmtDur(m.loadSeconds) : '–'}</td>
          <td class="num">${m.deaths}</td>
          <td class="num">${m.partySize > 1 ? m.partySize : esc(t('common.solo'))}</td>
          <td>${esc(m.server || '–')}</td></tr>`).join('')}</tbody>
      </table></div></div>` : `<div class="empty-state">${esc(empty)}</div>`}`;
    el.querySelectorAll('input[name=range]').forEach((r) => {
      r.onchange = () => {
        store.set('arenaRange', r.value);
        renderArena();
      };
    });
    tick();
  }

  function bindTooltips() {
    const tip = $('#tip');
    let hideTimer = null;
    const hide = () => {
      clearTimeout(hideTimer);
      tip.hidden = true;
    };
    const place = (x, y) => {
      const left = Math.min(x + 12, window.innerWidth - tip.offsetWidth - 8);
      const above = y - tip.offsetHeight - 10;
      tip.style.left = Math.max(8, left) + 'px';
      tip.style.top = (above < 8 ? y + 18 : above) + 'px';
    };
    const tipTarget = (e) => {
      const t = e.target.closest?.('[data-tip]');
      return t && t.dataset.tip ? t : null;
    };

    document.addEventListener('pointerover', (e) => {
      if (e.pointerType !== 'mouse') return;
      const t = tipTarget(e);
      if (!t) return hide();
      tip.textContent = t.dataset.tip;
      tip.hidden = false;
      place(e.clientX, e.clientY);
    });
    document.addEventListener('pointermove', (e) => {
      if (e.pointerType === 'mouse' && !tip.hidden) place(e.clientX, e.clientY);
    });
    document.addEventListener('pointerdown', (e) => {
      hide();
      if (e.pointerType === 'mouse') return;
      const t = tipTarget(e);
      if (!t || t.closest('#rail, .views, .floor-bar')) return;
      tip.textContent = t.dataset.tip;
      tip.hidden = false;
      place(e.clientX, e.clientY);
      hideTimer = setTimeout(hide, 2500);
    });
    window.addEventListener('scroll', hide, true);
  }

  const isLocalPage = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname);
  let phoneIp = null;

  async function renderPhone() {
    const body = $('#phoneBody');
    let info;
    try {
      info = await fetchJson('/api/phone');
    } catch (e) {
      body.innerHTML = `<p class="phone-note">${esc(t('phone.error', { msg: e.message }))}</p>`;
      return;
    }
    $('#phoneEnabled').checked = info.enabled;
    if (!info.enabled) {
      body.innerHTML = `<p class="phone-note">${esc(t('phone.off'))}</p>`;
      return;
    }
    if (!info.lan) {
      body.innerHTML = `<p class="phone-note">${esc(t('phone.restartNote'))}</p>`
        + `<button id="phoneRestart" class="btn phone-restart">${esc(t('phone.restart'))}</button>`;
      const btn = $('#phoneRestart');
      btn.onclick = async () => {
        btn.disabled = true;
        btn.textContent = t('phone.restarting');
        try { await post('/api/restart'); } catch { }
        for (let i = 0; i < 40; i++) {
          await sleep(1000);
          try {
            if ((await fetchJson('/api/phone')).lan) break;
          } catch { }
        }
        renderPhone();
      };
      return;
    }
    if (!info.addresses.length) {
      body.innerHTML = `<p class="phone-note">${esc(t('phone.noNet'))}</p>`;
      return;
    }
    if (!info.addresses.includes(phoneIp)) phoneIp = info.addresses[0];
    body.innerHTML = (info.addresses.length > 1
      ? `<div class="field-row"><span>${esc(t('phone.network'))}</span><select id="phoneIp">${info.addresses.map((a) => `<option ${a === phoneIp ? 'selected' : ''}>${esc(a)}</option>`).join('')}</select></div>`
      : '')
      + `<img class="qr" src="/api/phone/qr.png?ip=${encodeURIComponent(phoneIp)}&t=${Date.now()}" alt="${esc(t('phone.qrAlt'))}">`
      + `<div class="phone-url">http://${esc(phoneIp)}:${info.port}</div>`
      + `<ol class="phone-steps">${['phone.step1', 'phone.step2', 'phone.step3'].map((k) => `<li>${esc(t(k))}</li>`).join('')}</ol>`
      + `<p class="phone-note">${esc(t('phone.firewall'))}</p>`
      + `<button id="phoneRotate" class="link-btn">${esc(t('phone.rotate'))}</button>`;
    const select = $('#phoneIp');
    if (select) {
      select.onchange = () => {
        phoneIp = select.value;
        renderPhone();
      };
    }
    $('#phoneRotate').onclick = async () => {
      if (!confirm(t('phone.rotateConfirm'))) return;
      await post('/api/phone/rotate');
      renderPhone();
    };
  }

  const post = (url, body) => fetch(url, {
    method: 'POST',
    headers: { 'X-Shturman': '1', ...(body ? { 'Content-Type': 'application/json' } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });

  let eventSource = null;
  let tickTimer = null;
  const tabId = Math.random().toString(36).slice(2);
  let tabChannel = null;
  try { tabChannel = new BroadcastChannel('shturman'); } catch { }

  function claimTab() {
    tabChannel?.postMessage({ type: 'claim', id: tabId });
  }

  function releaseTab() {
    eventSource?.close();
    eventSource = null;
    setConn(false);
    $('#elsewhere').hidden = false;
  }

  function connect() {
    eventSource?.close();
    const es = new EventSource(`/api/events?lang=${encodeURIComponent(settings.lang)}`);
    eventSource = es;
    es.addEventListener('open', () => setConn(true));
    es.addEventListener('error', () => setConn(false));
    es.addEventListener('state', (e) => onState(JSON.parse(e.data)));
    es.addEventListener('position', (e) => onPosition(JSON.parse(e.data)));
  }

  function bindControls() {
    const auto = $('#autoMap');
    auto.checked = settings.autoMap;
    auto.onchange = () => {
      settings.autoMap = auto.checked;
      manualMapFor = null;
      saveSettings();
      maybeFollowRaidMap();
    };
    const sound = $('#sound');
    sound.checked = settings.sound;
    sound.onchange = () => {
      settings.sound = sound.checked;
      saveSettings();
      if (sound.checked) beep([880]);
    };
    for (const id of ['sceneMap', 'sceneTime', 'sceneWeather']) {
      const field = $('#' + id), key = field.type === 'checkbox' ? 'checked' : 'value';
      field[key] = settings[id];
      field.onchange = () => {
        settings[id] = field[key];
        saveSettings();
        renderScene();
      };
    }
    const animSound = $('#animSound');
    animSound.checked = settings.animSound;
    animSound.onchange = () => {
      settings.animSound = animSound.checked;
      saveSettings();
      if (!animSound.checked) ShturmanRaidEnd.mute();
    };
    document.querySelectorAll('[data-event]').forEach((c) => {
      c.checked = settings.eventCats[c.dataset.event] !== false;
      c.onchange = () => {
        settings.eventCats[c.dataset.event] = c.checked;
        saveSettings();
        renderFeed();
      };
    });
    $('#soundTest').onclick = () => beep(TONES.match);
    $('#hint').onclick = () => {
      shotHintUntil = 0;
      $('#hint').hidden = true;
    };
    const langSelect = $('#lang');
    langSelect.value = settings.lang;
    langSelect.onchange = async () => {
      settings.lang = langSelect.value;
      saveSettings();
      if (isLocalPage) post('/api/settings', { language: settings.lang });
      await relocalize();
      connect();
      reloadAll();
    };

    const serverSwitches = { deleteShots: 'deleteScreenshotsAfterRaid', discordPresence: 'discordPresence', debugOutput: 'debugOutput' };
    document.querySelectorAll('[data-pc]').forEach((el) => { el.hidden = !isLocalPage; });
    const shotsInput = $('#shotsDir');
    const showShots = (s) => {
      shotsInput.value = s.screenshotsCustom || s.screenshotsLocked ? s.screenshotsDir : '';
      shotsInput.placeholder = s.screenshotsDefault;
      shotsInput.disabled = $('#shotsDirSave').disabled = s.screenshotsLocked;
      $('#shotsDirReset').hidden = !s.screenshotsCustom || s.screenshotsLocked;
      const state = $('#shotsDirState');
      state.className = s.screenshotsFound ? 'ok' : 'warn';
      state.textContent = s.screenshotsLocked ? t('set.shotsDirLocked') : t(s.screenshotsFound ? 'set.shotsDirFound' : 'set.shotsDirMissing');
    };
    const saveShots = async (value) => {
      try {
        const res = await post('/api/settings', { screenshotsDir: value });
        if (!res.ok) throw new Error(String(res.status));
        showShots(await res.json());
        toast(t('set.saved'));
      } catch {
        toast(t('err.shotsDir'));
      }
    };
    $('#shotsDirSave').onclick = () => saveShots(shotsInput.value.trim());
    shotsInput.onkeydown = (e) => { if (e.key === 'Enter') saveShots(shotsInput.value.trim()); };
    $('#shotsDirReset').onclick = () => saveShots('');
    $('#openLogs').onclick = async () => {
      try {
        const res = await post('/api/logs/open');
        if (!res.ok) throw new Error(String(res.status));
      } catch {
        toast(t('err.settings'));
      }
    };
    fetchJson('/api/settings').then((s) => {
      for (const [id, key] of Object.entries(serverSwitches)) $('#' + id).checked = !!s[key];
      document.querySelectorAll('[data-discord]').forEach((el) => { el.hidden = !s.discordAvailable || !isLocalPage; });
      showShots(s);
      if (isLocalPage && s.language !== settings.lang) post('/api/settings', { language: settings.lang });
    }).catch(() => {});
    for (const [id, key] of Object.entries(serverSwitches)) {
      const input = $('#' + id);
      input.onchange = async () => {
        try {
          const res = await post('/api/settings', { [key]: input.checked });
          if (!res.ok) throw new Error(String(res.status));
        } catch {
          input.checked = !input.checked;
          toast(t('err.settings'));
        }
      };
    }
    document.addEventListener('visibilitychange', () => setTimeout(playRaidEnd, 300));
    $('#mapPicker').onchange = (e) => {
      if (view === 'map' && !$('#debrief').hidden) closeDebrief();
      if (raidPhase()) manualMapFor = raidKey();
      loadMap(e.target.value);
    };
    $('#floorBar').onclick = (e) => {
      const value = e.target.closest('[data-floor]')?.dataset.floor;
      if (!value) return;
      if (value === 'auto') {
        settings.autoFloor = !settings.autoFloor;
        saveSettings();
        markFloorBar();
        if (settings.autoFloor) renderPlayer();
        return;
      }
      settings.autoFloor = false;
      saveSettings();
      setFloor(value);
    };
    const follow = $('#follow');
    follow.checked = settings.follow;
    follow.onchange = () => {
      settings.follow = follow.checked;
      saveSettings();
    };
    document.querySelectorAll('input[name=style]').forEach((r) => {
      r.onchange = () => {
        settings.style = r.value;
        saveSettings();
        if (data) renderAll();
      };
    });
    $('#clearTrail').onclick = () => post('/api/trail/clear');

    document.querySelectorAll('.views button').forEach((b) => { b.onclick = () => setView(b.dataset.view); });
    document.querySelectorAll('#rail [data-panel]').forEach((b) => {
      b.onclick = () => openPanel(openPanelName === b.dataset.panel ? null : b.dataset.panel);
    });
    $('#drawerClose').onclick = () => openPanel(null);
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape' && openPanelName) openPanel(null);
    });

    document.querySelectorAll('input[name=questView]').forEach((r) => {
      r.checked = r.value === settings.questView;
      r.onchange = () => {
        settings.questView = r.value;
        saveSettings();
        renderMapQuests();
      };
    });
    $('#mapQuests').onclick = (e) => {
      const li = e.target.closest('[data-q]');
      if (li) focusObjective(li.dataset.q, +li.dataset.o);
    };

    bindKeys();

    $('#phoneRailBtn').hidden = !isLocalPage;
    $('#phoneEnabled').onchange = async (e) => {
      await post(`/api/phone/enabled/${e.target.checked}`);
      renderPhone();
    };

    const shutdown = $('#shutdown');
    shutdown.hidden = !isLocalPage;
    shutdown.onclick = async () => {
      if (!confirm(t('shutdown.confirm'))) return;
      eventSource?.close();
      try {
        const res = await post('/api/shutdown');
        if (!res.ok) throw new Error(String(res.status));
      } catch (e) {
        toast(t('shutdown.error', { msg: e.message }));
        return;
      }
      clearInterval(tickTimer);
      document.body.innerHTML = `<div class="stopped"><h1>${esc(t('shutdown.done'))}</h1><p>${esc(t('shutdown.doneText'))}</p></div>`;
    };

    $('#lobbyClose').onclick = () => {
      lobbyDismissedFor = raidKey();
      renderLobby();
    };
  }

  function uiLanguage() {
    const supported = (code) => (code && UI_LANGS.includes(code) ? code : null);
    if (settings.lang !== 'auto') return supported(settings.lang) || 'en';
    if (live?.gameLang) return supported(live.gameLang) || 'en';
    return supported((navigator.language || '').slice(0, 2).toLowerCase()) || 'en';
  }

  async function relocalize() {
    await setLanguage(uiLanguage());
    renderLayerPanel();
    renderMapPanels();
    renderStatus();
    renderFeed();
    renderMapQuests();
    renderKeys();
    renderLobby();
    if (view !== 'map') setView(view);
    if (openPanelName === 'phone') renderPhone();
  }

  function showSplash() {
    const key = live?.started || 'unknown';
    if (store.get('splashFor', null) === key) return;
    store.set('splashFor', key);
    const el = $('#splash'), btn = $('#splashClose');
    const close = () => {
      el.classList.add('out');
      setTimeout(() => { el.hidden = true; }, 400);
    };
    let left = 5;
    const label = () => {
      btn.disabled = left > 0;
      btn.textContent = left > 0 ? `${t('splash.continue')} (${left})` : t('splash.continue');
    };
    label();
    el.hidden = false;
    btn.onclick = close;
    $('#splash .bmc-btn').addEventListener('click', () => setTimeout(close, 300));
    const timer = setInterval(() => {
      left--;
      label();
      if (left <= 0) clearInterval(timer);
    }, 1000);
  }

  async function init() {
    try {
      const s = await (await fetch(`/api/status?lang=${encodeURIComponent(settings.lang)}`)).json();
      live = s;
      serverOffset = Date.parse(s.now) - Date.now();
    } catch { }
    renderScene();
    setInterval(renderScene, 60000);
    await setLanguage(uiLanguage());
    showSplash();
    buildLayerPanel();
    bindControls();
    bindTooltips();
    openPanel(isMobile() ? null : store.get('panel', null));
    if (live) {
      renderStatus();
      renderFeed();
    }
    if (tabChannel) tabChannel.onmessage = (e) => { if (e.data?.type === 'claim' && e.data.id !== tabId) releaseTab(); };
    $('#elsewhereUse').onclick = () => {
      $('#elsewhere').hidden = true;
      claimTab();
      connect();
    };
    claimTab();
    connect();
    await loadMapList();
    let start = store.get('map', 'customs');
    if (settings.autoMap && live?.mapKey && raidPhase()) start = live.mapKey;
    if (!mapList.some((m) => m.key === start)) start = mapList[0]?.key;
    await loadMap(start);
    if (live?.game === 'arena' && view === 'map') setView('arena');
    tickTimer = setInterval(tick, 1000);
  }

  init();
})();
