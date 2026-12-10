(function (window) {
  const GP = window.GP;

  const forState = {
    leakText: '',
    lastResult: null,
    samples: null
  };

  async function renderForensicsTab(el) {
    if (!forState.samples) {
      try {
        forState.samples = await GP.apiFetch('/api/forensics/samples?repoId=' + encodeURIComponent(GP.state.repoId));
      } catch (_) {
        forState.samples = [];
      }
    }

    const exampleLabels = [
      'Example 1: Exact Leak (25 Qs)',
      'Example 2: Small Leak (6 Qs)',
      'Example 3: Reworded + Fake Qs',
      'Example 4: Two Centers Mixed'
    ];

    el.innerHTML = `
      <div class="grid grid-2 mb-2">
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Trace a Leaked Paper</h3>
            <span class="badge badge-outline">Checks All 500 Centers</span>
          </div>
          <p class="small muted" style="margin-top:0">
            Paste leaked questions below or pick a test example to find which exam center they came from. It also detects reworded questions, fake questions, and low-confidence matches.
          </p>
          <div class="row mb-2">
            ${(forState.samples || []).map((s, idx) => `
              <button class="btn btn-sm load-sample-btn" data-idx="${idx}" title="${GP.esc(s.groundTruth)}">${GP.esc(exampleLabels[idx] || s.title)}</button>
            `).join('')}
          </div>
          <label>Leaked Questions Text</label>
          <textarea id="leak-input" rows="10" class="mono" placeholder="Paste leaked questions here (one per line or numbered)...">${GP.esc(forState.leakText)}</textarea>
          <div class="row between mt-2">
            <input type="file" id="leak-file" accept=".txt,.json,.md" style="width:210px;padding:4px" />
            <button class="btn btn-primary" id="run-forensics-btn">Check Leak Source</button>
          </div>
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Result Summary</h3>
            <span class="badge badge-slate">Honest Confidence Check</span>
          </div>
          ${forState.lastResult ? renderVerdictSummary(forState.lastResult) : `
            <div class="alert alert-info">
              No leak checked yet. Pick an example on the left or paste leaked questions and click <strong>Check Leak Source</strong>.
            </div>
            <div class="small muted mt-2">
              <strong>How it works:</strong>
              <ul style="padding-left:18px;margin:6px 0">
                <li>Checks exact wording and similar reworded sentences against all 3,000 questions.</li>
                <li>Spots fake questions that are not in the exam bank.</li>
                <li>Compares question order and warns you when a leak is too small to be sure.</li>
              </ul>
            </div>
          `}
        </div>
      </div>

      <div id="forensics-results">
        ${forState.lastResult ? renderForensicsResults(forState.lastResult) : ''}
      </div>
    `;

    el.querySelectorAll('.load-sample-btn').forEach(btn => {
      btn.onclick = () => {
        const s = forState.samples[parseInt(btn.dataset.idx, 10)];
        forState.leakText = s.text;
        document.getElementById('leak-input').value = s.text;
        GP.toast('Loaded ' + (exampleLabels[parseInt(btn.dataset.idx, 10)] || s.title), 'ok');
      };
    });

    document.getElementById('leak-file').onchange = async (e) => {
      const f = e.target.files[0];
      if (!f) return;
      const text = await f.text();
      forState.leakText = text;
      document.getElementById('leak-input').value = text;
    };

    document.getElementById('run-forensics-btn').onclick = async () => {
      try {
        forState.leakText = document.getElementById('leak-input').value;
        if (!forState.leakText.trim()) return GP.toast('Please paste or load some questions first.', 'err');
        const res = await GP.apiFetch('/api/forensics/analyze', {
          method: 'POST',
          body: { repoId: GP.state.repoId, leakText: forState.leakText }
        });
        forState.lastResult = res;
        renderForensicsTab(el);
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  function friendlyConfidence(conf) {
    if (conf === 'HIGH') return '<span class="badge badge-solid">High Confidence</span>';
    if (conf === 'MODERATE') return '<span class="badge badge-amber">Medium Confidence</span>';
    if (conf === 'MODERATE_COLLUSION') return '<span class="badge badge-amber">Two Centers Involved</span>';
    if (conf === 'LOW_OR_AMBIGUOUS') return '<span class="badge badge-red">Low / Unclear Match</span>';
    return '<span class="badge badge-red">Not Enough Proof / Fake</span>';
  }

  function renderVerdictSummary(r) {
    return `
      <div class="alert alert-info">
        <div class="row between mb-1">
          <strong>Findings (${GP.esc(r.AnalysisId)})</strong>
          ${friendlyConfidence(r.ConfidenceLevel)}
        </div>
        <div>${GP.esc(r.AttributionVerdict)}</div>
        ${r.MultiCenterCollusionDetected ? `<div class="mt-1"><strong>Multiple Centers Detected:</strong> ${GP.esc(r.CollusionSummary)}</div>` : ''}
        ${r.UncertaintyNotes && r.UncertaintyNotes.length ? `
          <div class="mt-1 small"><strong>Things to Keep in Mind:</strong>
            <ul style="margin:4px 0 0 18px">${r.UncertaintyNotes.map(n => `<li>${GP.esc(n)}</li>`).join('')}</ul>
          </div>` : ''}
      </div>
    `;
  }

  function renderForensicsResults(r) {
    return `
      <div class="grid grid-4 mb-2">
        <div class="kpi-card"><div class="kpi-label">Questions Checked</div><div class="kpi-value">${r.ParsedItemCount}</div><div class="kpi-sub">Total lines found</div></div>
        <div class="kpi-card"><div class="kpi-label">Exact Matches</div><div class="kpi-value">${r.ExactMatchCount}</div><div class="kpi-sub">Same wording</div></div>
        <div class="kpi-card"><div class="kpi-label">Reworded Matches</div><div class="kpi-value">${r.ModifiedMatchCount}</div><div class="kpi-sub">Edited or partial text</div></div>
        <div class="kpi-card"><div class="kpi-label">Fake / Unknown</div><div class="kpi-value">${r.FabricatedOrUnmatchedCount}</div><div class="kpi-sub">Not in question bank</div></div>
      </div>

      <div class="card mb-2">
        <div class="card-header">
          <h3 class="card-title">Most Likely Source Centers</h3>
          <span class="badge badge-slate">Top ${r.SuspectCenters.length}</span>
        </div>
        ${r.SuspectCenters.length === 0 ? '<div class="muted small">No centers matched the bank questions.</div>' : `
          <div class="table-wrap">
            <table>
              <thead>
                <tr><th>Rank</th><th>Center</th><th>Type &amp; Status</th><th>Match Score</th><th>Matched Qs</th><th>Share of Leak</th><th>Order Match</th><th>Notes</th></tr>
              </thead>
              <tbody>
                ${r.SuspectCenters.map(s => `
                  <tr>
                    <td class="mono"><strong>#${s.Rank}</strong></td>
                    <td><div class="mono"><strong>${GP.esc(s.CenterId)}</strong></div><div class="small muted">${GP.esc(s.CenterName)}</div></td>
                    <td>${GP.modeBadge(s.ConnectivityMode)}<div class="mt-1">${GP.lockBadge(s.LockStatus)}</div></td>
                    <td class="mono"><strong>${s.AttributionScore}%</strong></td>
                    <td class="mono">${s.TotalMatched} (${s.ExactMatches} exact, ${s.ModifiedMatches} edited)</td>
                    <td class="mono">${Math.round(s.CoverageRatio * 100)}%</td>
                    <td class="mono">${s.OrderingCorrelation}</td>
                    <td class="small muted">${GP.esc(s.EvidenceSummary)}</td>
                  </tr>
                `).join('')}
              </tbody>
            </table>
          </div>
        `}
      </div>

      <div class="card">
        <div class="card-header">
          <h3 class="card-title">Question-by-Question Check</h3>
          <span class="badge badge-slate">${r.ItemBreakdown.length} Questions</span>
        </div>
        <div class="table-wrap">
          <table>
            <thead>
              <tr><th>#</th><th>Result</th><th>Bank ID</th><th>Subject &amp; Teacher</th><th>Similarity</th><th>In Centers</th><th>Leaked Text</th></tr>
            </thead>
            <tbody>
              ${r.ItemBreakdown.map(it => {
                const label = it.MatchClassification === 'EXACT_BANK_MATCH' ? 'Exact Match'
                  : it.MatchClassification === 'MODIFIED_MATCH' ? 'Reworded' : 'Fake / Unknown';
                const cls = it.MatchClassification === 'EXACT_BANK_MATCH' ? 'badge-solid'
                  : it.MatchClassification === 'MODIFIED_MATCH' ? 'badge-amber' : 'badge-red';
                return `
                  <tr>
                    <td class="mono">${it.InputIndex}</td>
                    <td><span class="badge ${cls}">${label}</span></td>
                    <td class="mono">${GP.esc(it.MatchedQuestionId || '-')}</td>
                    <td class="small">${it.MatchedTopic ? GP.esc(it.MatchedTopic) + ' (' + GP.esc(it.MatchedSetterId) + ')' : '-'}</td>
                    <td class="mono">${Math.round(it.SimilarityScore * 100)}%</td>
                    <td class="mono small">${it.CenterFrequency ? it.CenterFrequency + ' / 500' : '-'}</td>
                    <td class="small muted">${GP.esc(it.InputSnippet)}</td>
                  </tr>
                `;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>
    `;
  }

  window.GP.renderForensicsTab = renderForensicsTab;
})(window);
