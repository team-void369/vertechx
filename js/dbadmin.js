(function (window) {
  const GP = window.GP;

  const dbState = {
    userRole: 'ALL',
    userSearch: ''
  };

  async function renderDatabaseTab(el) {
    const hasRepo = GP.state.overview && GP.state.overview.hasRepositories;
    const reqsPromise = GP.apiFetch('/api/admin/requests');
    const emailsPromise = GP.apiFetch('/api/admin/emails');
    const settersPromise = hasRepo
      ? GP.apiFetch('/api/admin/setters?repoId=' + encodeURIComponent(GP.state.repoId))
      : Promise.resolve([]);

    const [summary, userRes, reqRes, emailRes, examSetters] = await Promise.all([
      GP.apiFetch('/api/admin/db'),
      GP.apiFetch('/api/admin/users?' + new URLSearchParams({
        role: dbState.userRole,
        search: dbState.userSearch
      }).toString()),
      reqsPromise,
      emailsPromise,
      settersPromise
    ]);

    const dbTabBtn = document.querySelector('.tab-btn[data-tab="database"]');
    if (dbTabBtn) dbTabBtn.textContent = 'Database & Users' + (reqRes.pendingCount ? ' (' + reqRes.pendingCount + ' Pending)' : '');

    const c = summary.collections;
    const myUserId = GP.state.session ? GP.state.session.UserId : '';
    const setters = examSetters.length ? examSetters : ((GP.state.demoOptions && GP.state.demoOptions.setters) || []);

    el.innerHTML = `
      <div class="grid grid-4 mb-2">
        <div class="kpi-card">
          <div class="kpi-label">Registered Users</div>
          <div class="kpi-value">${c.users}</div>
          <div class="kpi-sub">${reqRes.pendingCount} pending approvals</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Exams &amp; Questions</div>
          <div class="kpi-value">${c.repositories}</div>
          <div class="kpi-sub">${c.branchQuestionRecords} question records</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Centers &amp; Papers</div>
          <div class="kpi-value">${c.centers}</div>
          <div class="kpi-sub">${c.paperAssignments} sealed papers</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Storage File Size</div>
          <div class="kpi-value" style="font-size:20px">${summary.fileSizeMb} MB</div>
          <div class="kpi-sub">${c.commits} history • ${c.studentSubmissions} receipts</div>
        </div>
      </div>

      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">Pending Setter &amp; Student Access Approvals (${reqRes.pendingCount})</h3>
          <span class="badge ${reqRes.pendingCount > 0 ? 'badge-solid' : 'badge-slate'}">${reqRes.pendingCount} Pending</span>
        </div>
        ${reqRes.items.length === 0 ? '<div class="muted small">No access requests yet. Students and Setters can request access from the login screen with their email, or you can create/generate their logins below.</div>' : `
          <div class="table-wrap">
            <table>
              <thead><tr><th>Request ID</th><th>Exam ID</th><th>Role</th><th>Name</th><th>Email Address</th><th>Center</th><th>Status / Emailed Login</th><th>Action</th></tr></thead>
              <tbody>
                ${reqRes.items.map((r, idx) => `
                  <tr>
                    <td class="mono small">${GP.esc(r.RequestId)}</td>
                    <td class="mono small"><strong>${GP.esc(r.ExamId || '-')}</strong></td>
                    <td><span class="badge badge-outline">${GP.esc(r.Role)}</span></td>
                    <td>${GP.esc(r.FullName)}</td>
                    <td class="mono">${GP.esc(r.Email || r.PreferredUsername)}</td>
                    <td class="mono small">${GP.esc(r.CenterId || '-')}</td>
                    <td class="small">
                      ${r.Status === 'PENDING'
                        ? '<span class="badge badge-amber">Waiting Approval</span>'
                        : r.Status === 'APPROVED'
                          ? `<span class="badge badge-solid">Approved &mdash; Sent to ${GP.esc(r.Email || r.PreferredUsername)}</span> <span class="mono">Pass: <strong>${GP.esc(r.IssuedPassword)}</strong></span>`
                          : '<span class="badge badge-red">Rejected</span>'}
                    </td>
                    <td>
                      ${r.Status === 'PENDING' ? `
                        <div class="row">
                          <button class="btn btn-sm btn-primary req-approve-btn" data-idx="${idx}">Approve &amp; Send Mail</button>
                          <button class="btn btn-sm btn-danger req-reject-btn" data-id="${GP.esc(r.RequestId)}">Reject</button>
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

      <div class="card mb-2">
        <div class="card-header">
          <div>
            <h3 class="card-title">Sent Credentials Mail Outbox (${emailRes.total})</h3>
            <div class="small muted">Recorded credential emails upon Organiser approval (sent via SMTP when configured, or stored in local mail outbox).</div>
          </div>
        </div>
        ${emailRes.items.length === 0 ? '<div class="muted small">No credential emails sent yet. Approve a Student or Setter request above to generate and email their login details.</div>' : `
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

      <div class="card mb-2">
        <div class="card-header">
          <div>
            <h3 class="card-title">Database Backup &amp; Storage</h3>
            <div class="small muted mono">${GP.esc(summary.storageFile)}</div>
          </div>
          <div class="row">
            <button class="btn btn-sm" id="db-export-btn">Download JSON Backup</button>
            <button class="btn btn-sm btn-danger" id="db-reset-btn">Reset Database</button>
          </div>
        </div>
        <div class="row small muted">
          <span>Setters: <strong>${c.setters}</strong></span>
          <span>•</span>
          <span>Approvals: <strong>${c.pullRequests}</strong></span>
          <span>•</span>
          <span>History Records: <strong>${c.commits}</strong></span>
          <span>•</span>
          <span>Student Receipts: <strong>${c.studentSubmissions}</strong></span>
        </div>
      </div>

      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">User Accounts Database (${userRes.allUsersTotal})</h3>
          <div class="row">
            <select id="db-user-role" style="width:140px">
              <option value="ALL" ${dbState.userRole === 'ALL' ? 'selected' : ''}>All Roles</option>
              <option value="organiser" ${dbState.userRole === 'organiser' ? 'selected' : ''}>Organiser</option>
              <option value="setter" ${dbState.userRole === 'setter' ? 'selected' : ''}>Setter</option>
              <option value="trustee" ${dbState.userRole === 'trustee' ? 'selected' : ''}>Key Holder</option>
              <option value="student" ${dbState.userRole === 'student' ? 'selected' : ''}>Student</option>
            </select>
            <input id="db-user-search" value="${GP.esc(dbState.userSearch)}" placeholder="Search user, name, center..." style="width:190px" />
            <button class="btn btn-sm" id="db-user-filter-btn">Search</button>
            <button class="btn btn-sm btn-primary" id="db-add-user-btn">+ Add User</button>
          </div>
        </div>

        ${hasRepo ? `
          <div class="row mb-2" style="padding:10px;background:var(--bg-soft);border:1px solid var(--border);border-radius:6px">
            <span class="small" style="font-weight:700">Quick Student Logins:</span>
            <input id="stu-prov-ctr" value="CTR-001" placeholder="Center ID" style="width:110px" />
            <input id="stu-prov-cnt" type="number" min="1" max="25" value="3" style="width:70px" />
            <button class="btn btn-sm btn-primary" id="stu-prov-btn">Generate Student Logins</button>
          </div>
        ` : ''}

        <div class="table-wrap">
          <table>
            <thead>
              <tr><th>Account ID</th><th>Username / Email</th><th>Display Name</th><th>Role</th><th>Assigned Center / Setter</th><th>Password</th><th>Actions</th></tr>
            </thead>
            <tbody>
              ${userRes.items.map((u, idx) => {
                const isMe = u.UserId === myUserId;
                const assigned = u.CenterId ? (u.Role === 'trustee' && u.TrusteeIndex ? (u.CenterId + ' (Key #' + u.TrusteeIndex + ')') : u.CenterId) : (u.SetterId || '-');
                return `
                  <tr>
                    <td class="mono"><strong>${GP.esc(u.UserId)}</strong> ${isMe ? '<span class="badge badge-solid">You</span>' : ''}</td>
                    <td class="mono">${GP.esc(u.Username)}${u.Email && u.Email !== u.Username ? `<div class="small muted">${GP.esc(u.Email)}</div>` : ''}</td>
                    <td>${GP.esc(u.DisplayName)}</td>
                    <td><span class="badge badge-outline">${GP.esc(u.Role)}</span></td>
                    <td class="mono small">${GP.esc(assigned)}</td>
                    <td class="mono small muted">${GP.esc(u.passwordHashShort)}</td>
                    <td>
                      <div class="row">
                        <button class="btn btn-sm db-edit-user-btn" data-idx="${idx}">Edit</button>
                        <button class="btn btn-sm btn-danger db-del-user-btn" data-uid="${GP.esc(u.UserId)}" ${isMe ? 'disabled title="Cannot delete active account"' : ''}>Delete</button>
                      </div>
                    </td>
                  </tr>
                `;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>

      ${hasRepo ? `
        <div class="card mb-2">
          <div class="card-header">
            <h3 class="card-title">Question Paper Setters — Credentials (${examSetters.length})</h3>
            <div class="row">
              <button class="btn btn-sm btn-primary" id="set-prov-btn">Generate All Setter Logins</button>
              <button class="btn btn-sm" id="set-rot-btn">Rotate Setter Passwords</button>
            </div>
          </div>
          <div class="table-wrap" style="max-height:360px;overflow-y:auto">
            <table>
              <thead><tr><th>Setter ID</th><th>Subject</th><th>Prepared</th><th>Login Username</th><th>Issued Password</th><th>Action</th></tr></thead>
              <tbody>
                ${examSetters.map(s => `
                  <tr>
                    <td class="mono"><strong>${GP.esc(s.SetterId)}</strong></td>
                    <td class="small muted">${GP.esc(s.Specialty)}</td>
                    <td class="mono small">${s.PreparedCount != null ? s.PreparedCount : 0} / ${s.MaxQuestions || 75}</td>
                    <td class="mono">${GP.esc(s.LoginUsername || 'Not generated')}</td>
                    <td class="mono"><strong>${GP.esc(s.IssuedPassword || '-')}</strong></td>
                    <td><button class="btn btn-sm set-edit-cred-btn" data-sid="${GP.esc(s.SetterId)}" data-uname="${GP.esc(s.LoginUsername || '')}">Set Login</button></td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </div>
        </div>
      ` : ''}

      <div class="grid grid-2">
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Exams in Database (${summary.repositories.length})</h3>
          </div>
          <div class="table-wrap">
            <table>
              <thead><tr><th>Exam ID</th><th>Title</th><th>Questions</th><th>Delete</th></tr></thead>
              <tbody>
                ${summary.repositories.map(r => `
                  <tr>
                    <td class="mono"><strong>${GP.esc(r.RepoId)}</strong></td>
                    <td class="small">${GP.esc(r.Name)}</td>
                    <td class="mono">${r.questionCount}</td>
                    <td>
                      <button class="btn btn-sm btn-danger db-del-repo-btn" data-rid="${GP.esc(r.RepoId)}">Delete</button>
                    </td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </div>
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Recent Student Submissions (${summary.submissions.length})</h3>
          </div>
          ${summary.submissions.length === 0 ? '<div class="muted small">No student exam submissions recorded yet.</div>' : `
            <div class="table-wrap">
              <table>
                <thead><tr><th>Receipt</th><th>Student</th><th>Center</th><th>Score</th><th>Delete</th></tr></thead>
                <tbody>
                  ${summary.submissions.map(s => `
                    <tr>
                      <td class="mono small">${GP.esc(s.ReceiptId)}</td>
                      <td class="small">${GP.esc(s.StudentId)}</td>
                      <td class="mono small">${GP.esc(s.CenterId)}</td>
                      <td class="mono small">${s.Score}/${s.MaxScore}</td>
                      <td><button class="btn btn-sm btn-danger db-del-sub-btn" data-rcp="${GP.esc(s.ReceiptId)}">Delete</button></td>
                    </tr>
                  `).join('')}
                </tbody>
              </table>
            </div>
          `}
        </div>
      </div>
    `;

    el.querySelectorAll('.req-approve-btn').forEach(btn => {
      btn.onclick = () => {
        const r = reqRes.items[parseInt(btn.dataset.idx, 10)];
        GP.showModal('Approve & Email Credentials — ' + r.FullName, `
          <div class="code-box mb-2">
            Role: <strong>${GP.esc(r.Role)}</strong> • Email: <strong>${GP.esc(r.Email || r.PreferredUsername)}</strong> • Exam: <strong>${GP.esc(r.ExamId || '-')}</strong>
          </div>
          ${r.Role === 'setter' ? `
            <div class="mb-1">
              <label>Assign Question Setter ID</label>
              <select id="ap-sid">
                ${setters.map(s => `<option value="${GP.esc(s.SetterId)}">${GP.esc(s.SetterId)}</option>`).join('')}
              </select>
            </div>
          ` : `
            <div class="mb-1">
              <label>Assign Exam Center ID</label>
              <input id="ap-cid" value="${GP.esc(r.CenterId || 'CTR-001')}" />
            </div>
          `}
          <div class="mb-2">
            <label>Password (leave blank to auto-generate)</label>
            <input id="ap-pw" placeholder="Auto-generate or enter password" />
          </div>
          <div class="row between">
            <button class="btn btn-sm" id="ap-cancel">Cancel</button>
            <button class="btn btn-primary btn-sm" id="ap-confirm">Approve &amp; Send Mail</button>
          </div>
        `);
        document.getElementById('ap-cancel').onclick = GP.closeModal;
        document.getElementById('ap-confirm').onclick = async () => {
          try {
            const decided = await GP.apiFetch('/api/admin/requests/decide', {
              method: 'POST',
              body: {
                requestId: r.RequestId,
                decision: 'APPROVE',
                setterId: document.getElementById('ap-sid') ? document.getElementById('ap-sid').value : '',
                centerId: document.getElementById('ap-cid') ? document.getElementById('ap-cid').value : '',
                password: document.getElementById('ap-pw').value.trim()
              }
            });
            GP.closeModal();
            GP.toast('Approved! Credentials sent to ' + (decided.Email || decided.IssuedUsername) + ' (Password: ' + decided.IssuedPassword + ')', 'ok');
            renderDatabaseTab(el);
          } catch (e) { GP.toast(e.message, 'err'); }
        };
      };
    });

    el.querySelectorAll('.req-reject-btn').forEach(btn => {
      btn.onclick = async () => {
        try {
          await GP.apiFetch('/api/admin/requests/decide', {
            method: 'POST',
            body: { requestId: btn.dataset.id, decision: 'REJECT' }
          });
          GP.toast('Request rejected.', 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });

    if (document.getElementById('stu-prov-btn')) {
      document.getElementById('stu-prov-btn').onclick = async () => {
        try {
          const res = await GP.apiFetch('/api/admin/students/provision', {
            method: 'POST',
            body: {
              repoId: GP.state.repoId,
              centerId: document.getElementById('stu-prov-ctr').value.trim(),
              count: parseInt(document.getElementById('stu-prov-cnt').value || '3', 10)
            }
          });
          GP.showModal('Generated Student Logins (' + res.centerId + ')', `
            <p class="small muted" style="margin-top:0">Share these credentials with your students:</p>
            ${res.students.map(s => `<div class="code-box mb-1">Username: <strong>${GP.esc(s.username)}</strong> • Password: <strong>${GP.esc(s.password)}</strong> • Center: ${GP.esc(s.centerId)}</div>`).join('')}
          `);
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    }

    if (document.getElementById('set-prov-btn')) {
      document.getElementById('set-prov-btn').onclick = async () => {
        try {
          const res = await GP.apiFetch('/api/admin/setters/provision', {
            method: 'POST',
            body: { repoId: GP.state.repoId, resetPasswords: false }
          });
          GP.toast('Generated logins for ' + res.count + ' setters.', 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
      document.getElementById('set-rot-btn').onclick = async () => {
        try {
          const res = await GP.apiFetch('/api/admin/setters/provision', {
            method: 'POST',
            body: { repoId: GP.state.repoId, resetPasswords: true }
          });
          GP.toast('Rotated passwords for ' + res.count + ' setters.', 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
      el.querySelectorAll('.set-edit-cred-btn').forEach(btn => {
        btn.onclick = () => {
          const sid = btn.dataset.sid;
          const curU = btn.dataset.uname || ('set-' + sid.toLowerCase());
          GP.showModal('Set Setter Login — ' + sid, `
            <div class="mb-1"><label>Username</label><input id="ss-user" value="${GP.esc(curU)}" /></div>
            <div class="mb-2"><label>Password (leave blank to auto-generate)</label><input id="ss-pass" placeholder="Auto-generate or enter password" /></div>
            <div class="row between">
              <button class="btn btn-sm" id="ss-cancel">Cancel</button>
              <button class="btn btn-primary btn-sm" id="ss-save">Save Login</button>
            </div>
          `);
          document.getElementById('ss-cancel').onclick = GP.closeModal;
          document.getElementById('ss-save').onclick = async () => {
            try {
              await GP.apiFetch('/api/admin/setters/credential', {
                method: 'POST',
                body: {
                  repoId: GP.state.repoId,
                  setterId: sid,
                  username: document.getElementById('ss-user').value.trim(),
                  password: document.getElementById('ss-pass').value.trim()
                }
              });
              GP.closeModal();
              GP.toast('Saved login for ' + sid, 'ok');
              renderDatabaseTab(el);
            } catch (e) { GP.toast(e.message, 'err'); }
          };
        };
      });
    }

    document.getElementById('db-user-role').onchange = (e) => {
      dbState.userRole = e.target.value;
      renderDatabaseTab(el);
    };
    document.getElementById('db-user-filter-btn').onclick = () => {
      dbState.userSearch = document.getElementById('db-user-search').value;
      renderDatabaseTab(el);
    };

    document.getElementById('db-export-btn').onclick = async () => {
      try {
        const data = await GP.apiFetch('/api/admin/db/export');
        const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = 'ghostpapers_backup_' + new Date().toISOString().slice(0, 10) + '.json';
        a.click();
        URL.revokeObjectURL(url);
        GP.toast('Database backup downloaded.', 'ok');
      } catch (e) { GP.toast(e.message, 'err'); }
    };

    document.getElementById('db-reset-btn').onclick = async () => {
      if (!window.confirm('Reset the entire database back to clean starter data? Custom users and exams will be erased.')) return;
      try {
        await GP.apiFetch('/api/admin/db/reset', { method: 'POST', body: {} });
        GP.state.repoId = '';
        GP.toast('Database reset complete.', 'ok');
        GP.renderOrganiserPortal(document.getElementById('app-root'));
      } catch (e) { GP.toast(e.message, 'err'); }
    };

    document.getElementById('db-add-user-btn').onclick = () => {
      GP.showModal('Add New User Account', `
        <div class="grid grid-2 mb-1">
          <div>
            <label>Role</label>
            <select id="nu-role">
              <option value="student">Student</option>
              <option value="trustee">Center Key Holder (Trustee)</option>
              <option value="setter">Question Setter</option>
              <option value="organiser">Exam Organiser</option>
            </select>
          </div>
          <div><label>Display Name</label><input id="nu-name" placeholder="Full Name" /></div>
        </div>
        <div class="grid grid-2 mb-1">
          <div><label>Username</label><input id="nu-user" placeholder="min 3 chars" /></div>
          <div><label>Password</label><input id="nu-pass" type="password" placeholder="min 4 chars" /></div>
        </div>
        <div class="grid grid-3 mb-2">
          <div><label>Center ID (Student / Key Holder)</label><input id="nu-center" value="CTR-001" placeholder="CTR-001..CTR-500" /></div>
          <div>
            <label>Key Holder Slot (1–5)</label>
            <select id="nu-tidx">
              ${[1,2,3,4,5].map(i => `<option value="${i}">Key Holder #${i}</option>`).join('')}
            </select>
          </div>
          <div>
            <label>Setter ID (for Setter)</label>
            <select id="nu-setter">
              ${setters.length ? setters.map(s => `<option value="${GP.esc(s.SetterId)}">${GP.esc(s.SetterId)}</option>`).join('') : '<option value="SET-01">SET-01</option>'}
            </select>
          </div>
        </div>
        <div class="row between">
          <button class="btn btn-sm" id="nu-cancel">Cancel</button>
          <button class="btn btn-primary btn-sm" id="nu-save">Create User</button>
        </div>
      `);
      document.getElementById('nu-cancel').onclick = GP.closeModal;
      document.getElementById('nu-save').onclick = async () => {
        try {
          await GP.apiFetch('/api/admin/users/create', {
            method: 'POST',
            body: {
              role: document.getElementById('nu-role').value,
              displayName: document.getElementById('nu-name').value,
              username: document.getElementById('nu-user').value,
              password: document.getElementById('nu-pass').value,
              centerId: document.getElementById('nu-center').value,
              trusteeIndex: parseInt(document.getElementById('nu-tidx').value, 10),
              setterId: document.getElementById('nu-setter').value
            }
          });
          GP.closeModal();
          GP.toast('User account created.', 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    };

    el.querySelectorAll('.db-edit-user-btn').forEach(btn => {
      btn.onclick = () => {
        const u = userRes.items[parseInt(btn.dataset.idx, 10)];
        GP.showModal('Edit User: ' + u.Username, `
          <div class="code-box mb-2">Account ID: <strong>${GP.esc(u.UserId)}</strong> • Username: <strong>${GP.esc(u.Username)}</strong></div>
          <div class="grid grid-2 mb-1">
            <div>
              <label>Role</label>
              <select id="eu-role">
                <option value="student" ${u.Role === 'student' ? 'selected' : ''}>Student</option>
                <option value="trustee" ${u.Role === 'trustee' ? 'selected' : ''}>Center Key Holder</option>
                <option value="setter" ${u.Role === 'setter' ? 'selected' : ''}>Question Setter</option>
                <option value="organiser" ${u.Role === 'organiser' ? 'selected' : ''}>Exam Organiser</option>
              </select>
            </div>
            <div><label>Display Name</label><input id="eu-name" value="${GP.esc(u.DisplayName)}" /></div>
          </div>
          <div class="grid grid-3 mb-1">
            <div><label>Center ID (Student / Key Holder)</label><input id="eu-center" value="${GP.esc(u.CenterId || '')}" placeholder="e.g. CTR-001" /></div>
            <div>
              <label>Key Holder Slot (1–5)</label>
              <select id="eu-tidx">
                ${[1,2,3,4,5].map(i => `<option value="${i}" ${u.TrusteeIndex === i ? 'selected' : ''}>Key Holder #${i}</option>`).join('')}
              </select>
            </div>
            <div><label>Setter ID (Setter)</label><input id="eu-setter" value="${GP.esc(u.SetterId || '')}" placeholder="e.g. SET-01" /></div>
          </div>
          <div class="mb-2">
            <label>Reset Password (leave blank to keep current)</label>
            <input id="eu-pass" type="password" placeholder="Optional new password" />
          </div>
          <div class="row between">
            <button class="btn btn-sm" id="eu-cancel">Cancel</button>
            <button class="btn btn-primary btn-sm" id="eu-save">Save Changes</button>
          </div>
        `);
        document.getElementById('eu-cancel').onclick = GP.closeModal;
        document.getElementById('eu-save').onclick = async () => {
          try {
            await GP.apiFetch('/api/admin/users/update', {
              method: 'POST',
              body: {
                userId: u.UserId,
                role: document.getElementById('eu-role').value,
                displayName: document.getElementById('eu-name').value,
                centerId: document.getElementById('eu-center').value,
                trusteeIndex: parseInt(document.getElementById('eu-tidx').value, 10),
                setterId: document.getElementById('eu-setter').value,
                newPassword: document.getElementById('eu-pass').value
              }
            });
            GP.closeModal();
            GP.toast('Updated user ' + u.Username, 'ok');
            renderDatabaseTab(el);
          } catch (e) { GP.toast(e.message, 'err'); }
        };
      };
    });

    el.querySelectorAll('.db-del-user-btn').forEach(btn => {
      btn.onclick = async () => {
        const uid = btn.dataset.uid;
        if (!window.confirm('Delete user account ' + uid + '?')) return;
        try {
          await GP.apiFetch('/api/admin/users/delete', { method: 'POST', body: { userId: uid } });
          GP.toast('Deleted user ' + uid, 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });

    el.querySelectorAll('.db-del-repo-btn').forEach(btn => {
      btn.onclick = async () => {
        const rid = btn.dataset.rid;
        if (!window.confirm('Permanently delete exam "' + rid + '" and all its questions & generated papers?')) return;
        try {
          const res = await GP.apiFetch('/api/repos/delete', { method: 'POST', body: { repoId: rid } });
          if (GP.state.repoId === rid) GP.state.repoId = res.nextRepoId || '';
          GP.toast('Deleted exam ' + rid, 'ok');
          GP.renderOrganiserPortal(document.getElementById('app-root'));
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });

    el.querySelectorAll('.db-del-sub-btn').forEach(btn => {
      btn.onclick = async () => {
        const rcp = btn.dataset.rcp;
        if (!window.confirm('Delete submission receipt ' + rcp + '?')) return;
        try {
          await GP.apiFetch('/api/admin/submissions/delete', { method: 'POST', body: { receiptId: rcp } });
          GP.toast('Deleted receipt ' + rcp, 'ok');
          renderDatabaseTab(el);
        } catch (e) { GP.toast(e.message, 'err'); }
      };
    });
  }

  window.GP.renderDatabaseTab = renderDatabaseTab;
})(window);
