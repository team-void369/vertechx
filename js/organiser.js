(function (window) {
  const GP = window.GP;

  const orgState = {
    tab: 'overview',
    showCreateForm: false,
    centerMode: 'ALL',
    centerStatus: 'ALL',
    centerSearch: '',
    centerPage: 1,
    commitBranch: ''
  };

  async function renderOrganiserPortal(root) {
    const ov = await GP.apiFetch('/api/overview?repoId=' + encodeURIComponent(GP.state.repoId || ''));
    GP.state.overview = ov;

    // Empty dashboard when no exams exist yet, or when creating a new exam
    if (!ov.hasRepositories || orgState.showCreateForm) {
      renderEmptyOrCreateView(root, ov);
      return;
    }

    const repo = ov.repository;
    GP.state.repoId = repo.RepoId;
    const m = ov.metrics;

    root.innerHTML = `
      <div class="row between mb-2">
        <div>
          <h2 style="margin:0;font-size:20px">Exam Organiser Dashboard</h2>
          <div class="muted small">
            Exam: <span class="mono">${GP.esc(repo.RepoId)}</span> — ${GP.esc(repo.Name)}
            • ${repo.TotalCenters} Centers (${repo.OnlineCenters} Online / ${repo.OfflineCenters} Offline)
            • ${repo.QuestionsPerPaper} Qs/Paper • ${repo.SetterCount} Setters
          </div>
        </div>
        <div class="row">
          <button class="btn btn-primary btn-sm" id="open-new-exam-btn">+ New Exam</button>
          <span class="badge ${ov.chainVerification.Valid ? 'badge-solid' : 'badge-red'}">
            ${ov.chainVerification.Valid ? 'History Verified (' + ov.chainVerification.VerifiedCommits + ')' : 'History Tamper Alert'}
          </span>
          <span class="badge ${ov.withinReleaseWindow ? 'badge-solid' : 'badge-amber'}">
            ${ov.withinReleaseWindow ? 'Exam Window Open' : 'Exam Window Closed'}
          </span>
        </div>
      </div>

      <div class="tabs">
        <button class="tab-btn ${orgState.tab === 'overview' ? 'active' : ''}" data-tab="overview">Summary &amp; Schedule</button>
        <button class="tab-btn ${orgState.tab === 'approvals' ? 'active' : ''}" data-tab="approvals">Student &amp; Setter Approvals (${ov.pendingAccessRequests || 0})</button>
        <button class="tab-btn ${orgState.tab === 'engine' ? 'active' : ''}" data-tab="engine">Generate Papers</button>
        <button class="tab-btn ${orgState.tab === 'git' ? 'active' : ''}" data-tab="git">Question Approvals (${m.openPullRequests})</button>
        <button class="tab-btn ${orgState.tab === 'centers' ? 'active' : ''}" data-tab="centers">Exam Centers (${m.totalCenters})</button>
        <button class="tab-btn ${orgState.tab === 'forensics' ? 'active' : ''}" data-tab="forensics">Trace a Leak</button>
        <button class="tab-btn ${orgState.tab === 'database' ? 'active' : ''}" data-tab="database">Database &amp; Users</button>
      </div>

      <div id="org-tab-body"></div>
    `;

    document.getElementById('open-new-exam-btn').onclick = () => {
      orgState.showCreateForm = true;
      renderOrganiserPortal(root);
    };

    root.querySelectorAll('.tab-btn').forEach(btn => {
      btn.onclick = () => {
        orgState.tab = btn.dataset.tab;
        renderOrganiserPortal(root);
      };
    });

    const body = document.getElementById('org-tab-body');
    if (orgState.tab === 'overview') await renderOverviewTab(body, ov);
    else if (orgState.tab === 'approvals') await renderAccessApprovalsTab(body, ov);
    else if (orgState.tab === 'engine') await renderEngineTab(body, ov);
    else if (orgState.tab === 'git') await renderGitTab(body, ov);
    else if (orgState.tab === 'centers') await renderCentersTab(body, ov);
    else if (orgState.tab === 'forensics') await window.GP.renderForensicsTab(body, ov);
    else if (orgState.tab === 'database') await window.GP.renderDatabaseTab(body, ov);
  }

  function renderEmptyOrCreateView(root, ov) {
    const hasRepos = ov && ov.hasRepositories;
    root.innerHTML = `
      <div style="max-width:860px;margin:12px auto">
        <div class="row between mb-2">
          <div>
            <h2 style="margin:0;font-size:22px">${hasRepos ? 'Create a New Exam' : 'Exam Organiser Dashboard'}</h2>
            <div class="muted small">${hasRepos
              ? 'Configure exam centers, question rules, setters, and access credentials for this exam.'
              : 'Your dashboard is empty. Create your first exam below to unlock the full organiser workspace.'}</div>
          </div>
          <div class="row">
            ${hasRepos ? '<button class="btn btn-sm" id="cancel-new-exam-btn">← Back to Dashboard</button>' : `<button class="btn btn-sm" id="empty-db-btn">Database &amp; Users${(ov && ov.pendingAccessRequests) ? ' (' + ov.pendingAccessRequests + ' Pending)' : ''}</button>`}
          </div>
        </div>

        ${!hasRepos ? `
          <div class="alert alert-info mb-2">
            <strong>No exams created yet.</strong> Fill out the exam setup below (number of centers, online/offline split, questions per paper, question setters, and credentials) to initialize your dashboard.
          </div>
        ` : ''}

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Exam Configuration</h3>
            <span class="badge badge-outline">Exam Setup</span>
          </div>

          <div class="grid grid-2 mb-2">
            <div>
              <label>Exam ID *</label>
              <input id="cr-id" placeholder="e.g. CS-2026-MAIN" />
            </div>
            <div>
              <label>Exam Title *</label>
              <input id="cr-name" placeholder="e.g. National Computer Science Exam 2026" />
            </div>
          </div>

          <div class="mb-2">
            <label>Description</label>
            <input id="cr-desc" placeholder="Short description of this exam" />
          </div>

          <hr style="border:0;border-top:1px solid var(--border);margin:16px 0" />
          <div class="small" style="font-weight:700;margin-bottom:10px">1. Examination Centers</div>
          <div class="grid grid-3 mb-2">
            <div>
              <label>Total Centers</label>
              <input id="cr-total-centers" type="number" min="1" max="2000" value="500" />
            </div>
            <div>
              <label>Online Centers</label>
              <input id="cr-online-centers" type="number" min="0" max="2000" value="400" />
            </div>
            <div>
              <label>Offline Centers (auto-calculated)</label>
              <input id="cr-offline-centers" type="number" min="0" max="2000" value="100" />
            </div>
          </div>

          <hr style="border:0;border-top:1px solid var(--border);margin:16px 0" />
          <div class="small" style="font-weight:700;margin-bottom:10px">2. Papers &amp; Question Paper Setters</div>
          <div class="grid grid-3 mb-1">
            <div>
              <label>Questions per Paper</label>
              <input id="cr-q-paper" type="number" min="1" max="500" value="90" />
            </div>
            <div>
              <label>Number of Subjects / Topics (1–10)</label>
              <input id="cr-topics" type="number" min="1" max="10" value="10" />
            </div>
            <div>
              <label>Number of Question Setters</label>
              <input id="cr-setters" type="number" min="1" max="200" value="40" />
            </div>
          </div>
          <div class="grid grid-3 mb-2">
            <div>
              <label>Max Questions per Setter (Pool)</label>
              <input id="cr-max-setter-bank" type="number" min="1" max="500" value="75" />
            </div>
            <div>
              <label>Max Same-Setter Qs in 1 Paper</label>
              <input id="cr-max-same-setter" type="number" min="1" max="500" value="6" />
            </div>
            <div>
              <label>Exam Duration (Minutes)</label>
              <input id="cr-duration" type="number" min="10" max="600" value="120" />
            </div>
          </div>

          <hr style="border:0;border-top:1px solid var(--border);margin:16px 0" />
          <div class="small" style="font-weight:700;margin-bottom:10px">3. Exam Credentials &amp; Initialization</div>
          <div class="grid grid-2 mb-2">
            <div>
              <label>Exam Access Key / PIN Seed</label>
              <input id="cr-access-code" placeholder="e.g. EXAM-KEY-2026 (used to derive center PINs)" />
            </div>
            <div style="display:flex;flex-direction:column;justify-content:center;gap:8px;padding-top:16px">
              <div class="small" id="cr-pool-calc" style="font-weight:700">Target Pool: 40 Setters &times; 75 Qs = 3,000 Questions</div>
              <label class="login-check"><input type="checkbox" id="cr-seed-pool" checked /> Pre-fill starter pool (or uncheck so setters input 3,000 Qs)</label>
              <label class="login-check"><input type="checkbox" id="cr-auto-gen" checked /> Generate &amp; seal center papers immediately</label>
            </div>
          </div>

          <div class="row between mt-2">
            <span class="small muted">Exam stages created automatically: <span class="mono">main, draft-bank, verified-pool, release-candidate</span></span>
            <button class="btn btn-primary" id="cr-submit-btn">Create Exam</button>
          </div>
        </div>

        <div id="empty-db-panel" class="mt-3"></div>
      </div>
    `;

    const totIn = document.getElementById('cr-total-centers');
    const onIn = document.getElementById('cr-online-centers');
    const offIn = document.getElementById('cr-offline-centers');

    totIn.oninput = () => {
      const t = Math.max(1, parseInt(totIn.value || '0', 10));
      const on = Math.min(t, Math.max(0, parseInt(onIn.value || '0', 10)));
      onIn.value = on;
      offIn.value = t - on;
    };
    onIn.oninput = () => {
      const t = Math.max(1, parseInt(totIn.value || '0', 10));
      const on = Math.min(t, Math.max(0, parseInt(onIn.value || '0', 10)));
      offIn.value = t - on;
    };
    offIn.oninput = () => {
      const t = Math.max(1, parseInt(totIn.value || '0', 10));
      const off = Math.min(t, Math.max(0, parseInt(offIn.value || '0', 10)));
      onIn.value = t - off;
    };

    const sCntIn = document.getElementById('cr-setters');
    const maxSIn = document.getElementById('cr-max-setter-bank');
    const poolCalc = document.getElementById('cr-pool-calc');
    const updatePoolCalc = () => {
      const sc = Math.max(1, parseInt(sCntIn.value || '40', 10));
      const mq = Math.max(1, parseInt(maxSIn.value || '75', 10));
      if (poolCalc) poolCalc.textContent = 'Target Pool: ' + sc + ' Setters \u00d7 ' + mq + ' Qs = ' + (sc * mq).toLocaleString() + ' Questions';
    };
    sCntIn.oninput = updatePoolCalc;
    maxSIn.oninput = updatePoolCalc;

    if (document.getElementById('cancel-new-exam-btn')) {
      document.getElementById('cancel-new-exam-btn').onclick = () => {
        orgState.showCreateForm = false;
        renderOrganiserPortal(root);
      };
    }

    if (document.getElementById('empty-db-btn')) {
      document.getElementById('empty-db-btn').onclick = async () => {
        const panel = document.getElementById('empty-db-panel');
        await window.GP.renderDatabaseTab(panel);
      };
    }

    document.getElementById('cr-submit-btn').onclick = async () => {
      const btn = document.getElementById('cr-submit-btn');
      btn.disabled = true;
      btn.textContent = 'Creating Exam...';
      try {
        const created = await GP.apiFetch('/api/repos', {
          method: 'POST',
          body: {
            repoId: document.getElementById('cr-id').value.trim(),
            name: document.getElementById('cr-name').value.trim(),
            description: document.getElementById('cr-desc').value.trim(),
            totalCenters: parseInt(totIn.value || '500', 10),
            onlineCenters: parseInt(onIn.value || '400', 10),
            offlineCenters: parseInt(offIn.value || '100', 10),
            questionsPerPaper: parseInt(document.getElementById('cr-q-paper').value || '90', 10),
            topicCount: parseInt(document.getElementById('cr-topics').value || '10', 10),
            setterCount: parseInt(document.getElementById('cr-setters').value || '40', 10),
            maxQuestionsPerSetter: parseInt(document.getElementById('cr-max-setter-bank').value || '75', 10),
            maxFromSameSetterInPaper: parseInt(document.getElementById('cr-max-same-setter').value || '6', 10),
            durationMinutes: parseInt(document.getElementById('cr-duration').value || '120', 10),
            examAccessCode: document.getElementById('cr-access-code').value.trim(),
            seedInitialPool: document.getElementById('cr-seed-pool').checked,
            autoGeneratePapers: document.getElementById('cr-auto-gen').checked
          }
        });
        GP.state.repoId = created.RepoId;
        orgState.showCreateForm = false;
        orgState.tab = 'overview';
        GP.toast('Exam ' + created.RepoId + ' created!', 'ok');
        renderOrganiserPortal(root);
      } catch (e) {
        btn.disabled = false;
        btn.textContent = 'Create Exam';
        GP.toast(e.message, 'err');
      }
    };
  }

  async function renderOverviewTab(el, ov) {
    const m = ov.metrics;
    const repo = ov.repository;
    const topicEntries = Object.keys(m.topicCounts || {}).map(k => ({ label: k, value: m.topicCounts[k], display: m.topicCounts[k] + ' Qs' }));
    const diffEntries = Object.keys(m.difficultyCounts || {}).map(k => ({ label: k, value: m.difficultyCounts[k], display: m.difficultyCounts[k] + ' Qs' }));

    el.innerHTML = `
      ${(ov.pendingAccessRequests || 0) > 0 ? `
        <div class="alert alert-info mb-2 row between">
          <span><strong>${ov.pendingAccessRequests} pending registration request${ov.pendingAccessRequests === 1 ? '' : 's'}</strong> from Students / Question Setters waiting for Organiser approval.</span>
          <button class="btn btn-sm btn-primary" id="ov-open-approvals-btn">Review &amp; Approve Students</button>
        </div>
      ` : ''}
      <div class="grid grid-4 mb-2">
        <div class="kpi-card">
          <div class="kpi-label">Total Questions</div>
          <div class="kpi-value">${m.totalPoolQuestions} <span class="small muted" style="font-size:13px">/ ${m.targetPoolQuestions || (repo.SetterCount * repo.MaxQuestionsPerSetter)}</span></div>
          <div class="kpi-sub">${m.activeSetterContributors != null ? m.activeSetterContributors + ' / ' : ''}${m.totalSetters} Setters (max ${repo.MaxQuestionsPerSetter} each) • ${m.topicCount} Subjects</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Exam Centers</div>
          <div class="kpi-value">${m.totalCenters}</div>
          <div class="kpi-sub">${m.onlineCenters} Online • ${m.offlineCenters} Offline</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Unlocked Centers</div>
          <div class="kpi-value">${m.releasedOnline + m.releasedOffline}</div>
          <div class="kpi-sub">${m.releasedOnline} Online • ${m.releasedOffline} Offline • ${m.partialQuorum} In Progress</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Recorded Changes</div>
          <div class="kpi-value">${m.totalCommits}</div>
          <div class="kpi-sub">${m.openPullRequests} Pending Approvals • ${m.studentSubmissions} Submissions</div>
        </div>
      </div>

      <div class="grid grid-2">
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Questions by Subject (${GP.esc(repo.DefaultBranch)})</h3>
            <span class="badge badge-slate">${m.topicCount} Subjects</span>
          </div>
          ${topicEntries.length ? GP.renderBarRows(topicEntries, Math.max(10, ...topicEntries.map(e => e.value))) : '<div class="muted small">No questions added yet.</div>'}
          <div class="mt-2">
            <div class="small muted mb-1">Difficulty Mix</div>
            ${GP.renderBarRows(diffEntries, Math.max(10, ...diffEntries.map(e => e.value)))}
          </div>
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Exam Schedule &amp; Details</h3>
            <span class="badge badge-outline">${ov.withinReleaseWindow ? 'Open Now' : 'Closed'}</span>
          </div>
          <div class="code-box mb-2">
            Opens:  ${GP.fmtUnix(repo.ReleaseWindowStartUnix)}<br/>
            Closes: ${GP.fmtUnix(repo.ReleaseWindowEndUnix)}<br/>
            Length: ${repo.DurationMinutes} minutes • Access Key: ${GP.esc(repo.ExamAccessCode || repo.RepoId)}<br/>
            Paper Rules: ${repo.QuestionsPerPaper} Qs/paper • Max ${repo.MaxFromSameSetterInPaper} from 1 teacher
          </div>
          <div class="small muted mb-1">Change when centers are allowed to unlock papers:</div>
          <div class="row mb-2">
            <button class="btn btn-sm btn-primary" id="win-active-btn">Open Now</button>
            <button class="btn btn-sm" id="win-future-btn">Open Later (+2h)</button>
            <button class="btn btn-sm" id="win-expired-btn">Mark Expired</button>
          </div>

          <hr style="border:0;border-top:1px solid var(--border);margin:14px 0" />
          <div class="row between mb-1">
            <div class="small" style="font-weight:700">All Exams (${(ov.repositories || []).length})</div>
            <button class="btn btn-sm btn-primary" id="ov-new-repo-btn">+ New Exam</button>
          </div>
          ${(ov.repositories || []).map(r => `
            <div class="row between mb-1" style="padding:6px 8px;border:1px solid var(--border);border-radius:6px">
              <div>
                <span class="mono" style="font-weight:700">${GP.esc(r.RepoId)}</span>
                <span class="small muted"> — ${GP.esc(r.Name)}</span>
              </div>
              <button class="btn btn-sm btn-danger ov-del-repo-btn" data-rid="${GP.esc(r.RepoId)}">Delete Exam</button>
            </div>
          `).join('')}
        </div>
      </div>
    `;

    if (document.getElementById('ov-open-approvals-btn')) {
      document.getElementById('ov-open-approvals-btn').onclick = () => {
        orgState.tab = 'approvals';
        renderOrganiserPortal(document.getElementById('app-root'));
      };
    }
    document.getElementById('win-active-btn').onclick = () => updateWindow(-3600, 21600, 'RELEASE_ACTIVE');
    document.getElementById('win-future-btn').onclick = () => updateWindow(7200, 21600, 'GENERATED_SEALED');
    document.getElementById('win-expired-btn').onclick = () => updateWindow(-21600, -3600, 'GENERATED_SEALED');
    document.getElementById('ov-new-repo-btn').onclick = () => {
      orgState.showCreateForm = true;
      renderOrganiserPortal(document.getElementById('app-root'));
    };
    el.querySelectorAll('.ov-del-repo-btn').forEach(btn => {
      btn.onclick = async () => {
        const rid = btn.dataset.rid;
        if (!window.confirm('Delete exam "' + rid + '" and all its questions and generated papers?')) return;
        try {
          const res = await GP.apiFetch('/api/repos/delete', { method: 'POST', body: { repoId: rid } });
          if (GP.state.repoId === rid) GP.state.repoId = res.nextRepoId || '';
          GP.toast('Deleted exam ' + rid, 'ok');
          renderOrganiserPortal(document.getElementById('app-root'));
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });
  }

  async function updateWindow(startOff, endOff, lockState) {
    try {
      await GP.apiFetch('/api/repos/window', {
        method: 'POST',
        body: { repoId: GP.state.repoId, startOffsetSec: startOff, endOffsetSec: endOff, lockState }
      });
      GP.toast('Exam schedule updated.', 'ok');
      renderOrganiserPortal(document.getElementById('app-root'));
    } catch (e) { GP.toast(e.message, 'err'); }
  }

  async function renderAccessApprovalsTab(el, ov) {
    const [reqRes, emailRes, setters] = await Promise.all([
      GP.apiFetch('/api/admin/requests'),
      GP.apiFetch('/api/admin/emails'),
      GP.apiFetch('/api/admin/setters?repoId=' + encodeURIComponent(GP.state.repoId || ''))
    ]);

    el.innerHTML = `
      <div class="card mb-2">
        <div class="card-header">
          <div>
            <h3 class="card-title">Student &amp; Question Setter Approval Queue (${reqRes.pendingCount} Pending)</h3>
            <div class="small muted">Approve registered students and question setters so their login credentials are generated and sent to their email.</div>
          </div>
          <span class="badge ${reqRes.pendingCount > 0 ? 'badge-solid' : 'badge-slate'}">${reqRes.pendingCount} Waiting</span>
        </div>
        ${reqRes.items.length === 0 ? '<div class="muted small">No student or setter registration requests yet.</div>' : `
          <div class="table-wrap">
            <table>
              <thead><tr><th>Request ID</th><th>Exam ID</th><th>Role</th><th>Full Name</th><th>Email Address</th><th>Center</th><th>Status / Login Details</th><th>Action</th></tr></thead>
              <tbody>
                ${reqRes.items.map((r, idx) => `
                  <tr>
                    <td class="mono small">${GP.esc(r.RequestId)}</td>
                    <td class="mono small"><strong>${GP.esc(r.ExamId || '-')}</strong></td>
                    <td><span class="badge badge-outline">${GP.esc(r.Role)}</span></td>
                    <td><strong>${GP.esc(r.FullName)}</strong></td>
                    <td class="mono">${GP.esc(r.Email || r.PreferredUsername)}</td>
                    <td class="mono small">${GP.esc(r.CenterId || '-')}</td>
                    <td class="small">
                      ${r.Status === 'PENDING'
                        ? '<span class="badge badge-amber">Waiting Approval</span>'
                        : r.Status === 'APPROVED'
                          ? `<span class="badge badge-solid">Approved &mdash; Emailed</span> <span class="mono">Pass: <strong>${GP.esc(r.IssuedPassword)}</strong></span>`
                          : '<span class="badge badge-red">Rejected</span>'}
                    </td>
                    <td>
                      ${r.Status === 'PENDING' ? `
                        <div class="row">
                          <button class="btn btn-sm btn-primary org-req-approve-btn" data-idx="${idx}">Approve &amp; Send Mail</button>
                          <button class="btn btn-sm btn-danger org-req-reject-btn" data-id="${GP.esc(r.RequestId)}">Reject</button>
                        </div>
                      ` : '<span class="dim small">-</span>'}
                    </td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </div>
        `}
      </div>

      <div class="card">
        <div class="card-header">
          <div>
            <h3 class="card-title">Sent Credentials Mail Outbox (${emailRes.total})</h3>
            <div class="small muted">Credentials sent upon Organiser approval (via SMTP when configured, or recorded in the local outbox).</div>
          </div>
        </div>
        ${emailRes.items.length === 0 ? '<div class="muted small">No credential emails sent yet.</div>' : `
          <div class="table-wrap">
            <table>
              <thead><tr><th>Mail ID</th><th>To Email</th><th>Role</th><th>Exam ID</th><th>Delivery Status</th><th>Email Contents (Credentials)</th><th>Sent At</th></tr></thead>
              <tbody>
                ${emailRes.items.map(m => `
                  <tr>
                    <td class="mono small">${GP.esc(m.MailId)}</td>
                    <td class="mono"><strong>${GP.esc(m.ToEmail)}</strong><div class="small muted">${GP.esc(m.RecipientName)}</div></td>
                    <td><span class="badge badge-outline">${GP.esc(m.Role)}</span></td>
                    <td class="mono small">${GP.esc(m.ExamId || '-')}</td>
                    <td class="small"><span class="badge badge-slate">${GP.esc(m.DeliveryMode)}</span></td>
                    <td><pre class="mono small" style="margin:0;white-space:pre-wrap;font-size:11px;line-height:1.35">${GP.esc(m.Body)}</pre></td>
                    <td class="mono small muted">${GP.esc((m.SentAt || '').replace('T', ' ').slice(0, 19))}</td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </div>
        `}
      </div>
    `;

    el.querySelectorAll('.org-req-approve-btn').forEach(btn => {
      btn.onclick = () => {
        const r = reqRes.items[parseInt(btn.dataset.idx, 10)];
        GP.showModal('Approve & Email Credentials — ' + r.FullName, `
          <div class="code-box mb-2">
            Role: <strong>${GP.esc(r.Role)}</strong> • Email: <strong>${GP.esc(r.Email || r.PreferredUsername)}</strong> • Exam: <strong>${GP.esc(r.ExamId || '-')}</strong>
          </div>
          ${r.Role === 'setter' ? `
            <div class="mb-1">
              <label>Assign Question Setter ID</label>
              <select id="oap-sid">
                ${setters.map(s => `<option value="${GP.esc(s.SetterId)}">${GP.esc(s.SetterId)}</option>`).join('')}
              </select>
            </div>
          ` : `
            <div class="mb-1">
              <label>Assign Exam Center ID</label>
              <input id="oap-cid" value="${GP.esc(r.CenterId || 'CTR-001')}" />
            </div>
          `}
          <div class="mb-2">
            <label>Password (leave blank to auto-generate)</label>
            <input id="oap-pw" placeholder="Auto-generate or enter password" />
          </div>
          <div class="row between">
            <button class="btn btn-sm" id="oap-cancel">Cancel</button>
            <button class="btn btn-primary btn-sm" id="oap-confirm">Approve &amp; Send Mail</button>
          </div>
        `);
        document.getElementById('oap-cancel').onclick = GP.closeModal;
        document.getElementById('oap-confirm').onclick = async () => {
          try {
            const decided = await GP.apiFetch('/api/admin/requests/decide', {
              method: 'POST',
              body: {
                requestId: r.RequestId,
                decision: 'APPROVE',
                setterId: document.getElementById('oap-sid') ? document.getElementById('oap-sid').value : '',
                centerId: document.getElementById('oap-cid') ? document.getElementById('oap-cid').value : '',
                password: document.getElementById('oap-pw').value.trim()
              }
            });
            GP.closeModal();
            GP.toast('Approved! Credentials sent to ' + (decided.Email || decided.IssuedUsername) + ' (Password: ' + decided.IssuedPassword + ')', 'ok');
            renderOrganiserPortal(document.getElementById('app-root'));
          } catch (e) { GP.toast(e.message, 'err'); }
        };
      };
    });

    el.querySelectorAll('.org-req-reject-btn').forEach(btn => {
      btn.onclick = async () => {
        try {
          await GP.apiFetch('/api/admin/requests/decide', {
            method: 'POST',
            body: { requestId: btn.dataset.id, decision: 'REJECT' }
          });
          GP.toast('Request rejected.', 'ok');
          renderOrganiserPortal(document.getElementById('app-root'));
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });
  }

  async function renderEngineTab(el, ov) {
    const repo = ov.repository;
    const rep = repo.LastGenerationReport;
    const d = rep ? rep.Diagnostics : null;

    el.innerHTML = `
      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">Create Unique Papers for All ${repo.TotalCenters} Centers</h3>
          <span class="badge badge-outline">${repo.QuestionsPerPaper} Questions • ${repo.TopicCount} Subjects • Max ${repo.MaxFromSameSetterInPaper} per Teacher</span>
        </div>
        <p class="small muted" style="margin-top:0">
          Generates a unique, locked ${repo.QuestionsPerPaper}-question paper for each of the ${repo.TotalCenters} centers (${repo.OnlineCenters} online, ${repo.OfflineCenters} offline), keeping at most ${repo.MaxFromSameSetterInPaper} questions from the same teacher.
        </p>
        <div class="grid grid-3">
          <div>
            <label>Question Pool Stage</label>
            <select id="gen-branch">
              ${(repo.Branches || []).map(b => `<option value="${GP.esc(b)}" ${b === repo.DefaultBranch ? 'selected' : ''}>${GP.esc(b)}</option>`).join('')}
            </select>
          </div>
          <div>
            <label>Generation Code (Seed)</label>
            <input id="gen-seed" value="GHOST-SEED-${GP.esc(repo.RepoId)}" />
          </div>
          <div style="display:flex;align-items:flex-end">
            <button class="btn btn-primary" id="run-gen-btn" style="width:100%">Generate All ${repo.TotalCenters} Papers</button>
          </div>
        </div>
      </div>

      ${d ? `
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Rule Check Results</h3>
            <span class="badge ${d.Status === 'OPTIMAL' ? 'badge-solid' : 'badge-amber'}">${d.Status === 'OPTIMAL' ? 'All Rules Met' : GP.esc(d.Status)}</span>
          </div>
          <div class="grid grid-4 mb-2">
            <div class="kpi-card">
              <div class="kpi-label">Centers Ready</div>
              <div class="kpi-value">${d.TotalCentersGenerated}</div>
              <div class="kpi-sub">${d.OnlineCentersCount} Online • ${d.OfflineCentersCount} Offline</div>
            </div>
            <div class="kpi-card">
              <div class="kpi-label">Max Qs from 1 Teacher</div>
              <div class="kpi-value">${d.ObservedMaxPerSetter} / ${d.MaxAllowedPerSetter}</div>
              <div class="kpi-sub">${d.ObservedMaxPerSetter <= d.MaxAllowedPerSetter ? 'Within limit' : 'Over limit'}</div>
            </div>
            <div class="kpi-card">
              <div class="kpi-label">Avg Difficulty (E / M / H)</div>
              <div class="kpi-value" style="font-size:19px">${d.AvgEasyPerPaper} / ${d.AvgMediumPerPaper} / ${d.AvgHardPerPaper}</div>
              <div class="kpi-sub">Balanced across centers</div>
            </div>
            <div class="kpi-card">
              <div class="kpi-label">Offline Code Size</div>
              <div class="kpi-value" style="font-size:19px">${d.MaxOfflinePayloadBytes} / 200 B</div>
              <div class="kpi-sub">Shared questions avg: ${d.AvgPairwiseOverlapPct}%</div>
            </div>
          </div>
          <div class="alert ${d.Warnings && d.Warnings.length ? 'alert-amber' : 'alert-emerald'}">
            ${d.Warnings && d.Warnings.length
              ? '<strong>Notes:</strong><ul style="margin:6px 0 0 18px">' + d.Warnings.map(w => `<li>${GP.esc(w)}</li>`).join('') + '</ul>'
              : 'All rules passed cleanly: balanced difficulty, setter limit satisfied, and offline unlock codes under 200 bytes.'}
          </div>
          <div class="small muted mt-2">Code: <span class="mono">${GP.esc(rep.Seed)}</span> • Version: <span class="mono">${GP.esc(rep.Branch)}</span> • Created: ${GP.fmtIso(rep.GeneratedAt)}</div>
        </div>
      ` : '<div class="alert alert-info">No papers created for this exam yet.</div>'}
    `;

    document.getElementById('run-gen-btn').onclick = async () => {
      try {
        const branch = document.getElementById('gen-branch').value;
        const seed = document.getElementById('gen-seed').value;
        const report = await GP.apiFetch('/api/generate', { method: 'POST', body: { repoId: GP.state.repoId, branch, seed } });
        GP.toast('Generated ' + report.Diagnostics.TotalCentersGenerated + ' center papers (' + report.Diagnostics.Status + ')', report.Diagnostics.Status === 'INFEASIBLE' ? 'err' : 'ok');
        renderOrganiserPortal(document.getElementById('app-root'));
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  async function renderGitTab(el, ov) {
    const [commits, prs] = await Promise.all([
      GP.apiFetch('/api/commits?repoId=' + encodeURIComponent(GP.state.repoId) + '&branch=' + encodeURIComponent(orgState.commitBranch) + '&limit=50'),
      GP.apiFetch('/api/prs?repoId=' + encodeURIComponent(GP.state.repoId))
    ]);

    el.innerHTML = `
      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">Pending Question Updates (Approvals)</h3>
          <span class="badge badge-slate">${prs.length} Total</span>
        </div>
        ${prs.length === 0 ? '<div class="muted small">No updates waiting for review.</div>' : prs.map(pr => `
          <div class="card mb-1" style="background:var(--bg-soft)">
            <div class="row between">
              <div>
                <span class="mono badge badge-outline">${GP.esc(pr.PrId)}</span>
                <strong>${GP.esc(pr.Title)}</strong>
                <span class="small muted">(${GP.esc(pr.SourceBranch)} → ${GP.esc(pr.TargetBranch)}) by ${GP.esc(pr.AuthorName)}</span>
              </div>
              <div class="row">
                <span class="badge ${pr.Status === 'MERGED' ? 'badge-solid' : pr.Status === 'OPEN' ? 'badge-amber' : 'badge-red'}">${pr.Status === 'MERGED' ? 'Approved' : pr.Status === 'OPEN' ? 'Waiting' : 'Rejected'}</span>
                ${pr.Status === 'OPEN' ? `
                  <button class="btn btn-sm btn-primary pr-decide-btn" data-id="${GP.esc(pr.PrId)}" data-dec="MERGE">Approve</button>
                  <button class="btn btn-sm btn-danger pr-decide-btn" data-id="${GP.esc(pr.PrId)}" data-dec="REJECT">Reject</button>
                ` : ''}
              </div>
            </div>
            <div class="small muted mt-1">${GP.esc(pr.Description)} • ${(pr.Diffs || []).length} change(s)</div>
            ${(pr.Diffs || []).slice(0, 2).map(d => `
              <div class="diff-box">
                <div class="diff-old"><div class="dim">BEFORE (${GP.esc(d.QuestionId)})</div>${GP.esc(d.BeforeJson)}</div>
                <div class="diff-new"><div class="dim">AFTER (${GP.esc(d.Action)})</div>${GP.esc(d.AfterJson)}</div>
              </div>
            `).join('')}
          </div>
        `).join('')}
      </div>

      <div class="card">
        <div class="card-header">
          <h3 class="card-title">Full Change History</h3>
          <div class="row">
            <select id="commit-branch-filter" style="width:160px">
              <option value="">All Stages</option>
              ${(ov.repository.Branches || []).map(b => `<option value="${GP.esc(b)}" ${orgState.commitBranch === b ? 'selected' : ''}>${GP.esc(b)}</option>`).join('')}
            </select>
            <button class="btn btn-sm btn-primary" id="verify-chain-btn">Check History Integrity</button>
          </div>
        </div>
        <div class="table-wrap">
          <table>
            <thead>
              <tr><th>#</th><th>Record ID</th><th>Stage</th><th>Author</th><th>Summary</th><th>Changes</th><th>Time</th></tr>
            </thead>
            <tbody>
              ${commits.map((c, idx) => `
                <tr>
                  <td class="mono">${c.Seq}</td>
                  <td class="mono small" title="${GP.esc(c.CommitHash)}">${GP.esc(GP.shortHash(c.CommitHash))}</td>
                  <td><span class="badge badge-slate mono">${GP.esc(c.Branch)}</span></td>
                  <td><div>${GP.esc(c.AuthorName)}</div><div class="dim small">${GP.esc(c.AuthorRole)}</div></td>
                  <td>${GP.esc(c.Message)}</td>
                  <td><button class="btn btn-sm view-diff-btn" data-idx="${idx}">View (${(c.Diffs || []).length})</button></td>
                  <td class="small muted">${GP.fmtIso(c.Timestamp)}</td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>
      </div>
    `;

    el.querySelectorAll('.pr-decide-btn').forEach(btn => {
      btn.onclick = async () => {
        try {
          await GP.apiFetch('/api/prs/decide', { method: 'POST', body: { prId: btn.dataset.id, decision: btn.dataset.dec } });
          GP.toast('Update ' + (btn.dataset.dec === 'MERGE' ? 'approved.' : 'rejected.'), 'ok');
          renderOrganiserPortal(document.getElementById('app-root'));
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });

    document.getElementById('commit-branch-filter').onchange = (e) => {
      orgState.commitBranch = e.target.value;
      renderGitTab(el, ov);
    };

    document.getElementById('verify-chain-btn').onclick = async () => {
      try {
        const res = await GP.apiFetch('/api/commits/verify');
        GP.toast(res.Message, res.Valid ? 'ok' : 'err');
      } catch (e) { GP.toast(e.message, 'err'); }
    };

    el.querySelectorAll('.view-diff-btn').forEach(btn => {
      btn.onclick = () => {
        const c = commits[parseInt(btn.dataset.idx, 10)];
        const html = `
          <div class="code-box mb-2">
            Record Hash: ${GP.esc(c.CommitHash)}<br/>
            Previous Hash: ${GP.esc(c.ParentHash)}<br/>
            Author: ${GP.esc(c.AuthorName)} (${GP.esc(c.AuthorId)}) • Stage: ${GP.esc(c.Branch)}
          </div>
          ${(c.Diffs || []).map(d => `
            <div class="mb-2">
              <div class="small"><strong>${GP.esc(d.Action)}</strong> <span class="mono">${GP.esc(d.QuestionId)}</span> — ${GP.esc(d.Summary)}</div>
              <div class="diff-box">
                <div class="diff-old"><div class="dim">BEFORE</div>${GP.esc(d.BeforeJson)}</div>
                <div class="diff-new"><div class="dim">AFTER</div>${GP.esc(d.AfterJson)}</div>
              </div>
            </div>
          `).join('')}
        `;
        GP.showModal('Change #' + c.Seq + ' Details', html);
      };
    });
  }

  async function renderCentersTab(el) {
    const qs = new URLSearchParams({
      repoId: GP.state.repoId,
      mode: orgState.centerMode,
      status: orgState.centerStatus,
      search: orgState.centerSearch,
      page: String(orgState.centerPage),
      pageSize: '20'
    });
    const data = await GP.apiFetch('/api/centers?' + qs.toString());
    const totalPages = Math.max(1, Math.ceil(data.total / data.pageSize));
    const totalAll = data.onlineTotal + data.offlineTotal;

    el.innerHTML = `
      <div class="card">
        <div class="card-header">
          <h3 class="card-title">${totalAll} Exam Centers (${data.onlineTotal} Online / ${data.offlineTotal} Offline)</h3>
          <div class="row">
            <select id="ctr-mode" style="width:135px">
              <option value="ALL" ${orgState.centerMode === 'ALL' ? 'selected' : ''}>All (${totalAll})</option>
              <option value="ONLINE" ${orgState.centerMode === 'ONLINE' ? 'selected' : ''}>Online (${data.onlineTotal})</option>
              <option value="OFFLINE" ${orgState.centerMode === 'OFFLINE' ? 'selected' : ''}>Offline (${data.offlineTotal})</option>
            </select>
            <select id="ctr-status" style="width:150px">
              <option value="ALL" ${orgState.centerStatus === 'ALL' ? 'selected' : ''}>All Statuses</option>
              <option value="LOCKED" ${orgState.centerStatus === 'LOCKED' ? 'selected' : ''}>Locked</option>
              <option value="QUORUM_PARTIAL" ${orgState.centerStatus === 'QUORUM_PARTIAL' ? 'selected' : ''}>Waiting for Codes</option>
              <option value="RELEASED" ${orgState.centerStatus === 'RELEASED' ? 'selected' : ''}>Unlocked</option>
            </select>
            <input id="ctr-search" value="${GP.esc(orgState.centerSearch)}" placeholder="Search ID, city..." style="width:175px" />
            <button class="btn btn-sm" id="ctr-search-btn">Search</button>
            <button class="btn btn-sm btn-primary" id="ctr-add-btn">+ Add Center</button>
          </div>
        </div>

        <div class="table-wrap">
          <table>
            <thead>
              <tr><th>Center</th><th>Name &amp; City</th><th>Connection</th><th>Status</th><th>Unlock Codes</th><th>Offline Size</th><th>Max/Teacher</th><th>Actions</th></tr>
            </thead>
            <tbody>
              ${data.items.map(c => `
                <tr>
                  <td class="mono"><strong>${GP.esc(c.CenterId)}</strong></td>
                  <td><div>${GP.esc(c.Name)}</div><div class="small muted">${GP.esc(c.City)} • ${GP.esc(c.Region)}</div></td>
                  <td>${GP.modeBadge(c.ConnectivityMode)}</td>
                  <td>${GP.lockBadge(c.LockStatus)}</td>
                  <td class="mono">${c.SharesSubmittedCount} / 3 (of 5)</td>
                  <td class="mono small">${c.offlinePayloadBytes ? c.offlinePayloadBytes + ' B' : '-'}</td>
                  <td class="mono">${c.maxSetterCount ? c.maxSetterCount : '-'}</td>
                  <td>
                    <div class="row">
                      <button class="btn btn-sm inspect-ctr-btn" data-cid="${GP.esc(c.CenterId)}">View Keys</button>
                      <button class="btn btn-sm edit-ctr-btn" data-cid="${GP.esc(c.CenterId)}">Edit / Keys</button>
                    </div>
                  </td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>

        <div class="row between mt-2">
          <div class="small muted">Showing ${data.items.length} of ${data.total} centers (Page ${data.page} of ${totalPages})</div>
          <div class="row">
            <button class="btn btn-sm" id="ctr-prev" ${data.page <= 1 ? 'disabled' : ''}>Previous</button>
            <button class="btn btn-sm" id="ctr-next" ${data.page >= totalPages ? 'disabled' : ''}>Next</button>
          </div>
        </div>
      </div>
    `;

    document.getElementById('ctr-mode').onchange = (e) => { orgState.centerMode = e.target.value; orgState.centerPage = 1; renderCentersTab(el); };
    document.getElementById('ctr-status').onchange = (e) => { orgState.centerStatus = e.target.value; orgState.centerPage = 1; renderCentersTab(el); };
    document.getElementById('ctr-search-btn').onclick = () => { orgState.centerSearch = document.getElementById('ctr-search').value; orgState.centerPage = 1; renderCentersTab(el); };
    document.getElementById('ctr-prev').onclick = () => { orgState.centerPage = Math.max(1, orgState.centerPage - 1); renderCentersTab(el); };
    document.getElementById('ctr-next').onclick = () => { orgState.centerPage = Math.min(totalPages, orgState.centerPage + 1); renderCentersTab(el); };

    document.getElementById('ctr-add-btn').onclick = () => {
      GP.showModal('Add New Exam Center', `
        <div class="grid grid-2 mb-1">
          <div><label>Center ID (leave blank to auto-number)</label><input id="ac-id" placeholder="e.g. CTR-051" /></div>
          <div><label>Center Name *</label><input id="ac-name" placeholder="e.g. City Central College" /></div>
        </div>
        <div class="grid grid-3 mb-1">
          <div><label>City</label><input id="ac-city" placeholder="e.g. Bengaluru" /></div>
          <div><label>Region</label><input id="ac-region" placeholder="e.g. South Zone" /></div>
          <div>
            <label>Connection Mode</label>
            <select id="ac-mode">
              <option value="ONLINE">Online</option>
              <option value="OFFLINE">Offline</option>
            </select>
          </div>
        </div>
        <div class="grid grid-2 mb-2">
          <div><label>Seat Capacity</label><input id="ac-cap" type="number" value="150" /></div>
          <div><label>Center PIN (leave blank to auto-create)</label><input id="ac-pin" placeholder="e.g. PIN-884422" /></div>
        </div>
        <div class="small" style="font-weight:700;margin-bottom:6px">5 Key Holder Names (Optional)</div>
        <div class="grid grid-2 mb-2">
          ${[1,2,3,4,5].map(i => `<div><input id="ac-t${i}" placeholder="Key Holder ${i} Name" /></div>`).join('')}
        </div>
        <div class="row between">
          <button class="btn btn-sm" id="ac-cancel">Cancel</button>
          <button class="btn btn-primary btn-sm" id="ac-save">Add Center</button>
        </div>
      `);
      document.getElementById('ac-cancel').onclick = GP.closeModal;
      document.getElementById('ac-save').onclick = async () => {
        try {
          const added = await GP.apiFetch('/api/centers/add', {
            method: 'POST',
            body: {
              repoId: GP.state.repoId,
              centerId: document.getElementById('ac-id').value.trim(),
              name: document.getElementById('ac-name').value.trim(),
              city: document.getElementById('ac-city').value.trim(),
              region: document.getElementById('ac-region').value.trim(),
              connectivityMode: document.getElementById('ac-mode').value,
              capacity: parseInt(document.getElementById('ac-cap').value || '150', 10),
              centerPasscode: document.getElementById('ac-pin').value.trim(),
              trusteeNames: [1,2,3,4,5].map(i => document.getElementById('ac-t' + i).value.trim())
            }
          });
          GP.closeModal();
          GP.toast('Added center ' + added.CenterId, 'ok');
          renderOrganiserPortal(document.getElementById('app-root'));
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    };

    el.querySelectorAll('.edit-ctr-btn').forEach(btn => {
      btn.onclick = async () => {
        try {
          const det = await GP.apiFetch('/api/centers/detail?repoId=' + encodeURIComponent(GP.state.repoId) + '&centerId=' + encodeURIComponent(btn.dataset.cid));
          const c = det.center;
          GP.showModal('Edit Center & Keys — ' + c.CenterId, `
            <div class="grid grid-2 mb-1">
              <div><label>Center Name</label><input id="ec-name" value="${GP.esc(c.Name)}" /></div>
              <div><label>Center PIN</label><input id="ec-pin" value="${GP.esc(c.centerPasscode || '')}" /></div>
            </div>
            <div class="grid grid-3 mb-1">
              <div><label>City</label><input id="ec-city" value="${GP.esc(c.City)}" /></div>
              <div><label>Region</label><input id="ec-region" value="${GP.esc(c.Region)}" /></div>
              <div>
                <label>Connection Mode</label>
                <select id="ec-mode">
                  <option value="ONLINE" ${c.ConnectivityMode === 'ONLINE' ? 'selected' : ''}>Online</option>
                  <option value="OFFLINE" ${c.ConnectivityMode === 'OFFLINE' ? 'selected' : ''}>Offline</option>
                </select>
              </div>
            </div>
            <div class="grid grid-2 mb-2">
              <div><label>Seat Capacity</label><input id="ec-cap" type="number" value="${c.Capacity}" /></div>
              <div style="display:flex;align-items:flex-end;padding-bottom:6px">
                <label class="login-check"><input type="checkbox" id="ec-regen" /> Regenerate all 5 Unlock Keys &amp; Offline Code</label>
              </div>
            </div>
            <div class="small" style="font-weight:700;margin-bottom:6px">5 Key Holder Names</div>
            <div class="grid grid-2 mb-2">
              ${(c.trustees || []).map(t => `
                <div>
                  <label>Key Holder ${t.TrusteeIndex}</label>
                  <input id="ec-t${t.TrusteeIndex}" value="${GP.esc(t.TrusteeName)}" />
                </div>
              `).join('')}
            </div>
            <div class="row between">
              <button class="btn btn-danger btn-sm" id="ec-delete">Delete Center</button>
              <div class="row">
                <button class="btn btn-sm" id="ec-cancel">Cancel</button>
                <button class="btn btn-primary btn-sm" id="ec-save">Save Changes</button>
              </div>
            </div>
          `);
          document.getElementById('ec-cancel').onclick = GP.closeModal;
          document.getElementById('ec-save').onclick = async () => {
            try {
              const res = await GP.apiFetch('/api/centers/update', {
                method: 'POST',
                body: {
                  repoId: GP.state.repoId,
                  centerId: c.CenterId,
                  name: document.getElementById('ec-name').value.trim(),
                  city: document.getElementById('ec-city').value.trim(),
                  region: document.getElementById('ec-region').value.trim(),
                  connectivityMode: document.getElementById('ec-mode').value,
                  capacity: parseInt(document.getElementById('ec-cap').value || '150', 10),
                  centerPasscode: document.getElementById('ec-pin').value.trim(),
                  trusteeNames: [1,2,3,4,5].map(i => (document.getElementById('ec-t' + i) ? document.getElementById('ec-t' + i).value.trim() : '')),
                  regenerateKeys: document.getElementById('ec-regen').checked
                }
              });
              GP.closeModal();
              GP.toast(res.keysRegenerated ? ('Updated ' + c.CenterId + ' & regenerated unlock keys.') : ('Updated ' + c.CenterId), 'ok');
              renderOrganiserPortal(document.getElementById('app-root'));
            } catch (e) { GP.toast(e.message, 'err'); }
          };
          document.getElementById('ec-delete').onclick = async () => {
            if (!window.confirm('Delete center ' + c.CenterId + '?')) return;
            try {
              await GP.apiFetch('/api/centers/delete', { method: 'POST', body: { repoId: GP.state.repoId, centerId: c.CenterId } });
              GP.closeModal();
              GP.toast('Deleted center ' + c.CenterId, 'ok');
              renderOrganiserPortal(document.getElementById('app-root'));
            } catch (e) { GP.toast(e.message, 'err'); }
          };
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });

    el.querySelectorAll('.inspect-ctr-btn').forEach(btn => {
      btn.onclick = () => openCenterKeysModal(btn.dataset.cid);
    });
  }

  async function openCenterKeysModal(centerId) {
    try {
      const det = await GP.apiFetch('/api/centers/detail?repoId=' + encodeURIComponent(GP.state.repoId) + '&centerId=' + encodeURIComponent(centerId));
      const c = det.center;
      const a = det.assignment;
      const html = `
        <div class="row between mb-2">
          <div class="row">${GP.modeBadge(c.ConnectivityMode)} ${GP.lockBadge(c.LockStatus)} <span class="badge badge-outline">Center PIN: <span class="mono">${GP.esc(c.centerPasscode)}</span></span></div>
          <div class="row">
            <button class="btn btn-sm btn-primary" id="mk-provision-btn">Generate All 5 Logins (T1–T5)</button>
            <button class="btn btn-sm" id="mk-rotate-pw-btn">Rotate Passwords</button>
            ${c.SharesSubmittedCount > 0 ? '<button class="btn btn-sm" id="mk-reset-lock-btn">Reset Center Lock</button>' : ''}
          </div>
        </div>
        ${a ? `
          <div class="small" style="font-weight:700;margin-bottom:4px">Paper Verification Details</div>
          <div class="code-box mb-2">
            Paper ID Hash: ${GP.esc(a.PaperDigest)}<br/>
            Signature Check: ${a.assignmentSignatureValid ? 'Valid (Not Tampered)' : 'Invalid'}<br/>
            Max Questions from 1 Teacher: ${a.MaxSetterCount}
          </div>
          <div class="small" style="font-weight:700;margin-bottom:4px">Short Offline Unlock Code (${a.OfflinePayloadBytes} bytes, under 200 byte limit)</div>
          <div class="code-box mb-2">${GP.esc(a.OfflinePayload)}</div>
        ` : '<div class="alert alert-amber mb-2">No paper created yet for this exam.</div>'}
        <div class="small" style="font-weight:700;margin-bottom:6px">5 Key Holders — Individual Logins &amp; Private Unlock Codes (Need any 3 to unlock)</div>
        ${c.trustees.map(t => `
          <div class="card mb-1" style="padding:10px;background:var(--bg-soft)">
            <div class="row between mb-1">
              <div>
                <strong>Key Holder ${t.TrusteeIndex}: ${GP.esc(t.TrusteeName)}</strong>
                <span class="badge ${t.Submitted ? 'badge-solid' : 'badge-outline'}" style="margin-left:6px">${t.Submitted ? 'Entered' : 'Waiting'}</span>
              </div>
              <button class="btn btn-sm mk-edit-cred-btn" data-tidx="${t.TrusteeIndex}" data-uname="${GP.esc(t.loginUsername || '')}">Set Login</button>
            </div>
            <div class="code-box" style="font-size:11px;background:var(--white)">
              Login: <strong>${GP.esc(t.loginUsername || 'Not generated yet')}</strong>
              ${t.issuedPassword ? ' • Password: <strong>' + GP.esc(t.issuedPassword) + '</strong>' : ''}<br/>
              Unlock Code: ${GP.esc(t.shareToken || 'Not created yet')}
            </div>
          </div>
        `).join('')}
      `;
      GP.showModal(c.CenterId + ' — Keys & Key Holder Credentials', html);

      document.getElementById('mk-provision-btn').onclick = async () => {
        try {
          await GP.apiFetch('/api/admin/trustees/provision', {
            method: 'POST',
            body: { repoId: GP.state.repoId, centerId: c.CenterId, resetPasswords: false }
          });
          GP.toast('Provisioned 5 Key Holder logins for ' + c.CenterId, 'ok');
          openCenterKeysModal(c.CenterId);
        } catch (e) { GP.toast(e.message, 'err'); }
      };

      document.getElementById('mk-rotate-pw-btn').onclick = async () => {
        try {
          await GP.apiFetch('/api/admin/trustees/provision', {
            method: 'POST',
            body: { repoId: GP.state.repoId, centerId: c.CenterId, resetPasswords: true }
          });
          GP.toast('Generated new passwords for all 5 Key Holders of ' + c.CenterId, 'ok');
          openCenterKeysModal(c.CenterId);
        } catch (e) { GP.toast(e.message, 'err'); }
      };

      if (document.getElementById('mk-reset-lock-btn')) {
        document.getElementById('mk-reset-lock-btn').onclick = async () => {
          try {
            await GP.apiFetch('/api/centers/reset', { method: 'POST', body: { repoId: GP.state.repoId, centerId: c.CenterId } });
            GP.toast('Reset center lock for ' + c.CenterId, 'ok');
            openCenterKeysModal(c.CenterId);
            renderOrganiserPortal(document.getElementById('app-root'));
          } catch (e) { GP.toast(e.message, 'err'); }
        };
      }

      document.querySelectorAll('.mk-edit-cred-btn').forEach(eb => {
        eb.onclick = () => {
          const tidx = parseInt(eb.dataset.tidx, 10);
          const curU = eb.dataset.uname || ('kh-' + c.CenterId.toLowerCase() + '-t' + tidx);
          GP.showModal('Set Login for ' + c.CenterId + ' Key Holder #' + tidx, `
            <div class="mb-1"><label>Username</label><input id="sk-user" value="${GP.esc(curU)}" /></div>
            <div class="mb-2"><label>Password (leave blank to auto-generate)</label><input id="sk-pass" placeholder="Auto-generate or type custom password" /></div>
            <div class="row between">
              <button class="btn btn-sm" id="sk-back">Back</button>
              <button class="btn btn-primary btn-sm" id="sk-save">Save Login</button>
            </div>
          `);
          document.getElementById('sk-back').onclick = () => openCenterKeysModal(c.CenterId);
          document.getElementById('sk-save').onclick = async () => {
            try {
              await GP.apiFetch('/api/admin/trustees/credential', {
                method: 'POST',
                body: {
                  repoId: GP.state.repoId,
                  centerId: c.CenterId,
                  trusteeIndex: tidx,
                  username: document.getElementById('sk-user').value.trim(),
                  password: document.getElementById('sk-pass').value.trim()
                }
              });
              GP.toast('Saved login for Key Holder #' + tidx, 'ok');
              openCenterKeysModal(c.CenterId);
            } catch (e) { GP.toast(e.message, 'err'); }
          };
        };
      });
    } catch (e) { GP.toast(e.message, 'err'); }
  }

  window.GP.renderOrganiserPortal = renderOrganiserPortal;
})(window);
