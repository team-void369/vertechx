(function (window) {
  const GP = window.GP;

  const stuState = {
    currentIdx: 0,
    answers: {},
    flagged: {},
    topicFilter: 'ALL',
    receipt: null
  };

  async function renderStudentPortal(root) {
    const sess = GP.state.session;
    const ov = await GP.apiFetch('/api/overview?repoId=' + encodeURIComponent(GP.state.repoId || ''));
    GP.state.overview = ov;
    if (!ov.hasRepositories) {
      root.innerHTML = `<div class="card" style="max-width:640px;margin:28px auto"><h2 style="margin-top:0">Student Exam Portal</h2><div class="alert alert-info">No exams have been created yet. Please check back when your exam is scheduled.</div></div>`;
      return;
    }
    GP.state.repoId = ov.repository.RepoId;
    const data = await GP.apiFetch('/api/student/paper?repoId=' + encodeURIComponent(GP.state.repoId) + '&centerId=' + encodeURIComponent(sess.CenterId));

    if (!data.authorized) {
      root.innerHTML = `
        <div class="card" style="max-width:680px;margin:28px auto">
          <div class="row between mb-2">
            <h2 style="margin:0;font-size:20px">Exam Room Locked</h2>
            ${GP.lockBadge(data.lockStatus)}
          </div>
          <div class="alert alert-amber mb-2">
            <strong>Cannot open exam yet:</strong> ${GP.esc(data.reason)}
          </div>
          <div class="code-box mb-2">
            Student: ${GP.esc(sess.DisplayName)} (${GP.esc(sess.UserId)})<br/>
            Center: ${GP.esc(data.centerId)} — ${GP.esc(data.centerName)} (${GP.esc(data.connectivityMode)})<br/>
            Unlock Codes Entered: ${data.sharesSubmitted} of ${data.thresholdRequired}<br/>
            Exam Window Open: ${data.withinReleaseWindow ? 'Yes' : 'No'}
          </div>
          <div class="row between">
            <div class="small muted">Ask your Center Key Holders for <strong>${GP.esc(data.centerId)}</strong> to enter 3 of 5 unlock codes first.</div>
            <button class="btn btn-primary btn-sm" id="stu-refresh-btn">Check Again</button>
          </div>
        </div>
      `;
      document.getElementById('stu-refresh-btn').onclick = () => renderStudentPortal(root);
      return;
    }

    if (stuState.receipt) {
      renderReceiptView(root, data, stuState.receipt);
      return;
    }

    const qs = data.questions || [];
    const topics = Array.from(new Set(qs.map(q => q.Topic)));
    const visibleIndices = qs
      .map((q, i) => ({ q, i }))
      .filter(x => stuState.topicFilter === 'ALL' || x.q.Topic === stuState.topicFilter)
      .map(x => x.i);

    if (!visibleIndices.includes(stuState.currentIdx) && visibleIndices.length > 0) {
      stuState.currentIdx = visibleIndices[0];
    }
    const q = qs[stuState.currentIdx];
    const answeredCount = Object.keys(stuState.answers).length;

    root.innerHTML = `
      <div class="row between mb-2">
        <div>
          <h2 style="margin:0;font-size:20px">${GP.esc(data.repoName)}</h2>
          <div class="muted small">
            Center <span class="mono">${GP.esc(data.centerId)}</span> •
            ${data.totalQuestions} Questions (${data.totalMarks} Marks)
          </div>
        </div>
        <div class="row">
          <span class="badge badge-solid">Exam Open</span>
          <span class="badge badge-outline mono">${answeredCount} / ${qs.length} Answered</span>
          <button class="btn btn-primary btn-sm" id="stu-submit-btn">Finish &amp; Submit</button>
        </div>
      </div>

      ${data.previousReceipts && data.previousReceipts.length ? `
        <div class="alert alert-info mb-2 row between">
          <span>Previous submission found (Receipt <strong class="mono">${GP.esc(data.previousReceipts[0].ReceiptId)}</strong>, Score ${data.previousReceipts[0].Score}/${data.previousReceipts[0].MaxScore}).</span>
          <button class="btn btn-sm" id="view-prev-rcp-btn">View Receipt</button>
        </div>
      ` : ''}

      <div class="grid" style="grid-template-columns:2fr 1fr;align-items:start">
        <div class="card">
          <div class="row between mb-2">
            <div class="row">
              <span class="badge badge-solid mono">Question ${q.index} of ${qs.length}</span>
              <span class="badge badge-slate">${GP.esc(q.Topic)}</span>
              <span class="badge badge-outline">${GP.esc(q.Difficulty)} • 1 Mark</span>
            </div>
            <button class="btn btn-sm" id="flag-q-btn">
              ${stuState.flagged[q.QuestionId] ? 'Marked for Review' : 'Mark for Review'}
            </button>
          </div>

          <div style="font-size:15px;font-weight:500;margin-bottom:16px">${GP.esc(q.Stem)}</div>

          <div>
            ${(q.Options || []).map((opt, idx) => {
              const sel = stuState.answers[q.QuestionId] === idx;
              return `
                <div class="option-item ${sel ? 'selected' : ''}" data-opt="${idx}">
                  <span class="mono badge ${sel ? 'badge-solid' : 'badge-slate'}">${String.fromCharCode(65 + idx)}</span>
                  <div>${GP.esc(opt)}</div>
                </div>
              `;
            }).join('')}
          </div>

          <div class="row between mt-2">
            <button class="btn btn-sm" id="stu-prev-btn" ${stuState.currentIdx <= 0 ? 'disabled' : ''}>← Previous</button>
            <button class="btn btn-sm" id="stu-clear-btn">Clear Answer</button>
            <button class="btn btn-primary btn-sm" id="stu-next-btn" ${stuState.currentIdx >= qs.length - 1 ? 'disabled' : ''}>Next →</button>
          </div>
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">All 90 Questions</h3>
            <span class="small muted">9 / Subject</span>
          </div>
          <div class="mb-2">
            <label>Filter by Subject</label>
            <select id="stu-topic-filter">
              <option value="ALL">All 10 Subjects (${qs.length})</option>
              ${topics.map(t => `<option value="${GP.esc(t)}" ${stuState.topicFilter === t ? 'selected' : ''}>${GP.esc(t)}</option>`).join('')}
            </select>
          </div>
          <div class="q-palette">
            ${visibleIndices.map(i => {
              const item = qs[i];
              const cls = [
                'q-pill',
                stuState.answers[item.QuestionId] !== undefined ? 'answered' : '',
                stuState.flagged[item.QuestionId] ? 'flagged' : '',
                i === stuState.currentIdx ? 'current' : ''
              ].filter(Boolean).join(' ');
              return `<button class="${cls}" data-qidx="${i}">${i + 1}</button>`;
            }).join('')}
          </div>
        </div>
      </div>
    `;

    root.querySelectorAll('.option-item').forEach(el => {
      el.onclick = () => {
        stuState.answers[q.QuestionId] = parseInt(el.dataset.opt, 10);
        renderStudentPortal(root);
      };
    });

    root.querySelectorAll('.q-pill').forEach(btn => {
      btn.onclick = () => {
        stuState.currentIdx = parseInt(btn.dataset.qidx, 10);
        renderStudentPortal(root);
      };
    });

    document.getElementById('stu-topic-filter').onchange = (e) => {
      stuState.topicFilter = e.target.value;
      renderStudentPortal(root);
    };
    document.getElementById('flag-q-btn').onclick = () => {
      stuState.flagged[q.QuestionId] = !stuState.flagged[q.QuestionId];
      renderStudentPortal(root);
    };
    document.getElementById('stu-prev-btn').onclick = () => {
      if (stuState.currentIdx > 0) { stuState.currentIdx--; renderStudentPortal(root); }
    };
    document.getElementById('stu-next-btn').onclick = () => {
      if (stuState.currentIdx < qs.length - 1) { stuState.currentIdx++; renderStudentPortal(root); }
    };
    document.getElementById('stu-clear-btn').onclick = () => {
      delete stuState.answers[q.QuestionId];
      renderStudentPortal(root);
    };

    if (document.getElementById('view-prev-rcp-btn')) {
      document.getElementById('view-prev-rcp-btn').onclick = () => {
        stuState.receipt = data.previousReceipts[0];
        renderStudentPortal(root);
      };
    }

    document.getElementById('stu-submit-btn').onclick = async () => {
      try {
        const rcp = await GP.apiFetch('/api/student/submit', {
          method: 'POST',
          body: { repoId: data.repoId, centerId: data.centerId, answers: stuState.answers }
        });
        stuState.receipt = rcp;
        GP.toast('Exam submitted! Receipt ' + rcp.ReceiptId + ' saved.', 'ok');
        renderStudentPortal(root);
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  function renderReceiptView(root, data, rcp) {
    root.innerHTML = `
      <div class="card" style="max-width:700px;margin:20px auto">
        <div class="row between mb-2">
          <h2 style="margin:0;font-size:20px">Exam Submission Receipt</h2>
          <span class="badge badge-solid">Verified Receipt</span>
        </div>
        <div class="grid grid-3 mb-2">
          <div class="kpi-card"><div class="kpi-label">Receipt ID</div><div class="kpi-value" style="font-size:18px">${GP.esc(rcp.ReceiptId)}</div></div>
          <div class="kpi-card"><div class="kpi-label">Score</div><div class="kpi-value" style="font-size:18px">${rcp.Score} / ${rcp.MaxScore}</div></div>
          <div class="kpi-card"><div class="kpi-label">Answered</div><div class="kpi-value" style="font-size:18px">${rcp.AnsweredCount} / ${rcp.TotalQuestions}</div></div>
        </div>
        <div class="code-box mb-2">
          Student: ${GP.esc(rcp.StudentName)} (${GP.esc(rcp.StudentId)})<br/>
          Exam: ${GP.esc(rcp.RepoId)} • Center: ${GP.esc(rcp.CenterId)}<br/>
          Submitted: ${GP.fmtIso(rcp.SubmittedAt)}<br/>
          Answer Checksum: ${GP.esc(rcp.AnswerDigest)}<br/>
          Receipt Signature: ${GP.esc(rcp.ReceiptSignature)}
        </div>
        <div class="row between">
          <button class="btn btn-sm" id="stu-retake-btn">Back to Exam</button>
          <button class="btn btn-primary btn-sm" id="stu-dl-rcp-btn">Download Receipt</button>
        </div>
      </div>
    `;
    document.getElementById('stu-retake-btn').onclick = () => {
      stuState.receipt = null;
      renderStudentPortal(root);
    };
    document.getElementById('stu-dl-rcp-btn').onclick = () => {
      const blob = new Blob([JSON.stringify(rcp, null, 2)], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = rcp.ReceiptId + '.json';
      a.click();
      URL.revokeObjectURL(url);
    };
  }

  window.GP.renderStudentPortal = renderStudentPortal;
})(window);
