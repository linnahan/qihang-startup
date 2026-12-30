/* ============================================================
   启航 · 开机自启管家 — 界面逻辑
   ============================================================ */
(function () {
  'use strict';

  var $ = function (s, root) { return (root || document).querySelector(s); };
  var $$ = function (s, root) { return Array.prototype.slice.call((root || document).querySelectorAll(s)); };

  var KIND_META = {
    run: { label: '登录启动项', route: 'logon', icon: 'power' },
    task: { label: '计划任务', route: 'task', icon: 'calendar' },
    service: { label: '系统服务', route: 'service', icon: 'server' },
    folder: { label: '启动文件夹', route: 'folder', icon: 'folder' }
  };
  var VIEW_TO_KIND = { logon: 'run', task: 'task', service: 'service', folder: 'folder' };
  var VIEW_META = {
    logon: {
      kind: 'run', icon: 'power', eyebrow: '开机自启 · 登录时运行', title: '登录启动项',
      desc: '登录 Windows 时自动运行的程序与脚本，主要来自注册表的 Run 键和当前用户的启动配置。关闭后，下次登录时它不再自动启动；软件不会被卸载，需要时仍可手动打开。'
    },
    task: {
      kind: 'task', icon: 'calendar', eyebrow: '开机自启 · 按计划触发', title: '计划任务',
      desc: '系统中的计划任务。这里只列出带有“登录时”或“开机时”触发器的任务；普通定时任务、系统维护任务不会出现在这里。'
    },
    service: {
      kind: 'service', icon: 'server', eyebrow: '后台服务 · 开机自动启动', title: '系统服务',
      desc: '开机时自动启动的后台服务（启动类型为“自动”）。关闭会把启动类型改为“手动”，不会停止当前正在运行的服务，下次开机时它才不再自启。'
    },
    folder: {
      kind: 'folder', icon: 'folder', eyebrow: '开机自启 · 启动文件夹', title: '启动文件夹',
      desc: '放在 Windows“启动”文件夹里的程序和脚本。登录 Windows 后，系统会自动运行这里的快捷方式与脚本。'
    }
  };
  var GLYPH_MAP = {
    wand: 'wand', search: 'search', shield: 'shield', cloud: 'cloud', chat: 'chat', game: 'game', remote: 'remote',
    network: 'network', video: 'video', sync: 'sync', monitor: 'monitor', link: 'link', gear: 'gear', box: 'box',
    taskbar: 'taskbar', update: 'update', power: 'power', folder: 'folder', terminal: 'terminal', printer: 'printer',
    music: 'music', mail: 'mail', key: 'key', globe: 'globe', cart: 'cart', star: 'star', download: 'download',
    code: 'code', image: 'image', cpu: 'cpu', play: 'play', fire: 'fire', lock: 'lock'
  };

  var state = {
    scan: null,
    loading: true,
    error: null,
    refreshing: false,
    view: 'overview',
    prevView: null,
    query: '',
    filter: 'all',
    sort: 'default',
    selectedId: null,
    auditOpen: false,
    confirm: null,
    pending: new Set(),
    toast: null
  };

  var els = {};
  var lastMainMode = '';
  var renderedDrawerId = null;
  var seq = 0;
  var pendingReq = new Map();
  var opChain = Promise.resolve();
  var toastTimer = null;

  /* ---------------- helpers ---------------- */
  function hasHost() { return !!(window.chrome && window.chrome.webview && typeof window.chrome.webview.postMessage === 'function'); }

  function esc(value) {
    return String(value == null ? '' : value)
      .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
  }
  function escAttr(value) { return esc(value); }
  function ico(name, cls) {
    return '<svg class="ico' + (cls ? ' ' + cls : '') + '" aria-hidden="true"><use href="#i-' + name + '"></use></svg>';
  }
  function safeColor(c) { return (typeof c === 'string' && /^#[0-9a-fA-F]{3,8}$/.test(c)) ? c : '#5b5bd6'; }
  function tint(hex, alpha) {
    hex = safeColor(hex).slice(1);
    if (hex.length === 3) hex = hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
    var r = parseInt(hex.slice(0, 2), 16), g = parseInt(hex.slice(2, 4), 16), b = parseInt(hex.slice(4, 6), 16);
    return 'rgba(' + r + ',' + g + ',' + b + ',' + alpha + ')';
  }
  function truncate(text, max) {
    text = String(text == null ? '' : text);
    return text.length > max ? text.slice(0, max - 1) + '…' : text;
  }
  function parseTime(s) {
    if (!s) return null;
    var d = new Date(String(s).replace(/-/g, '/'));
    if (isNaN(d.getTime())) d = new Date(s);
    return isNaN(d.getTime()) ? null : d;
  }
  function pad2(n) { return n < 10 ? '0' + n : '' + n; }
  function formatClock(s) {
    var d = parseTime(s);
    if (!d) return s || '';
    return pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds());
  }
  function formatShort(s) {
    var d = parseTime(s);
    if (!d) return s || '';
    return pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + ' ' + pad2(d.getHours()) + ':' + pad2(d.getMinutes());
  }
  function formatFull(s) {
    var d = parseTime(s);
    if (!d) return s || '';
    return d.getFullYear() + '-' + pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + ' ' + pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds());
  }
  function titleOf(item) { return item.Title || item.Name || '未命名项目'; }
  function riskLabel(risk) {
    if (risk === 'high') return '高影响';
    if (risk === 'medium') return '需留意';
    if (risk === 'low') return '低风险';
    if (risk === 'protected') return '系统保护';
    return '需留意';
  }
  function riskClass(risk) {
    if (risk === 'high') return 'high';
    if (risk === 'medium') return 'medium';
    if (risk === 'low') return 'low';
    if (risk === 'protected') return 'protected';
    return 'medium';
  }
  function riskIcon(risk) {
    if (risk === 'high') return ico('alert');
    if (risk === 'medium') return ico('info');
    if (risk === 'protected') return ico('lock');
    return '';
  }
  function auditClass(action) {
    action = String(action || '');
    if (action.indexOf('关闭') >= 0 || action.indexOf('停用') >= 0) return 'off';
    if (action.indexOf('恢复') >= 0) return 'restore';
    return 'on';
  }
  function auditIcon(action) {
    var c = auditClass(action);
    return c === 'off' ? 'power' : (c === 'restore' ? 'undo' : 'check');
  }
  function findItem(id) {
    if (!state.scan || !id) return null;
    var arr = state.scan.Items;
    for (var i = 0; i < arr.length; i++) if (arr[i].Id === id) return arr[i];
    return null;
  }
  function normalizeScan(data) {
    var d = data || {};
    var items = Array.isArray(d.Items) ? d.Items.map(function (it) {
      var copy = Object.assign({}, it);
      copy.Tags = Array.isArray(copy.Tags) ? copy.Tags : [];
      return copy;
    }) : [];
    return {
      GeneratedAt: d.GeneratedAt || '',
      MachineName: d.MachineName || '',
      UserName: d.UserName || '',
      IsAdmin: !!d.IsAdmin,
      OsVersion: d.OsVersion || '',
      ScanSeconds: Number(d.ScanSeconds) || 0,
      AppVersion: d.AppVersion || '',
      Items: items,
      Audit: Array.isArray(d.Audit) ? d.Audit : []
    };
  }
  function itemIconHTML(item) {
    if (item.Icon) return '<img src="' + escAttr(item.Icon) + '" alt="" draggable="false">';
    var g = GLYPH_MAP[item.Glyph] || 'box';
    return ico(g);
  }
  function titleBit(risk) {
    return '<span class="badge badge-' + riskClass(risk) + '">' + riskIcon(risk) + esc(riskLabel(risk)) + '</span>';
  }

  /* ---------------- API bridge ---------------- */
  function postCmd(cmd) {
    if (!hasHost()) return;
    try { window.chrome.webview.postMessage({ Id: 0, Cmd: cmd }); } catch (e) { /* ignore */ }
  }
  function api(cmd, payload) {
    return new Promise(function (resolve, reject) {
      if (!hasHost()) { reject(new Error('当前不在启航桌面程序中运行。')); return; }
      var id = ++seq;
      pendingReq.set(id, { resolve: resolve, reject: reject });
      var req = Object.assign({ Id: id, Cmd: cmd }, payload || {});
      try { window.chrome.webview.postMessage(req); }
      catch (e) { pendingReq.delete(id); reject(e); }
    });
  }
  function onWebMessage(e) {
    var msg = e.data;
    if (typeof msg === 'string') { try { msg = JSON.parse(msg); } catch (err) { return; } }
    if (!msg || typeof msg !== 'object') return;
    if (msg.type === 'windowState') {
      document.documentElement.setAttribute('data-maximized', msg.maximized ? '1' : '0');
      return;
    }
    var p = pendingReq.get(msg.Id);
    if (!p) return;
    pendingReq.delete(msg.Id);
    if (msg.Ok) p.resolve(msg);
    else p.reject(new Error(msg.Error || '操作失败，请稍后重试。'));
  }

  /* ---------------- init / data loading ---------------- */
  function init() {
    els.main = $('#main');
    els.nav = $('#nav');
    els.searchInput = $('#searchInput');
    els.searchWrap = $('#searchWrap') || $('.search-wrap');
    els.searchClear = $('#searchClear');
    els.refreshBtn = $('#refreshBtn');
    els.deviceCard = $('#deviceCard');
    els.deviceUser = $('#deviceUser');
    els.deviceHost = $('#deviceHost');
    els.deviceAvatar = $('#deviceAvatar');
    els.deviceAdmin = $('#deviceAdmin');
    els.deviceScan = $('#deviceScan');
    els.crumb = $('#crumb');
    els.scanMeta = $('#scanMeta');
    els.overlayRoot = $('#overlayRoot');
    els.toastRoot = $('#toastRoot');

    if (!hasHost()) {
      state.loading = false;
      state.error = '请通过 QihangStartup.exe 打开本软件。当前界面需要与桌面程序通信，直接在浏览器中打开无法扫描系统。';
      render();
      return;
    }
    window.chrome.webview.addEventListener('message', onWebMessage);
    bindEvents();
    postCmd('winState');
    loadInitial();
  }

  function bindEvents() {
    document.addEventListener('click', onDocClick);
    document.addEventListener('change', function (e) {
      if (e.target && e.target.id === 'sortSelect') { state.sort = e.target.value; render(); }
    });
    document.addEventListener('mousedown', onMouseDown);
    document.addEventListener('dblclick', onDblClick);
    document.addEventListener('keydown', onKeyDown);
    els.searchInput.addEventListener('input', onSearchInput);
    els.searchClear.addEventListener('click', function (e) { e.preventDefault(); clearSearch(); });
  }

  async function loadInitial() {
    state.loading = true;
    state.error = null;
    state.refreshing = false;
    render();
    try {
      var res = await api('scan');
      state.scan = normalizeScan(res.Data);
      state.loading = false;
      state.error = null;
      render();
    } catch (err) {
      state.loading = false;
      state.error = (err && err.message) ? err.message : String(err);
      render();
    }
  }

  async function refresh() {
    if (state.refreshing || state.loading || !hasHost()) return;
    state.refreshing = true;
    updateChrome();
    try {
      var res = await api('scan');
      state.scan = normalizeScan(res.Data);
      state.refreshing = false;
      state.error = null;
      render();
      var secs = state.scan.ScanSeconds ? '，用时 ' + Number(state.scan.ScanSeconds).toFixed(1) + ' 秒' : '';
      showToast('扫描完成，共发现 ' + state.scan.Items.length + ' 项开机自启' + secs, { kind: 'ok' });
    } catch (err) {
      state.refreshing = false;
      render();
      showToast('扫描失败：' + ((err && err.message) ? err.message : String(err)), { kind: 'error' });
    }
  }

  /* ---------------- chrome ---------------- */
  function updateChrome() {
    var scan = state.scan;
    var viewTitle = state.view === 'search' ? '搜索结果' : ((VIEW_META[state.view] && VIEW_META[state.view].title) || '总览');
    els.crumb.textContent = viewTitle;
    if (scan) {
      var meta = (scan.MachineName || '本机') + ' · 上次扫描 ' + formatClock(scan.GeneratedAt);
      if (scan.ScanSeconds) meta += ' · 用时 ' + Number(scan.ScanSeconds).toFixed(1) + ' 秒';
      els.scanMeta.textContent = meta;
    } else {
      els.scanMeta.textContent = state.error ? '扫描未完成' : '正在准备扫描…';
    }

    $$('.nav-item').forEach(function (btn) {
      btn.classList.toggle('active', btn.dataset.nav === state.view);
    });
    if (scan) {
      var counts = { run: 0, task: 0, service: 0, folder: 0 };
      scan.Items.forEach(function (it) { if (counts[it.Kind] != null) counts[it.Kind]++; });
      var setBadge = function (id, n) { var el = $('#' + id); if (el) el.textContent = n > 0 ? String(n) : ''; };
      setBadge('navBadgeOverview', scan.Items.length);
      setBadge('navBadgeLogon', counts.run);
      setBadge('navBadgeTask', counts.task);
      setBadge('navBadgeService', counts.service);
      setBadge('navBadgeFolder', counts.folder);

      els.deviceUser.textContent = scan.UserName || '本机用户';
      els.deviceHost.textContent = scan.MachineName || '本机';
      var initial = (scan.UserName || 'S').trim().charAt(0).toUpperCase() || 'S';
      els.deviceAvatar.textContent = initial;
      els.deviceAdmin.innerHTML = scan.IsAdmin ? ico('shield') + '管理员' : ico('info') + '标准权限';
      els.deviceAdmin.classList.toggle('off', !scan.IsAdmin);
      els.deviceScan.textContent = '上次扫描 ' + formatClock(scan.GeneratedAt);
      if (els.deviceCard) els.deviceCard.title = scan.OsVersion || '';
    }

    els.refreshBtn.classList.toggle('spinning', !!state.refreshing);
    els.refreshBtn.disabled = !!state.refreshing || !!state.loading;
    var hasVal = els.searchInput.value.length > 0;
    els.searchWrap.classList.toggle('has-value', hasVal);
    els.searchClear.hidden = !hasVal;
  }

  function render() {
    updateChrome();
    var mode = state.loading ? 'loading' : (((!state.scan) || (state.error && !state.scan)) ? 'error' : 'view');
    if (mode === 'loading') {
      if (lastMainMode !== 'loading') els.main.innerHTML = loadingHTML();
    } else if (mode === 'error') {
      els.main.innerHTML = errorHTML(state.error || '没有获取到扫描数据，请重试。');
    } else {
      els.main.innerHTML = state.view === 'overview' ? overviewHTML() : listHTML();
    }
    lastMainMode = mode;
    renderOverlays();
    renderToast();
  }

  function loadingHTML() {
    return '<div class="loading-view">' +
      '<div class="loader"><div class="loader-ring"></div><div class="loader-logo"><svg viewBox="0 0 24 24"><use href="#i-logo"></use></svg></div></div>' +
      '<h2>正在扫描这台电脑的开机自启项</h2>' +
      '<p>读取登录启动项、计划任务、系统服务与启动文件夹…</p>' +
      '<div class="skeleton-list">' +
      '<div class="skeleton-row"><span class="sk sk-ico"></span><span class="sk-lines"><span class="sk sk-t1"></span><span class="sk sk-t2"></span></span></div>' +
      '<div class="skeleton-row"><span class="sk sk-ico"></span><span class="sk-lines"><span class="sk sk-t1 short"></span><span class="sk sk-t2"></span></span></div>' +
      '<div class="skeleton-row"><span class="sk sk-ico"></span><span class="sk-lines"><span class="sk sk-t1"></span><span class="sk sk-t2"></span></span></div>' +
      '</div></div>';
  }
  function errorHTML(message) {
    return '<div class="error-view">' +
      '<div class="error-art">' + ico('alert') + '</div>' +
      '<h2>扫描没有完成</h2>' +
      '<p>' + esc(message || '发生未知错误，请重试。') + '</p>' +
      '<button class="btn btn-primary" type="button" data-action="retry">' + ico('refresh') + '重新扫描</button>' +
      '</div>';
  }

  /* ---------------- navigation / search ---------------- */
  function navigate(view) {
    state.view = view;
    state.prevView = null;
    state.filter = 'all';
    state.query = '';
    els.searchInput.value = '';
    render();
    els.main.scrollTop = 0;
  }
  function onSearchInput() {
    var raw = els.searchInput.value;
    var q = raw.trim();
    var wasSearch = state.view === 'search';
    state.query = raw;
    if (q && !wasSearch) {
      state.prevView = state.view;
      state.filter = 'all';
      state.view = 'search';
    } else if (!q && wasSearch) {
      state.view = state.prevView || 'overview';
      state.prevView = null;
      state.filter = 'all';
    }
    render();
    els.main.scrollTop = 0;
  }
  function clearSearch() {
    els.searchInput.value = '';
    state.query = '';
    if (state.view === 'search') {
      state.view = state.prevView || 'overview';
      state.prevView = null;
      state.filter = 'all';
    }
    render();
    els.main.scrollTop = 0;
    try { els.searchInput.focus(); } catch (e) { /* ignore */ }
  }

  /* ---------------- item filtering ---------------- */
  function haystack(item) {
    return [item.Title, item.Name, item.TechnicalName, item.Description, item.Impact, item.Advice, item.Source,
      item.Command, item.Path, item.Args, item.Publisher, item.TriggerInfo, item.RiskLabel,
      (item.Tags || []).join(' ')].join(' ').toLowerCase();
  }
  function filterAndSort(base) {
    var items = base.filter(function (it) {
      if (state.filter === 'enabled') return !!it.Enabled;
      if (state.filter === 'disabled') return !it.Enabled;
      if (state.filter === 'high') return it.Risk === 'high';
      return true;
    });
    if (state.sort === 'name') {
      items.sort(function (a, b) { return titleOf(a).localeCompare(titleOf(b), 'zh-Hans-CN', { sensitivity: 'base' }); });
    } else if (state.sort === 'risk') {
      var rank = { high: 0, medium: 1, low: 2, protected: 3 };
      items.sort(function (a, b) {
        var d = (rank[a.Risk] == null ? 1 : rank[a.Risk]) - (rank[b.Risk] == null ? 1 : rank[b.Risk]);
        if (d !== 0) return d;
        return (b.Enabled ? 1 : 0) - (a.Enabled ? 1 : 0);
      });
    } else if (state.sort === 'status') {
      items.sort(function (a, b) { return (b.Enabled ? 1 : 0) - (a.Enabled ? 1 : 0); });
    }
    return items;
  }

  function highlight(text, query) {
    var raw = String(text == null ? '' : text);
    var tokens = String(query || '').trim().split(/\s+/).filter(Boolean);
    if (!tokens.length) return esc(raw);
    var lower = raw.toLowerCase();
    var ranges = [];
    tokens.forEach(function (tok) {
      var t = tok.toLowerCase();
      if (!t) return;
      var idx = 0;
      while (idx <= lower.length) {
        var at = lower.indexOf(t, idx);
        if (at < 0) break;
        ranges.push([at, at + t.length]);
        idx = at + t.length;
      }
    });
    if (!ranges.length) return esc(raw);
    ranges.sort(function (a, b) { return a[0] - b[0]; });
    var merged = [];
    ranges.forEach(function (r) {
      if (merged.length && r[0] <= merged[merged.length - 1][1]) {
        if (r[1] > merged[merged.length - 1][1]) merged[merged.length - 1][1] = r[1];
      } else merged.push([r[0], r[1]]);
    });
    var out = '', pos = 0;
    merged.forEach(function (r) {
      out += esc(raw.slice(pos, r[0])) + '<mark>' + esc(raw.slice(r[0], r[1])) + '</mark>';
      pos = r[1];
    });
    out += esc(raw.slice(pos));
    return out;
  }

  /* ---------------- overview ---------------- */
  function greet() {
    var h = new Date().getHours();
    if (h < 5) return '夜深了';
    if (h < 11) return '早上好';
    if (h < 13) return '中午好';
    if (h < 18) return '下午好';
    return '晚上好';
  }

  function statCard(route, icon, tone, label, kind) {
    var items = state.scan.Items.filter(function (it) { return it.Kind === kind; });
    var enabled = items.filter(function (it) { return it.Enabled; }).length;
    var foot = items.length ? '<b>' + enabled + ' 项</b>已启用' : '未发现此类项目';
    return '<button class="stat-card" type="button" data-nav="' + route + '">' +
      '<div class="stat-top"><span class="stat-ico tone-' + tone + '">' + ico(icon) + '</span><span class="stat-label">' + esc(label) + '</span><span class="stat-arrow">' + ico('arrow-right') + '</span></div>' +
      '<div class="stat-num"><strong>' + items.length + '</strong><span>项</span></div>' +
      '<div class="stat-foot"><span>' + foot + '</span><span>查看全部</span></div>' +
      '</button>';
  }

  function auditRowHTML(entry) {
    var cls = auditClass(entry.Action);
    return '<div class="audit-row" title="' + escAttr(entry.Detail || '') + '">' +
      '<span class="audit-dot ' + cls + '">' + ico(auditIcon(entry.Action)) + '</span>' +
      '<div class="audit-main"><div class="audit-title">' + esc(entry.Title || '未命名项目') + '</div>' +
      '<div class="audit-meta"><span>' + esc(entry.Action || '') + '</span><span class="sep"></span><span>' + esc(formatShort(entry.Time)) + '</span></div></div>' +
      '</div>';
  }

  function overviewHTML() {
    var scan = state.scan;
    var items = scan.Items;
    var total = items.length;
    var enabled = items.filter(function (it) { return it.Enabled; }).length;
    var disabled = total - enabled;
    var high = items.filter(function (it) { return it.Enabled && it.Risk === 'high'; });
    var locked = items.filter(function (it) { return it.CanToggle === false; }).length;
    var rate = total ? Math.round(enabled / total * 100) : 0;
    var circ = 2 * Math.PI * 52;
    var dash = (circ * rate / 100).toFixed(1);
    var who = scan.UserName || '你好';

    var heroLine = '这台电脑共有 <b>' + total + '</b> 项开机自启，其中 <b>' + enabled + '</b> 项正在启用。';
    if (high.length) heroLine += ' 有 <b>' + high.length + '</b> 项高影响项正在运行，建议逐项确认是否真的需要。';
    else if (total) heroLine += ' 目前没有高影响项在运行，整体状态不错。';
    else heroLine += ' 没有发现需要管理的自启项。';

    var chips = '<span class="hero-chip"><i></i>已启用 ' + enabled + '</span>' +
      '<span class="hero-chip off"><i></i>已关闭 ' + disabled + '</span>' +
      (high.length ? '<span class="hero-chip warn"><i></i>高影响 ' + high.length + '</span>' : '') +
      (locked ? '<span class="hero-chip"><i></i>系统保护 ' + locked + '</span>' : '');

    var hero = '<section class="hero">' +
      '<div class="hero-copy">' +
      '<div class="hero-eyebrow">' + ico('sparkle') + greet() + '，' + esc(who) + '</div>' +
      '<h1>开机自启，<em>尽在掌握</em></h1>' +
      '<p>' + heroLine + '</p>' +
      '<div class="hero-chips">' + chips + '</div>' +
      '</div>' +
      '<div class="hero-ring" aria-label="已启用 ' + enabled + ' 项，共 ' + total + ' 项">' +
      '<svg viewBox="0 0 132 132"><circle class="ring-track" cx="66" cy="66" r="52" fill="none" stroke-width="9"></circle>' +
      '<circle class="ring-bar" cx="66" cy="66" r="52" fill="none" stroke-width="9" stroke-linecap="round" stroke-dasharray="' + dash + ' ' + circ.toFixed(1) + '"></circle></svg>' +
      '<div class="hero-ring-center"><strong>' + enabled + '</strong><span>正在启用</span></div>' +
      '</div></section>';

    var stats = '<div class="stat-grid">' +
      statCard('logon', 'power', 'indigo', '登录启动项', 'run') +
      statCard('task', 'calendar', 'sky', '计划任务', 'task') +
      statCard('service', 'server', 'green', '系统服务', 'service') +
      statCard('folder', 'folder', 'amber', '启动文件夹', 'folder') +
      '</div>';

    var catOrder = [
      { kind: 'run', route: 'logon', label: '登录启动项', icon: 'power', color: '#6366F1' },
      { kind: 'task', route: 'task', label: '计划任务', icon: 'calendar', color: '#0EA5E9' },
      { kind: 'service', route: 'service', label: '系统服务', icon: 'server', color: '#10B981' },
      { kind: 'folder', route: 'folder', label: '启动文件夹', icon: 'folder', color: '#F59E0B' }
    ];
    var breakRows = catOrder.map(function (c) {
      var list = items.filter(function (it) { return it.Kind === c.kind; });
      var en = list.filter(function (it) { return it.Enabled; }).length;
      var pct = list.length ? Math.round(en / list.length * 100) : 0;
      return '<button class="break-row" type="button" data-nav="' + c.route + '">' +
        '<span class="break-ico" style="background:' + tint(c.color, 0.13) + ';color:' + c.color + '">' + ico(c.icon) + '</span>' +
        '<span class="break-main"><span class="break-line"><span class="break-name">' + c.label + '</span><span class="break-count"><b>' + en + '</b> / ' + list.length + ' 项启用</span></span>' +
        '<span class="break-bar"><span class="break-fill" style="width:' + pct + '%;background:' + c.color + '"></span></span></span>' +
        '<span class="break-chevron">' + ico('chevron') + '</span></button>';
    }).join('');

    var categoryCard = '<div class="card"><div class="card-head">' + ico('server') + '<h3>自启分布</h3><span class="head-sub">按来源查看</span><span class="spacer"></span><button class="link-btn" type="button" data-nav="overview" style="visibility:hidden">查看</button></div>' +
      '<div class="break-list">' + breakRows + '</div></div>';

    var attItems = high.slice(0, 4).map(function (it) {
      var m = KIND_META[it.Kind] || KIND_META.run;
      return '<button class="attention-item" type="button" data-action="open" data-id="' + escAttr(it.Id) + '">' +
        '<span class="att-ico">' + ico('alert') + '</span>' +
        '<span class="att-main"><span class="att-title">' + esc(titleOf(it)) + '</span><span class="att-sub">' + esc(m.label + ' · ' + (it.Source || '')) + '</span></span>' +
        '<span class="att-go">查看' + ico('chevron') + '</span></button>';
    }).join('');

    var attentionInner;
    if (high.length) attentionInner = '<div class="attention-list">' + attItems + '</div>';
    else attentionInner = '<div class="empty-inline"><span class="ok-ico">' + ico('check') + '</span><span>目前没有高影响项在运行，启动状态比较清爽。</span></div>';
    var attentionFoot = high.length
      ? '<div class="attention-foot">' + ico('info') + '<span>' + (high.length > 4 ? '还有 ' + (high.length - 4) + ' 项高影响项未列出，可在各分类中筛选「高影响」查看。' : '高影响项不一定拖慢开机，但关闭前请确认它的用途。') + '</span></div>'
      : '';
    var attentionCard = '<div class="card"><div class="card-head">' + ico('alert') + '<h3>需要留意</h3><span class="head-sub">' + (high.length ? high.length + ' 项高影响开启中' : '状态良好') + '</span></div>' +
      attentionInner + attentionFoot + '</div>';

    var audit = scan.Audit.slice(0, 4);
    var auditBody = audit.length
      ? audit.map(auditRowHTML).join('')
      : '<div class="empty-audit">' + ico('history') + '<b>还没有操作记录</b>在列表里切换任意一项的开机自启后，这里会出现记录。</div>';
    var auditCard = '<div class="card"><div class="card-head">' + ico('history') + '<h3>最近操作</h3><span class="spacer"></span><button class="link-btn" type="button" data-action="audit">全部记录' + ico('chevron') + '</button></div>' +
      '<div class="audit-list">' + auditBody + '</div></div>';

    var tipCard = '<div class="card tip-card"><div class="card-head">' + ico('lightbulb') + '<h3>小提示</h3></div>' +
      '<div class="tip-body">' +
      '<p><span class="tip-dot">●</span><b>关闭自启 ≠ 卸载软件。</b>关闭后只是下次开机或登录时不再自动运行，软件仍然可以手动打开。</p>' +
      '<p><span class="tip-dot">●</span><b>随时可以反悔。</b>再次打开开关即可恢复；每次改动都会写进「操作记录」，也可以在提示条里点「撤销」。</p>' +
      '<p><span class="tip-dot">●</span><b>带锁的项目不要硬关。</b>标记为「系统保护」或「不可切换」的项目，建议保持原样。</p>' +
      '</div></div>';

    return '<section class="view view-overview">' + hero + stats +
      '<div class="dash-grid"><div class="dash-col">' + categoryCard + attentionCard + '</div>' +
      '<div class="dash-col">' + auditCard + tipCard + '</div></div></section>';
  }

  /* ---------------- list views ---------------- */
  function itemHTML(item) {
    var meta = KIND_META[item.Kind] || KIND_META.run;
    var title = titleOf(item);
    var enabled = !!item.Enabled;
    var allowed = item.CanToggle !== false;
    var pending = state.pending.has(item.Id);
    var risk = item.Risk || 'medium';
    var q = state.view === 'search' ? state.query : '';
    var desc = item.Description || item.Impact || '暂无说明。';
    var isSearch = state.view === 'search';

    var badges = '';
    if (isSearch) badges += '<span class="badge badge-cat">' + esc(meta.label) + '</span>';
    badges += titleBit(risk);
    if (item.DisabledByApp) badges += '<span class="badge badge-app" title="由本工具于 ' + escAttr(item.ChangedAt || '') + ' 关闭">' + ico('power') + '本工具已关闭</span>';

    var metaParts = [];
    if (item.Source) metaParts.push('<span class="meta-chip">' + ico(meta.icon) + esc(truncate(item.Source, 46)) + '</span>');
    if (item.Kind === 'task' && item.TriggerInfo) metaParts.push('<span class="meta-text" title="' + escAttr(item.TriggerInfo) + '">' + esc(item.TriggerInfo) + '</span>');
    else if (item.Kind === 'service' && item.StartMode) metaParts.push('<span class="meta-text">启动类型：' + esc(item.StartMode) + '</span>');
    if (item.Publisher) metaParts.push('<span class="meta-text" title="发布者：' + escAttr(item.Publisher) + '">发布者：' + esc(item.Publisher) + '</span>');

    var switchTitle = allowed ? (pending ? '正在处理…' : (enabled ? '点击关闭开机自启' : '点击重新启用开机自启')) : (item.ProtectedReason || '系统保护项，不可切换');
    var stateLabel = pending ? '<span class="state-label busy">处理中…</span>' : (enabled ? '<span class="state-label on">已启用</span>' : '<span class="state-label off">已关闭</span>');
    var lockNote = allowed ? '' : '<span class="protect-note" title="' + escAttr(item.ProtectedReason || '系统保护项，不可切换') + '">' + ico('lock') + '不可切换</span>';

    return '<article class="item' + (enabled ? '' : ' is-off') + '" data-id="' + escAttr(item.Id) + '">' +
      '<span class="item-icon" style="--c:' + safeColor(item.Color) + '">' + itemIconHTML(item) + '</span>' +
      '<div class="item-main">' +
      '<div class="item-top">' +
      '<button class="item-title-btn" type="button" data-action="open" title="' + escAttr(title) + '">' + highlight(title, q) + '</button>' +
      badges +
      '</div>' +
      '<p class="item-desc">' + highlight(desc, q) + '</p>' +
      (metaParts.length ? '<div class="item-meta">' + metaParts.join('') + '</div>' : '') +
      '</div>' +
      '<div class="item-side">' + stateLabel +
      '<button class="switch' + (enabled ? ' on' : '') + (pending ? ' is-busy' : '') + '" type="button" role="switch" aria-checked="' + (enabled ? 'true' : 'false') + '" aria-label="' + (enabled ? '关闭 ' : '启用 ') + escAttr(title) + ' 的开机自启" title="' + escAttr(switchTitle) + '" data-action="toggle"' + ((!allowed || pending) ? ' disabled' : '') + '><span class="knob"></span></button>' +
      lockNote + '</div>' +
      '</article>';
  }

  function emptyBlock(kind) {
    if (kind === 'search') {
      return '<div class="empty-state"><div class="empty-art">' + ico('search') + '</div><h3>没有找到匹配的自启项</h3><p>换个关键词试试，比如“更新”“云盘”“计划任务”，或者检查有没有多打了字。</p><button class="btn btn-primary" type="button" data-action="clearSearch">' + ico('close') + '清空搜索</button></div>';
    }
    if (kind === 'filter') {
      return '<div class="empty-state"><div class="empty-art">' + ico('filter') + '</div><h3>当前筛选下没有项目</h3><p>试试切换到「全部」，或换一个筛选条件看看。</p><button class="btn btn-primary" type="button" data-action="resetFilter">' + ico('check') + '查看全部</button></div>';
    }
    var meta = VIEW_META[state.view] || VIEW_META.logon;
    return '<div class="empty-state"><div class="empty-art">' + ico(meta.icon) + '</div><h3>这一类目前没有开机自启项</h3><p>' + esc(meta.desc) + '</p></div>';
  }

  function listHTML() {
    var scan = state.scan;
    var isSearch = state.view === 'search';
    var q = state.query.trim();
    var meta = isSearch ? { icon: 'search', eyebrow: '全局搜索', title: '搜索结果' } : (VIEW_META[state.view] || VIEW_META.logon);
    var base;
    if (isSearch) {
      var tokens = q.toLowerCase().split(/\s+/).filter(Boolean);
      base = scan.Items.filter(function (it) {
        var hay = haystack(it);
        for (var i = 0; i < tokens.length; i++) if (hay.indexOf(tokens[i]) < 0) return false;
        return true;
      });
    } else {
      var kind = VIEW_TO_KIND[state.view];
      base = scan.Items.filter(function (it) { return it.Kind === kind; });
    }
    var counts = {
      all: base.length,
      enabled: base.filter(function (it) { return it.Enabled; }).length,
      disabled: base.filter(function (it) { return !it.Enabled; }).length,
      high: base.filter(function (it) { return it.Risk === 'high'; }).length
    };
    var items = filterAndSort(base);

    var headDesc = isSearch
      ? '在全部开机自启项中查找 “<b>' + esc(q) + '</b>”，匹配名称、作用、发布者和启动命令。'
      : esc(meta.desc);
    var head = '<div class="page-head"><div>' +
      '<div class="page-eyebrow">' + ico(meta.icon) + ' ' + esc(meta.eyebrow) + '</div>' +
      '<h1>' + esc(meta.title) + ' <span class="count-pill">' + base.length + '</span></h1>' +
      '<p>' + headDesc + '</p>' +
      '</div></div>';

    var chipDefs = [
      ['all', '全部', counts.all], ['enabled', '已启用', counts.enabled],
      ['disabled', '已关闭', counts.disabled], ['high', '高影响', counts.high]
    ];
    var chips = chipDefs.map(function (c) {
      return '<button class="chip' + (state.filter === c[0] ? ' active' : '') + '" type="button" data-filter="' + c[0] + '">' + c[1] + ' <span class="num">' + c[2] + '</span></button>';
    }).join('');

    var sortOptions = [
      ['default', '默认排序'], ['name', '名称 A–Z'], ['risk', '风险优先'], ['status', '已启用优先']
    ].map(function (o) {
      return '<option value="' + o[0] + '"' + (state.sort === o[0] ? ' selected' : '') + '>' + o[1] + '</option>';
    }).join('');

    var toolbar = '<div class="list-toolbar"><div class="chips" role="group" aria-label="筛选">' + chips + '</div>' +
      '<div class="toolbar-right"><span class="result-count">显示 ' + items.length + ' 项</span>' +
      '<span class="select-wrap"><select class="sort-select" id="sortSelect" aria-label="排序方式">' + sortOptions + '</select></span></div></div>';

    var body;
    if (!base.length) body = emptyBlock(isSearch ? 'search' : 'empty');
    else if (!items.length) body = emptyBlock('filter');
    else body = '<div class="item-list">' + items.map(itemHTML).join('') + '</div>';

    return '<section class="view view-list">' + head + '<div class="card list-card">' + toolbar + body + '</div></section>';
  }

  /* ---------------- overlays ---------------- */
  function renderOverlays() {
    var item = state.selectedId ? findItem(state.selectedId) : null;
    if (state.selectedId && !item) state.selectedId = null;
    if (state.confirm && !findItem(state.confirm.id)) state.confirm = null;
    var sameDrawer = !!(item && renderedDrawerId === item.Id);
    var prevScroll = 0;
    if (sameDrawer) {
      var oldBody = els.overlayRoot.querySelector('.drawer-body');
      if (oldBody) prevScroll = oldBody.scrollTop;
    }
    var html = '';
    if (item) html += drawerHTML(item);
    if (state.auditOpen) html += auditModalHTML();
    if (state.confirm) html += confirmModalHTML();
    els.overlayRoot.innerHTML = html;
    if (sameDrawer) {
      var d = els.overlayRoot.querySelector('.drawer');
      if (d) d.style.animation = 'none';
      var nb = els.overlayRoot.querySelector('.drawer-body');
      if (nb) nb.scrollTop = prevScroll;
    }
    renderedDrawerId = item ? item.Id : null;
  }

  function openDrawer(id) {
    if (!findItem(id)) return;
    state.selectedId = id;
    renderOverlays();
  }
  function closeDrawer() { state.selectedId = null; renderOverlays(); }
  function openAudit() {
    if (!state.scan) { showToast(state.loading ? '正在扫描，请稍后再查看操作记录。' : '暂时没有可查看的操作记录。', { kind: 'error' }); return; }
    state.auditOpen = true;
    renderOverlays();
  }
  function closeAudit() { state.auditOpen = false; renderOverlays(); }
  function cancelConfirm() { state.confirm = null; renderOverlays(); }

  function drawerHTML(item) {
    var meta = KIND_META[item.Kind] || KIND_META.run;
    var title = titleOf(item);
    var allowed = item.CanToggle !== false;
    var pending = state.pending.has(item.Id);
    var enabled = !!item.Enabled;
    var risk = item.Risk || 'medium';
    var command = item.Command || item.Path || '';
    var trigger = item.TriggerInfo || '';
    var hint;
    if (pending) hint = '正在应用更改，请稍候…';
    else if (enabled) {
      if (item.Kind === 'task') hint = '当前已启用' + (trigger ? '，触发条件：' + trigger : '，满足计划任务触发条件时会自动运行') + '。';
      else if (item.Kind === 'service') hint = '当前已启用，启动类型：' + (item.StartMode || '自动') + '。关闭只会改为“手动”，不会停止当前正在运行的服务。';
      else hint = '当前已启用，登录 Windows 时会自动运行。';
    } else {
      if (item.Kind === 'task') hint = '已关闭，满足触发条件时不会自动运行。';
      else if (item.Kind === 'service') hint = '已关闭，下次开机时不会自动启动；需要时仍可在“服务”中手动启动。';
      else hint = '已关闭，下次登录 Windows 时不会自动运行。';
    }

    var badges = titleBit(risk);
    if (item.DisabledByApp) badges += '<span class="badge badge-app" title="' + escAttr(item.ChangedAt || '') + '">' + ico('power') + '本工具已关闭</span>';
    if (!allowed) badges += '<span class="badge badge-protected">' + ico('lock') + '不可切换</span>';

    var banner = '';
    if (item.DisabledByApp) banner += '<div class="banner banner-amber">' + ico('info') + '<div class="banner-text"><b>由本工具关闭于 ' + esc(item.ChangedAt || '—') + '。</b> 这是你之前的操作，随时可以重新启用，每次改动都会记录在「操作记录」里。</div></div>';
    if (item.EffectiveNote) banner += '<div class="banner banner-blue">' + ico('info') + '<div class="banner-text">' + esc(item.EffectiveNote) + '</div></div>';
    if (!allowed) banner += '<div class="banner banner-slate">' + ico('lock') + '<div class="banner-text"><b>不可一键切换：</b>' + esc(item.ProtectedReason || '这是系统保护项，建议保持原样。') + '</div></div>';

    var infoRows = [];
    infoRows.push(['来源类型', meta.label]);
    if (item.Source) infoRows.push(['来源位置', item.Source]);
    if (item.Kind === 'service' && item.StartMode) infoRows.push(['启动类型', item.StartMode]);
    else if (item.Kind === 'task' && trigger) infoRows.push(['触发条件', trigger]);
    else if (item.Kind === 'run' || item.Kind === 'folder') infoRows.push(['启动方式', '登录 Windows 时自动运行']);
    if (item.UserName) infoRows.push(['运行账户', item.UserName]);
    if (item.Location && item.Location !== item.Source) infoRows.push(['所在位置', item.Location]);
    if (item.Publisher) infoRows.push(['发布者', item.Publisher]);
    if (item.Version) infoRows.push(['版本', item.Version]);

    var kvHTML = infoRows.map(function (r) {
      return '<dt>' + esc(r[0]) + '</dt><dd>' + esc(r[1]) + '</dd>';
    }).join('');

    var switchTitle = allowed ? (pending ? '正在处理…' : (enabled ? '点击关闭开机自启' : '点击重新启用开机自启')) : (item.ProtectedReason || '系统保护项，不可切换');
    var switchHTML = '<button class="switch' + (enabled ? ' on' : '') + (pending ? ' is-busy' : '') + '" type="button" role="switch" aria-checked="' + (enabled ? 'true' : 'false') + '" aria-label="' + (enabled ? '关闭 ' : '启用 ') + escAttr(title) + ' 的开机自启" title="' + escAttr(switchTitle) + '" data-action="drawerToggle" data-id="' + escAttr(item.Id) + '"' + ((!allowed || pending) ? ' disabled' : '') + '><span class="knob"></span></button>';

    var codeBlock = '';
    if (command) {
      codeBlock = '<section class="detail-block"><h3 class="detail-h">' + ico('terminal') + '命令或文件路径</h3>' +
        '<div class="code-box"><code>' + esc(command) + '</code><button class="copy-btn" type="button" data-action="copy" title="复制" aria-label="复制命令或路径">' + ico('copy') + '</button></div></section>';
    }

    var foot;
    if (allowed) {
      foot = '<button class="btn btn-outline" type="button" data-action="drawerLocation">' + ico('external') + '打开系统位置</button>' +
        '<button class="btn ' + (enabled ? 'btn-danger' : 'btn-success') + '" type="button" data-action="drawerToggle" data-id="' + escAttr(item.Id) + '"' + (pending ? ' disabled' : '') + '>' + ico(enabled ? 'power' : 'check') + (pending ? '处理中…' : (enabled ? '关闭开机自启' : (item.DisabledByApp ? '重新启用' : '启用开机自启'))) + '</button>';
    } else {
      foot = '<div class="foot-note">' + ico('lock') + '<span>' + esc(item.ProtectedReason || '系统保护项不可一键切换，可在系统工具中手动调整。') + '</span></div>' +
        '<button class="btn btn-outline auto" type="button" data-action="drawerLocation">' + ico('external') + '打开系统位置</button>';
    }

    return '<div class="drawer-backdrop" data-action="closeDrawer"></div>' +
      '<aside class="drawer" role="dialog" aria-modal="true" aria-label="' + escAttr(title) + '">' +
      '<div class="drawer-head">' +
      '<span class="drawer-icon" style="--c:' + safeColor(item.Color) + '">' + itemIconHTML(item) + '</span>' +
      '<div class="drawer-title-wrap"><div class="drawer-eyebrow">' + ico(meta.icon) + esc(meta.label) + (item.Source ? ' · ' + esc(truncate(item.Source, 38)) : '') + '</div>' +
      '<h2 class="drawer-title">' + esc(title) + '</h2><div class="drawer-badges">' + badges + '</div></div>' +
      '<button class="icon-btn drawer-close" type="button" data-action="closeDrawerX" aria-label="关闭详情">' + ico('close') + '</button>' +
      '</div>' +
      '<div class="drawer-body">' +
      '<div class="drawer-status-row"><div><div class="drawer-status-label">当前状态</div><div class="drawer-status-value ' + (enabled ? 'on' : 'off') + '"><span class="dot"></span>' + (pending ? '正在应用更改…' : (enabled ? '已启用' : '已关闭')) + '</div><div class="drawer-status-hint">' + esc(hint) + '</div></div><div class="drawer-status-actions">' + switchHTML + '</div></div>' +
      banner +
      '<section class="detail-block"><h3 class="detail-h">' + ico('info') + '它是什么</h3><p class="detail-text">' + esc(item.Description || '暂无说明。') + '</p></section>' +
      '<section class="detail-block"><h3 class="detail-h risk-h">' + ico('alert') + '对开机的影响</h3><div class="detail-box impact"><p class="detail-text">' + esc(item.Impact || '暂无影响说明。') + '</p></div></section>' +
      '<section class="detail-block"><h3 class="detail-h advice-h">' + ico('lightbulb') + '使用建议</h3><div class="detail-box advice"><p class="detail-text">' + esc(item.Advice || '请根据自己的使用习惯决定是否关闭。') + '</p></div></section>' +
      '<section class="detail-block"><h3 class="detail-h">' + ico('gear') + '启动信息</h3><dl class="kv">' + kvHTML + '</dl></section>' +
      codeBlock +
      '<div class="source-note">' + ico('info') + '<span>说明来源：' + esc(item.InfoSource || '系统信息与内置知识库') + '。作用与影响为整理后的参考信息。</span></div>' +
      '</div>' +
      '<div class="drawer-foot">' + foot + '</div>' +
      '</aside>';
  }

  function auditEntryHTML(entry) {
    var cls = auditClass(entry.Action);
    var km = KIND_META[entry.Kind];
    return '<div class="audit-entry">' +
      '<span class="audit-dot ' + cls + '">' + ico(auditIcon(entry.Action)) + '</span>' +
      '<div class="audit-entry-main">' +
      '<div class="audit-entry-title">' + esc(entry.Title || '未命名项目') + '</div>' +
      '<div class="audit-entry-meta"><span>' + esc(entry.Action || '') + '</span>' + (km ? '<span>· ' + esc(km.label) + '</span>' : '') + (entry.Source ? '<span>· ' + esc(entry.Source) + '</span>' : '') + '<span>· ' + esc(formatFull(entry.Time)) + '</span></div>' +
      (entry.Detail ? '<div class="audit-entry-detail">' + esc(entry.Detail) + '</div>' : '') +
      '</div></div>';
  }

  function auditModalHTML() {
    var audit = state.scan ? state.scan.Audit : [];
    var body = audit.length
      ? '<div class="audit-modal-list">' + audit.map(auditEntryHTML).join('') + '</div>'
      : '<div class="audit-empty">' + ico('history') + '<b>还没有操作记录</b>在列表里切换任意一项的开机自启后，这里就会出现记录。</div>';
    return '<div class="modal-backdrop" data-action="closeAudit">' +
      '<div class="modal modal-wide" role="dialog" aria-modal="true" aria-label="操作记录">' +
      '<div class="modal-head"><div class="modal-icon" style="background:var(--brand-soft);color:var(--brand)">' + ico('history') + '</div>' +
      '<div class="modal-head-main"><h3>操作记录</h3></div>' +
      '<button class="icon-btn modal-x" type="button" data-action="closeAuditBtn" aria-label="关闭">' + ico('close') + '</button></div>' +
      '<div class="modal-body"><p>这里记录了通过启航开启、关闭或恢复的每一项开机自启；最新的记录在最前面，最多保留 120 条。</p>' + body + '</div>' +
      '<div class="modal-foot"><button class="btn btn-outline" type="button" data-action="dataDir">' + ico('folder') + '打开数据目录</button><button class="btn btn-primary" type="button" data-action="closeAuditBtn">知道了</button></div>' +
      '</div></div>';
  }

  function confirmModalHTML() {
    var c = state.confirm;
    var item = c ? findItem(c.id) : null;
    if (!item) return '';
    var title = titleOf(item);
    var impact = item.Impact || '关闭后该项将不会自动运行，相关功能可能需要手动打开后才能使用。';
    var advice = item.Advice ? '<div class="confirm-advice">' + ico('lightbulb') + '<span><b>建议：</b>' + esc(item.Advice) + '</span></div>' : '';
    return '<div class="modal-backdrop" data-action="confirmCancel">' +
      '<div class="modal" role="alertdialog" aria-modal="true" aria-labelledby="confirmTitle">' +
      '<div class="modal-head"><div class="modal-icon warn">' + ico('alert') + '</div>' +
      '<div class="modal-head-main"><h3 id="confirmTitle">关闭「' + esc(title) + '」的开机自启？</h3></div>' +
      '<button class="icon-btn modal-x" type="button" data-action="confirmCancelBtn" aria-label="取消">' + ico('close') + '</button></div>' +
      '<div class="modal-body">' +
      '<p>关闭后，<b>下次开机或登录时它不会再自动启动</b>。软件本身不会被卸载，需要时仍可手动打开。</p>' +
      '<div class="confirm-impact"><div class="ci-label">' + ico('alert') + '可能的影响</div><p>' + esc(impact) + '</p></div>' +
      advice +
      '<div class="confirm-note">关闭后可随时在这里重新启用，也可以立即在底部提示条里点「撤销」。</div>' +
      '</div>' +
      '<div class="modal-foot"><button class="btn btn-outline" type="button" data-action="confirmCancelBtn">' + ico('close') + '先不关闭</button>' +
      '<button class="btn btn-danger" type="button" data-action="confirmOk">' + ico('power') + '确认关闭</button></div>' +
      '</div></div>';
  }

  /* ---------------- toast ---------------- */
  function renderToast() {
    var t = state.toast;
    if (!t) { els.toastRoot.innerHTML = ''; return; }
    var isErr = t.kind === 'error';
    els.toastRoot.innerHTML = '<div class="toast' + (isErr ? ' error' : '') + '" role="status">' +
      '<span class="toast-ico">' + ico(isErr ? 'alert' : 'check') + '</span>' +
      '<span class="toast-msg">' + esc(t.message) + '</span>' +
      (t.actionLabel ? '<button class="toast-btn" type="button" data-action="toastUndo">' + ico('undo') + esc(t.actionLabel) + '</button>' : '') +
      '<button class="toast-close" type="button" data-action="toastClose" aria-label="关闭提示">' + ico('close') + '</button>' +
      '</div>';
  }
  function showToast(message, opts) {
    opts = opts || {};
    if (toastTimer) { clearTimeout(toastTimer); toastTimer = null; }
    state.toast = {
      message: String(message == null ? '' : message),
      kind: opts.kind === 'error' ? 'error' : 'ok',
      actionLabel: opts.actionLabel || '',
      onAction: typeof opts.onAction === 'function' ? opts.onAction : null
    };
    renderToast();
    var ttl = state.toast.actionLabel ? 9000 : 4200;
    toastTimer = setTimeout(function () { state.toast = null; toastTimer = null; renderToast(); }, ttl);
  }
  function hideToast() {
    if (toastTimer) { clearTimeout(toastTimer); toastTimer = null; }
    state.toast = null;
    renderToast();
  }

  /* ---------------- toggle operations ---------------- */
  function doToggle(item, enabled, skipConfirm) {
    if (!item) return;
    if (state.pending.has(item.Id) || state.pending.size > 0) {
      // Allow toggling a different item while another is pending? Operations are queued; only block the same item.
      if (state.pending.has(item.Id)) return;
    }
    if (!item.CanToggle) {
      showToast(item.ProtectedReason || '这是系统保护项，不能通过本工具切换。', { kind: 'error' });
      return;
    }
    if (!enabled && item.Enabled && item.Risk === 'high' && !skipConfirm) {
      state.confirm = { id: item.Id, enabled: false };
      renderOverlays();
      return;
    }
    performToggle(item, enabled);
  }

  function performToggle(item, enabled) {
    var id = item.Id;
    state.pending.add(id);
    state.confirm = null;
    render();
    opChain = opChain.then(async function () {
      try {
        var res = await api('setEnabled', { ItemId: id, Enabled: !!enabled });
        if (res.Data) state.scan = normalizeScan(res.Data);
        state.pending.delete(id);
        render();
        showToast(res.Message || (enabled ? '已重新启用开机自启。' : '已关闭开机自启，下次开机或登录时生效。'), {
          kind: 'ok',
          actionLabel: '撤销',
          onAction: function () {
            var fresh = findItem(id);
            if (fresh) doToggle(fresh, !enabled, true);
          }
        });
      } catch (err) {
        state.pending.delete(id);
        render();
        showToast((err && err.message) ? err.message : '操作失败，请重试。', { kind: 'error' });
      }
    });
  }

  function onConfirmOk() {
    var c = state.confirm;
    state.confirm = null;
    if (!c) { renderOverlays(); return; }
    var item = findItem(c.id);
    if (!item) { renderOverlays(); return; }
    performToggle(item, false);
  }

  /* ---------------- simple commands ---------------- */
  async function openLocation(id) {
    if (!id || !hasHost()) return;
    try {
      var res = await api('openLocation', { ItemId: id });
      if (res.Message) showToast(res.Message, { kind: 'ok' });
    } catch (err) {
      showToast((err && err.message) ? err.message : '打开系统位置失败。', { kind: 'error' });
    }
  }
  async function callSimple(cmd) {
    if (!hasHost()) { showToast('当前不在启航桌面程序中运行。', { kind: 'error' }); return; }
    try {
      var res = await api(cmd);
      if (res.Message) showToast(res.Message, { kind: 'ok' });
    } catch (err) {
      showToast((err && err.message) ? err.message : '操作失败，请重试。', { kind: 'error' });
    }
  }
  function copySelectedCommand() {
    var item = state.selectedId ? findItem(state.selectedId) : null;
    if (!item) return;
    var text = item.Command || item.Path || item.Args || '';
    if (!text) { showToast('这一项没有可复制的命令或路径。', { kind: 'error' }); return; }
    var fallback = function () {
      try {
        var ta = document.createElement('textarea');
        ta.value = text;
        ta.setAttribute('readonly', 'readonly');
        ta.style.position = 'fixed';
        ta.style.left = '-9999px';
        document.body.appendChild(ta);
        ta.select();
        var ok = document.execCommand('copy');
        document.body.removeChild(ta);
        showToast(ok ? '已复制到剪贴板。' : '复制失败，请手动选中文字复制。', { kind: ok ? 'ok' : 'error' });
      } catch (e) {
        showToast('复制失败，请手动选中文字复制。', { kind: 'error' });
      }
    };
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(function () { showToast('已复制到剪贴板。', { kind: 'ok' }); }, fallback);
    } else fallback();
  }
  function toggleTheme() {
    var cur = document.documentElement.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
    var next = cur === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    try { localStorage.setItem('qihang-theme', next); } catch (e) { /* ignore */ }
  }

  /* ---------------- event handling ---------------- */
  function onDocClick(e) {
    if (!(e.target instanceof Element)) return;
    var nav = e.target.closest('[data-nav]');
    if (nav) { navigate(nav.dataset.nav); return; }
    var filter = e.target.closest('[data-filter]');
    if (filter) { state.filter = filter.dataset.filter; render(); return; }
    var actEl = e.target.closest('[data-action]');
    if (actEl) { handleAction(actEl.dataset.action, actEl, e); return; }
    var itemEl = e.target.closest('.item[data-id]');
    if (itemEl) openDrawer(itemEl.dataset.id);
  }

  function handleAction(action, act, e) {
    switch (action) {
      case 'toggle': {
        var wrap = act.closest('.item[data-id]');
        var id = wrap ? wrap.dataset.id : act.dataset.id;
        var item = findItem(id);
        if (item) doToggle(item, !item.Enabled, false);
        break;
      }
      case 'open': {
        var holder = act.closest('[data-id]');
        if (holder) openDrawer(holder.dataset.id);
        else if (act.dataset.id) openDrawer(act.dataset.id);
        break;
      }
      case 'closeDrawer': if (e.target === act) closeDrawer(); break;
      case 'closeDrawerX': closeDrawer(); break;
      case 'drawerToggle': {
        var did = act.dataset.id || state.selectedId;
        var ditem = findItem(did);
        if (ditem) doToggle(ditem, !ditem.Enabled, false);
        break;
      }
      case 'drawerLocation': openLocation(state.selectedId); break;
      case 'copy': copySelectedCommand(); break;
      case 'audit': openAudit(); break;
      case 'closeAudit': if (e.target === act) closeAudit(); break;
      case 'closeAuditBtn': closeAudit(); break;
      case 'confirmCancel': if (e.target === act) cancelConfirm(); break;
      case 'confirmCancelBtn': cancelConfirm(); break;
      case 'confirmOk': onConfirmOk(); break;
      case 'dataDir': callSimple('openDataDir'); break;
      case 'help': callSimple('openHelp'); break;
      case 'refresh': refresh(); break;
      case 'retry': loadInitial(); break;
      case 'theme': toggleTheme(); break;
      case 'resetFilter': state.filter = 'all'; render(); break;
      case 'clearSearch': clearSearch(); break;
      case 'toastUndo': {
        var t = state.toast;
        hideToast();
        if (t && typeof t.onAction === 'function') t.onAction();
        break;
      }
      case 'toastClose': hideToast(); break;
      case 'winMin': postCmd('winMin'); break;
      case 'winMax': postCmd('winMax'); break;
      case 'winClose': postCmd('winClose'); break;
      default: break;
    }
  }

  function onMouseDown(e) {
    if (e.button !== 0 || !hasHost()) return;
    var region = e.target.closest ? e.target.closest('.topbar, [data-drag]') : null;
    if (!region) return;
    if (e.target.closest('button, input, select, a, .search-wrap, .window-controls')) return;
    e.preventDefault();
    postCmd('winDrag');
  }
  function onDblClick(e) {
    if (!hasHost()) return;
    var region = e.target.closest ? e.target.closest('.topbar, [data-drag]') : null;
    if (!region) return;
    if (e.target.closest('button, input, select, a, .search-wrap, .window-controls')) return;
    e.preventDefault();
    postCmd('winMax');
  }
  function isTypingTarget(el) {
    if (!el || !el.tagName) return false;
    var tag = el.tagName.toLowerCase();
    return tag === 'input' || tag === 'textarea' || tag === 'select' || el.isContentEditable;
  }
  function onKeyDown(e) {
    if (e.key === 'Escape') {
      if (state.confirm) { cancelConfirm(); e.preventDefault(); return; }
      if (state.auditOpen) { closeAudit(); e.preventDefault(); return; }
      if (state.selectedId) { closeDrawer(); e.preventDefault(); return; }
      if (document.activeElement === els.searchInput) {
        if (els.searchInput.value) clearSearch(); else els.searchInput.blur();
        e.preventDefault(); return;
      }
    }
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      els.searchInput.focus();
      els.searchInput.select();
      return;
    }
    if (e.key === '/' && !isTypingTarget(e.target) && !state.selectedId && !state.auditOpen && !state.confirm) {
      e.preventDefault();
      els.searchInput.focus();
      els.searchInput.select();
      return;
    }
    if (e.key === 'F5' || ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'r')) {
      e.preventDefault();
      refresh();
    }
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();
})();
