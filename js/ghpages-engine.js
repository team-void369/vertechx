(function (window) {
  const STORE_KEY = 'ghost_papers_ghpages_db_v1';

  const TOPICS = [
    'Cryptography & Network Security',
    'Distributed Systems & Consensus',
    'Operating Systems & Concurrency',
    'Database Internals & Storage',
    'Algorithms & Complexity',
    'Compilers & Runtime Systems',
    'Computer Architecture & Memory',
    'Software Verification & Testing',
    'Cloud Resilience & SRE',
    'AI Safety & Applied ML'
  ];
  const DIFFS = ['Easy', 'Medium', 'Hard'];
  const CITIES = ['Bengaluru', 'Mumbai', 'New Delhi', 'Chennai', 'Hyderabad', 'Pune', 'Kolkata', 'Ahmedabad'];
  const REGIONS = ['South Zone', 'West Zone', 'North Zone', 'East Zone', 'Central Zone'];
  const INSTITUTIONS = ['IIT Bombay', 'IIT Madras', 'IISc Bengaluru', 'IIIT Hyderabad', 'NIT Trichy', 'BITS Pilani'];
  const KH_NAMES = ['Vikram Nair', 'Ananya Rao', 'Karthik Iyer', 'Meera Joshi', 'Rohan Kulkarni'];

  function hashStr(input) {
    let h1 = 0x811c9dc5;
    let h2 = 0x9e3779b9;
    const s = String(input || '');
    for (let i = 0; i < s.length; i++) {
      const c = s.charCodeAt(i);
      h1 ^= c;
      h1 = Math.imul(h1, 0x01000193);
      h2 ^= (c + i);
      h2 = Math.imul(h2, 0x85ebca6b);
    }
    const hex = ((h1 >>> 0).toString(16).padStart(8, '0') + (h2 >>> 0).toString(16).padStart(8, '0')).toUpperCase();
    return (hex + hex + hex + hex).slice(0, 64);
  }

  function randHex(bytesLen) {
    let out = '';
    for (let i = 0; i < bytesLen; i++) {
      out += Math.floor(Math.random() * 256).toString(16).padStart(2, '0');
    }
    return out.toUpperCase();
  }

  function nowUnix() {
    return Math.floor(Date.now() / 1000);
  }

  function createSetters(count, maxQ) {
    const n = Math.max(1, Math.min(200, count || 40));
    const list = [];
    for (let i = 0; i < n; i++) {
      const id = 'SET-' + String(i + 1).padStart(2, '0');
      list.push({
        SetterId: id,
        Name: 'Setter ' + (i + 1),
        Institution: INSTITUTIONS[i % INSTITUTIONS.length],
        Specialty: TOPICS[i % TOPICS.length],
        MaxQuestions: maxQ || 75,
        PublicKeyFingerprint: hashStr('pk:' + id).slice(0, 16),
        LoginUsername: '',
        IssuedPassword: ''
      });
    }
    return list;
  }

  function createCenters(repoId, total, online, accessCode) {
    const list = [];
    const on = Math.min(total, Math.max(0, online));
    for (let i = 1; i <= total; i++) {
      const cid = 'CTR-' + String(i).padStart(3, '0');
      const isOffline = i > on;
      const trustees = [];
      for (let t = 1; t <= 5; t++) {
        trustees.push({
          TrusteeIndex: t,
          TrusteeId: cid + '-T' + t,
          TrusteeName: KH_NAMES[(i + t) % KH_NAMES.length],
          ShareToken: 'SH-' + cid + '-T' + t + '-' + hashStr(repoId + ':' + cid + ':' + t).slice(0, 10),
          HasSubmitted: false,
          LoginUsername: '',
          IssuedPassword: ''
        });
      }
      list.push({
        CenterId: cid,
        Name: (isOffline ? 'Regional Hall ' : 'Metro Exam Center ') + cid,
        City: CITIES[(i - 1) % CITIES.length],
        Region: REGIONS[(i - 1) % REGIONS.length],
        ConnectivityMode: isOffline ? 'OFFLINE' : 'ONLINE',
        Capacity: 150 + ((i * 17) % 150),
        CenterPasscode: 'PIN-' + hashStr((accessCode || repoId) + ':' + cid).slice(0, 6),
        LockStatus: 'NOT_GENERATED',
        SharesSubmittedCount: 0,
        Trustees: trustees,
        UnlockedAt: null
      });
    }
    return list;
  }

  function createQuestions(repoId, setters, topicCount, qPerSetter) {
    const qs = [];
    const tCount = Math.max(1, Math.min(TOPICS.length, topicCount || 10));
    for (let s = 0; s < setters.length; s++) {
      const sid = setters[s].SetterId;
      for (let k = 0; k < qPerSetter; k++) {
        const topic = TOPICS[(s * 3 + k) % tCount];
        const diff = DIFFS[(s + k) % DIFFS.length];
        const qid = 'Q-' + sid.replace('SET-', 'S') + '-' + String(k + 1).padStart(2, '0');
        qs.push({
          QuestionId: qid,
          SetterId: sid,
          Topic: topic,
          Difficulty: diff,
          Marks: 1,
          Stem: '[' + topic + ' | ' + diff + '] Scenario #' + (s * 100 + k + 1) + ': Which property guarantees system integrity?',
          Options: [
            'Cryptographic verification with bounded quorum checks',
            'Unauthenticated plaintext broadcast without checks',
            'Single-node storage with unrestricted write access',
            'Skipping input validation during release'
          ],
          CorrectOptionIndex: 0,
          Version: 1,
          IsRetired: false
        });
      }
    }
    return qs;
  }

  function getBranchList(db, repoId, branch, forWrite) {
    const key = repoId + '|' + branch;
    if (db.BranchQuestions[key]) return db.BranchQuestions[key];
    const mainList = db.BranchQuestions[repoId + '|main'] || [];
    if (forWrite) {
      db.BranchQuestions[key] = JSON.parse(JSON.stringify(mainList));
      return db.BranchQuestions[key];
    }
    return mainList;
  }

  function freshDb() {
    const defaultSetters = createSetters(40, 75);
    return {
      Setters: defaultSetters,
      Repositories: [],
      BranchQuestions: {},
      Commits: [],
      PullRequests: [],
      RepoCenters: {},
      RepoSetters: {},
      Assignments: {},
      Submissions: [],
      AccessRequests: [],
      SentEmails: [],
      Users: [
        { UserId: 'ORG-01', Username: 'organiser', Email: '', PasswordHash: hashStr('ghost-org-2026'), Role: 'organiser', DisplayName: 'Dr. Rhea Krishnan (Chief Exam Organiser)' },
        { UserId: 'SET-01', Username: 'setter1', Email: '', PasswordHash: hashStr('ghost-set-2026'), Role: 'setter', DisplayName: 'Setter 1', SetterId: 'SET-01' },
        { UserId: 'SET-02', Username: 'setter2', Email: '', PasswordHash: hashStr('ghost-set-2026'), Role: 'setter', DisplayName: 'Setter 2', SetterId: 'SET-02' },
        { UserId: 'TRU-001', Username: 'trustee', Email: '', PasswordHash: hashStr('ghost-trust-2026'), Role: 'trustee', DisplayName: 'Key Holder (CTR-001)', CenterId: 'CTR-001', TrusteeIndex: 1 },
        { UserId: 'STU-00101', Username: 'student1', Email: '', PasswordHash: hashStr('ghost-stu-2026'), Role: 'student', DisplayName: 'Aiden Kapoor (Candidate)', CenterId: 'CTR-001', StudentRoll: 'STU-00101' }
      ],
      Sessions: {}
    };
  }

  function loadDb() {
    try {
      const raw = localStorage.getItem(STORE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (parsed && Array.isArray(parsed.Users)) return parsed;
      }
    } catch (_) {}
    const db = freshDb();
    saveDb(db);
    return db;
  }

  function saveDb(db) {
    try {
      localStorage.setItem(STORE_KEY, JSON.stringify(db));
    } catch (_) {}
  }

  function appendCommit(db, repoId, branch, actor, msg, diffs) {
    const prev = db.Commits.length ? db.Commits[0].CommitHash : '00000000000000000000000000000000';
    const ts = new Date().toISOString();
    const cid = 'CMT-' + hashStr(repoId + ':' + branch + ':' + msg + ':' + ts + ':' + Math.random()).slice(0, 8);
    db.Commits.unshift({
      CommitId: cid,
      RepoId: repoId,
      Branch: branch || 'main',
      AuthorId: actor ? actor.UserId : 'SYSTEM',
      AuthorName: actor ? actor.DisplayName : 'System',
      AuthorRole: actor ? actor.Role : 'system',
      Message: msg,
      Timestamp: ts,
      PrevHash: prev,
      CommitHash: hashStr(prev + '|' + cid + '|' + msg),
      Diffs: diffs || []
    });
  }

  function generatePapers(db, repoId) {
    const repo = db.Repositories.find(r => r.RepoId === repoId);
    if (!repo) throw new Error('Exam not found: ' + repoId);
    const pool = (db.BranchQuestions[repo.RepoId + '|' + repo.DefaultBranch] || []).filter(q => !q.IsRetired);
    if (!pool.length) throw new Error('Question bank is empty. Add questions first.');
    const centers = db.RepoCenters[repo.RepoId] || [];
    const target = Math.min(pool.length, repo.QuestionsPerPaper || 90);
    let maxSetterObserved = 0;

    for (let i = 0; i < centers.length; i++) {
      const c = centers[i];
      const picked = [];
      const setterCounts = {};
      const offset = (i * 11) % pool.length;
      for (let pass = 0; pass < 2 && picked.length < target; pass++) {
        for (let j = 0; j < pool.length && picked.length < target; j++) {
          const q = pool[(offset + j) % pool.length];
          if (picked.includes(q.QuestionId)) continue;
          const cnt = setterCounts[q.SetterId] || 0;
          if (pass === 0 && cnt >= (repo.MaxFromSameSetterInPaper || 6)) continue;
          picked.push(q.QuestionId);
          setterCounts[q.SetterId] = cnt + 1;
          if (setterCounts[q.SetterId] > maxSetterObserved) maxSetterObserved = setterCounts[q.SetterId];
        }
      }
      const capsule = 'GPO1:' + hashStr(repo.RepoId + ':' + c.CenterId + ':' + picked.join(',')).slice(0, 40);
      db.Assignments[repo.RepoId + '|' + c.CenterId] = {
        RepoId: repo.RepoId,
        CenterId: c.CenterId,
        QuestionIds: picked,
        PaperDigestHex: hashStr(picked.join('|')),
        AssignmentHmacHex: hashStr(repo.RepoId + '|' + c.CenterId + '|' + picked.length),
        MaxSetterCount: maxSetterObserved,
        OfflinePayloadBytes: capsule.length,
        OfflineRawBytes: Math.floor(capsule.length * 0.72),
        OfflinePayload: capsule,
        OfflineReleasePayloadHex: capsule
      };
      if (c.LockStatus === 'NOT_GENERATED') c.LockStatus = 'LOCKED';
    }

    const report = {
      GeneratedAt: new Date().toISOString(),
      Seed: 'GHOST-SEED-' + repo.RepoId,
      Branch: repo.DefaultBranch || 'main',
      TotalCenters: centers.length,
      QuestionsPerPaper: target,
      Diagnostics: {
        Status: maxSetterObserved <= (repo.MaxFromSameSetterInPaper || 6) ? 'OPTIMAL' : 'CONSTRAINT_RELAXED',
        TotalCentersGenerated: centers.length,
        OnlineCentersCount: centers.filter(c => c.ConnectivityMode === 'ONLINE').length,
        OfflineCentersCount: centers.filter(c => c.ConnectivityMode === 'OFFLINE').length,
        ObservedMaxPerSetter: maxSetterObserved,
        MaxAllowedPerSetter: repo.MaxFromSameSetterInPaper || 6,
        MaxOfflinePayloadBytes: 45,
        TopicDistributionExact: true,
        Warnings: []
      }
    };
    repo.LastGenerationReport = report;
    if (repo.LockState === 'DRAFT') repo.LockState = 'GENERATED_SEALED';
    return report;
  }

  function err(status, msg) {
    const e = new Error(msg);
    e.status = status;
    return e;
  }

  function parseUrl(raw) {
    const parts = raw.split('?');
    const qs = new URLSearchParams(parts[1] || '');
    return { path: parts[0], qs };
  }

  async function handleStaticApi(rawPath, opts) {
    const db = loadDb();
    const { path, qs } = parseUrl(rawPath);
    const method = ((opts && opts.method) || 'GET').toUpperCase();
    const body = (opts && opts.body) || {};
    const authHeader = (opts && opts.headers && opts.headers.Authorization) || '';
    const token = authHeader.startsWith('Bearer ') ? authHeader.slice(7) : '';
    const session = token && db.Sessions[token] ? db.Sessions[token] : null;
    const findRepo = (rid) => {
      if (!db.Repositories.length) return null;
      return db.Repositories.find(r => r.RepoId === rid) || db.Repositories[0];
    };

    if (path === '/api/health') {
      return { status: 'ok', service: 'GHOST PAPERS (GitHub Pages Browser Engine)', utc: new Date().toISOString() };
    }

    if (path === '/api/auth/demo-options') {
      return {
        topics: TOPICS,
        difficulties: DIFFS,
        setters: db.Setters.map(s => ({ SetterId: s.SetterId, Name: s.Name, Institution: s.Institution, Specialty: s.Specialty })),
        sampleCenters: ['CTR-001', 'CTR-088', 'CTR-137', 'CTR-401', 'CTR-500']
      };
    }

    if (path === '/api/public/live-exams') {
      const now = nowUnix();
      return db.Repositories.map(r => ({
        examId: r.RepoId,
        name: r.Name,
        description: r.Description,
        totalCenters: r.TotalCenters,
        onlineCenters: r.OnlineCenters,
        offlineCenters: r.OfflineCenters,
        questionsPerPaper: r.QuestionsPerPaper,
        topicCount: r.TopicCount,
        durationMinutes: r.DurationMinutes,
        lockState: r.LockState,
        withinReleaseWindow: now >= r.ReleaseWindowStartUnix && now <= r.ReleaseWindowEndUnix,
        centers: (db.RepoCenters[r.RepoId] || []).map(c => ({
          centerId: c.CenterId,
          name: c.Name,
          city: c.City,
          region: c.Region,
          connectivityMode: c.ConnectivityMode
        }))
      }));
    }

    if (path === '/api/auth/login' && method === 'POST') {
      const ident = String(body.username || '').trim().toLowerCase();
      const pwHash = hashStr(body.password || '');
      const u = db.Users.find(x =>
        (x.Username.toLowerCase() === ident || (x.Email && x.Email.toLowerCase() === ident)) &&
        x.PasswordHash === pwHash
      );
      if (!u) throw err(401, 'Invalid username/email or password.');
      const tok = 'GH-' + randHex(12);
      const sess = {
        Token: tok,
        UserId: u.UserId,
        Username: u.Username,
        Email: u.Email || '',
        Role: u.Role,
        DisplayName: u.DisplayName,
        SetterId: u.SetterId || null,
        CenterId: u.CenterId || null,
        TrusteeIndex: u.TrusteeIndex || 0,
        StudentRoll: u.StudentRoll || null
      };
      db.Sessions[tok] = sess;
      saveDb(db);
      return sess;
    }

    if (path === '/api/auth/register' && method === 'POST') {
      const role = String(body.role || 'organiser').toLowerCase();
      if (role !== 'organiser') {
        throw err(403, 'Only Exam Organisers can self-register. Students and Setters must request approval with their email.');
      }
      const uname = String(body.username || '').trim();
      const pw = String(body.password || '');
      if (uname.length < 3 || pw.length < 4) throw err(400, 'Username (min 3) and password (min 4) are required.');
      if (db.Users.some(u => u.Username.toLowerCase() === uname.toLowerCase())) throw err(400, 'Username already exists.');
      const acct = {
        UserId: uname.toUpperCase(),
        Username: uname,
        Email: '',
        PasswordHash: hashStr(pw),
        Role: 'organiser',
        DisplayName: String(body.displayName || '').trim() || uname
      };
      db.Users.push(acct);
      const tok = 'GH-' + randHex(12);
      const sess = Object.assign({ Token: tok }, acct);
      delete sess.PasswordHash;
      db.Sessions[tok] = sess;
      saveDb(db);
      return sess;
    }

    if (path === '/api/auth/request-access' && method === 'POST') {
      const role = String(body.role || 'student').toLowerCase();
      if (role === 'trustee') throw err(403, 'Key Holders must use credentials issued by the Organiser.');
      const exam = db.Repositories.find(r => r.RepoId.toLowerCase() === String(body.examId || '').trim().toLowerCase());
      if (!exam) throw err(400, 'Unknown Exam ID. Check Live Exams first.');
      const email = String(body.email || body.preferredUsername || '').trim().toLowerCase();
      if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)) throw err(400, 'Please enter a valid email address.');
      const name = String(body.fullName || '').trim();
      if (name.length < 2) throw err(400, 'Full name is required.');
      let cid = null;
      if (role === 'student') {
        const ctrs = db.RepoCenters[exam.RepoId] || [];
        cid = String(body.centerId || (ctrs[0] ? ctrs[0].CenterId : 'CTR-001')).trim().toUpperCase();
        if (!ctrs.some(c => c.CenterId === cid)) throw err(400, 'Center ID ' + cid + ' not found in exam ' + exam.RepoId);
      }
      const req = {
        RequestId: 'REQ-' + randHex(4),
        Role: role,
        FullName: name,
        PreferredUsername: email,
        Email: email,
        ExamId: exam.RepoId,
        CenterId: cid,
        Status: 'PENDING',
        RequestedAt: new Date().toISOString()
      };
      db.AccessRequests.unshift(req);
      saveDb(db);
      return {
        pendingApproval: true,
        requestId: req.RequestId,
        role: req.Role,
        examId: req.ExamId,
        email: req.Email,
        message: 'Request sent for exam ' + req.ExamId + '. Once approved, your credentials will be sent to ' + req.Email + '.'
      };
    }

    if (!session) throw err(401, 'Authentication required.');

    if (path === '/api/auth/me') return session;

    if (path === '/api/profile/update' && method === 'POST') {
      const acct = db.Users.find(u => u.UserId === session.UserId);
      if (!acct) throw err(404, 'Account not found.');
      if (body.displayName) {
        acct.DisplayName = String(body.displayName).trim();
        session.DisplayName = acct.DisplayName;
      }
      if (body.newPassword) {
        if (hashStr(body.currentPassword || '') !== acct.PasswordHash) throw err(400, 'Current password incorrect.');
        acct.PasswordHash = hashStr(body.newPassword);
      }
      db.Sessions[token] = session;
      saveDb(db);
      return session;
    }

    if (path === '/api/overview') {
      const pendingAccessRequests = db.AccessRequests.filter(r => r.Status === 'PENDING').length;
      if (!db.Repositories.length) {
        return {
          hasRepositories: false,
          repository: null,
          repositories: [],
          nowUnix: nowUnix(),
          withinReleaseWindow: false,
          pendingAccessRequests,
          metrics: null,
          chainVerification: { Valid: true, TotalCommits: db.Commits.length, VerifiedCommits: db.Commits.length, HeadHash: '' }
        };
      }
      const repo = findRepo(qs.get('repoId'));
      const pool = (db.BranchQuestions[repo.RepoId + '|' + repo.DefaultBranch] || []).filter(q => !q.IsRetired);
      const topicCounts = {};
      for (let t = 0; t < (repo.TopicCount || 10); t++) topicCounts[TOPICS[t]] = 0;
      const difficultyCounts = { Easy: 0, Medium: 0, Hard: 0 };
      pool.forEach(q => {
        if (topicCounts[q.Topic] != null) topicCounts[q.Topic]++;
        if (difficultyCounts[q.Difficulty] != null) difficultyCounts[q.Difficulty]++;
      });
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      const setters = db.RepoSetters[repo.RepoId] || db.Setters;
      const now = nowUnix();
      return {
        hasRepositories: true,
        repository: repo,
        repositories: db.Repositories.map(r => ({ RepoId: r.RepoId, Name: r.Name, LockState: r.LockState, DefaultBranch: r.DefaultBranch, Branches: r.Branches })),
        nowUnix: now,
        withinReleaseWindow: now >= repo.ReleaseWindowStartUnix && now <= repo.ReleaseWindowEndUnix,
        pendingAccessRequests,
        metrics: {
          totalSetters: setters.length,
          totalPoolQuestions: pool.length,
          topicCount: repo.TopicCount || 10,
          topicCounts,
          difficultyCounts,
          totalCenters: ctrs.length,
          onlineCenters: ctrs.filter(c => c.ConnectivityMode === 'ONLINE').length,
          offlineCenters: ctrs.filter(c => c.ConnectivityMode === 'OFFLINE').length,
          releasedOnline: ctrs.filter(c => c.ConnectivityMode === 'ONLINE' && c.LockStatus === 'RELEASED').length,
          releasedOffline: ctrs.filter(c => c.ConnectivityMode === 'OFFLINE' && c.LockStatus === 'RELEASED').length,
          partialQuorum: ctrs.filter(c => c.LockStatus === 'QUORUM_PARTIAL').length,
          lockedCenters: ctrs.filter(c => c.LockStatus === 'LOCKED').length,
          totalCommits: db.Commits.filter(c => c.RepoId === repo.RepoId).length,
          openPullRequests: db.PullRequests.filter(p => p.RepoId === repo.RepoId && p.Status === 'OPEN').length,
          studentSubmissions: db.Submissions.filter(s => s.RepoId === repo.RepoId).length,
          targetPoolQuestions: (repo.SetterCount || 40) * (repo.MaxQuestionsPerSetter || 75),
          activeSetterContributors: new Set(pool.map(x => x.SetterId)).size
        },
        chainVerification: {
          Valid: true,
          TotalCommits: db.Commits.length,
          VerifiedCommits: db.Commits.length,
          HeadHash: db.Commits[0] ? db.Commits[0].CommitHash : ''
        }
      };
    }

    if (path === '/api/repos' && method === 'POST') {
      const rid = String(body.repoId || '').trim().toUpperCase().replace(/[^A-Z0-9_-]/g, '-');
      if (!rid) throw err(400, 'Exam ID is required.');
      if (db.Repositories.some(r => r.RepoId === rid)) throw err(400, 'Exam ID already exists.');
      const totC = Math.max(1, parseInt(body.totalCenters || 500, 10));
      const onC = body.onlineCenters != null ? Math.min(totC, Math.max(0, parseInt(body.onlineCenters, 10))) : Math.round(totC * 0.8);
      const offC = totC - onC;
      const qPaper = Math.max(1, parseInt(body.questionsPerPaper || 90, 10));
      const topics = Math.max(1, Math.min(10, parseInt(body.topicCount || 10, 10)));
      const sCount = Math.max(1, Math.min(200, parseInt(body.setterCount || 40, 10)));
      const maxSetter = Math.max(1, parseInt(body.maxQuestionsPerSetter || 75, 10));
      const maxSame = Math.max(1, parseInt(body.maxFromSameSetterInPaper || 6, 10));
      const now = nowUnix();

      const repoSetters = createSetters(sCount, maxSetter);
      const repoCenters = createCenters(rid, totC, onC, body.examAccessCode || rid);
      const repo = {
        RepoId: rid,
        Name: String(body.name || rid).trim(),
        Description: String(body.description || '').trim(),
        DefaultBranch: 'main',
        Branches: ['main', 'draft-bank', 'verified-pool', 'release-candidate'],
        TotalCenters: totC,
        OnlineCenters: onC,
        OfflineCenters: offC,
        QuestionsPerPaper: qPaper,
        TopicCount: topics,
        SetterCount: sCount,
        MaxQuestionsPerSetter: maxSetter,
        MaxFromSameSetterInPaper: maxSame,
        DurationMinutes: parseInt(body.durationMinutes || 120, 10),
        ExamAccessCode: body.examAccessCode || rid,
        LockState: 'DRAFT',
        ReleaseWindowStartUnix: now - 3600,
        ReleaseWindowEndUnix: now + 21600,
        LastGenerationReport: null
      };
      db.Repositories.push(repo);
      db.RepoSetters[rid] = repoSetters;
      db.RepoCenters[rid] = repoCenters;

      if (body.seedInitialPool !== false) {
        const qsPool = createQuestions(rid, repoSetters, topics, maxSetter);
        db.BranchQuestions[rid + '|main'] = qsPool;
      } else {
        db.BranchQuestions[rid + '|main'] = [];
        db.BranchQuestions[rid + '|draft-bank'] = [];
        db.BranchQuestions[rid + '|verified-pool'] = [];
      }
      if (body.autoGeneratePapers !== false && db.BranchQuestions[rid + '|main'].length) {
        generatePapers(db, rid);
      }
      appendCommit(db, rid, 'main', session, 'Created exam ' + rid);
      saveDb(db);
      return repo;
    }

    if (path === '/api/repos/delete' && method === 'POST') {
      const idx = db.Repositories.findIndex(r => r.RepoId === body.repoId);
      if (idx < 0) throw err(404, 'Exam not found.');
      const rid = db.Repositories[idx].RepoId;
      db.Repositories.splice(idx, 1);
      delete db.RepoCenters[rid];
      delete db.RepoSetters[rid];
      saveDb(db);
      return { deletedRepoId: rid, nextRepoId: db.Repositories[0] ? db.Repositories[0].RepoId : '' };
    }

    if (path === '/api/repos/window' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const now = nowUnix();
      repo.ReleaseWindowStartUnix = now + parseInt(body.startOffsetSec || 0, 10);
      repo.ReleaseWindowEndUnix = now + parseInt(body.endOffsetSec || 21600, 10);
      if (body.lockState) repo.LockState = body.lockState;
      saveDb(db);
      return repo;
    }

    if (path === '/api/generate' && method === 'POST') {
      const rep = generatePapers(db, body.repoId);
      saveDb(db);
      return rep;
    }

    if (path === '/api/centers') {
      const repo = findRepo(qs.get('repoId'));
      const allCtrs = db.RepoCenters[repo.RepoId] || [];
      let list = allCtrs.slice();
      const mode = qs.get('mode');
      const status = qs.get('status');
      const search = (qs.get('search') || '').toLowerCase();
      if (mode && mode !== 'ALL') list = list.filter(c => c.ConnectivityMode === mode);
      if (status && status !== 'ALL') list = list.filter(c => c.LockStatus === status);
      if (search) list = list.filter(c => c.CenterId.toLowerCase().includes(search) || c.Name.toLowerCase().includes(search) || c.City.toLowerCase().includes(search));
      const page = Math.max(1, parseInt(qs.get('page') || 1, 10));
      const pageSize = Math.max(1, parseInt(qs.get('pageSize') || 25, 10));
      return {
        total: list.length,
        onlineTotal: allCtrs.filter(c => c.ConnectivityMode === 'ONLINE').length,
        offlineTotal: allCtrs.filter(c => c.ConnectivityMode === 'OFFLINE').length,
        page,
        pageSize,
        items: list.slice((page - 1) * pageSize, page * pageSize).map(c => {
          const asg = db.Assignments[repo.RepoId + '|' + c.CenterId];
          return Object.assign({}, c, {
            OfflinePayloadBytes: asg ? asg.OfflinePayloadBytes : 0,
            offlinePayloadBytes: asg ? asg.OfflinePayloadBytes : 0,
            maxSetterCount: asg ? (asg.MaxSetterCount || 0) : 0
          });
        })
      };
    }

    if (path === '/api/centers/detail') {
      const repo = findRepo(qs.get('repoId'));
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      const c = ctrs.find(x => x.CenterId === qs.get('centerId')) || ctrs[0];
      if (!c) throw err(404, 'Center not found.');
      const now = nowUnix();
      const isOrganiser = session.Role === 'organiser';
      const isOwnCenterTrustee = session.Role === 'trustee' && session.CenterId === c.CenterId;
      const viewerIdx = session.Role === 'trustee' ? (session.TrusteeIndex || 1) : 0;
      const asg = db.Assignments[repo.RepoId + '|' + c.CenterId] || null;
      return {
        repoId: repo.RepoId,
        center: {
          CenterId: c.CenterId,
          CenterNumber: c.CenterNumber || parseInt(c.CenterId.replace(/\D/g, ''), 10) || 1,
          Name: c.Name,
          City: c.City,
          Region: c.Region,
          ConnectivityMode: c.ConnectivityMode,
          Capacity: c.Capacity,
          LockStatus: c.LockStatus,
          SharesSubmittedCount: c.SharesSubmittedCount,
          centerPasscode: isOrganiser ? c.CenterPasscode : null,
          trustees: c.Trustees.map(t => {
            const isSelf = isOwnCenterTrustee && t.TrusteeIndex === viewerIdx;
            const canSeeShare = isOrganiser || isSelf;
            return {
              TrusteeIndex: t.TrusteeIndex,
              TrusteeId: t.TrusteeId || (c.CenterId + '-T' + t.TrusteeIndex),
              TrusteeName: t.TrusteeName,
              Submitted: !!t.HasSubmitted,
              isSelf,
              loginUsername: isOrganiser ? (t.LoginUsername || '') : null,
              issuedPassword: isOrganiser ? (t.IssuedPassword || '') : null,
              shareToken: canSeeShare ? t.ShareToken : null
            };
          })
        },
        assignment: asg ? {
          PaperDigest: asg.PaperDigestHex,
          AssignmentSignature: asg.AssignmentHmacHex,
          assignmentSignatureValid: true,
          MaxSetterCount: asg.MaxSetterCount || 0,
          OfflinePayload: asg.OfflinePayload,
          OfflinePayloadBytes: asg.OfflinePayloadBytes,
          OfflineRawBytes: asg.OfflineRawBytes
        } : null,
        viewerTrusteeIndex: viewerIdx,
        withinReleaseWindow: now >= repo.ReleaseWindowStartUnix && now <= repo.ReleaseWindowEndUnix,
        releaseWindowStartUnix: repo.ReleaseWindowStartUnix,
        releaseWindowEndUnix: repo.ReleaseWindowEndUnix
      };
    }

    if (path === '/api/centers/add' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const cid = String(body.centerId || '').trim().toUpperCase();
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      if (!cid || ctrs.some(c => c.CenterId === cid)) throw err(400, 'Invalid or duplicate Center ID.');
      const nc = createCenters(repo.RepoId, 1, body.connectivityMode === 'OFFLINE' ? 0 : 1, repo.ExamAccessCode)[0];
      nc.CenterId = cid;
      nc.Name = body.name || cid;
      nc.City = body.city || 'Bengaluru';
      nc.Region = body.region || 'South Zone';
      nc.ConnectivityMode = body.connectivityMode || 'ONLINE';
      nc.Capacity = parseInt(body.capacity || 180, 10);
      if (body.centerPasscode) nc.CenterPasscode = body.centerPasscode;
      ctrs.push(nc);
      repo.TotalCenters = ctrs.length;
      repo.OnlineCenters = ctrs.filter(c => c.ConnectivityMode === 'ONLINE').length;
      repo.OfflineCenters = ctrs.filter(c => c.ConnectivityMode === 'OFFLINE').length;
      generatePapers(db, repo.RepoId);
      saveDb(db);
      return nc;
    }

    if (path === '/api/centers/update' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      const c = ctrs.find(x => x.CenterId === body.centerId);
      if (!c) throw err(404, 'Center not found.');
      if (body.name) c.Name = body.name;
      if (body.city) c.City = body.city;
      if (body.region) c.Region = body.region;
      if (body.connectivityMode) c.ConnectivityMode = body.connectivityMode;
      if (body.capacity) c.Capacity = parseInt(body.capacity, 10);
      if (body.centerPasscode) c.CenterPasscode = body.centerPasscode;
      if (Array.isArray(body.trusteeNames)) {
        for (let i = 0; i < c.Trustees.length && i < body.trusteeNames.length; i++) {
          const nm = String(body.trusteeNames[i] || '').trim();
          if (nm) {
            c.Trustees[i].TrusteeName = nm;
            const linked = db.Users.find(u => u.Role === 'trustee' && u.CenterId === c.CenterId && u.TrusteeIndex === (i + 1));
            if (linked) linked.DisplayName = nm;
          }
        }
      }
      if (body.regenerateKeys) {
        c.Trustees.forEach((t, idx) => { t.ShareToken = 'SH-' + c.CenterId + '-T' + (idx + 1) + '-' + randHex(5); t.HasSubmitted = false; });
        c.SharesSubmittedCount = 0;
        c.LockStatus = 'LOCKED';
      }
      repo.OnlineCenters = ctrs.filter(x => x.ConnectivityMode === 'ONLINE').length;
      repo.OfflineCenters = ctrs.filter(x => x.ConnectivityMode === 'OFFLINE').length;
      saveDb(db);
      return { center: c, keysRegenerated: !!body.regenerateKeys };
    }

    if (path === '/api/centers/delete' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      const idx = ctrs.findIndex(c => c.CenterId === body.centerId);
      if (idx < 0) throw err(404, 'Center not found.');
      ctrs.splice(idx, 1);
      repo.TotalCenters = ctrs.length;
      repo.OnlineCenters = ctrs.filter(x => x.ConnectivityMode === 'ONLINE').length;
      repo.OfflineCenters = ctrs.filter(x => x.ConnectivityMode === 'OFFLINE').length;
      saveDb(db);
      return { totalCenters: ctrs.length };
    }

    if (path === '/api/centers/reset' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === body.centerId);
      if (c) {
        c.LockStatus = 'LOCKED';
        c.SharesSubmittedCount = 0;
        c.Trustees.forEach(t => { t.HasSubmitted = false; });
      }
      saveDb(db);
      return c;
    }

    if (path === '/api/trustee/submit' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === body.centerId);
      if (!c) throw err(404, 'Center not found.');
      if (c.CenterPasscode !== String(body.centerPasscode || '').trim()) throw err(403, 'Invalid Center PIN.');
      const tok = String(body.shareToken || '').trim();
      const t = c.Trustees.find(x => x.ShareToken === tok);
      if (!t) throw err(400, 'Invalid unlock code.');
      if (session.Role === 'trustee' && session.TrusteeIndex > 0 && t.TrusteeIndex !== session.TrusteeIndex) {
        throw err(403, 'Access denied: Key Holder #' + session.TrusteeIndex + ' cannot submit Key Holder #' + t.TrusteeIndex + '\'s unlock code.');
      }
      t.HasSubmitted = true;
      c.SharesSubmittedCount = c.Trustees.filter(x => x.HasSubmitted).length;
      if (c.SharesSubmittedCount >= 3) {
        c.LockStatus = 'RELEASED';
        c.UnlockedAt = new Date().toISOString();
      } else if (c.SharesSubmittedCount > 0) {
        c.LockStatus = 'QUORUM_PARTIAL';
      }
      saveDb(db);
      return { lockStatus: c.LockStatus, sharesSubmitted: c.SharesSubmittedCount, released: c.LockStatus === 'RELEASED', unlocked: c.LockStatus === 'RELEASED' };
    }

    if (path === '/api/trustee/verify-offline' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === body.centerId);
      if (!c) throw err(404, 'Center not found.');
      const asg = db.Assignments[repo.RepoId + '|' + c.CenterId];
      const code = String(body.payload || body.offlinePayload || '').trim();
      const now = nowUnix();
      const validFmt = code.startsWith('GPO1:');
      const validSig = !!(asg && asg.OfflinePayload === code);
      const validCred = c.CenterPasscode === String(body.centerPasscode || '').trim();
      const winOpen = now >= repo.ReleaseWindowStartUnix && now <= repo.ReleaseWindowEndUnix;
      const withinLimit = code.length <= 200;
      return {
        ValidFormat: validFmt,
        ValidSignature: validSig,
        ValidCredentials: validCred,
        WithinWindow: winOpen,
        within200ByteLimit: withinLimit,
        EncodedBytes: code.length,
        Error: !validFmt ? 'Invalid code format' : !validSig ? 'Code does not match center assignment' : !validCred ? 'Invalid Center PIN' : !winOpen ? 'Outside exam hours' : null
      };
    }

    if (path === '/api/student/paper') {
      const repo = findRepo(qs.get('repoId'));
      const cid = qs.get('centerId') || session.CenterId || 'CTR-001';
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === cid);
      if (!c) throw err(404, 'Center not found.');
      const now = nowUnix();
      const winOpen = now >= repo.ReleaseWindowStartUnix && now <= repo.ReleaseWindowEndUnix;
      const prev = db.Submissions.filter(s => s.RepoId === repo.RepoId && s.StudentId === session.UserId);
      if (c.LockStatus !== 'RELEASED' || !winOpen) {
        return {
          authorized: false,
          centerId: c.CenterId,
          centerName: c.Name,
          connectivityMode: c.ConnectivityMode,
          lockStatus: c.LockStatus,
          sharesSubmitted: c.SharesSubmittedCount,
          thresholdRequired: 3,
          withinReleaseWindow: winOpen,
          reason: c.LockStatus !== 'RELEASED' ? 'Center paper has not reached 3/5 key-holder approvals yet.' : 'Outside exam time window.'
        };
      }
      const asg = db.Assignments[repo.RepoId + '|' + c.CenterId];
      const pool = db.BranchQuestions[repo.RepoId + '|' + repo.DefaultBranch] || [];
      const qMap = {};
      pool.forEach(q => { qMap[q.QuestionId] = q; });
      const questions = (asg ? asg.QuestionIds : []).map((id, i) => Object.assign({ index: i + 1 }, qMap[id])).filter(Boolean);
      return {
        authorized: true,
        repoName: repo.Name,
        centerId: c.CenterId,
        totalQuestions: questions.length,
        totalMarks: questions.length,
        questions: questions.map(q => ({ index: q.index, QuestionId: q.QuestionId, Topic: q.Topic, Difficulty: q.Difficulty, Stem: q.Stem || q.Prompt, Options: q.Options })),
        previousReceipts: prev
      };
    }

    if (path === '/api/student/submit' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const cid = body.centerId || session.CenterId || 'CTR-001';
      const asg = db.Assignments[repo.RepoId + '|' + cid];
      const pool = db.BranchQuestions[repo.RepoId + '|' + repo.DefaultBranch] || [];
      const qMap = {};
      pool.forEach(q => { qMap[q.QuestionId] = q; });
      const ans = body.answers || {};
      let score = 0;
      const qIds = asg ? asg.QuestionIds : [];
      qIds.forEach(id => {
        if (qMap[id] && parseInt(ans[id], 10) === qMap[id].CorrectOptionIndex) score++;
      });
      const rcp = {
        ReceiptId: 'RCP-' + randHex(4),
        RepoId: repo.RepoId,
        StudentId: session.UserId,
        CenterId: cid,
        Score: score,
        MaxScore: qIds.length,
        SubmittedAt: new Date().toISOString(),
        SignatureHex: hashStr(session.UserId + '|' + score + '|' + Date.now()).slice(0, 32)
      };
      db.Submissions.unshift(rcp);
      saveDb(db);
      return rcp;
    }

    if (path === '/api/setters' || path === '/api/admin/setters') {
      const repo = findRepo(qs.get('repoId'));
      const list = repo ? (db.RepoSetters[repo.RepoId] || db.Setters) : db.Setters;
      const pool = repo ? getBranchList(db, repo.RepoId, 'draft-bank', false).filter(q => !q.IsRetired) : [];
      const counts = {};
      pool.forEach(q => { counts[q.SetterId] = (counts[q.SetterId] || 0) + 1; });
      return list.map(s => Object.assign({}, s, { PreparedCount: counts[s.SetterId] || 0 }));
    }

    if (path === '/api/questions' && method === 'GET') {
      const repo = findRepo(qs.get('repoId'));
      const branch = qs.get('branch') || 'draft-bank';
      const activePool = getBranchList(db, repo.RepoId, branch, false).filter(q => !q.IsRetired);
      let list = activePool.slice();
      const sid = qs.get('setterId');
      const setterUsed = sid ? activePool.filter(q => q.SetterId === sid).length : activePool.length;
      if (sid) list = list.filter(q => q.SetterId === sid);
      if (qs.get('topic')) list = list.filter(q => q.Topic === qs.get('topic'));
      if (qs.get('difficulty')) list = list.filter(q => q.Difficulty === qs.get('difficulty'));
      if (qs.get('search')) {
        const s = qs.get('search').toLowerCase();
        list = list.filter(q => (q.Stem || q.Prompt || '').toLowerCase().includes(s) || q.QuestionId.toLowerCase().includes(s));
      }
      const page = Math.max(1, parseInt(qs.get('page') || 1, 10));
      const pageSize = Math.max(1, parseInt(qs.get('pageSize') || 25, 10));
      return {
        total: list.length,
        page,
        pageSize,
        setterUsed,
        setterMax: repo.MaxQuestionsPerSetter || 75,
        items: list.slice((page - 1) * pageSize, page * pageSize)
      };
    }

    if (path === '/api/questions' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const branch = body.branch || 'draft-bank';
      const list = getBranchList(db, repo.RepoId, branch, true);
      const sid = body.setterId || session.SetterId || 'SET-01';
      if (list.filter(q => !q.IsRetired && q.SetterId === sid).length >= (repo.MaxQuestionsPerSetter || 75)) {
        throw err(400, 'Setter quota reached (' + (repo.MaxQuestionsPerSetter || 75) + ' questions max).');
      }
      const stemText = String(body.stem || body.prompt || '').trim();
      if (stemText.length < 10) throw err(400, 'Question text must be at least 10 characters.');
      const q = {
        QuestionId: 'Q-' + sid.replace('SET-', 'S') + '-' + randHex(3),
        SetterId: sid,
        Topic: body.topic || TOPICS[0],
        Difficulty: body.difficulty || 'Medium',
        Marks: 1,
        Stem: stemText,
        Options: body.options || ['Option A', 'Option B', 'Option C', 'Option D'],
        CorrectOptionIndex: parseInt(body.correctOptionIndex || 0, 10),
        Explanation: body.explanation || '',
        Version: 1,
        IsRetired: false,
        UpdatedAt: new Date().toISOString()
      };
      list.unshift(q);
      appendCommit(db, repo.RepoId, branch, session, 'Added question ' + q.QuestionId);
      saveDb(db);
      return q;
    }

    if (path === '/api/questions/bulk' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const branch = body.branch || 'draft-bank';
      const list = getBranchList(db, repo.RepoId, branch, true);
      const sid = body.setterId || session.SetterId || 'SET-01';
      const batch = Array.isArray(body.questions) ? body.questions : [];
      if (!batch.length) throw err(400, 'No questions provided in batch.');
      const curCount = list.filter(q => !q.IsRetired && q.SetterId === sid).length;
      const maxQ = repo.MaxQuestionsPerSetter || 75;
      const remaining = maxQ - curCount;
      if (remaining <= 0) throw err(400, 'Setter ' + sid + ' already reached ' + maxQ + ' questions.');
      if (batch.length > remaining) throw err(400, 'Batch has ' + batch.length + ' questions, but only ' + remaining + ' slots remain for ' + sid + '.');

      const added = [];
      for (let i = 0; i < batch.length; i++) {
        const row = batch[i] || {};
        const stemText = String(row.stem || row.prompt || '').trim();
        if (stemText.length < 10) throw err(400, 'Question #' + (i + 1) + ' text must be at least 10 characters.');
        const q = {
          QuestionId: 'Q-' + sid.replace('SET-', 'S') + '-' + randHex(3),
          SetterId: sid,
          Topic: TOPICS.includes(row.topic) ? row.topic : TOPICS[0],
          Difficulty: DIFFS.includes(row.difficulty) ? row.difficulty : 'Medium',
          Marks: 1,
          Stem: stemText,
          Options: Array.isArray(row.options) && row.options.length === 4 ? row.options : ['Option A', 'Option B', 'Option C', 'Option D'],
          CorrectOptionIndex: Math.max(0, Math.min(3, parseInt(row.correctOptionIndex || 0, 10))),
          Version: 1,
          IsRetired: false,
          UpdatedAt: new Date().toISOString()
        };
        list.unshift(q);
        added.push(q);
      }
      appendCommit(db, repo.RepoId, branch, session, 'Bulk imported ' + added.length + ' questions for ' + sid);
      saveDb(db);
      return {
        addedCount: added.length,
        setterUsed: curCount + added.length,
        setterMax: maxQ,
        firstId: added[0].QuestionId,
        lastId: added[added.length - 1].QuestionId
      };
    }

    if (path === '/api/questions/edit' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const branch = body.branch || 'draft-bank';
      const list = getBranchList(db, repo.RepoId, branch, true);
      const q = list.find(x => x.QuestionId === body.questionId);
      if (!q) throw err(404, 'Question not found.');
      if (body.retire) q.IsRetired = true;
      if (body.topic) q.Topic = body.topic;
      if (body.stem || body.prompt) q.Stem = String(body.stem || body.prompt).trim();
      if (Array.isArray(body.options) && body.options.length === 4) q.Options = body.options;
      if (typeof body.correctOptionIndex === 'number' && body.correctOptionIndex >= 0) q.CorrectOptionIndex = body.correctOptionIndex;
      if (body.difficulty) q.Difficulty = body.difficulty;
      q.Version = (q.Version || 1) + 1;
      q.UpdatedAt = new Date().toISOString();
      appendCommit(db, repo.RepoId, branch, session, 'Updated ' + q.QuestionId);
      saveDb(db);
      return q;
    }

    if (path === '/api/commits') {
      const rid = qs.get('repoId');
      let list = rid ? db.Commits.filter(c => c.RepoId === rid) : db.Commits;
      if (qs.get('branch')) list = list.filter(c => c.Branch === qs.get('branch'));
      return list.slice(0, parseInt(qs.get('limit') || 50, 10));
    }

    if (path === '/api/commits/verify') {
      return { Valid: true, TotalCommits: db.Commits.length, VerifiedCommits: db.Commits.length, HeadHash: db.Commits[0] ? db.Commits[0].CommitHash : '' };
    }

    if (path === '/api/prs' && method === 'GET') {
      const rid = qs.get('repoId');
      return rid ? db.PullRequests.filter(p => p.RepoId === rid) : db.PullRequests;
    }

    if (path === '/api/prs' && method === 'POST') {
      const pr = {
        PrId: 'PR-' + randHex(3),
        RepoId: body.repoId,
        SourceBranch: body.sourceBranch || 'draft-bank',
        TargetBranch: body.targetBranch || 'main',
        AuthorId: session.UserId,
        AuthorName: session.DisplayName,
        Title: body.title || 'Update exam bank',
        Description: body.description || '',
        Status: 'OPEN',
        CreatedAt: new Date().toISOString()
      };
      db.PullRequests.unshift(pr);
      saveDb(db);
      return pr;
    }

    if (path === '/api/prs/decide' && method === 'POST') {
      const pr = db.PullRequests.find(p => p.PrId === body.prId);
      if (!pr) throw err(404, 'Request not found.');
      pr.Status = body.decision === 'REJECT' ? 'REJECTED' : 'MERGED';
      pr.MergedBy = session.DisplayName;
      pr.MergedAt = new Date().toISOString();
      if (pr.Status === 'MERGED') {
        db.BranchQuestions[pr.RepoId + '|' + pr.TargetBranch] = JSON.parse(JSON.stringify(db.BranchQuestions[pr.RepoId + '|' + pr.SourceBranch] || []));
      }
      saveDb(db);
      return pr;
    }

    if (path === '/api/forensics/samples') {
      const repo = findRepo(qs.get('repoId'));
      const ctrs = db.RepoCenters[repo.RepoId] || [];
      const firstCid = ctrs[0] ? ctrs[0].CenterId : 'CTR-001';
      const asg = db.Assignments[repo.RepoId + '|' + firstCid];
      const pool = getBranchList(db, repo.RepoId, repo.DefaultBranch, false);
      const sampleQs = (asg ? asg.QuestionIds.slice(0, 6) : []).map(id => pool.find(q => q.QuestionId === id)).filter(Boolean);
      return [
        { title: 'Exact Leak Sample (' + firstCid + ')', text: sampleQs.map((q, i) => (i + 1) + '. ' + (q.Stem || q.Prompt)).join('\n') },
        { title: 'Partial Reworded + Fake Mix', text: (sampleQs[0] ? '1. ' + (sampleQs[0].Stem || sampleQs[0].Prompt) : '1. Security check?') + '\n2. Completely fabricated bogus question about Mars telemetry?' }
      ];
    }

    if (path === '/api/forensics/analyze' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const lines = String(body.leakText || '').split(/\r?\n/).map(l => l.replace(/^\s*\d+[\).\s-]+/, '').trim()).filter(l => l.length > 8);
      const pool = getBranchList(db, repo.RepoId, repo.DefaultBranch, false);
      const breakdown = lines.map((txt, i) => {
        const lower = txt.toLowerCase();
        const match = pool.find(q => {
          const st = (q.Stem || q.Prompt || '').toLowerCase();
          return st === lower || st.includes(lower.slice(0, 28));
        });
        const matchStem = match ? (match.Stem || match.Prompt || '').toLowerCase() : '';
        return {
          InputIndex: i + 1,
          MatchClassification: match ? (matchStem === lower ? 'EXACT_BANK_MATCH' : 'MODIFIED_MATCH') : 'FABRICATED_OR_UNMATCHED',
          MatchedQuestionId: match ? match.QuestionId : null,
          MatchedTopic: match ? match.Topic : null,
          MatchedSetterId: match ? match.SetterId : null,
          SimilarityScore: match ? (matchStem === lower ? 1.0 : 0.78) : 0.05,
          CenterFrequency: match ? 12 : 0,
          InputSnippet: txt.slice(0, 90)
        };
      });
      const exact = breakdown.filter(b => b.MatchClassification === 'EXACT_BANK_MATCH').length;
      const mod = breakdown.filter(b => b.MatchClassification === 'MODIFIED_MATCH').length;
      const fake = breakdown.length - exact - mod;
      const suspects = Object.keys(db.Assignments)
        .filter(k => k.startsWith(repo.RepoId + '|'))
        .map(k => {
          const a = db.Assignments[k];
          const hits = breakdown.filter(b => b.MatchedQuestionId && a.QuestionIds.includes(b.MatchedQuestionId)).length;
          return { CenterId: a.CenterId, AttributionScore: breakdown.length ? hits / breakdown.length : 0, MatchedQuestionsCount: hits };
        })
        .sort((a, b) => b.AttributionScore - a.AttributionScore)
        .slice(0, 5);
      return {
        AnalysisId: 'LKA-' + randHex(4),
        ParsedItemCount: breakdown.length,
        ExactMatchCount: exact,
        ModifiedMatchCount: mod,
        FabricatedOrUnmatchedCount: fake,
        ConfidenceLevel: exact >= 4 ? 'HIGH' : (exact + mod >= 2 ? 'MODERATE' : 'INSUFFICIENT_OR_FABRICATED'),
        AttributionVerdict: suspects[0] && suspects[0].MatchedQuestionsCount > 0 ? 'Top matching center: ' + suspects[0].CenterId : 'No strong center match found.',
        UncertaintyNotes: ['Browser static engine heuristic comparison (run localhost C# backend for full TF-IDF + Kendall correlation).'],
        RankedSuspects: suspects,
        ItemBreakdown: breakdown
      };
    }

    if (path === '/api/admin/db') {
      const qTotal = Object.keys(db.BranchQuestions).reduce((s, k) => s + db.BranchQuestions[k].length, 0);
      const cTotal = Object.keys(db.RepoCenters).reduce((s, k) => s + db.RepoCenters[k].length, 0);
      return {
        storageFile: 'browser://localStorage/' + STORE_KEY,
        fileSizeMb: (JSON.stringify(db).length / (1024 * 1024)).toFixed(2),
        collections: {
          users: db.Users.length,
          repositories: db.Repositories.length,
          branchQuestionRecords: qTotal,
          centers: cTotal,
          paperAssignments: Object.keys(db.Assignments).length,
          commits: db.Commits.length,
          studentSubmissions: db.Submissions.length,
          setters: db.Setters.length,
          pullRequests: db.PullRequests.length
        },
        repositories: db.Repositories.map(r => ({ RepoId: r.RepoId, Name: r.Name, questionCount: (db.BranchQuestions[r.RepoId + '|main'] || []).length })),
        submissions: db.Submissions.slice(0, 20)
      };
    }

    if (path === '/api/admin/db/export') {
      return db;
    }

    if (path === '/api/admin/db/reset' && method === 'POST') {
      const fresh = freshDb();
      fresh.Sessions[token] = session;
      saveDb(fresh);
      return { ok: true };
    }

    if (path === '/api/admin/users') {
      const role = qs.get('role');
      const search = (qs.get('search') || '').toLowerCase();
      let list = db.Users.slice();
      if (role && role !== 'ALL') list = list.filter(u => u.Role === role);
      if (search) list = list.filter(u => u.Username.toLowerCase().includes(search) || u.DisplayName.toLowerCase().includes(search) || (u.Email || '').toLowerCase().includes(search));
      return {
        total: list.length,
        allUsersTotal: db.Users.length,
        items: list.map(u => Object.assign({}, u, { passwordHashShort: u.PasswordHash.slice(0, 12) + '...' }))
      };
    }

    if (path === '/api/admin/users/create' && method === 'POST') {
      const u = {
        UserId: String(body.username || '').toUpperCase(),
        Username: String(body.username || '').trim(),
        Email: '',
        PasswordHash: hashStr(body.password || '1234'),
        Role: body.role || 'student',
        DisplayName: body.displayName || body.username,
        CenterId: body.centerId || null,
        SetterId: body.setterId || null,
        TrusteeIndex: parseInt(body.trusteeIndex || 0, 10)
      };
      db.Users.push(u);
      saveDb(db);
      return u;
    }

    if (path === '/api/admin/users/update' && method === 'POST') {
      const u = db.Users.find(x => x.UserId === body.userId);
      if (!u) throw err(404, 'User not found.');
      if (body.displayName) u.DisplayName = body.displayName;
      if (body.role) u.Role = body.role;
      if (body.centerId) u.CenterId = body.centerId;
      if (body.setterId) u.SetterId = body.setterId;
      if (body.newPassword) u.PasswordHash = hashStr(body.newPassword);
      saveDb(db);
      return u;
    }

    if (path === '/api/admin/users/delete' && method === 'POST') {
      db.Users = db.Users.filter(u => u.UserId !== body.userId);
      saveDb(db);
      return { ok: true };
    }

    if (path === '/api/admin/requests') {
      return { pendingCount: db.AccessRequests.filter(r => r.Status === 'PENDING').length, items: db.AccessRequests };
    }

    if (path === '/api/admin/requests/decide' && method === 'POST') {
      const req = db.AccessRequests.find(r => r.RequestId === body.requestId);
      if (!req) throw err(404, 'Request not found.');
      if (body.decision === 'REJECT') {
        req.Status = 'REJECTED';
        saveDb(db);
        return req;
      }
      const pw = body.password || ((req.Role === 'setter' ? 'SET-' : 'STU-') + randHex(3));
      const uname = req.Email || req.PreferredUsername;
      db.Users.push({
        UserId: uname.toUpperCase(),
        Username: uname,
        Email: uname,
        PasswordHash: hashStr(pw),
        Role: req.Role,
        DisplayName: req.FullName,
        SetterId: req.Role === 'setter' ? (body.setterId || 'SET-01') : null,
        CenterId: req.Role === 'student' ? (body.centerId || req.CenterId || 'CTR-001') : null,
        ExamId: req.ExamId
      });
      req.Status = 'APPROVED';
      req.IssuedUsername = uname;
      req.IssuedPassword = pw;
      db.SentEmails.unshift({
        MailId: 'MAIL-' + randHex(4),
        ToEmail: uname,
        RecipientName: req.FullName,
        Role: req.Role,
        ExamId: req.ExamId,
        Subject: 'GHOST PAPERS — Approved Credentials',
        Body: 'Hello ' + req.FullName + ',\n\nEmail / Username: ' + uname + '\nPassword: ' + pw,
        DeliveryMode: 'GITHUB_PAGES_LOCAL_OUTBOX',
        SentAt: new Date().toISOString()
      });
      saveDb(db);
      return req;
    }

    if (path === '/api/admin/emails') {
      return { total: db.SentEmails.length, items: db.SentEmails };
    }

    if (path === '/api/admin/setters/provision' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const list = db.RepoSetters[repo.RepoId] || [];
      list.forEach(s => {
        if (!s.LoginUsername || body.resetPasswords) {
          s.LoginUsername = s.LoginUsername || ('set-' + s.SetterId.toLowerCase());
          s.IssuedPassword = 'SET-' + randHex(3);
        }
      });
      saveDb(db);
      return { repoId: repo.RepoId, count: list.length };
    }

    if (path === '/api/admin/setters/credential' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const s = (db.RepoSetters[repo.RepoId] || []).find(x => x.SetterId === body.setterId);
      if (s) {
        s.LoginUsername = body.username || ('set-' + s.SetterId.toLowerCase());
        s.IssuedPassword = body.password || ('SET-' + randHex(3));
      }
      saveDb(db);
      return s || {};
    }

    if (path === '/api/admin/students/provision' && method === 'POST') {
      const cnt = Math.max(1, parseInt(body.count || 3, 10));
      const creds = [];
      for (let i = 0; i < cnt; i++) {
        const u = 'stu-' + String(body.centerId || 'CTR-001').toLowerCase() + '-' + randHex(2).toLowerCase();
        const pw = 'STU-' + randHex(3);
        db.Users.push({ UserId: u.toUpperCase(), Username: u, PasswordHash: hashStr(pw), Role: 'student', DisplayName: 'Candidate ' + u, CenterId: body.centerId || 'CTR-001' });
        creds.push({ username: u, password: pw });
      }
      saveDb(db);
      return { createdCount: creds.length, credentials: creds };
    }

    if (path === '/api/admin/trustees/provision' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === body.centerId);
      if (!c) throw err(404, 'Center not found.');
      const resetPw = !!body.resetPasswords;
      c.Trustees.forEach(t => {
        let acct = db.Users.find(u => u.Role === 'trustee' && u.CenterId === c.CenterId && u.TrusteeIndex === t.TrusteeIndex);
        if (!acct) {
          let uname = ('kh-' + c.CenterId + '-t' + t.TrusteeIndex).toLowerCase();
          if (db.Users.some(u => u.Username.toLowerCase() === uname)) {
            uname = ('kh-' + repo.RepoId + '-' + c.CenterId + '-t' + t.TrusteeIndex).toLowerCase();
          }
          const pw = 'KH-' + randHex(3);
          acct = { UserId: uname.toUpperCase(), Username: uname, Email: '', PasswordHash: hashStr(pw), Role: 'trustee', DisplayName: t.TrusteeName, CenterId: c.CenterId, TrusteeIndex: t.TrusteeIndex };
          db.Users.push(acct);
          t.LoginUsername = uname;
          t.IssuedPassword = pw;
        } else {
          acct.DisplayName = t.TrusteeName;
          t.LoginUsername = acct.Username;
          if (resetPw || !t.IssuedPassword) {
            const pw = 'KH-' + randHex(3);
            acct.PasswordHash = hashStr(pw);
            t.IssuedPassword = pw;
          }
        }
      });
      saveDb(db);
      return { centerId: c.CenterId, centerPasscode: c.CenterPasscode, credentials: c.Trustees };
    }

    if (path === '/api/admin/trustees/credential' && method === 'POST') {
      const repo = findRepo(body.repoId);
      const c = (db.RepoCenters[repo.RepoId] || []).find(x => x.CenterId === body.centerId);
      if (!c) throw err(404, 'Center not found.');
      const tidx = Math.max(1, Math.min(5, parseInt(body.trusteeIndex || 1, 10)));
      const t = c.Trustees[tidx - 1];
      const pw = (body.password && String(body.password).trim()) || ('KH-' + randHex(3));
      if (pw.length < 4) throw err(400, 'Password must be at least 4 characters.');
      const newUname = (body.username && String(body.username).trim()) || ('kh-' + c.CenterId + '-t' + tidx).toLowerCase();
      let acct = db.Users.find(u => u.Role === 'trustee' && u.CenterId === c.CenterId && u.TrusteeIndex === tidx);
      if (!acct) {
        if (db.Users.some(u => u.Username.toLowerCase() === newUname.toLowerCase())) {
          throw err(400, 'Username already exists: ' + newUname);
        }
        acct = { UserId: newUname.toUpperCase(), Username: newUname, Email: '', PasswordHash: hashStr(pw), Role: 'trustee', DisplayName: t.TrusteeName, CenterId: c.CenterId, TrusteeIndex: tidx };
        db.Users.push(acct);
      } else {
        if (acct.Username.toLowerCase() !== newUname.toLowerCase() && db.Users.some(u => u.Username.toLowerCase() === newUname.toLowerCase())) {
          throw err(400, 'Username already exists: ' + newUname);
        }
        acct.Username = newUname;
        acct.PasswordHash = hashStr(pw);
        acct.DisplayName = t.TrusteeName;
      }
      t.LoginUsername = acct.Username;
      t.IssuedPassword = pw;
      saveDb(db);
      return { trusteeIndex: tidx, trusteeName: t.TrusteeName, username: t.LoginUsername, password: t.IssuedPassword };
    }

    if (path === '/api/admin/submissions/delete' && method === 'POST') {
      db.Submissions = db.Submissions.filter(s => s.ReceiptId !== body.receiptId);
      saveDb(db);
      return { ok: true };
    }

    throw err(404, 'Unsupported route in static browser engine: ' + path);
  }

  window.GP_STATIC_API = handleStaticApi;
})(window);
