(function (window) {
  const GP = window.GP;

  async function renderTrusteePortal(root) {
    const sess = GP.state.session;
    const ov = await GP.apiFetch('/api/overview?repoId=' + encodeURIComponent(GP.state.repoId || ''));
    GP.state.overview = ov;
    if (!ov.hasRepositories) {
      root.innerHTML = `<div class="card" style="max-width:640px;margin:28px auto"><h2 style="margin-top:0">Center Unlock Desk</h2><div class="alert alert-info">No exams have been created yet. Please check back once an Exam Organiser creates an exam.</div></div>`;
      return;
    }
    GP.state.repoId = ov.repository.RepoId;
    const det = await GP.apiFetch('/api/centers/detail?repoId=' + encodeURIComponent(GP.state.repoId) + '&centerId=' + encodeURIComponent(sess.CenterId));
    const c = det.center;
    const a = det.assignment;
    const myIndex = det.viewerTrusteeIndex || sess.TrusteeIndex || 1;
    const quorumPct = Math.min(100, Math.round((c.SharesSubmittedCount / 3) * 100));

    root.innerHTML = `
      <div class="row between mb-2">
        <div>
          <h2 style="margin:0;font-size:20px">Center Unlock Desk — Key Holder #${myIndex}</h2>
          <div class="muted small"><span class="mono">${GP.esc(c.CenterId)}</span> — ${GP.esc(c.Name)} (${GP.esc(c.City)})</div>
        </div>
        <div class="row">
          ${GP.modeBadge(c.ConnectivityMode)}
          ${GP.lockBadge(c.LockStatus)}
          <span class="badge ${det.withinReleaseWindow ? 'badge-solid' : 'badge-red'}">
            ${det.withinReleaseWindow ? 'Exam Time Open' : 'Exam Time Closed'}
          </span>
        </div>
      </div>

      <div class="alert alert-info mb-2">
        <strong>Private Key Holder View (#${myIndex} of 5):</strong>
        You can only see and submit <strong>your own unlock code</strong>. Other key holders must sign in with their own credentials to submit theirs. Once <strong>3 of 5</strong> key holders submit valid codes with the Center PIN, the exam opens.
      </div>

      <div class="grid grid-3 mb-2">
        <div class="kpi-card">
          <div class="kpi-label">Unlock Codes Entered</div>
          <div class="kpi-value">${c.SharesSubmittedCount} / 3</div>
          <div class="bar-track mt-1"><div class="bar-fill" style="width:${quorumPct}%"></div></div>
          <div class="kpi-sub mt-1">Need 3 of 5 key holders</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Allowed Exam Hours</div>
          <div class="small mono mt-1">${GP.fmtUnix(det.releaseWindowStartUnix)}</div>
          <div class="small mono">to ${GP.fmtUnix(det.releaseWindowEndUnix)}</div>
          <div class="kpi-sub mt-1">${det.withinReleaseWindow ? 'Open right now' : 'Outside allowed hours'}</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Offline Unlock Code Size</div>
          <div class="kpi-value" style="font-size:20px">${a ? a.OfflinePayloadBytes + ' / 200 B' : '-'}</div>
          <div class="kpi-sub">${a ? a.OfflineRawBytes + ' raw bytes (under 200 B limit)' : 'Not generated'}</div>
        </div>
      </div>

      <div class="grid grid-2">
        <div class="card">
          <div class="card-header">
            <h3 class="card-title">Submit Your Unlock Code (Key Holder #${myIndex})</h3>
          </div>
          ${c.LockStatus === 'RELEASED' ? `
            <div class="alert alert-emerald mb-2">
              <strong>Paper Unlocked!</strong> Students at ${GP.esc(c.CenterId)} can now log in and take the exam.
            </div>` : ''}
          <div class="grid grid-2 mb-1">
            <div>
              <label>Center PIN (provided by Organiser)</label>
              <input id="tr-passcode" value="" autocomplete="off" placeholder="Enter Center PIN" />
            </div>
            <div>
              <label>Unlock Method</label>
              <select id="tr-mode">
                <option value="false" ${c.ConnectivityMode === 'ONLINE' ? 'selected' : ''}>Standard Online Unlock</option>
                <option value="true" ${c.ConnectivityMode === 'OFFLINE' ? 'selected' : ''}>Offline Mode (with Short Code)</option>
              </select>
            </div>
          </div>
          <div class="mb-2">
            <label>Your Unlock Code</label>
            <textarea id="tr-share-input" rows="2" class="mono" placeholder="Click 'Use My Code' on the right or paste your unlock code..."></textarea>
          </div>
          <div class="mb-2">
            <label>Short Offline Code (max 200 bytes)</label>
            <textarea id="tr-offline-input" rows="2" class="mono">${GP.esc(a ? a.OfflinePayload : '')}</textarea>
            <div class="row between mt-1 small muted">
              <span>Size: <strong class="mono" id="offline-byte-count">${a ? a.OfflinePayloadBytes : 0}</strong> / 200 bytes</span>
              <button class="btn btn-sm" id="verify-offline-btn">Check Short Code</button>
            </div>
          </div>
          <button class="btn btn-primary" id="submit-share-btn" style="width:100%">Submit My Unlock Code</button>
          <div id="offline-verify-result" class="mt-2"></div>
        </div>

        <div class="card">
          <div class="card-header">
            <h3 class="card-title">5 Center Key Holders</h3>
            <span class="badge badge-slate">Isolated Access</span>
          </div>
          ${c.trustees.map(t => `
            <div class="card mb-1" style="background:${t.isSelf ? 'var(--white)' : 'var(--bg-soft)'};border-color:${t.isSelf ? 'var(--black)' : 'var(--border)'};padding:12px">
              <div class="row between mb-1">
                <div>
                  <strong>${t.TrusteeIndex}. ${GP.esc(t.TrusteeName)}</strong> ${t.isSelf ? '<span class="badge badge-solid">You</span>' : ''}
                  <div class="dim small mono">${GP.esc(t.TrusteeId)}</div>
                </div>
                <div class="row">
                  ${t.Submitted ? '<span class="badge badge-solid">Entered</span>' : '<span class="badge badge-outline">Waiting</span>'}
                  ${t.isSelf ? `<button class="btn btn-sm load-share-btn" data-token="${GP.esc(t.shareToken || '')}">Use My Code</button>` : ''}
                </div>
              </div>
              ${t.isSelf
                ? `<div class="code-box" style="font-size:11px;padding:6px 8px;background:var(--bg-soft)">${GP.esc(t.shareToken || 'Not created yet')}</div>`
                : `<div class="small muted" style="font-style:italic">Private — only visible to Key Holder #${t.TrusteeIndex}</div>`}
            </div>
          `).join('')}
        </div>
      </div>
    `;

    const offIn = document.getElementById('tr-offline-input');
    offIn.oninput = () => {
      const len = new TextEncoder().encode(offIn.value.trim()).length;
      document.getElementById('offline-byte-count').textContent = len;
    };

    root.querySelectorAll('.load-share-btn').forEach(btn => {
      btn.onclick = () => {
        document.getElementById('tr-share-input').value = btn.dataset.token;
        GP.toast('Your unlock code was placed in the form.', 'ok');
      };
    });

    document.getElementById('submit-share-btn').onclick = async () => {
      try {
        const res = await GP.apiFetch('/api/trustee/submit', {
          method: 'POST',
          body: {
            repoId: GP.state.repoId,
            centerId: c.CenterId,
            centerPasscode: document.getElementById('tr-passcode').value,
            shareToken: document.getElementById('tr-share-input').value,
            offlineMode: document.getElementById('tr-mode').value === 'true',
            offlinePayload: document.getElementById('tr-offline-input').value
          }
        });
        if (res.unlocked) {
          GP.toast('3 of 5 codes verified! Center ' + c.CenterId + ' is now unlocked.', 'ok');
        } else {
          GP.toast('Your code was accepted (' + res.sharesSubmitted + ' of 3). Waiting for ' + (3 - res.sharesSubmitted) + ' more key holder(s).', 'ok');
        }
        renderTrusteePortal(root);
      } catch (e) { GP.toast(e.message, 'err'); }
    };

    document.getElementById('verify-offline-btn').onclick = async () => {
      try {
        const res = await GP.apiFetch('/api/trustee/verify-offline', {
          method: 'POST',
          body: {
            repoId: GP.state.repoId,
            centerId: c.CenterId,
            centerPasscode: document.getElementById('tr-passcode').value,
            offlinePayload: document.getElementById('tr-offline-input').value
          }
        });
        const ok = res.ValidFormat && res.ValidSignature && res.ValidCredentials && res.WithinWindow && res.within200ByteLimit;
        document.getElementById('offline-verify-result').innerHTML = `
          <div class="alert ${ok ? 'alert-emerald' : 'alert-red'} small">
            <strong>Short Offline Code Check (${res.EncodedBytes} / 200 bytes):</strong><br/>
            Format: ${res.ValidFormat ? 'OK' : 'Invalid'} • Signature: ${res.ValidSignature ? 'Valid' : 'Invalid'} • Center PIN: ${res.ValidCredentials ? 'Match' : 'Wrong'} • Time: ${res.WithinWindow ? 'Open' : 'Closed'}
            ${res.Error ? '<div class="mt-1"><strong>Reason:</strong> ' + GP.esc(res.Error) + '</div>' : ''}
          </div>
        `;
      } catch (e) { GP.toast(e.message, 'err'); }
    };
  }

  window.GP.renderTrusteePortal = renderTrusteePortal;
})(window);
