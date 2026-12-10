(function (window) {
  const GP = window.GP;

  const setState = {
    branch: 'draft-bank',
    topic: '',
    difficulty: '',
    search: '',
    page: 1,
    tab: 'questions'
  };

  async function renderSetterPortal(root) {
    const sess = GP.state.session;
    const ov = await GP.apiFetch('/api/overview?repoId=' + encodeURIComponent(GP.state.repoId || ''));
    GP.state.overview = ov;
    if (!ov.hasRepositories) {
      root.innerHTML = `<div class="card" style="max-width:640px;margin:28px auto"><h2 style="margin-top:0">Question Setter Workspace</h2><div class="alert alert-info">No exams have been created yet. Please wait for an Exam Organiser to create an exam.</div></div>`;
      return;
    }
    GP.state.repoId = ov.repository.RepoId;
    const [setters, qData] = await Promise.all([
      GP.apiFetch('/api/setters?repoId=' + encodeURIComponent(GP.state.repoId)),
      GP.apiFetch('/api/questions?' + new URLSearchParams({
        repoId: GP.state.repoId,
        branch: setState.branch,
        setterId: sess.SetterId,
        topic: setState.topic,
        difficulty: setState.difficulty,
        search: setState.search,
        page: String(setState.page),
        pageSize: '20'
      }).toString())
    ]);
    const me = setters.find(s => s.SetterId === sess.SetterId) || { SetterId: sess.SetterId, Name: sess.DisplayName, Institution: '-', Specialty: '-' };
    const topics = (GP.state.demoOptions && GP.state.demoOptions.topics) || [];
    const diffs = (GP.state.demoOptions && GP.state.demoOptions.difficulties) || ['Easy', 'Medium', 'Hard'];
    const quotaPct = Math.min(100, Math.round((qData.setterUsed / qData.setterMax) * 100));

    root.innerHTML = `
      <div class="row between mb-2">
        <div>
          <h2 style="margin:0;font-size:20px">Question Setter Workspace</h2>
          <div class="muted small"><span class="mono"><strong>${GP.esc(me.SetterId)}</strong></span>${sess.DisplayName && !sess.DisplayName.startsWith('Setter ') && sess.DisplayName !== me.SetterId ? ' • ' + GP.esc(sess.DisplayName) : ''} • ${GP.esc(me.Institution)}</div>
        </div>
        <div class="row">
          <span class="badge ${qData.setterUsed >= qData.setterMax ? 'badge-amber' : 'badge-solid'}">${qData.setterUsed} / ${qData.setterMax} Questions Used</span>
          <span class="badge badge-outline">1 Mark per Question</span>
        </div>
      </div>

      <div class="card mb-2">
        <div class="row between">
          <div style="flex:1;min-width:240px">
            <div class="small muted mb-1">Your Question Limit on <strong>${GP.esc(setState.branch)}</strong> (${qData.setterUsed} of ${qData.setterMax} max)</div>
            <div class="bar-track" style="height:10px"><div class="bar-fill" style="width:${quotaPct}%"></div></div>
          </div>
          <div>
            <label style="margin:0 0 3px">Working Stage</label>
            <select id="set-branch" style="width:180px">
              ${(ov.repository.Branches || []).map(b => `<option value="${GP.esc(b)}" ${setState.branch === b ? 'selected' : ''}>${GP.esc(b)}</option>`).join('')}
            </select>
          </div>
        </div>
      </div>

      <div class="tabs">
        <button class="tab-btn ${setState.tab === 'questions' ? 'active' : ''}" data-tab="questions">My Questions (${qData.total})</button>
        <button class="tab-btn ${setState.tab === 'create' ? 'active' : ''}" data-tab="create">Add New Question</button>
        <button class="tab-btn ${setState.tab === 'prs' ? 'active' : ''}" data-tab="prs">Send for Review &amp; History</button>
      </div>

      <div id="setter-tab-body"></div>
    `;

    document.getElementById('set-branch').onchange = (e) => {
      setState.branch = e.target.value;
      setState.page = 1;
      renderSetterPortal(root);
    };
    root.querySelectorAll('.tab-btn').forEach(btn => {
      btn.onclick = () => { setState.tab = btn.dataset.tab; renderSetterPortal(root); };
    });

    const body = document.getElementById('setter-tab-body');
    if (setState.tab === 'questions') renderSetterQuestions(body, qData, topics, diffs, root);
    else if (setState.tab === 'create') renderSetterCreate(body, qData, topics, diffs, root);
    else await renderSetterPrs(body, ov, root);
  }

  function renderSetterQuestions(el, qData, topics, diffs, root) {
    const totalPages = Math.max(1, Math.ceil(qData.total / qData.pageSize));
    el.innerHTML = `
      <div class="card">
        <div class="card-header">
          <h3 class="card-title">My Questions (${GP.esc(setState.branch)})</h3>
          <div class="row">
            <select id="sq-topic" style="width:190px">
              <option value="">All 10 Subjects</option>
              ${topics.map(t => `<option value="${GP.esc(t)}" ${setState.topic === t ? 'selected' : ''}>${GP.esc(t)}</option>`).join('')}
            </select>
            <select id="sq-diff" style="width:120px">
              <option value="">All Levels</option>
              ${diffs.map(d => `<option value="${GP.esc(d)}" ${setState.difficulty === d ? 'selected' : ''}>${GP.esc(d)}</option>`).join('')}
            </select>
            <input id="sq-search" value="${GP.esc(setState.search)}" placeholder="Search text or ID..." style="width:180px" />
            <button class="btn btn-sm btn-primary" id="sq-filter-btn">Search</button>
          </div>
        </div>
        <div class="table-wrap">
          <table>
            <thead><tr><th>ID</th><th>Subject</th><th>Difficulty</th><th>Marks</th><th>Question</th><th>Action</th></tr></thead>
            <tbody>
              ${qData.items.map((q, idx) => `
                <tr>
                  <td class="mono"><strong>${GP.esc(q.QuestionId)}</strong><div class="dim small">v${q.Version}</div></td>
                  <td class="small">${GP.esc(q.Topic)}</td>
                  <td><span class="badge ${q.Difficulty === 'Hard' ? 'badge-solid' : q.Difficulty === 'Medium' ? 'badge-outline' : 'badge-slate'}">${GP.esc(q.Difficulty)}</span></td>
                  <td class="mono">1</td>
                  <td class="small">${GP.esc(q.Stem)}</td>
                  <td><button class="btn btn-sm edit-q-btn" data-idx="${idx}">Edit</button></td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>
        <div class="row between mt-2">
          <div class="small muted">Page ${qData.page} of ${totalPages} (${qData.total} questions)</div>
          <div class="row">
            <button class="btn btn-sm" id="sq-prev" ${qData.page <= 1 ? 'disabled' : ''}>Previous</button>
            <button class="btn btn-sm" id="sq-next" ${qData.page >= totalPages ? 'disabled' : ''}>Next</button>
          </div>
        </div>
      </div>
    `;

    document.getElementById('sq-topic').onchange = (e) => { setState.topic = e.target.value; setState.page = 1; renderSetterPortal(root); };
    document.getElementById('sq-diff').onchange = (e) => { setState.difficulty = e.target.value; setState.page = 1; renderSetterPortal(root); };
    document.getElementById('sq-filter-btn').onclick = () => { setState.search = document.getElementById('sq-search').value; setState.page = 1; renderSetterPortal(root); };
    document.getElementById('sq-prev').onclick = () => { setState.page = Math.max(1, setState.page - 1); renderSetterPortal(root); };
    document.getElementById('sq-next').onclick = () => { setState.page = Math.min(totalPages, setState.page + 1); renderSetterPortal(root); };

    el.querySelectorAll('.edit-q-btn').forEach(btn => {
      btn.onclick = () => {
        const q = qData.items[parseInt(btn.dataset.idx, 10)];
        GP.showModal('Edit Question ' + q.QuestionId, `
          <div class="grid grid-2 mb-1">
            <div><label>Subject</label><select id="eq-topic">${topics.map(t => `<option value="${GP.esc(t)}" ${q.Topic === t ? 'selected' : ''}>${GP.esc(t)}</option>`).join('')}</select></div>
            <div><label>Difficulty</label><select id="eq-diff">${diffs.map(d => `<option value="${GP.esc(d)}" ${q.Difficulty === d ? 'selected' : ''}>${GP.esc(d)}</option>`).join('')}</select></div>
          </div>
          <div class="mb-1"><label>Question Text</label><textarea id="eq-stem" rows="3">${GP.esc(q.Stem)}</textarea></div>
          <div class="grid grid-2 mb-1">
            ${[0,1,2,3].map(i => `<div><label>Choice ${String.fromCharCode(65+i)}</label><input id="eq-opt-${i}" value="${GP.esc((q.Options || [])[i] || '')}" /></div>`).join('')}
          </div>
          <div class="grid grid-2 mb-2">
            <div><label>Right Answer</label><select id="eq-correct">${[0,1,2,3].map(i => `<option value="${i}" ${q.CorrectOptionIndex === i ? 'selected' : ''}>Choice ${String.fromCharCode(65+i)}</option>`).join('')}</select></div>
            <div><label>Reason for Change</label><input id="eq-msg" value="Updated ${GP.esc(q.QuestionId)}" /></div>
          </div>
          <div class="row between">
            <button class="btn btn-danger btn-sm" id="eq-retire-btn">Remove Question</button>
            <button class="btn btn-primary" id="eq-save-btn">Save Changes</button>
          </div>
        `);

        document.getElementById('eq-save-btn').onclick = async () => {
          try {
            await GP.apiFetch('/api/questions/edit', {
              method: 'POST',
              body: {
                repoId: GP.state.repoId,
                branch: setState.branch,
                questionId: q.QuestionId,
                topic: document.getElementById('eq-topic').value,
                difficulty: document.getElementById('eq-diff').value,
                stem: document.getElementById('eq-stem').value,
                options: [0,1,2,3].map(i => document.getElementById('eq-opt-' + i).value),
                correctOptionIndex: parseInt(document.getElementById('eq-correct').value, 10),
                retire: false,
                commitMessage: document.getElementById('eq-msg').value
              }
            });
            GP.closeModal();
            GP.toast('Saved update to ' + q.QuestionId, 'ok');
            renderSetterPortal(root);
          } catch (e) { GP.toast(e.message, 'err'); }
        };

        document.getElementById('eq-retire-btn').onclick = async () => {
          try {
            await GP.apiFetch('/api/questions/edit', {
              method: 'POST',
              body: {
                repoId: GP.state.repoId,
                branch: setState.branch,
                questionId: q.QuestionId,
                retire: true,
                commitMessage: 'Removed ' + q.QuestionId
              }
            });
            GP.closeModal();
            GP.toast('Removed ' + q.QuestionId + '. You can now add a replacement.', 'ok');
            renderSetterPortal(root);
          } catch (e) { GP.toast(e.message, 'err'); }
        };
      };
    });
  }

  function renderSetterCreate(el, qData, topics, diffs, root) {
    const atCap = qData.setterUsed >= qData.setterMax;
    const remaining = Math.max(0, qData.setterMax - qData.setterUsed);
    el.innerHTML = `
      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">Add a New 1-Mark Question</h3>
          <span class="badge ${atCap ? 'badge-amber' : 'badge-solid'}">${qData.setterUsed} / ${qData.setterMax} Used (${remaining} slots left)</span>
        </div>
        ${atCap ? `
          <div class="alert alert-amber mb-2">
            You have reached the <strong>${qData.setterMax}-question limit</strong> on <span class="mono">${GP.esc(GP.state.repoId)}</span>.
            To add a new question, remove one in <strong>My Questions</strong> or switch to another exam in the top dropdown.
          </div>` : ''}
        <div class="grid grid-3 mb-1">
          <div><label>Subject (1 of 10)</label><select id="nq-topic">${topics.map(t => `<option value="${GP.esc(t)}">${GP.esc(t)}</option>`).join('')}</select></div>
          <div><label>Difficulty</label><select id="nq-diff">${diffs.map(d => `<option value="${GP.esc(d)}">${GP.esc(d)}</option>`).join('')}</select></div>
          <div><label>Marks</label><input value="1 Mark" disabled /></div>
        </div>
        <div class="mb-1"><label>Question Text</label><textarea id="nq-stem" rows="3" placeholder="Type your question here..."></textarea></div>
        <div class="grid grid-2 mb-1">
          <div><label>Choice A</label><input id="nq-o0" placeholder="First option" /></div>
          <div><label>Choice B</label><input id="nq-o1" placeholder="Second option" /></div>
          <div><label>Choice C</label><input id="nq-o2" placeholder="Third option" /></div>
          <div><label>Choice D</label><input id="nq-o3" placeholder="Fourth option" /></div>
        </div>
        <div class="grid grid-2 mb-2">
          <div><label>Right Answer</label><select id="nq-correct"><option value="0">Choice A</option><option value="1">Choice B</option><option value="2">Choice C</option><option value="3">Choice D</option></select></div>
          <div><label>Note (Optional)</label><input id="nq-msg" placeholder="e.g. Added new networking question" /></div>
        </div>
        <button class="btn btn-primary" id="nq-submit-btn" ${atCap ? 'disabled' : ''}>Save New Question</button>
      </div>

      <div class="card">
        <div class="card-header">
          <div>
            <h3 class="card-title">Bulk Prepare / Import Questions (Up to ${qData.setterMax} per Setter)</h3>
            <div class="small muted">40 setters &times; ${qData.setterMax} questions = ${40 * qData.setterMax} total pool. Paste lines or upload a file to submit up to ${remaining} remaining questions in one batch.</div>
          </div>
          <div class="row">
            <input type="file" id="bulk-q-file" accept=".txt,.csv,.json" style="width:210px;padding:4px" />
            <button type="button" class="btn btn-sm" id="bulk-fill-btn" ${atCap ? 'disabled' : ''}>Fill ${remaining} Sample Slots</button>
          </div>
        </div>
        <div class="grid grid-2 mb-1">
          <div><label>Default Subject (for plain lines)</label><select id="bq-topic">${topics.map(t => `<option value="${GP.esc(t)}">${GP.esc(t)}</option>`).join('')}</select></div>
          <div><label>Default Difficulty</label><select id="bq-diff">${diffs.map(d => `<option value="${GP.esc(d)}">${GP.esc(d)}</option>`).join('')}</select></div>
        </div>
        <div class="mb-2">
          <label>Questions Input (1 per line: <span class="mono">Question | Option A | Option B | Option C | Option D | A-D</span>, plain question lines, or JSON array)</label>
          <textarea id="bq-input" rows="7" class="mono" placeholder="What guarantees AES-GCM message authenticity? | Authentication tag | Padding bytes | ECB mode | Plaintext IV | A"></textarea>
        </div>
        <div class="row between">
          <span class="small muted" id="bq-count-note">0 lines ready (${remaining} slots available)</span>
          <button type="button" class="btn btn-primary" id="bq-submit-btn" ${atCap ? 'disabled' : ''}>Import Batch to Bank</button>
        </div>
      </div>
    `;

    const parseBulkInput = (rawText, defTopic, defDiff) => {
      const trimmed = (rawText || '').trim();
      if (!trimmed) return [];
      if (trimmed.startsWith('[')) {
        const arr = JSON.parse(trimmed);
        return arr.map((x, idx) => ({
          topic: x.topic || topics[idx % topics.length] || defTopic,
          difficulty: x.difficulty || diffs[idx % diffs.length] || defDiff,
          stem: String(x.stem || x.prompt || x.question || '').trim(),
          options: Array.isArray(x.options) && x.options.length === 4 ? x.options : ['Option A', 'Option B', 'Option C', 'Option D'],
          correctOptionIndex: typeof x.correctOptionIndex === 'number' ? x.correctOptionIndex : 0
        }));
      }
      const lines = trimmed.split(/\r?\n/).map(l => l.trim()).filter(Boolean);
      return lines.map((line, idx) => {
        const parts = line.split('|').map(p => p.trim());
        const stem = (parts[0] || '').replace(/^\d+[\).\s-]+/, '').trim();
        const opts = parts.length >= 5
          ? [parts[1], parts[2], parts[3], parts[4]]
          : ['Verified primary guarantee', 'Unchecked bypass state', 'Static hardcoded fallback', 'Disabled audit verification'];
        const ansRaw = (parts[5] || 'A').toUpperCase();
        const ansIdx = ansRaw === 'B' || ansRaw === '1' ? 1 : ansRaw === 'C' || ansRaw === '2' ? 2 : ansRaw === 'D' || ansRaw === '3' ? 3 : 0;
        const topic = parts[6] && topics.includes(parts[6]) ? parts[6] : (topics.length ? topics[idx % topics.length] : defTopic);
        const diff = parts[7] && diffs.includes(parts[7]) ? parts[7] : defDiff;
        return { topic, difficulty: diff, stem, options: opts, correctOptionIndex: ansIdx };
      });
    };

    const bqInput = document.getElementById('bq-input');
    const bqNote = document.getElementById('bq-count-note');
    const updateBulkCount = () => {
      try {
        const list = parseBulkInput(bqInput.value, document.getElementById('bq-topic').value, document.getElementById('bq-diff').value);
        bqNote.textContent = list.length + ' question(s) detected (' + remaining + ' slots available)';
      } catch (_) {
        bqNote.textContent = 'Invalid JSON array format';
      }
    };
    bqInput.oninput = updateBulkCount;

    document.getElementById('bulk-q-file').onchange = async (e) => {
      const f = e.target.files[0];
      if (!f) return;
      bqInput.value = await f.text();
      updateBulkCount();
    };

    document.getElementById('bulk-fill-btn').onclick = () => {
      if (remaining <= 0) return;
      const sampleLines = [];
      for (let i = 0; i < remaining; i++) {
        const t = topics[i % topics.length] || 'Computer Science';
        const d = diffs[i % diffs.length] || 'Medium';
        sampleLines.push(
          'Prepared question #' + (qData.setterUsed + i + 1) + ' on ' + t + ': Which control preserves integrity under failure? | Cryptographic verification & quorum check | Plaintext unauthenticated broadcast | Single-node mutable log | Bypassing signature validation | A | ' + t + ' | ' + d
        );
      }
      bqInput.value = sampleLines.join('\n');
      updateBulkCount();
      GP.toast('Prefilled ' + remaining + ' sample questions. Click "Import Batch to Bank" to save.', 'ok');
    };

    document.getElementById('bq-submit-btn').onclick = async () => {
      try {
        const defTopic = document.getElementById('bq-topic').value;
        const defDiff = document.getElementById('bq-diff').value;
        const questions = parseBulkInput(bqInput.value, defTopic, defDiff);
        if (!questions.length) return GP.toast('Enter or fill at least 1 question first.', 'err');
        const res = await GP.apiFetch('/api/questions/bulk', {
          method: 'POST',
          body: {
            repoId: GP.state.repoId,
            branch: setState.branch,
            questions,
            commitMessage: 'Prepared batch of ' + questions.length + ' questions'
          }
        });
        GP.toast('Imported ' + res.addedCount + ' questions (' + res.setterUsed + '/' + res.setterMax + ' used)!', 'ok');
        setState.tab = 'questions';
        renderSetterPortal(root);
      } catch (e) { GP.toast(e.message, 'err'); }
    };

    document.getElementById('nq-submit-btn').onclick = async () => {
      try {
        const created = await GP.apiFetch('/api/questions', {
          method: 'POST',
          body: {
            repoId: GP.state.repoId,
            branch: setState.branch,
            topic: document.getElementById('nq-topic').value,
            difficulty: document.getElementById('nq-diff').value,
            stem: document.getElementById('nq-stem').value,
            options: [0,1,2,3].map(i => document.getElementById('nq-o' + i).value),
            correctOptionIndex: parseInt(document.getElementById('nq-correct').value, 10),
            commitMessage: document.getElementById('nq-msg').value
          }
        });
        GP.toast('Saved question ' + created.QuestionId, 'ok');
        setState.tab = 'questions';
        renderSetterPortal(root);
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  async function renderSetterPrs(el, ov, root) {
    const [prs, commits] = await Promise.all([
      GP.apiFetch('/api/prs?repoId=' + encodeURIComponent(GP.state.repoId)),
      GP.apiFetch('/api/commits?repoId=' + encodeURIComponent(GP.state.repoId) + '&limit=20')
    ]);

    el.innerHTML = `
      <div class="card mb-2">
        <div class="card-header"><h3 class="card-title">Send Questions for Approval</h3></div>
        <div class="grid grid-3 mb-1">
          <div><label>From Version</label><select id="pr-src">${(ov.repository.Branches || []).map(b => `<option value="${GP.esc(b)}" ${b === 'draft-bank' ? 'selected' : ''}>${GP.esc(b)}</option>`).join('')}</select></div>
          <div><label>Into Version</label><select id="pr-tgt">${(ov.repository.Branches || []).map(b => `<option value="${GP.esc(b)}" ${b === 'verified-pool' ? 'selected' : ''}>${GP.esc(b)}</option>`).join('')}</select></div>
          <div><label>Short Title</label><input id="pr-title" placeholder="Describe your updates" /></div>
        </div>
        <button class="btn btn-primary btn-sm mt-1" id="create-pr-btn">Submit for Review</button>
      </div>

      <div class="card mb-2">
        <div class="card-header"><h3 class="card-title">Approval Requests</h3></div>
        ${prs.length === 0 ? '<div class="muted small">No review requests yet.</div>' : prs.map(pr => `
          <div class="code-box mb-1">
            <strong>${GP.esc(pr.PrId)}</strong> [${GP.esc(pr.Status)}] ${GP.esc(pr.Title)} — <span class="muted">${GP.esc(pr.SourceBranch)} → ${GP.esc(pr.TargetBranch)}</span>
          </div>
        `).join('')}
      </div>

      <div class="card">
        <div class="card-header"><h3 class="card-title">Recent Saved Changes</h3></div>
        ${commits.slice(0, 10).map(c => `
          <div class="code-box mb-1" style="font-size:11px">
            #${c.Seq} <span class="badge badge-slate">${GP.esc(c.Branch)}</span> ${GP.esc(c.Message)} (${GP.esc(c.AuthorId)})
          </div>
        `).join('')}
      </div>
    `;

    document.getElementById('create-pr-btn').onclick = async () => {
      try {
        const pr = await GP.apiFetch('/api/prs', {
          method: 'POST',
          body: {
            repoId: GP.state.repoId,
            sourceBranch: document.getElementById('pr-src').value,
            targetBranch: document.getElementById('pr-tgt').value,
            title: document.getElementById('pr-title').value
          }
        });
        GP.toast('Submitted ' + pr.PrId + ' for review.', 'ok');
        renderSetterPortal(root);
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  window.GP.renderSetterPortal = renderSetterPortal;
})(window);
