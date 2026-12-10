(function (window) {
  const GP = window.GP;

  const ROLE_LABELS = {
    organiser: 'Exam Organiser',
    setter: 'Question Setter',
    trustee: 'Center Key Holder',
    student: 'Student'
  };

  const uiState = {
    authMode: 'login', // login | signup
    signupRole: 'student',
    prefillExamId: '',
    prefillCenterId: '',
    showPassword: false,
    profileOpen: false
  };

  async function init() {
    try {
      GP.state.demoOptions = await GP.apiFetch('/api/auth/demo-options');
    } catch (_) {}

    if (GP.state.session) {
      try {
        await GP.apiFetch('/api/auth/me');
      } catch (_) {
        GP.saveSession(null);
      }
    }

    document.addEventListener('click', (e) => {
      if (uiState.profileOpen && !e.target.closest('.profile-wrap')) {
        uiState.profileOpen = false;
        const menu = document.getElementById('profile-dropdown');
        if (menu) menu.style.display = 'none';
      }
    });

    render();
  }

  function getInitials(name) {
    const parts = String(name || 'GP').replace(/[^a-zA-Z0-9\s]/g, '').trim().split(/\s+/);
    if (parts.length >= 2) return (parts[0][0] + parts[1][0]).toUpperCase();
    return (parts[0] || 'GP').slice(0, 2).toUpperCase();
  }

  async function render() {
    const topbar = document.getElementById('topbar-controls');
    const root = document.getElementById('app-root');
    const sess = GP.state.session;

    if (!sess) {
      document.body.classList.add('login-mode');
      topbar.innerHTML = '';
      renderLoginScreen(root);
      return;
    }

    document.body.classList.remove('login-mode');

    let repos = (GP.state.overview && GP.state.overview.repositories) || [];

    const roleLabel = ROLE_LABELS[sess.Role] || sess.Role;
    const subTag = sess.CenterId ? sess.CenterId : (sess.SetterId ? sess.SetterId : sess.UserId);

    topbar.innerHTML = `
      <select id="top-repo-select" style="width:200px;padding:5px 8px;font-size:12px;${repos.length === 0 ? 'display:none' : ''}" title="Switch Exam">
        ${repos.map(r => `<option value="${GP.esc(r.RepoId)}" ${GP.state.repoId === r.RepoId ? 'selected' : ''}>${GP.esc(r.RepoId)}</option>`).join('')}
      </select>

      <div class="profile-wrap">
        <button class="profile-trigger" id="profile-trigger-btn" type="button">
          <span class="profile-avatar">${GP.esc(getInitials(sess.DisplayName))}</span>
          <span>${GP.esc(sess.DisplayName)}</span>
          <span class="badge badge-slate" style="padding:1px 6px;font-size:10px">${GP.esc(roleLabel)}</span>
          <span style="font-size:11px">▾</span>
        </button>
        <div class="profile-menu" id="profile-dropdown" style="display:${uiState.profileOpen ? 'block' : 'none'}">
          <div class="profile-menu-head">
            <div style="font-weight:700;font-size:13px">${GP.esc(sess.DisplayName)}</div>
            <div class="small muted">${GP.esc(roleLabel)} • <span class="mono">${GP.esc(subTag)}</span></div>
          </div>
          <button class="profile-menu-item" id="pm-manage-btn" type="button">
            <span>Manage Profile</span><span class="dim small">Edit</span>
          </button>
          <button class="profile-menu-item" id="pm-logout-btn" type="button" style="border-top:1px solid var(--border);margin-top:4px;padding-top:10px">
            <span>Log out</span><span class="dim small">→</span>
          </button>
        </div>
      </div>
    `;

    document.getElementById('top-repo-select').onchange = (e) => {
      GP.state.repoId = e.target.value;
      render();
    };

    document.getElementById('profile-trigger-btn').onclick = (e) => {
      e.stopPropagation();
      uiState.profileOpen = !uiState.profileOpen;
      document.getElementById('profile-dropdown').style.display = uiState.profileOpen ? 'block' : 'none';
    };

    document.getElementById('pm-manage-btn').onclick = () => {
      uiState.profileOpen = false;
      document.getElementById('profile-dropdown').style.display = 'none';
      openManageProfileModal(sess);
    };

    document.getElementById('pm-logout-btn').onclick = () => {
      uiState.profileOpen = false;
      uiState.authMode = 'login';
      GP.saveSession(null);
      GP.state.overview = null;
      render();
    };

    try {
      if (sess.Role === 'organiser') await GP.renderOrganiserPortal(root);
      else if (sess.Role === 'setter') await GP.renderSetterPortal(root);
      else if (sess.Role === 'trustee') await GP.renderTrusteePortal(root);
      else if (sess.Role === 'student') await GP.renderStudentPortal(root);

      if (GP.state.overview && GP.state.overview.repositories) {
        const sel = document.getElementById('top-repo-select');
        if (sel) {
          const list = GP.state.overview.repositories;
          sel.style.display = list.length === 0 ? 'none' : '';
          sel.innerHTML = list.map(r =>
            `<option value="${GP.esc(r.RepoId)}" ${GP.state.repoId === r.RepoId ? 'selected' : ''}>${GP.esc(r.RepoId)}</option>`
          ).join('');
          if (GP.state.overview.repository && GP.state.overview.repository.RepoId) {
            GP.state.repoId = GP.state.overview.repository.RepoId;
            sel.value = GP.state.repoId;
          }
        }
      }
    } catch (err) {
      root.innerHTML = `<div class="alert alert-red"><strong>Something went wrong:</strong> ${GP.esc(err.message)}</div>`;
    }
  }

  function openManageProfileModal(sess) {
    const canChangeCenter = (sess.Role === 'student');
    GP.showModal('Manage Profile', `
      <div class="code-box mb-2">
        Account ID: <strong>${GP.esc(sess.UserId)}</strong><br/>
        Role: <strong>${GP.esc(ROLE_LABELS[sess.Role] || sess.Role)}</strong>
        ${sess.TrusteeIndex ? '<br/>Key Holder Slot: <strong>#' + GP.esc(sess.TrusteeIndex) + ' of 5</strong>' : ''}
        ${sess.SetterId ? '<br/>Setter ID: <strong>' + GP.esc(sess.SetterId) + '</strong>' : ''}
        ${sess.CenterId ? '<br/>Assigned Center: <strong>' + GP.esc(sess.CenterId) + '</strong>' : ''}
      </div>
      <div class="mb-1">
        <label>Display Name</label>
        <input id="mp-name" value="${GP.esc(sess.DisplayName)}" />
      </div>
      ${canChangeCenter ? `
        <div class="mb-1">
          <label>Assigned Center ID</label>
          <input id="mp-center" value="${GP.esc(sess.CenterId || '')}" placeholder="e.g. CTR-001" />
        </div>
      ` : ''}
      <div class="mb-2">
        <label>New Password (leave blank to keep current)</label>
        <input id="mp-pass" type="password" placeholder="Enter new password" />
      </div>
      <div class="row between">
        <button class="btn btn-sm" id="mp-cancel-btn">Cancel</button>
        <button class="btn btn-primary btn-sm" id="mp-save-btn">Save Profile</button>
      </div>
    `);

    document.getElementById('mp-cancel-btn').onclick = GP.closeModal;
    document.getElementById('mp-save-btn').onclick = async () => {
      try {
        const updated = await GP.apiFetch('/api/profile/update', {
          method: 'POST',
          body: {
            displayName: document.getElementById('mp-name').value,
            newPassword: document.getElementById('mp-pass').value,
            centerId: canChangeCenter ? document.getElementById('mp-center').value : ''
          }
        });
        GP.saveSession(updated);
        GP.closeModal();
        GP.toast('Profile updated.', 'ok');
        render();
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  function renderLoginScreen(root) {
    const isSignup = uiState.authMode === 'signup';

    root.innerHTML = `
      <div class="login-shell">
        <div class="login-left">
          <svg class="login-art" viewBox="0 0 640 600" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
            <defs>
              <linearGradient id="ribbonShade1" x1="0" y1="0" x2="1" y2="1">
                <stop offset="0%" stop-color="#f2f2f2"/>
                <stop offset="35%" stop-color="#6e6e73"/>
                <stop offset="70%" stop-color="#18181b"/>
                <stop offset="100%" stop-color="#d4d4d8"/>
              </linearGradient>
              <linearGradient id="ribbonShade2" x1="1" y1="0" x2="0" y2="1">
                <stop offset="0%" stop-color="#ffffff"/>
                <stop offset="40%" stop-color="#52525b"/>
                <stop offset="80%" stop-color="#111113"/>
                <stop offset="100%" stop-color="#a1a1aa"/>
              </linearGradient>
            </defs>
            <path d="M-40,120 C120,40 240,160 150,310 C60,460 140,610 290,540 C410,485 330,270 210,160 C110,70 260,-30 390,40"
                  fill="none" stroke="url(#ribbonShade1)" stroke-width="58" stroke-linecap="round" opacity="0.88"/>
            <path d="M-40,120 C120,40 240,160 150,310 C60,460 140,610 290,540 C410,485 330,270 210,160 C110,70 260,-30 390,40"
                  fill="none" stroke="#ffffff" stroke-width="4" stroke-linecap="round" opacity="0.45"/>
            <path d="M520,60 C340,150 320,380 490,470 C620,540 430,650 310,580"
                  fill="none" stroke="url(#ribbonShade2)" stroke-width="54" stroke-linecap="round" opacity="0.85"/>
            <path d="M520,60 C340,150 320,380 490,470 C620,540 430,650 310,580"
                  fill="none" stroke="#ffffff" stroke-width="3" stroke-linecap="round" opacity="0.4"/>
          </svg>

          <div class="login-left-top">
            <div class="login-brand">
              <svg viewBox="0 0 100 100" width="32" height="32" fill="#ffffff" aria-hidden="true">
                <g transform="rotate(14 50 52)">
                  <path fill-rule="evenodd" d="M 50 29 C 55 29, 60 30, 64 31 C 70 25, 76 20, 80 20 C 82 20, 83 22, 82 27 C 80 34, 79 39, 82 44 C 84 49, 83 56, 77 63 C 69 72, 57 79, 51 83 Q 50 84, 49 83 C 43 79, 31 72, 23 63 C 17 56, 16 49, 18 44 C 21 39, 20 34, 18 27 C 17 22, 18 20, 20 20 C 24 20, 30 25, 36 31 C 40 30, 45 29, 50 29 Z M 25 45 C 34 45, 42 52, 46 65 C 34 65, 25 57, 25 45 Z M 75 45 C 75 57, 66 65, 54 65 C 58 52, 66 45, 75 45 Z" />
                </g>
              </svg>
              <span>GHOST PAPERS.</span>
            </div>
            <div class="login-nav">
              <button type="button" id="lnav-live-exams">LIVE EXAMS</button>
              <button type="button" id="lnav-about">ABOUT US</button>
              <button type="button" id="lnav-contact">CONTACT</button>
              <button type="button" class="active" id="lnav-login">LOG IN</button>
            </div>
          </div>

          <div class="login-left-bottom">
            <h1>${isSignup ? 'Create Account' : 'Welcome Back!'}</h1>
          </div>
        </div>

        <div class="login-right">
          <h2>${isSignup ? (uiState.signupRole === 'organiser' ? 'Organiser Sign up' : 'Request Access') : 'Log in'}</h2>

          ${isSignup ? `
            <div class="pill-role-row">
              <button type="button" class="pill-role-btn ${uiState.signupRole === 'student' ? 'active' : ''}" data-srole="student">Student</button>
              <button type="button" class="pill-role-btn ${uiState.signupRole === 'setter' ? 'active' : ''}" data-srole="setter">Setter</button>
              <button type="button" class="pill-role-btn ${uiState.signupRole === 'organiser' ? 'active' : ''}" data-srole="organiser">Organiser</button>
            </div>
            <div class="dim small mb-1" style="font-size:11px">
              ${uiState.signupRole === 'organiser'
                ? 'Create an Exam Organiser account.'
                : 'Students, Question Setters, and Key Holders can only enter after Organiser approval using credentials provided by the Organiser.'}
            </div>
            <div class="pill-input-wrap">
              <svg class="lead-icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 12a5 5 0 1 0-5-5 5 5 0 0 0 5 5zm0 2c-4.4 0-8 2.2-8 5v1h16v-1c0-2.8-3.6-5-8-5z"/></svg>
              <input id="su-name" value="" autocomplete="off" placeholder="Full Name" />
            </div>
            ${uiState.signupRole !== 'organiser' ? `
              <div class="pill-input-wrap">
                <svg class="lead-icon" viewBox="0 0 24 24" fill="currentColor"><path d="M4 6h16v2H4zm0 5h16v2H4zm0 5h10v2H4z"/></svg>
                <input id="su-exam" value="${GP.esc(uiState.prefillExamId || '')}" autocomplete="off" placeholder="Exam ID * (click LIVE EXAMS to view)" />
              </div>
            ` : ''}
            ${uiState.signupRole === 'student' ? `
              <div class="pill-input-wrap">
                <svg class="lead-icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2a7 7 0 0 0-7 7c0 5.25 7 13 7 13s7-7.75 7-13a7 7 0 0 0-7-7zm0 9.5A2.5 2.5 0 1 1 14.5 9 2.5 2.5 0 0 1 12 11.5z"/></svg>
                <input id="su-center" value="${GP.esc(uiState.prefillCenterId || '')}" autocomplete="off" placeholder="Center ID * (check LIVE EXAMS, e.g. CTR-001)" />
              </div>
            ` : ''}
          ` : ''}

          <div class="pill-input-wrap">
            <svg class="lead-icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 12a5 5 0 1 0-5-5 5 5 0 0 0 5 5zm0 2c-4.4 0-8 2.2-8 5v1h16v-1c0-2.8-3.6-5-8-5z"/></svg>
            <input id="auth-user" type="${isSignup && uiState.signupRole !== 'organiser' ? 'email' : 'text'}" value="" autocomplete="off" placeholder="${isSignup ? (uiState.signupRole !== 'organiser' ? 'Email Address (credentials sent to mail)' : 'Username') : 'Username or Email'}" />
          </div>

          ${(!isSignup || uiState.signupRole === 'organiser') ? `
            <div class="pill-input-wrap">
              <svg class="lead-icon" viewBox="0 0 24 24" fill="currentColor"><path d="M17 9h-1V7a4 4 0 0 0-8 0v2H7a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-8a2 2 0 0 0-2-2zm-7-2a2 2 0 0 1 4 0v2h-4V7z"/></svg>
              <input id="auth-pass" type="${uiState.showPassword ? 'text' : 'password'}" value="" autocomplete="new-password" placeholder="Password" />
              <button type="button" class="pill-eye-btn" id="toggle-eye-btn" title="Show or hide password">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/>
                  <circle cx="12" cy="12" r="3"/>
                </svg>
              </button>
            </div>
          ` : ''}

          <div class="login-meta-row">
            <label class="login-check"><input type="checkbox" id="remember-me" /> Remember Me</label>
            <button type="button" class="link-btn" id="forgot-btn">${isSignup ? 'Back to Log in' : 'Forgot Password?'}</button>
          </div>

          <button type="button" class="btn-pill-black" id="primary-auth-btn">${isSignup ? (uiState.signupRole === 'organiser' ? 'Create Organiser Account' : 'Request Organiser Approval') : 'Log in'}</button>

          <div class="or-divider">Or</div>

          <button type="button" class="btn-pill-gray" id="secondary-auth-btn">${isSignup ? 'Log in' : 'Request Access / Sign up'}</button>
        </div>
      </div>
    `;

    document.getElementById('lnav-login').onclick = () => {
      uiState.authMode = 'login';
      renderLoginScreen(root);
    };
    document.getElementById('lnav-live-exams').onclick = async () => {
      try {
        const exams = await GP.apiFetch('/api/public/live-exams');
        const html = exams.length === 0
          ? '<div class="alert alert-info">No live exams right now. Check back once an Exam Organiser creates an exam.</div>'
          : `
            <p class="small muted" style="margin-top:0">Find your <strong>Exam ID</strong> and <strong>Center ID</strong> below, then click <strong>Register</strong> or <strong>Select Center</strong> for Student / Setter registration.</p>
            <div class="table-wrap mb-2">
              <table>
                <thead><tr><th>Exam ID</th><th>Title</th><th>Centers</th><th>Questions</th><th>Window</th><th>Actions</th></tr></thead>
                <tbody>
                  ${exams.map((ex, idx) => `
                    <tr>
                      <td class="mono"><strong>${GP.esc(ex.examId)}</strong></td>
                      <td>${GP.esc(ex.name)}</td>
                      <td class="mono small">${ex.totalCenters} (${ex.onlineCenters} On / ${ex.offlineCenters} Off)</td>
                      <td class="mono small">${ex.questionsPerPaper} Qs (${ex.durationMinutes}m)</td>
                      <td><span class="badge ${ex.withinReleaseWindow ? 'badge-solid' : 'badge-outline'}">${ex.withinReleaseWindow ? 'Open' : 'Scheduled'}</span></td>
                      <td>
                        <div class="row">
                          <button type="button" class="btn btn-sm show-live-centers-btn" data-idx="${idx}">Centers (${(ex.centers || []).length})</button>
                          <button type="button" class="btn btn-sm btn-primary pick-live-exam-btn" data-eid="${GP.esc(ex.examId)}">Register</button>
                        </div>
                      </td>
                    </tr>
                  `).join('')}
                </tbody>
              </table>
            </div>
            <div id="live-centers-panel" style="border-top:1px solid var(--border);padding-top:12px"></div>
          `;
        GP.showModal('Live Exams & Exam Centers', html);

        const renderLiveCenters = (examIdx, qText) => {
          const panel = document.getElementById('live-centers-panel');
          if (!panel || !exams[examIdx]) return;
          const ex = exams[examIdx];
          const allCenters = ex.centers || [];
          const q = (qText || '').trim().toLowerCase();
          const filtered = q
            ? allCenters.filter(c =>
                (c.centerId || '').toLowerCase().includes(q) ||
                (c.name || '').toLowerCase().includes(q) ||
                (c.city || '').toLowerCase().includes(q) ||
                (c.region || '').toLowerCase().includes(q))
            : allCenters;
          const shown = filtered.slice(0, 60);

          panel.innerHTML = `
            <div class="row between mb-1">
              <div>
                <strong>Center Directory — <span class="mono">${GP.esc(ex.examId)}</span></strong>
                <span class="small muted"> (${filtered.length} of ${allCenters.length} centers)</span>
              </div>
              <input id="live-ctr-search" value="${GP.esc(qText || '')}" placeholder="Search Center ID, name, or city..." style="width:240px" />
            </div>
            <div class="table-wrap" style="max-height:240px;overflow-y:auto">
              <table>
                <thead><tr><th>Center ID</th><th>Center Name</th><th>City / Region</th><th>Mode</th><th>Register</th></tr></thead>
                <tbody>
                  ${shown.length === 0 ? '<tr><td colspan="5" class="muted small">No centers match your search.</td></tr>' : shown.map(c => `
                    <tr>
                      <td class="mono"><strong>${GP.esc(c.centerId)}</strong></td>
                      <td>${GP.esc(c.name)}</td>
                      <td class="small muted">${GP.esc(c.city || '-')} / ${GP.esc(c.region || '-')}</td>
                      <td><span class="badge ${c.connectivityMode === 'OFFLINE' ? 'badge-amber' : 'badge-outline'}">${GP.esc(c.connectivityMode)}</span></td>
                      <td><button type="button" class="btn btn-sm btn-primary pick-live-center-btn" data-eid="${GP.esc(ex.examId)}" data-cid="${GP.esc(c.centerId)}">Use Center</button></td>
                    </tr>
                  `).join('')}
                </tbody>
              </table>
            </div>
            ${filtered.length > shown.length ? `<div class="small muted mt-1">Showing first ${shown.length} matching centers. Use Search above to find your exact Center ID.</div>` : ''}
          `;

          const searchInp = document.getElementById('live-ctr-search');
          if (searchInp) {
            searchInp.oninput = (ev) => {
              const pos = ev.target.selectionStart;
              renderLiveCenters(examIdx, ev.target.value);
              const next = document.getElementById('live-ctr-search');
              if (next) {
                next.focus();
                if (typeof pos === 'number') next.setSelectionRange(pos, pos);
              }
            };
          }
          panel.querySelectorAll('.pick-live-center-btn').forEach(btn => {
            btn.onclick = () => {
              uiState.prefillExamId = btn.dataset.eid;
              uiState.prefillCenterId = btn.dataset.cid;
              uiState.authMode = 'signup';
              uiState.signupRole = 'student';
              GP.closeModal();
              renderLoginScreen(root);
            };
          });
        };

        if (exams.length > 0) renderLiveCenters(0, '');
        document.querySelectorAll('.show-live-centers-btn').forEach(btn => {
          btn.onclick = () => renderLiveCenters(parseInt(btn.dataset.idx, 10), '');
        });
        document.querySelectorAll('.pick-live-exam-btn').forEach(btn => {
          btn.onclick = () => {
            uiState.prefillExamId = btn.dataset.eid;
            uiState.prefillCenterId = '';
            uiState.authMode = 'signup';
            if (uiState.signupRole === 'organiser') uiState.signupRole = 'student';
            GP.closeModal();
            renderLoginScreen(root);
          };
        });
      } catch (e) { GP.toast(e.message, 'err'); }
    };
    document.getElementById('lnav-about').onclick = () => {
      GP.showModal('About GHOST PAPERS', `
        <p style="margin-top:0"><strong>GHOST PAPERS</strong> is a secure examination paper management system built for exam organisers, question setters, center key holders, and students.</p>
        <ul style="padding-left:18px;margin:0">
          <li>Track every question edit in a verifiable change history.</li>
          <li>Protect center exam papers until authorized key holders unlock them at exam time.</li>
          <li>Investigate suspected paper leaks across all examination centers.</li>
        </ul>
      `);
    };
    document.getElementById('lnav-contact').onclick = () => {
      GP.showModal('Contact & Support', `
        <p style="margin:0">Need an account or having trouble signing in? Contact your Exam Controller or click <strong>Sign up</strong> to register a new account.</p>
      `);
    };

    if (isSignup) {
      root.querySelectorAll('.pill-role-btn').forEach(btn => {
        btn.onclick = () => {
          uiState.signupRole = btn.dataset.srole;
          renderLoginScreen(root);
        };
      });
    }

    if (document.getElementById('toggle-eye-btn')) {
      document.getElementById('toggle-eye-btn').onclick = () => {
        uiState.showPassword = !uiState.showPassword;
        const inp = document.getElementById('auth-pass');
        inp.type = uiState.showPassword ? 'text' : 'password';
      };
    }

    document.getElementById('forgot-btn').onclick = () => {
      if (isSignup) {
        uiState.authMode = 'login';
        renderLoginScreen(root);
      } else {
        GP.showModal('Reset Password', '<p style="margin:0">Please contact your Exam Organiser to reset your account password, or request access from the login screen.</p>');
      }
    };

    document.getElementById('secondary-auth-btn').onclick = () => {
      uiState.authMode = isSignup ? 'login' : 'signup';
      renderLoginScreen(root);
    };

    const submitAuth = async () => {
      const username = document.getElementById('auth-user').value.trim();
      const passEl = document.getElementById('auth-pass');
      const password = passEl ? passEl.value : '';
      if (isSignup && uiState.signupRole !== 'organiser') {
        try {
          const fullName = document.getElementById('su-name').value.trim();
          const examEl = document.getElementById('su-exam');
          const centerEl = document.getElementById('su-center');
          const res = await GP.apiFetch('/api/auth/request-access', {
            method: 'POST',
            body: {
              role: uiState.signupRole,
              fullName,
              email: username,
              preferredUsername: username,
              examId: examEl ? examEl.value.trim() : '',
              centerId: centerEl ? centerEl.value.trim() : ''
            }
          });
          GP.toast(res.message, 'ok');
          GP.showModal('Access Request Submitted', `
            <p style="margin-top:0">Your <strong>${GP.esc(res.role)}</strong> registration for exam <strong>${GP.esc(res.examId)}</strong> has been sent to the Exam Organiser.</p>
            <p style="margin-bottom:0">Once approved, your login credentials will be sent to <strong>${GP.esc(res.email || username)}</strong>.</p>
          `);
          uiState.prefillExamId = '';
          uiState.prefillCenterId = '';
          uiState.authMode = 'login';
          renderLoginScreen(root);
        } catch (e) { GP.toast(e.message, 'err'); }
        return;
      }
      if (!username || !password) {
        return GP.toast('Please enter both username and password.', 'err');
      }
      if (isSignup) {
        try {
          const sess = await GP.apiFetch('/api/auth/register', {
            method: 'POST',
            body: {
              role: 'organiser',
              username,
              password,
              displayName: document.getElementById('su-name').value.trim()
            }
          });
          GP.saveSession(sess);
          GP.toast('Organiser account created! Welcome, ' + sess.DisplayName, 'ok');
          render();
        } catch (e) { GP.toast(e.message, 'err'); }
      } else {
        await quickLogin({ role: '', username, password, demoQuick: false });
      }
    };

    document.getElementById('primary-auth-btn').onclick = submitAuth;
    if (document.getElementById('auth-pass')) {
      document.getElementById('auth-pass').onkeydown = (e) => { if (e.key === 'Enter') submitAuth(); };
    }
  }

  async function quickLogin(payload) {
    try {
      const sess = await GP.apiFetch('/api/auth/login', { method: 'POST', body: payload });
      GP.saveSession(sess);
      if (sess.ExamId) GP.state.repoId = sess.ExamId;
      GP.toast('Signed in as ' + sess.DisplayName, 'ok');
      render();
    } catch (e) {
      GP.toast(e.message, 'err');
    }
  }

  init();
})(window);
