(function (window) {
  const STORAGE_KEY = 'ghost_papers_session_v1';

  const state = {
    session: null,
    repoId: 'CORE-2026-MAIN',
    demoOptions: null,
    overview: null
  };

  function loadSession() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) state.session = JSON.parse(raw);
    } catch (_) {
      state.session = null;
    }
  }

  function saveSession(sess) {
    state.session = sess;
    if (sess) localStorage.setItem(STORAGE_KEY, JSON.stringify(sess));
    else localStorage.removeItem(STORAGE_KEY);
  }

  function getApiBase() {
    try {
      const qs = new URLSearchParams(window.location.search);
      const paramApi = qs.get('api');
      if (paramApi) {
        sessionStorage.setItem('gp_api_base', paramApi.replace(/\/+$/, ''));
      }
      return sessionStorage.getItem('gp_api_base') || '';
    } catch (_) {
      return '';
    }
  }

  function isForcedStaticMode() {
    try {
      const qs = new URLSearchParams(window.location.search);
      if (qs.get('demo') === 'static') return true;
      if (window.location.protocol === 'file:') return true;
      if (window.location.hostname.endsWith('.github.io') && !getApiBase()) return true;
    } catch (_) {}
    return false;
  }

  async function apiFetch(path, opts) {
    const options = opts || {};
    const headers = Object.assign({ 'Content-Type': 'application/json' }, options.headers || {});
    if (state.session && state.session.Token) {
      headers['Authorization'] = 'Bearer ' + state.session.Token;
    }

    if (isForcedStaticMode() && typeof window.GP_STATIC_API === 'function') {
      return await window.GP_STATIC_API(path, Object.assign({}, options, { headers }));
    }

    const base = getApiBase();
    const relPath = base ? (base + path) : ('.' + path);
    try {
      const res = await fetch(relPath, {
        method: options.method || 'GET',
        headers,
        body: options.body ? JSON.stringify(options.body) : undefined
      });
      const text = await res.text();
      let data = null;
      try { data = text ? JSON.parse(text) : {}; } catch (_) { data = null; }

      // On static hosts (like GitHub Pages) /api/* returns HTML 404/405 -> seamlessly use browser engine
      if (data === null && (res.status === 404 || res.status === 405) && typeof window.GP_STATIC_API === 'function') {
        return await window.GP_STATIC_API(path, Object.assign({}, options, { headers }));
      }
      if (!data) data = { raw: text };
      if (!res.ok) {
        if (res.status === 401 && !path.includes('/api/auth/login')) {
          saveSession(null);
        }
        throw new Error(data.error || ('HTTP ' + res.status));
      }
      return data;
    } catch (networkErr) {
      if (!base && typeof window.GP_STATIC_API === 'function' && networkErr instanceof TypeError) {
        return await window.GP_STATIC_API(path, Object.assign({}, options, { headers }));
      }
      throw networkErr;
    }
  }

  function esc(val) {
    return String(val == null ? '' : val)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function toast(msg, kind) {
    const wrap = document.getElementById('toast-container');
    const el = document.createElement('div');
    el.className = 'toast ' + (kind === 'err' ? 'err' : kind === 'ok' ? 'ok' : '');
    el.textContent = msg;
    wrap.appendChild(el);
    setTimeout(() => { el.remove(); }, 4200);
  }

  function showModal(title, htmlContent) {
    const root = document.getElementById('modal-root');
    root.innerHTML = `
      <div class="modal-backdrop" id="modal-backdrop">
        <div class="modal-card">
          <div class="row between mb-2">
            <h3 style="margin:0;font-size:16px">${esc(title)}</h3>
            <button class="btn btn-sm" id="modal-close-btn">Close</button>
          </div>
          <div>${htmlContent}</div>
        </div>
      </div>
    `;
    document.getElementById('modal-close-btn').onclick = closeModal;
    document.getElementById('modal-backdrop').onclick = (e) => {
      if (e.target.id === 'modal-backdrop') closeModal();
    };
  }

  function closeModal() {
    document.getElementById('modal-root').innerHTML = '';
  }

  function fmtUnix(unix) {
    if (!unix) return '-';
    return new Date(unix * 1000).toLocaleString();
  }

  function fmtIso(iso) {
    if (!iso) return '-';
    try { return new Date(iso).toLocaleString(); } catch (_) { return iso; }
  }

  function shortHash(h) {
    if (!h) return '-';
    return h.length > 14 ? h.slice(0, 12) + '…' : h;
  }

  function lockBadge(status) {
    if (status === 'RELEASED') return '<span class="badge badge-solid">Unlocked</span>';
    if (status === 'QUORUM_PARTIAL') return '<span class="badge badge-amber">Waiting for Codes</span>';
    if (status === 'LOCKED') return '<span class="badge badge-outline">Locked</span>';
    return '<span class="badge badge-slate">' + esc(status || 'Not Ready') + '</span>';
  }

  function modeBadge(mode) {
    if (mode === 'OFFLINE') return '<span class="badge badge-outline">Offline</span>';
    return '<span class="badge badge-slate">Online</span>';
  }

  function renderBarRows(entries, maxVal) {
    const top = maxVal || Math.max(1, ...entries.map(e => e.value));
    return entries.map(e => {
      const pct = Math.min(100, Math.round((e.value / top) * 100));
      return `
        <div class="bar-row">
          <div class="muted" style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap" title="${esc(e.label)}">${esc(e.label)}</div>
          <div class="bar-track"><div class="bar-fill" style="width:${pct}%"></div></div>
          <div class="mono small" style="text-align:right">${esc(e.display || e.value)}</div>
        </div>
      `;
    }).join('');
  }

  loadSession();

  window.GP = {
    state,
    apiFetch,
    saveSession,
    esc,
    toast,
    showModal,
    closeModal,
    fmtUnix,
    fmtIso,
    shortHash,
    lockBadge,
    modeBadge,
    renderBarRows
  };
})(window);
