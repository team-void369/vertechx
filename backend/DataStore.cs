using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GhostPapers
{
    public class PersistedState
    {
        public List<SetterProfile> Setters { get; set; }
        public List<ExamRepository> Repositories { get; set; }
        // Key: repoId|branch -> list of QuestionItem
        public Dictionary<string, List<QuestionItem>> BranchQuestions { get; set; }
        public List<CommitRecord> Commits { get; set; }
        public List<PullRequestRecord> PullRequests { get; set; }
        public List<ExamCenter> Centers { get; set; }
        public Dictionary<string, List<ExamCenter>> RepoCenters { get; set; }
        public Dictionary<string, List<SetterProfile>> RepoSetters { get; set; }
        // Key: repoId|centerId -> CenterPaperAssignment
        public Dictionary<string, CenterPaperAssignment> Assignments { get; set; }
        // Key: repoId|centerId -> List of submitted share tokens (in-memory/persisted partial quorum)
        public Dictionary<string, List<string>> SubmittedShareTokens { get; set; }
        public List<StudentSubmission> Submissions { get; set; }
        public List<UserAccount> Users { get; set; }
        public List<AccessRequestRecord> AccessRequests { get; set; }
        public List<EmailDispatchRecord> SentEmails { get; set; }
    }

    public class ChainVerificationResult
    {
        public bool Valid { get; set; }
        public int TotalCommits { get; set; }
        public int VerifiedCommits { get; set; }
        public string HeadHash { get; set; }
        public string BrokenAtCommitHash { get; set; }
        public string Message { get; set; }
    }

    public class DataStore
    {
        private readonly object _sync = new object();
        private readonly string _dataFilePath;
        private readonly JavaScriptSerializer _ser;
        private PersistedState _state;

        public DataStore(string dataDir)
        {
            if (!Directory.Exists(dataDir)) Directory.CreateDirectory(dataDir);
            _dataFilePath = Path.Combine(dataDir, "ghostpapers_state.json");
            _ser = new JavaScriptSerializer();
            _ser.MaxJsonLength = 134217728; // 128 MB
            LoadOrSeed();
        }

        private static long UnixNow()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        private void LoadOrSeed()
        {
            lock (_sync)
            {
                if (File.Exists(_dataFilePath))
                {
                    try
                    {
                        string json = File.ReadAllText(_dataFilePath, Encoding.UTF8);
                        var loaded = _ser.Deserialize<PersistedState>(json);
                        if (loaded != null && loaded.Repositories != null && loaded.Users != null)
                        {
                            if (loaded.RepoCenters == null) loaded.RepoCenters = new Dictionary<string, List<ExamCenter>>();
                            if (loaded.RepoSetters == null) loaded.RepoSetters = new Dictionary<string, List<SetterProfile>>();
                            if (loaded.Centers == null) loaded.Centers = new List<ExamCenter>();
                            if (loaded.AccessRequests == null) loaded.AccessRequests = new List<AccessRequestRecord>();
                            if (loaded.SentEmails == null) loaded.SentEmails = new List<EmailDispatchRecord>();
                            // Remove legacy seeded "Prof. ..." names from setters and seeded setter accounts
                            if (loaded.Setters != null)
                            {
                                for (int si = 0; si < loaded.Setters.Count; si++)
                                {
                                    if (loaded.Setters[si].Name != null && loaded.Setters[si].Name.StartsWith("Prof. "))
                                    {
                                        loaded.Setters[si].Name = "Setter " + (si + 1);
                                    }
                                }
                            }
                            if (loaded.RepoSetters != null)
                            {
                                foreach (var kvp in loaded.RepoSetters)
                                {
                                    if (kvp.Value == null) continue;
                                    for (int si = 0; si < kvp.Value.Count; si++)
                                    {
                                        if (kvp.Value[si].Name != null && kvp.Value[si].Name.StartsWith("Prof. "))
                                        {
                                            kvp.Value[si].Name = "Setter " + (si + 1);
                                        }
                                    }
                                }
                            }
                            if (loaded.Users != null)
                            {
                                foreach (var u in loaded.Users)
                                {
                                    if (u.Role == "setter" && u.DisplayName != null && u.DisplayName.StartsWith("Prof. "))
                                    {
                                        u.DisplayName = string.IsNullOrWhiteSpace(u.SetterId) ? u.Username : u.SetterId;
                                    }
                                }
                            }
                            _state = loaded;
                            return;
                        }
                    }
                    catch { }
                }

                SeedFresh();
                SaveUnsafe();
            }
        }

        public void ResetToFreshSeed()
        {
            lock (_sync)
            {
                SeedFresh();
                SaveUnsafe();
            }
        }

        private void SeedFresh()
        {
            var defaultSetters = QuestionSeeder.CreateSetters(40, 75);
            var commits = new List<CommitRecord>();

            // Start with 0 exam repositories so Organiser dashboard begins empty like GitHub
            var users = new List<UserAccount>
            {
                new UserAccount { UserId = "ORG-01", Username = "organiser", PasswordHash = CryptoEngine.Sha256Hex("ghost-org-2026"), Role = "organiser", DisplayName = "Dr. Rhea Krishnan (Chief Exam Organiser)" },
                new UserAccount { UserId = "SET-01", Username = "setter1", PasswordHash = CryptoEngine.Sha256Hex("ghost-set-2026"), Role = "setter", DisplayName = defaultSetters[0].Name, SetterId = "SET-01" },
                new UserAccount { UserId = "SET-02", Username = "setter2", PasswordHash = CryptoEngine.Sha256Hex("ghost-set-2026"), Role = "setter", DisplayName = defaultSetters[1].Name, SetterId = "SET-02" },
                new UserAccount { UserId = "TRU-001", Username = "trustee", PasswordHash = CryptoEngine.Sha256Hex("ghost-trust-2026"), Role = "trustee", DisplayName = "Trustee Portal (CTR-001)", CenterId = "CTR-001", TrusteeIndex = 1 },
                new UserAccount { UserId = "TRU-401", Username = "trustee-offline", PasswordHash = CryptoEngine.Sha256Hex("ghost-trust-2026"), Role = "trustee", DisplayName = "Trustee Portal (CTR-401)", CenterId = "CTR-401", TrusteeIndex = 1 },
                new UserAccount { UserId = "STU-00101", Username = "student1", PasswordHash = CryptoEngine.Sha256Hex("ghost-stu-2026"), Role = "student", DisplayName = "Aiden Kapoor (Candidate)", CenterId = "CTR-001", StudentRoll = "STU-00101" },
                new UserAccount { UserId = "STU-40101", Username = "student-offline", PasswordHash = CryptoEngine.Sha256Hex("ghost-stu-2026"), Role = "student", DisplayName = "Maya Deshmukh (Offline Candidate)", CenterId = "CTR-401", StudentRoll = "STU-40101" }
            };

            _state = new PersistedState
            {
                Setters = defaultSetters,
                Repositories = new List<ExamRepository>(),
                BranchQuestions = new Dictionary<string, List<QuestionItem>>(),
                Commits = commits,
                PullRequests = new List<PullRequestRecord>(),
                Centers = new List<ExamCenter>(),
                RepoCenters = new Dictionary<string, List<ExamCenter>>(),
                RepoSetters = new Dictionary<string, List<SetterProfile>>(),
                Assignments = new Dictionary<string, CenterPaperAssignment>(),
                SubmittedShareTokens = new Dictionary<string, List<string>>(),
                Submissions = new List<StudentSubmission>(),
                Users = users,
                AccessRequests = new List<AccessRequestRecord>(),
                SentEmails = new List<EmailDispatchRecord>()
            };
        }

        private List<ExamCenter> GetRepoCentersUnsafe(string repoId)
        {
            List<ExamCenter> list;
            if (!string.IsNullOrWhiteSpace(repoId) && _state.RepoCenters != null && _state.RepoCenters.TryGetValue(repoId, out list) && list != null)
            {
                return list;
            }
            return _state.Centers ?? new List<ExamCenter>();
        }

        private List<SetterProfile> GetRepoSettersUnsafe(string repoId)
        {
            List<SetterProfile> list;
            if (!string.IsNullOrWhiteSpace(repoId) && _state.RepoSetters != null && _state.RepoSetters.TryGetValue(repoId, out list) && list != null)
            {
                return list;
            }
            return _state.Setters ?? new List<SetterProfile>();
        }

        private bool CenterExistsAnywhereUnsafe(string centerId)
        {
            if (string.IsNullOrWhiteSpace(centerId)) return false;
            if (_state.Repositories.Count == 0)
            {
                return System.Text.RegularExpressions.Regex.IsMatch(centerId.Trim().ToUpperInvariant(), @"^CTR-\d{3,4}$");
            }
            foreach (var r in _state.Repositories)
            {
                if (GetRepoCentersUnsafe(r.RepoId).Any(c => c.CenterId == centerId)) return true;
            }
            return false;
        }

        private static string BranchKey(string repoId, string branch)
        {
            return repoId + "|" + branch;
        }

        private static string AssignKey(string repoId, string centerId)
        {
            return repoId + "|" + centerId;
        }

        private void AppendCommitInternal(
            List<CommitRecord> commits,
            string repoId,
            string branch,
            string authorId,
            string authorName,
            string authorRole,
            string message,
            List<DiffEntry> diffs)
        {
            string parentHash = commits.Count > 0 ? commits[commits.Count - 1].CommitHash : new string('0', 64);
            string ts = DateTime.UtcNow.ToString("o");
            string canonicalDiff = _ser.Serialize(diffs ?? new List<DiffEntry>());
            string commitInput = parentHash + "|" + repoId + "|" + branch + "|" + authorId + "|" + ts + "|" + message + "|" + canonicalDiff;
            string hash = CryptoEngine.Sha256Hex(commitInput);
            commits.Add(new CommitRecord
            {
                Seq = commits.Count + 1,
                CommitHash = hash,
                ParentHash = parentHash,
                RepoId = repoId,
                Branch = branch,
                AuthorId = authorId,
                AuthorName = authorName,
                AuthorRole = authorRole,
                Timestamp = ts,
                Message = message,
                Diffs = diffs ?? new List<DiffEntry>()
            });
        }

        private void SaveUnsafe()
        {
            string tmp = _dataFilePath + ".tmp";
            string json = _ser.Serialize(_state);
            File.WriteAllText(tmp, json, Encoding.UTF8);
            if (File.Exists(_dataFilePath)) File.Delete(_dataFilePath);
            File.Move(tmp, _dataFilePath);
        }

        public SessionInfo Authenticate(string role, string username, string password, string setterId, string centerId, bool demoQuickLogin)
        {
            lock (_sync)
            {
                long exp = UnixNow() + 12 * 3600;
                UserAccount matched = null;

                if (demoQuickLogin)
                {
                    if (role == "organiser") matched = _state.Users.FirstOrDefault(u => u.Role == "organiser");
                    else if (role == "setter")
                    {
                        string sid = string.IsNullOrWhiteSpace(setterId) ? "SET-01" : setterId.Trim().ToUpperInvariant();
                        var sp = _state.Setters.FirstOrDefault(s => s.SetterId == sid);
                        if (sp != null)
                        {
                            matched = new UserAccount { UserId = sp.SetterId, Role = "setter", DisplayName = sp.Name, SetterId = sp.SetterId };
                        }
                    }
                    else if (role == "trustee")
                    {
                        string cid = string.IsNullOrWhiteSpace(centerId) ? "CTR-001" : centerId.Trim().ToUpperInvariant();
                        var repoCenters = _state.Repositories.Count > 0 ? GetRepoCentersUnsafe(_state.Repositories[0].RepoId) : new List<ExamCenter>();
                        var ctr = repoCenters.FirstOrDefault(c => c.CenterId == cid);
                        if (ctr != null)
                        {
                            matched = new UserAccount { UserId = "TRU-" + cid, Role = "trustee", DisplayName = "Release Trustee Desk (" + cid + " • " + ctr.ConnectivityMode + ")", CenterId = cid, TrusteeIndex = 1 };
                        }
                    }
                    else if (role == "student")
                    {
                        string cid = string.IsNullOrWhiteSpace(centerId) ? "CTR-001" : centerId.Trim().ToUpperInvariant();
                        var repoCenters = _state.Repositories.Count > 0 ? GetRepoCentersUnsafe(_state.Repositories[0].RepoId) : new List<ExamCenter>();
                        var ctr = repoCenters.FirstOrDefault(c => c.CenterId == cid);
                        if (ctr != null)
                        {
                            string roll = string.IsNullOrWhiteSpace(username) ? ("STU-" + cid.Replace("CTR-", "") + "01") : username.Trim().ToUpperInvariant();
                            matched = new UserAccount { UserId = roll, Role = "student", DisplayName = "Candidate " + roll + " (" + cid + ")", CenterId = cid, StudentRoll = roll };
                        }
                    }
                }
                else
                {
                    string pwHash = CryptoEngine.Sha256Hex(password ?? "");
                    string ident = (username ?? "").Trim();
                    matched = _state.Users.FirstOrDefault(u =>
                        (string.IsNullOrWhiteSpace(role) || u.Role == role) &&
                        (string.Equals(u.Username, ident, StringComparison.OrdinalIgnoreCase) ||
                         (!string.IsNullOrWhiteSpace(u.Email) && string.Equals(u.Email, ident, StringComparison.OrdinalIgnoreCase))) &&
                        CryptoEngine.ConstantTimeEqualsHex(u.PasswordHash, pwHash));
                }

                if (matched == null) return null;

                var sess = new SessionInfo
                {
                    UserId = matched.UserId,
                    Role = matched.Role,
                    DisplayName = matched.DisplayName,
                    SetterId = matched.SetterId,
                    CenterId = matched.CenterId,
                    ExamId = matched.ExamId,
                    TrusteeIndex = matched.TrusteeIndex,
                    ExpiresUnix = exp
                };
                string tokenJson = _ser.Serialize(sess);
                sess.Token = CryptoEngine.SignSessionToken(tokenJson);
                return sess;
            }
        }

        public SessionInfo ValidateToken(string token)
        {
            string json = CryptoEngine.VerifySessionToken(token);
            if (json == null) return null;
            try
            {
                var sess = _ser.Deserialize<SessionInfo>(json);
                if (sess == null || sess.ExpiresUnix < UnixNow()) return null;
                sess.Token = token;
                return sess;
            }
            catch
            {
                return null;
            }
        }

        public SessionInfo RegisterAccount(string role, string username, string password, string displayName, string centerId, string setterId)
        {
            lock (_sync)
            {
                string uname = (username ?? "").Trim();
                if (uname.Length < 3) throw new ArgumentException("Username must be at least 3 characters.");
                if (string.IsNullOrWhiteSpace(password) || password.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");
                if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException("Username already exists.");
                }
                string cleanRole = (role ?? "organiser").Trim().ToLowerInvariant();
                if (cleanRole != "organiser")
                {
                    throw new UnauthorizedAccessException("Question Setters, Students, and Key Holders cannot self-register directly. Please submit an approval request or sign in with credentials provided by your Exam Organiser.");
                }
                string effRole = "organiser";

                string cid = null;
                string sid = null;

                var acct = new UserAccount
                {
                    UserId = uname.ToUpperInvariant(),
                    Username = uname,
                    PasswordHash = CryptoEngine.Sha256Hex(password),
                    Role = effRole,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? uname : displayName.Trim(),
                    SetterId = sid,
                    CenterId = cid,
                    TrusteeIndex = effRole == "trustee" ? 1 : 0,
                    StudentRoll = effRole == "student" ? uname.ToUpperInvariant() : null
                };
                _state.Users.Add(acct);
                SaveUnsafe();

                long exp = UnixNow() + 12 * 3600;
                var sess = new SessionInfo
                {
                    UserId = acct.UserId,
                    Role = acct.Role,
                    DisplayName = acct.DisplayName,
                    SetterId = acct.SetterId,
                    CenterId = acct.CenterId,
                    TrusteeIndex = acct.TrusteeIndex,
                    ExpiresUnix = exp
                };
                sess.Token = CryptoEngine.SignSessionToken(_ser.Serialize(sess));
                return sess;
            }
        }

        public SessionInfo UpdateProfile(string displayName, string newPassword, string centerId, SessionInfo actor)
        {
            lock (_sync)
            {
                string newName = string.IsNullOrWhiteSpace(displayName) ? actor.DisplayName : displayName.Trim();
                string newCid = actor.CenterId;
                if (!string.IsNullOrWhiteSpace(centerId) && (actor.Role == "student" || actor.Role == "trustee"))
                {
                    string cleanCid = centerId.Trim().ToUpperInvariant();
                    if (!CenterExistsAnywhereUnsafe(cleanCid)) throw new ArgumentException("Unknown Center ID: " + cleanCid);
                    newCid = cleanCid;
                }

                var acct = _state.Users.FirstOrDefault(u => u.UserId == actor.UserId);
                if (acct != null)
                {
                    acct.DisplayName = newName;
                    if (!string.IsNullOrWhiteSpace(newCid)) acct.CenterId = newCid;
                    if (!string.IsNullOrWhiteSpace(newPassword))
                    {
                        if (newPassword.Length < 4) throw new ArgumentException("New password must be at least 4 characters.");
                        acct.PasswordHash = CryptoEngine.Sha256Hex(newPassword);
                    }
                    SaveUnsafe();
                }

                var updated = new SessionInfo
                {
                    UserId = actor.UserId,
                    Role = actor.Role,
                    DisplayName = newName,
                    SetterId = actor.SetterId,
                    CenterId = newCid,
                    TrusteeIndex = actor.TrusteeIndex,
                    ExpiresUnix = actor.ExpiresUnix
                };
                updated.Token = CryptoEngine.SignSessionToken(_ser.Serialize(updated));
                return updated;
            }
        }

        public object GetOverview(string repoId)
        {
            lock (_sync)
            {
                long nowUnix = UnixNow();
                int pendingReqs = _state.AccessRequests != null ? _state.AccessRequests.Count(r => r.Status == "PENDING") : 0;
                if (_state.Repositories.Count == 0)
                {
                    return new
                    {
                        hasRepositories = false,
                        repository = (ExamRepository)null,
                        repositories = new object[0],
                        nowUnix = nowUnix,
                        withinReleaseWindow = false,
                        pendingAccessRequests = pendingReqs,
                        metrics = (object)null,
                        chainVerification = VerifyCommitChainUnsafe()
                    };
                }

                var repo = GetRepoUnsafe(repoId);
                string bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                var pool = _state.BranchQuestions.ContainsKey(bKey) ? _state.BranchQuestions[bKey] : new List<QuestionItem>();
                int activePool = pool.Count(q => !q.IsRetired);

                int tCount = repo.TopicCount > 0 ? Math.Min(PaperEngine.Topics.Length, repo.TopicCount) : PaperEngine.Topics.Length;
                var topicCounts = new Dictionary<string, int>();
                for (int t = 0; t < tCount; t++) topicCounts[PaperEngine.Topics[t]] = 0;
                var diffCounts = new Dictionary<string, int> { { "Easy", 0 }, { "Medium", 0 }, { "Hard", 0 } };
                foreach (var q in pool)
                {
                    if (q.IsRetired) continue;
                    if (topicCounts.ContainsKey(q.Topic)) topicCounts[q.Topic]++;
                    if (diffCounts.ContainsKey(q.Difficulty)) diffCounts[q.Difficulty]++;
                }

                var centers = GetRepoCentersUnsafe(repo.RepoId);
                var setters = GetRepoSettersUnsafe(repo.RepoId);
                int releasedOnline = centers.Count(c => c.ConnectivityMode == "ONLINE" && c.LockStatus == "RELEASED");
                int releasedOffline = centers.Count(c => c.ConnectivityMode == "OFFLINE" && c.LockStatus == "RELEASED");
                int partialQuorum = centers.Count(c => c.LockStatus == "QUORUM_PARTIAL");
                int locked = centers.Count(c => c.LockStatus == "LOCKED");

                return new
                {
                    hasRepositories = true,
                    repository = repo,
                    repositories = _state.Repositories.Select(r => new { r.RepoId, r.Name, r.LockState, r.DefaultBranch, r.Branches }).ToList(),
                    nowUnix = nowUnix,
                    withinReleaseWindow = (nowUnix >= repo.ReleaseWindowStartUnix && nowUnix <= repo.ReleaseWindowEndUnix),
                    pendingAccessRequests = pendingReqs,
                    metrics = new
                    {
                        totalSetters = setters.Count,
                        totalPoolQuestions = activePool,
                        topicCount = tCount,
                        topicCounts = topicCounts,
                        difficultyCounts = diffCounts,
                        totalCenters = centers.Count,
                        onlineCenters = centers.Count(c => c.ConnectivityMode == "ONLINE"),
                        offlineCenters = centers.Count(c => c.ConnectivityMode == "OFFLINE"),
                        releasedOnline = releasedOnline,
                        releasedOffline = releasedOffline,
                        partialQuorum = partialQuorum,
                        lockedCenters = locked,
                        totalCommits = _state.Commits.Count(c => c.RepoId == repo.RepoId),
                        openPullRequests = _state.PullRequests.Count(p => p.RepoId == repo.RepoId && p.Status == "OPEN"),
                        studentSubmissions = _state.Submissions.Count(s => s.RepoId == repo.RepoId),
                        targetPoolQuestions = repo.SetterCount * repo.MaxQuestionsPerSetter,
                        activeSetterContributors = pool.Where(x => !x.IsRetired).Select(x => x.SetterId).Distinct().Count()
                    },
                    chainVerification = VerifyCommitChainUnsafe()
                };
            }
        }

        private ExamRepository GetRepoUnsafe(string repoId)
        {
            if (_state.Repositories.Count == 0)
            {
                throw new InvalidOperationException("No exam repository has been created yet.");
            }
            if (!string.IsNullOrWhiteSpace(repoId))
            {
                var found = _state.Repositories.FirstOrDefault(r => r.RepoId == repoId);
                if (found != null) return found;
            }
            return _state.Repositories[0];
        }

        public object GetAdminSettersWithCounts(string repoId)
        {
            lock (_sync)
            {
                var setters = GetSetters(repoId);
                Dictionary<string, int> counts = new Dictionary<string, int>();
                if (_state.Repositories.Count > 0)
                {
                    var repo = GetRepoUnsafe(repoId);
                    string bKey = BranchKey(repo.RepoId, "draft-bank");
                    if (!_state.BranchQuestions.ContainsKey(bKey)) bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                    var pool = _state.BranchQuestions.ContainsKey(bKey) ? _state.BranchQuestions[bKey] : new List<QuestionItem>();
                    foreach (var q in pool)
                    {
                        if (q.IsRetired || string.IsNullOrEmpty(q.SetterId)) continue;
                        int prev = 0;
                        counts.TryGetValue(q.SetterId, out prev);
                        counts[q.SetterId] = prev + 1;
                    }
                }
                return setters.Select(s => {
                    int cnt = 0;
                    counts.TryGetValue(s.SetterId, out cnt);
                    return new {
                        s.SetterId,
                        s.Name,
                        s.Institution,
                        s.Specialty,
                        s.MaxQuestions,
                        s.LoginUsername,
                        s.IssuedPassword,
                        PreparedCount = cnt
                    };
                }).ToList();
            }
        }

        public List<SetterProfile> GetSetters(string repoId)
        {
            lock (_sync)
            {
                if (!string.IsNullOrWhiteSpace(repoId) && _state.RepoSetters != null && _state.RepoSetters.ContainsKey(repoId))
                {
                    return _state.RepoSetters[repoId].ToList();
                }
                if (_state.Repositories.Count > 0)
                {
                    return GetRepoSettersUnsafe(_state.Repositories[0].RepoId).ToList();
                }
                return _state.Setters.ToList();
            }
        }

        public ExamRepository CreateRepository(
            string repoId,
            string name,
            string description,
            int durationMinutes,
            int totalCenters,
            int onlineCenters,
            int offlineCenters,
            int questionsPerPaper,
            int topicCount,
            int setterCount,
            int maxQuestionsPerSetter,
            int maxFromSameSetterInPaper,
            string examAccessCode,
            bool seedInitialPool,
            bool autoGeneratePapers,
            SessionInfo actor)
        {
            lock (_sync)
            {
                string cleanId = string.IsNullOrWhiteSpace(repoId)
                    ? ("EXAM-" + DateTime.UtcNow.ToString("yyyyMMddHHmm"))
                    : repoId.Trim().ToUpperInvariant().Replace(" ", "-");
                if (_state.Repositories.Any(r => r.RepoId == cleanId))
                {
                    throw new InvalidOperationException("Repository ID already exists: " + cleanId);
                }

                int totC = totalCenters > 0 ? totalCenters : 500;
                int onC = onlineCenters >= 0 ? onlineCenters : (int)Math.Round(totC * 0.8);
                int offC = offlineCenters >= 0 ? offlineCenters : (totC - onC);
                if (onC + offC != totC)
                {
                    throw new ArgumentException(string.Format("Online centers ({0}) + Offline centers ({1}) must equal Total centers ({2}).", onC, offC, totC));
                }
                if (totC < 1 || totC > 2000) throw new ArgumentException("Total centers must be between 1 and 2000.");

                int tCount = topicCount > 0 ? Math.Min(PaperEngine.Topics.Length, topicCount) : 10;
                int qPerPaper = questionsPerPaper > 0 ? questionsPerPaper : 90;
                if (qPerPaper < tCount || qPerPaper > 500) throw new ArgumentException("Questions per paper must be between " + tCount + " and 500.");

                int sCount = setterCount > 0 ? setterCount : 40;
                if (sCount < 1 || sCount > 200) throw new ArgumentException("Number of question setters must be between 1 and 200.");

                int maxPerSetterBank = maxQuestionsPerSetter > 0 ? maxQuestionsPerSetter : 75;
                int maxSameSetterPaper = maxFromSameSetterInPaper > 0 ? maxFromSameSetterInPaper : 6;
                if (maxSameSetterPaper < 1 || maxSameSetterPaper > qPerPaper) throw new ArgumentException("Max questions from same setter per paper must be between 1 and " + qPerPaper + ".");

                var repoSetters = QuestionSeeder.CreateSetters(sCount, maxPerSetterBank);
                string accessKey = string.IsNullOrWhiteSpace(examAccessCode) ? cleanId : examAccessCode.Trim();
                var repoCenters = QuestionSeeder.CreateCenters(onC, offC, accessKey);

                long nowUnix = UnixNow();
                var repo = new ExamRepository
                {
                    RepoId = cleanId,
                    Name = string.IsNullOrWhiteSpace(name) ? cleanId : name.Trim(),
                    Description = string.IsNullOrWhiteSpace(description) ? "Exam paper repository" : description.Trim(),
                    LockState = "UNLOCKED_DRAFT",
                    Branches = new List<string> { "main", "draft-bank", "verified-pool", "release-candidate" },
                    DefaultBranch = seedInitialPool ? "main" : "draft-bank",
                    ReleaseWindowStartUnix = nowUnix - 3600,
                    ReleaseWindowEndUnix = nowUnix + 6 * 3600,
                    DurationMinutes = durationMinutes > 0 ? durationMinutes : 120,
                    TotalCenters = totC,
                    OnlineCenters = onC,
                    OfflineCenters = offC,
                    QuestionsPerPaper = qPerPaper,
                    TopicCount = tCount,
                    SetterCount = sCount,
                    MaxQuestionsPerSetter = maxPerSetterBank,
                    MaxFromSameSetterInPaper = maxSameSetterPaper,
                    ExamAccessCode = accessKey,
                    SeededInitialPool = seedInitialPool,
                    CollaboratorSetterIds = repoSetters.Select(s => s.SetterId).ToList(),
                    CreatedAt = DateTime.UtcNow.ToString("o")
                };

                _state.Repositories.Add(repo);
                _state.RepoCenters[cleanId] = repoCenters;
                _state.RepoSetters[cleanId] = repoSetters;

                if (seedInitialPool)
                {
                    var seededQs = QuestionSeeder.CreateSeededQuestions(cleanId, "main", repoSetters, tCount, maxPerSetterBank);
                    _state.BranchQuestions[BranchKey(cleanId, "main")] = seededQs;
                    _state.BranchQuestions[BranchKey(cleanId, "verified-pool")] = seededQs.Select(q => q.Clone("verified-pool")).ToList();
                    _state.BranchQuestions[BranchKey(cleanId, "release-candidate")] = seededQs.Select(q => q.Clone("release-candidate")).ToList();
                    _state.BranchQuestions[BranchKey(cleanId, "draft-bank")] = seededQs.Select(q => q.Clone("draft-bank")).ToList();
                }
                else
                {
                    foreach (var b in repo.Branches)
                    {
                        _state.BranchQuestions[BranchKey(cleanId, b)] = new List<QuestionItem>();
                    }
                }

                AppendCommitInternal(_state.Commits, cleanId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    string.Format("Created exam repository {0} ({1} centers: {2} online/{3} offline, {4} Qs/paper, {5} setters)",
                        cleanId, totC, onC, offC, qPerPaper, sCount),
                    new List<DiffEntry> {
                        new DiffEntry {
                            QuestionId = "REPO-INIT", Action = "ADD", Topic = "System",
                            Summary = string.Format("Configured {0} centers, {1} Qs/paper across {2} topics, {3} setters", totC, qPerPaper, tCount, sCount),
                            BeforeJson = "{}",
                            AfterJson = _ser.Serialize(new { repo.RepoId, repo.Name, totC, onC, offC, qPerPaper, tCount, sCount, maxPerSetterBank, maxSameSetterPaper })
                        }
                    });

                if (seedInitialPool && autoGeneratePapers)
                {
                    var mainPool = _state.BranchQuestions[BranchKey(cleanId, "main")];
                    Dictionary<string, CenterPaperAssignment> genAssigns;
                    GenerationReport genReport;
                    string genSeed = "GHOST-SEED-" + cleanId;
                    PaperEngine.GenerateAllCenters(repo, "main", mainPool, repoCenters, genSeed, out genAssigns, out genReport);
                    if (genReport.Diagnostics.Status != "INFEASIBLE")
                    {
                        foreach (var kv in genAssigns)
                        {
                            _state.Assignments[AssignKey(cleanId, kv.Key)] = kv.Value;
                            _state.SubmittedShareTokens[AssignKey(cleanId, kv.Key)] = new List<string>();
                        }
                        repo.LockState = "RELEASE_ACTIVE";
                        repo.LastGeneratedAt = genReport.GeneratedAt;
                        repo.LastGenerationReport = genReport;
                        AppendCommitInternal(_state.Commits, cleanId, "release-candidate", actor.UserId, actor.DisplayName, actor.Role,
                            "Generated & sealed " + genReport.Diagnostics.TotalCentersGenerated + " center papers",
                            new List<DiffEntry> {
                                new DiffEntry { QuestionId = "ENGINE-INIT", Action = "MERGE", Topic = "Paper Engine", Summary = "Sealed " + genReport.Diagnostics.TotalCentersGenerated + " papers (" + genReport.Diagnostics.Status + ")", BeforeJson = "{}", AfterJson = _ser.Serialize(genReport.Diagnostics) }
                            });
                    }
                }

                SaveUnsafe();
                return repo;
            }
        }

        public object DeleteRepository(string repoId, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = _state.Repositories.FirstOrDefault(r => r.RepoId == repoId);
                if (repo == null)
                {
                    throw new KeyNotFoundException("Exam repository not found: " + repoId);
                }

                _state.Repositories.Remove(repo);
                if (_state.RepoCenters != null) _state.RepoCenters.Remove(repo.RepoId);
                if (_state.RepoSetters != null) _state.RepoSetters.Remove(repo.RepoId);

                string prefix = repo.RepoId + "|";
                var qKeys = _state.BranchQuestions.Keys.Where(k => k.StartsWith(prefix)).ToList();
                for (int i = 0; i < qKeys.Count; i++) _state.BranchQuestions.Remove(qKeys[i]);

                var aKeys = _state.Assignments.Keys.Where(k => k.StartsWith(prefix)).ToList();
                for (int i = 0; i < aKeys.Count; i++) _state.Assignments.Remove(aKeys[i]);

                var sKeys = _state.SubmittedShareTokens.Keys.Where(k => k.StartsWith(prefix)).ToList();
                for (int i = 0; i < sKeys.Count; i++) _state.SubmittedShareTokens.Remove(sKeys[i]);

                _state.PullRequests.RemoveAll(p => p.RepoId == repo.RepoId);
                _state.Submissions.RemoveAll(s => s.RepoId == repo.RepoId);

                // Append deletion record to preserve global hash-chain integrity
                AppendCommitInternal(_state.Commits, "SYSTEM", "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Deleted exam repository " + repo.RepoId + " (" + repo.Name + ")",
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = repo.RepoId, Action = "RETIRE", Topic = "System", Summary = "Deleted exam repository and its papers/assignments", BeforeJson = _ser.Serialize(new { repo.RepoId, repo.Name }), AfterJson = "{}" }
                    });

                SaveUnsafe();
                return new
                {
                    deletedRepoId = repo.RepoId,
                    nextRepoId = _state.Repositories.Count > 0 ? _state.Repositories[0].RepoId : null
                };
            }
        }

        public object GetDatabaseSummary()
        {
            lock (_sync)
            {
                long fileBytes = File.Exists(_dataFilePath) ? new FileInfo(_dataFilePath).Length : 0;
                int totalQuestions = 0;
                foreach (var kv in _state.BranchQuestions) totalQuestions += kv.Value.Count;

                int totalCentersCount = 0;
                if (_state.RepoCenters != null)
                {
                    foreach (var kv in _state.RepoCenters) totalCentersCount += kv.Value.Count;
                }

                return new
                {
                    storageFile = _dataFilePath,
                    fileBytes = fileBytes,
                    fileSizeMb = Math.Round(fileBytes / (1024.0 * 1024.0), 2),
                    collections = new
                    {
                        users = _state.Users.Count,
                        repositories = _state.Repositories.Count,
                        branchQuestionRecords = totalQuestions,
                        setters = _state.Repositories.Count > 0 ? GetRepoSettersUnsafe(_state.Repositories[0].RepoId).Count : 0,
                        centers = totalCentersCount,
                        paperAssignments = _state.Assignments.Count,
                        commits = _state.Commits.Count,
                        pullRequests = _state.PullRequests.Count,
                        studentSubmissions = _state.Submissions.Count
                    },
                    repositories = _state.Repositories.Select(r => new {
                        r.RepoId,
                        r.Name,
                        r.LockState,
                        r.DefaultBranch,
                        r.CreatedAt,
                        r.LastGeneratedAt,
                        questionCount = _state.BranchQuestions.ContainsKey(BranchKey(r.RepoId, r.DefaultBranch))
                            ? _state.BranchQuestions[BranchKey(r.RepoId, r.DefaultBranch)].Count(q => !q.IsRetired)
                            : 0
                    }).ToList(),
                    submissions = _state.Submissions.Take(50).ToList()
                };
            }
        }

        public object GetAdminUsers(string roleFilter, string search)
        {
            lock (_sync)
            {
                IEnumerable<UserAccount> q = _state.Users;
                if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "ALL")
                {
                    q = q.Where(u => u.Role == roleFilter);
                }
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string s = search.Trim().ToLowerInvariant();
                    q = q.Where(u =>
                        (u.UserId ?? "").ToLowerInvariant().Contains(s) ||
                        (u.Username ?? "").ToLowerInvariant().Contains(s) ||
                        (u.Email ?? "").ToLowerInvariant().Contains(s) ||
                        (u.DisplayName ?? "").ToLowerInvariant().Contains(s) ||
                        (u.CenterId ?? "").ToLowerInvariant().Contains(s) ||
                        (u.SetterId ?? "").ToLowerInvariant().Contains(s));
                }
                var items = q.Select(u => new {
                    u.UserId,
                    u.Username,
                    u.Email,
                    u.Role,
                    u.DisplayName,
                    u.SetterId,
                    u.CenterId,
                    u.ExamId,
                    u.TrusteeIndex,
                    u.StudentRoll,
                    passwordHashShort = u.PasswordHash != null && u.PasswordHash.Length >= 12 ? u.PasswordHash.Substring(0, 12) + "..." : "set"
                }).ToList();

                return new {
                    total = items.Count,
                    allUsersTotal = _state.Users.Count,
                    items = items
                };
            }
        }

        public object AdminCreateUser(string role, string username, string password, string displayName, string centerId, string setterId, int trusteeIndex)
        {
            lock (_sync)
            {
                string uname = (username ?? "").Trim();
                if (uname.Length < 3) throw new ArgumentException("Username must be at least 3 characters.");
                if (string.IsNullOrWhiteSpace(password) || password.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");
                if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException("Username already exists.");
                }
                string cleanRole = (role ?? "student").Trim().ToLowerInvariant();
                string effRole = (cleanRole == "organiser" || cleanRole == "setter" || cleanRole == "trustee" || cleanRole == "student")
                    ? cleanRole : "student";

                string cid = null;
                if (effRole == "student" || effRole == "trustee")
                {
                    cid = string.IsNullOrWhiteSpace(centerId) ? "CTR-001" : centerId.Trim().ToUpperInvariant();
                    if (!CenterExistsAnywhereUnsafe(cid)) throw new ArgumentException("Unknown Center ID: " + cid);
                }

                string sid = null;
                if (effRole == "setter")
                {
                    sid = string.IsNullOrWhiteSpace(setterId) ? "SET-01" : setterId.Trim().ToUpperInvariant();
                }

                int tIdx = effRole == "trustee" ? Math.Max(1, Math.Min(5, trusteeIndex <= 0 ? 1 : trusteeIndex)) : 0;

                var acct = new UserAccount
                {
                    UserId = uname.ToUpperInvariant(),
                    Username = uname,
                    PasswordHash = CryptoEngine.Sha256Hex(password),
                    Role = effRole,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? uname : displayName.Trim(),
                    SetterId = sid,
                    CenterId = cid,
                    TrusteeIndex = tIdx,
                    StudentRoll = effRole == "student" ? uname.ToUpperInvariant() : null
                };
                _state.Users.Add(acct);

                if (effRole == "trustee" && !string.IsNullOrWhiteSpace(cid))
                {
                    foreach (var r in _state.Repositories)
                    {
                        var c = GetRepoCentersUnsafe(r.RepoId).FirstOrDefault(x => x.CenterId == cid);
                        if (c != null && tIdx >= 1 && tIdx <= c.Trustees.Count)
                        {
                            c.Trustees[tIdx - 1].LoginUsername = uname;
                            c.Trustees[tIdx - 1].IssuedPassword = password;
                        }
                    }
                }

                SaveUnsafe();
                return new {
                    acct.UserId,
                    username = acct.Username,
                    acct.Role,
                    acct.DisplayName,
                    acct.CenterId,
                    acct.SetterId,
                    acct.TrusteeIndex
                };
            }
        }

        public object AdminUpdateUser(string userId, string role, string displayName, string newPassword, string centerId, string setterId, int trusteeIndex)
        {
            lock (_sync)
            {
                var acct = _state.Users.FirstOrDefault(u => u.UserId == userId);
                if (acct == null) throw new KeyNotFoundException("User not found: " + userId);

                if (!string.IsNullOrWhiteSpace(role))
                {
                    string r = role.Trim().ToLowerInvariant();
                    if (r == "organiser" || r == "setter" || r == "trustee" || r == "student")
                    {
                        acct.Role = r;
                    }
                }
                if (!string.IsNullOrWhiteSpace(displayName)) acct.DisplayName = displayName.Trim();

                if (acct.Role == "student" || acct.Role == "trustee")
                {
                    if (!string.IsNullOrWhiteSpace(centerId))
                    {
                        string cid = centerId.Trim().ToUpperInvariant();
                        if (!CenterExistsAnywhereUnsafe(cid)) throw new ArgumentException("Unknown Center ID: " + cid);
                        acct.CenterId = cid;
                    }
                    acct.SetterId = null;
                    int effIdx = trusteeIndex > 0 ? Math.Max(1, Math.Min(5, trusteeIndex)) : (acct.TrusteeIndex > 0 ? acct.TrusteeIndex : 1);
                    acct.TrusteeIndex = acct.Role == "trustee" ? effIdx : 0;
                    acct.StudentRoll = acct.Role == "student" ? acct.UserId : null;
                }
                else if (acct.Role == "setter")
                {
                    if (!string.IsNullOrWhiteSpace(setterId))
                    {
                        string sid = setterId.Trim().ToUpperInvariant();
                        acct.SetterId = sid;
                    }
                    acct.CenterId = null;
                }
                else
                {
                    acct.CenterId = null;
                    acct.SetterId = null;
                }

                if (!string.IsNullOrWhiteSpace(newPassword))
                {
                    if (newPassword.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");
                    acct.PasswordHash = CryptoEngine.Sha256Hex(newPassword);
                }

                if (acct.Role == "trustee" && !string.IsNullOrWhiteSpace(acct.CenterId))
                {
                    foreach (var r in _state.Repositories)
                    {
                        var c = GetRepoCentersUnsafe(r.RepoId).FirstOrDefault(x => x.CenterId == acct.CenterId);
                        if (c != null && acct.TrusteeIndex >= 1 && acct.TrusteeIndex <= c.Trustees.Count)
                        {
                            c.Trustees[acct.TrusteeIndex - 1].LoginUsername = acct.Username;
                            if (!string.IsNullOrWhiteSpace(newPassword))
                            {
                                c.Trustees[acct.TrusteeIndex - 1].IssuedPassword = newPassword;
                            }
                        }
                    }
                }

                SaveUnsafe();
                return new {
                    acct.UserId,
                    acct.Username,
                    acct.Role,
                    acct.DisplayName,
                    acct.CenterId,
                    acct.SetterId,
                    acct.TrusteeIndex
                };
            }
        }

        public object AdminDeleteUser(string userId, SessionInfo actor)
        {
            lock (_sync)
            {
                if (string.Equals(userId, actor.UserId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("You cannot delete your own currently signed-in account.");
                }
                var acct = _state.Users.FirstOrDefault(u => u.UserId == userId);
                if (acct == null) throw new KeyNotFoundException("User not found: " + userId);
                if (acct.Role == "trustee" && !string.IsNullOrWhiteSpace(acct.CenterId))
                {
                    foreach (var r in _state.Repositories)
                    {
                        var c = GetRepoCentersUnsafe(r.RepoId).FirstOrDefault(x => x.CenterId == acct.CenterId);
                        if (c != null && acct.TrusteeIndex >= 1 && acct.TrusteeIndex <= c.Trustees.Count)
                        {
                            if (c.Trustees[acct.TrusteeIndex - 1].LoginUsername == acct.Username)
                            {
                                c.Trustees[acct.TrusteeIndex - 1].LoginUsername = null;
                                c.Trustees[acct.TrusteeIndex - 1].IssuedPassword = null;
                            }
                        }
                    }
                }
                _state.Users.Remove(acct);
                SaveUnsafe();
                return new { deletedUserId = userId };
            }
        }

        private static string GenerateReadablePassword()
        {
            byte[] rnd = CryptoEngine.RandomBytes(4);
            return "KH-" + CryptoEngine.ToHex(rnd).ToUpperInvariant();
        }

        public object ProvisionCenterTrusteeLogins(string repoId, string centerId, bool resetPasswords, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);

                var credentials = new List<object>();
                for (int tIdx = 1; tIdx <= center.Trustees.Count; tIdx++)
                {
                    var t = center.Trustees[tIdx - 1];
                    string desiredUser = ("kh-" + center.CenterId + "-t" + tIdx).ToLowerInvariant();
                    var existing = _state.Users.FirstOrDefault(u =>
                        u.Role == "trustee" &&
                        u.CenterId == center.CenterId &&
                        u.TrusteeIndex == tIdx);

                    if (existing == null)
                    {
                        // Ensure unique username if another exam used the same center ID
                        string uname = desiredUser;
                        if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                        {
                            uname = ("kh-" + repo.RepoId.ToLowerInvariant() + "-" + center.CenterId.ToLowerInvariant() + "-t" + tIdx);
                        }
                        string pw = GenerateReadablePassword();
                        var acct = new UserAccount
                        {
                            UserId = uname.ToUpperInvariant(),
                            Username = uname,
                            PasswordHash = CryptoEngine.Sha256Hex(pw),
                            Role = "trustee",
                            DisplayName = t.TrusteeName,
                            CenterId = center.CenterId,
                            TrusteeIndex = tIdx
                        };
                        _state.Users.Add(acct);
                        t.LoginUsername = uname;
                        t.IssuedPassword = pw;
                    }
                    else
                    {
                        existing.DisplayName = t.TrusteeName;
                        t.LoginUsername = existing.Username;
                        if (resetPasswords || string.IsNullOrEmpty(t.IssuedPassword))
                        {
                            string pw = GenerateReadablePassword();
                            existing.PasswordHash = CryptoEngine.Sha256Hex(pw);
                            t.IssuedPassword = pw;
                        }
                    }

                    credentials.Add(new {
                        trusteeIndex = tIdx,
                        trusteeName = t.TrusteeName,
                        username = t.LoginUsername,
                        password = t.IssuedPassword,
                        shareToken = t.ShareToken
                    });
                }

                AppendCommitInternal(_state.Commits, repo.RepoId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Generated Key Holder login credentials for " + center.CenterId + " (T1-T5)",
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = center.CenterId, Action = "EDIT", Topic = "Key Holders", Summary = "Provisioned 5 individual Key Holder accounts for " + center.CenterId, BeforeJson = "{}", AfterJson = "{\"trustees\":5}" }
                    });

                SaveUnsafe();
                return new { centerId = center.CenterId, centerPasscode = center.CenterPasscode, credentials = credentials };
            }
        }

        public object SetSingleTrusteeCredential(string repoId, string centerId, int trusteeIndex, string customUsername, string customPassword, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);
                if (trusteeIndex < 1 || trusteeIndex > center.Trustees.Count) throw new ArgumentException("Invalid trustee index (1-5).");

                var t = center.Trustees[trusteeIndex - 1];
                var existing = _state.Users.FirstOrDefault(u => u.Role == "trustee" && u.CenterId == center.CenterId && u.TrusteeIndex == trusteeIndex);
                string pw = string.IsNullOrWhiteSpace(customPassword) ? GenerateReadablePassword() : customPassword.Trim();
                if (pw.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");

                if (existing == null)
                {
                    string uname = string.IsNullOrWhiteSpace(customUsername)
                        ? ("kh-" + center.CenterId + "-t" + trusteeIndex).ToLowerInvariant()
                        : customUsername.Trim();
                    if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new InvalidOperationException("Username already exists: " + uname);
                    }
                    existing = new UserAccount
                    {
                        UserId = uname.ToUpperInvariant(),
                        Username = uname,
                        PasswordHash = CryptoEngine.Sha256Hex(pw),
                        Role = "trustee",
                        DisplayName = t.TrusteeName,
                        CenterId = center.CenterId,
                        TrusteeIndex = trusteeIndex
                    };
                    _state.Users.Add(existing);
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(customUsername) && !string.Equals(existing.Username, customUsername.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        string newU = customUsername.Trim();
                        if (_state.Users.Any(u => string.Equals(u.Username, newU, StringComparison.OrdinalIgnoreCase)))
                        {
                            throw new InvalidOperationException("Username already exists: " + newU);
                        }
                        existing.Username = newU;
                    }
                    existing.PasswordHash = CryptoEngine.Sha256Hex(pw);
                    existing.DisplayName = t.TrusteeName;
                }

                t.LoginUsername = existing.Username;
                t.IssuedPassword = pw;
                SaveUnsafe();
                return new { trusteeIndex = trusteeIndex, trusteeName = t.TrusteeName, username = t.LoginUsername, password = t.IssuedPassword };
            }
        }

        public object GetPublicLiveExams()
        {
            lock (_sync)
            {
                long nowUnix = UnixNow();
                return _state.Repositories.Select(r => new {
                    examId = r.RepoId,
                    name = r.Name,
                    description = r.Description,
                    totalCenters = r.TotalCenters,
                    onlineCenters = r.OnlineCenters,
                    offlineCenters = r.OfflineCenters,
                    questionsPerPaper = r.QuestionsPerPaper,
                    topicCount = r.TopicCount,
                    durationMinutes = r.DurationMinutes,
                    lockState = r.LockState,
                    withinReleaseWindow = (nowUnix >= r.ReleaseWindowStartUnix && nowUnix <= r.ReleaseWindowEndUnix),
                    centers = GetRepoCentersUnsafe(r.RepoId).Select(c => new {
                        centerId = c.CenterId,
                        name = c.Name,
                        city = c.City,
                        region = c.Region,
                        connectivityMode = c.ConnectivityMode
                    }).ToList()
                }).ToList();
            }
        }

        public object SubmitAccessRequest(string role, string fullName, string preferredUsername, string examId, string centerId)
        {
            lock (_sync)
            {
                string cleanRole = (role ?? "").Trim().ToLowerInvariant();
                if (cleanRole == "trustee")
                {
                    throw new UnauthorizedAccessException("Key Holder (Trustee) accounts cannot request signup here. Use credentials generated by the Exam Organiser.");
                }
                if (cleanRole != "student" && cleanRole != "setter")
                {
                    throw new ArgumentException("Access requests are only for Question Setters and Students.");
                }

                string rawExam = (examId ?? "").Trim();
                if (string.IsNullOrEmpty(rawExam))
                {
                    throw new ArgumentException("Exam ID is required. Check Live Exams on the login page for valid Exam IDs.");
                }
                var exam = _state.Repositories.FirstOrDefault(r => string.Equals(r.RepoId, rawExam, StringComparison.OrdinalIgnoreCase));
                if (exam == null)
                {
                    throw new ArgumentException("Unknown Exam ID '" + rawExam + "'. Please check Live Exams to get a valid Exam ID.");
                }

                string name = (fullName ?? "").Trim();
                if (name.Length < 2) throw new ArgumentException("Full name is required.");

                string email = (preferredUsername ?? "").Trim().ToLowerInvariant();
                if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                {
                    throw new ArgumentException("Please enter a valid email address so your login credentials can be sent to your mail.");
                }
                if (_state.Users.Any(u => string.Equals(u.Username, email, StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrWhiteSpace(u.Email) && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase))) ||
                    _state.AccessRequests.Any(r => r.Status == "PENDING" && (string.Equals(r.Email, email, StringComparison.OrdinalIgnoreCase) || string.Equals(r.PreferredUsername, email, StringComparison.OrdinalIgnoreCase))))
                {
                    throw new InvalidOperationException("That email address is already registered or pending approval.");
                }

                string cid = null;
                if (cleanRole == "student")
                {
                    var examCenters = GetRepoCentersUnsafe(exam.RepoId);
                    cid = string.IsNullOrWhiteSpace(centerId)
                        ? (examCenters.Count > 0 ? examCenters[0].CenterId : "CTR-001")
                        : centerId.Trim().ToUpperInvariant();
                    if (!examCenters.Any(c => c.CenterId == cid))
                    {
                        throw new ArgumentException("Center ID '" + cid + "' does not exist in exam " + exam.RepoId + ".");
                    }
                }

                var req = new AccessRequestRecord
                {
                    RequestId = "REQ-" + CryptoEngine.Sha256Hex(email + ":" + exam.RepoId + ":" + DateTime.UtcNow.Ticks).Substring(0, 8).ToUpperInvariant(),
                    Role = cleanRole,
                    FullName = name,
                    PreferredUsername = email,
                    Email = email,
                    ExamId = exam.RepoId,
                    CenterId = cid,
                    Status = "PENDING",
                    RequestedAt = DateTime.UtcNow.ToString("o")
                };
                _state.AccessRequests.Insert(0, req);
                SaveUnsafe();
                return new
                {
                    pendingApproval = true,
                    requestId = req.RequestId,
                    role = req.Role,
                    examId = req.ExamId,
                    email = req.Email,
                    preferredUsername = req.PreferredUsername,
                    message = "Request sent for exam " + req.ExamId + ". Once approved by the Exam Organiser, your login credentials will be sent to " + req.Email + "."
                };
            }
        }

        public object GetAccessRequests()
        {
            lock (_sync)
            {
                return new
                {
                    pendingCount = _state.AccessRequests.Count(r => r.Status == "PENDING"),
                    items = _state.AccessRequests.ToList()
                };
            }
        }

        public object DecideAccessRequest(string requestId, string decision, string setterId, string centerId, string customPassword, SessionInfo actor)
        {
            lock (_sync)
            {
                var req = _state.AccessRequests.FirstOrDefault(r => r.RequestId == requestId);
                if (req == null) throw new KeyNotFoundException("Access request not found: " + requestId);
                if (req.Status != "PENDING") throw new InvalidOperationException("Request is already " + req.Status);

                if (string.Equals(decision, "REJECT", StringComparison.OrdinalIgnoreCase))
                {
                    req.Status = "REJECTED";
                    req.ReviewedBy = actor.DisplayName;
                    req.ReviewedAt = DateTime.UtcNow.ToString("o");
                    SaveUnsafe();
                    return req;
                }

                string targetEmail = !string.IsNullOrWhiteSpace(req.Email) ? req.Email.Trim().ToLowerInvariant() : (req.PreferredUsername ?? "").Trim().ToLowerInvariant();
                string uname = targetEmail;
                if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                {
                    uname = uname + "-" + CryptoEngine.ToHex(CryptoEngine.RandomBytes(2)).ToLowerInvariant();
                }
                string prefix = req.Role == "setter" ? "SET-" : "STU-";
                string pw = string.IsNullOrWhiteSpace(customPassword)
                    ? (prefix + CryptoEngine.ToHex(CryptoEngine.RandomBytes(3)).ToUpperInvariant())
                    : customPassword.Trim();
                if (pw.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");

                string effExamId = req.ExamId;
                if (string.IsNullOrWhiteSpace(effExamId) && _state.Repositories.Count > 0) effExamId = _state.Repositories[0].RepoId;

                string effSid = null;
                string effCid = null;
                if (req.Role == "setter")
                {
                    var repoSetters = !string.IsNullOrWhiteSpace(effExamId) ? GetRepoSettersUnsafe(effExamId) : _state.Setters;
                    if (!string.IsNullOrWhiteSpace(setterId))
                    {
                        effSid = setterId.Trim().ToUpperInvariant();
                    }
                    else
                    {
                        var unassigned = repoSetters.FirstOrDefault(s => string.IsNullOrEmpty(s.LoginUsername));
                        effSid = unassigned != null ? unassigned.SetterId : (repoSetters.Count > 0 ? repoSetters[0].SetterId : "SET-01");
                    }
                }
                else
                {
                    effCid = !string.IsNullOrWhiteSpace(centerId) ? centerId.Trim().ToUpperInvariant() : (req.CenterId ?? "CTR-001");
                    bool validCtr = !string.IsNullOrWhiteSpace(effExamId)
                        ? GetRepoCentersUnsafe(effExamId).Any(c => c.CenterId == effCid)
                        : CenterExistsAnywhereUnsafe(effCid);
                    if (!validCtr && !CenterExistsAnywhereUnsafe(effCid)) throw new ArgumentException("Unknown Center ID: " + effCid);
                }

                var acct = new UserAccount
                {
                    UserId = uname.ToUpperInvariant(),
                    Username = uname,
                    Email = targetEmail,
                    PasswordHash = CryptoEngine.Sha256Hex(pw),
                    Role = req.Role,
                    DisplayName = req.FullName,
                    SetterId = effSid,
                    CenterId = effCid,
                    ExamId = effExamId,
                    StudentRoll = req.Role == "student" ? uname.ToUpperInvariant() : null
                };
                _state.Users.Add(acct);

                if (req.Role == "setter" && !string.IsNullOrEmpty(effSid) && !string.IsNullOrEmpty(effExamId))
                {
                    var sp = GetRepoSettersUnsafe(effExamId).FirstOrDefault(s => s.SetterId == effSid);
                    if (sp != null)
                    {
                        sp.LoginUsername = uname;
                        sp.IssuedPassword = pw;
                    }
                }

                req.Status = "APPROVED";
                req.ReviewedBy = actor.DisplayName;
                req.ReviewedAt = DateTime.UtcNow.ToString("o");
                req.IssuedUsername = uname;
                req.IssuedPassword = pw;

                DispatchCredentialEmailUnsafe(targetEmail, req.FullName, req.Role, effExamId, effCid, effSid, uname, pw);

                SaveUnsafe();
                return req;
            }
        }

        private void DispatchCredentialEmailUnsafe(string toEmail, string fullName, string role, string examId, string centerId, string setterId, string username, string password)
        {
            if (_state.SentEmails == null) _state.SentEmails = new List<EmailDispatchRecord>();
            string roleLabel = role == "setter" ? "Question Paper Setter" : "Student";
            string assignLine = role == "setter" ? ("Setter Slot: " + (setterId ?? "-")) : ("Exam Center: " + (centerId ?? "-"));
            string subject = "GHOST PAPERS — Approved " + roleLabel + " Credentials (" + (examId ?? "Exam") + ")";
            string body = "Hello " + fullName + ",\n\n"
                + "Your " + roleLabel + " registration for exam " + (examId ?? "-") + " has been approved.\n"
                + assignLine + "\n\n"
                + "Sign in at GHOST PAPERS using:\n"
                + "Email / Username: " + username + "\n"
                + "Password: " + password + "\n";

            string deliveryMode = "LOCAL_OUTBOX (No external SMTP configured)";
            string smtpHost = Environment.GetEnvironmentVariable("GP_SMTP_HOST");
            if (!string.IsNullOrWhiteSpace(smtpHost))
            {
                try
                {
                    int smtpPort = 587;
                    string portStr = Environment.GetEnvironmentVariable("GP_SMTP_PORT");
                    int parsedPort;
                    if (!string.IsNullOrWhiteSpace(portStr) && int.TryParse(portStr, out parsedPort)) smtpPort = parsedPort;
                    string smtpUser = Environment.GetEnvironmentVariable("GP_SMTP_USER");
                    string smtpPass = Environment.GetEnvironmentVariable("GP_SMTP_PASS");
                    string fromAddr = Environment.GetEnvironmentVariable("GP_SMTP_FROM");
                    if (string.IsNullOrWhiteSpace(fromAddr)) fromAddr = smtpUser ?? "noreply@ghostpapers.local";

                    using (var msg = new MailMessage(fromAddr, toEmail, subject, body))
                    using (var client = new SmtpClient(smtpHost.Trim(), smtpPort))
                    {
                        client.EnableSsl = true;
                        if (!string.IsNullOrWhiteSpace(smtpUser))
                        {
                            client.Credentials = new NetworkCredential(smtpUser, smtpPass ?? "");
                        }
                        client.Send(msg);
                    }
                    deliveryMode = "SMTP_SENT (" + smtpHost.Trim() + ")";
                }
                catch (Exception ex)
                {
                    deliveryMode = "SMTP_FAILED_SAVED_OUTBOX (" + ex.Message + ")";
                }
            }

            _state.SentEmails.Insert(0, new EmailDispatchRecord
            {
                MailId = "MAIL-" + CryptoEngine.Sha256Hex(toEmail + ":" + DateTime.UtcNow.Ticks).Substring(0, 8).ToUpperInvariant(),
                ToEmail = toEmail,
                RecipientName = fullName,
                Role = role,
                ExamId = examId,
                Subject = subject,
                Body = body,
                DeliveryMode = deliveryMode,
                SentAt = DateTime.UtcNow.ToString("o")
            });
        }

        public object GetSentEmails()
        {
            lock (_sync)
            {
                if (_state.SentEmails == null) _state.SentEmails = new List<EmailDispatchRecord>();
                return new
                {
                    total = _state.SentEmails.Count,
                    items = _state.SentEmails.ToList()
                };
            }
        }

        public object ProvisionExamSetters(string repoId, bool resetPasswords, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var setters = GetRepoSettersUnsafe(repo.RepoId);
                var creds = new List<object>();

                for (int i = 0; i < setters.Count; i++)
                {
                    var s = setters[i];
                    var existing = _state.Users.FirstOrDefault(u => u.Role == "setter" && u.SetterId == s.SetterId);
                    if (existing == null)
                    {
                        string uname = ("set-" + repo.RepoId.ToLowerInvariant() + "-" + s.SetterId.ToLowerInvariant());
                        if (!_state.Users.Any(u => string.Equals(u.Username, ("set-" + s.SetterId.ToLowerInvariant()), StringComparison.OrdinalIgnoreCase)))
                        {
                            uname = "set-" + s.SetterId.ToLowerInvariant();
                        }
                        string pw = "SET-" + CryptoEngine.ToHex(CryptoEngine.RandomBytes(3)).ToUpperInvariant();
                        var acct = new UserAccount
                        {
                            UserId = uname.ToUpperInvariant(),
                            Username = uname,
                            PasswordHash = CryptoEngine.Sha256Hex(pw),
                            Role = "setter",
                            DisplayName = s.Name,
                            SetterId = s.SetterId
                        };
                        _state.Users.Add(acct);
                        s.LoginUsername = uname;
                        s.IssuedPassword = pw;
                    }
                    else
                    {
                        s.LoginUsername = existing.Username;
                        if (resetPasswords || string.IsNullOrEmpty(s.IssuedPassword))
                        {
                            string pw = "SET-" + CryptoEngine.ToHex(CryptoEngine.RandomBytes(3)).ToUpperInvariant();
                            existing.PasswordHash = CryptoEngine.Sha256Hex(pw);
                            s.IssuedPassword = pw;
                        }
                    }

                    creds.Add(new {
                        s.SetterId,
                        s.Name,
                        s.Specialty,
                        username = s.LoginUsername,
                        password = s.IssuedPassword
                    });
                }

                SaveUnsafe();
                return new { repoId = repo.RepoId, count = creds.Count, setters = creds };
            }
        }

        public object SetSingleSetterCredential(string repoId, string setterId, string customUsername, string customPassword, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var s = GetRepoSettersUnsafe(repo.RepoId).FirstOrDefault(x => x.SetterId == setterId);
                if (s == null) throw new KeyNotFoundException("Setter not found: " + setterId);

                var existing = _state.Users.FirstOrDefault(u => u.Role == "setter" && u.SetterId == s.SetterId);
                string pw = string.IsNullOrWhiteSpace(customPassword) ? ("SET-" + CryptoEngine.ToHex(CryptoEngine.RandomBytes(3)).ToUpperInvariant()) : customPassword.Trim();
                if (pw.Length < 4) throw new ArgumentException("Password must be at least 4 characters.");

                if (existing == null)
                {
                    string uname = string.IsNullOrWhiteSpace(customUsername) ? ("set-" + s.SetterId.ToLowerInvariant()) : customUsername.Trim();
                    if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase)))
                    {
                        throw new InvalidOperationException("Username already exists: " + uname);
                    }
                    existing = new UserAccount
                    {
                        UserId = uname.ToUpperInvariant(),
                        Username = uname,
                        PasswordHash = CryptoEngine.Sha256Hex(pw),
                        Role = "setter",
                        DisplayName = s.Name,
                        SetterId = s.SetterId
                    };
                    _state.Users.Add(existing);
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(customUsername) && !string.Equals(existing.Username, customUsername.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        string newU = customUsername.Trim();
                        if (_state.Users.Any(u => string.Equals(u.Username, newU, StringComparison.OrdinalIgnoreCase)))
                        {
                            throw new InvalidOperationException("Username already exists: " + newU);
                        }
                        existing.Username = newU;
                    }
                    existing.PasswordHash = CryptoEngine.Sha256Hex(pw);
                }

                s.LoginUsername = existing.Username;
                s.IssuedPassword = pw;
                SaveUnsafe();
                return new { s.SetterId, s.Name, username = s.LoginUsername, password = s.IssuedPassword };
            }
        }

        public object ProvisionStudentsForCenter(string repoId, string centerId, int count, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string cid = string.IsNullOrWhiteSpace(centerId) ? "CTR-001" : centerId.Trim().ToUpperInvariant();
                if (!CenterExistsAnywhereUnsafe(cid)) throw new ArgumentException("Unknown Center ID: " + cid);
                int n = Math.Max(1, Math.Min(25, count <= 0 ? 5 : count));

                var created = new List<object>();
                int seq = 1;
                while (created.Count < n && seq < 999)
                {
                    string uname = ("stu-" + cid.Replace("CTR-", "").ToLowerInvariant() + "-" + seq.ToString("D2"));
                    seq++;
                    if (_state.Users.Any(u => string.Equals(u.Username, uname, StringComparison.OrdinalIgnoreCase))) continue;

                    string pw = "STU-" + CryptoEngine.ToHex(CryptoEngine.RandomBytes(3)).ToUpperInvariant();
                    var acct = new UserAccount
                    {
                        UserId = uname.ToUpperInvariant(),
                        Username = uname,
                        PasswordHash = CryptoEngine.Sha256Hex(pw),
                        Role = "student",
                        DisplayName = "Student " + uname.ToUpperInvariant() + " (" + cid + ")",
                        CenterId = cid,
                        StudentRoll = uname.ToUpperInvariant()
                    };
                    _state.Users.Add(acct);
                    created.Add(new { username = uname, password = pw, centerId = cid, displayName = acct.DisplayName });
                }

                SaveUnsafe();
                return new { centerId = cid, createdCount = created.Count, students = created };
            }
        }

        public object DeleteSubmission(string receiptId)
        {
            lock (_sync)
            {
                int removed = _state.Submissions.RemoveAll(s => s.ReceiptId == receiptId);
                if (removed == 0) throw new KeyNotFoundException("Submission receipt not found: " + receiptId);
                SaveUnsafe();
                return new { deletedReceiptId = receiptId };
            }
        }

        public byte[] ExportDatabaseJsonBytes()
        {
            lock (_sync)
            {
                SaveUnsafe();
                return File.ReadAllBytes(_dataFilePath);
            }
        }

        public ExamRepository UpdateReleaseWindow(string repoId, long startOffsetSec, long endOffsetSec, string lockState, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                long nowUnix = UnixNow();
                string before = _ser.Serialize(new { repo.ReleaseWindowStartUnix, repo.ReleaseWindowEndUnix, repo.LockState });
                repo.ReleaseWindowStartUnix = nowUnix + startOffsetSec;
                repo.ReleaseWindowEndUnix = nowUnix + endOffsetSec;
                if (!string.IsNullOrWhiteSpace(lockState)) repo.LockState = lockState;

                // Refresh offline payloads when release window changes so <=200B capsules reflect new window
                foreach (var c in _state.Centers)
                {
                    string aKey = AssignKey(repo.RepoId, c.CenterId);
                    CenterPaperAssignment a;
                    if (_state.Assignments.TryGetValue(aKey, out a))
                    {
                        // Note: payload encodes window; if regenerated via engine it updates key commitment too.
                        // Keep existing assignment valid or re-run generation if needed.
                    }
                }

                string after = _ser.Serialize(new { repo.ReleaseWindowStartUnix, repo.ReleaseWindowEndUnix, repo.LockState });
                AppendCommitInternal(_state.Commits, repo.RepoId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Updated release window & lock state (" + repo.LockState + ")",
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = "SCHEDULE-WINDOW", Action = "EDIT", Topic = "Schedule", Summary = "Adjusted release window offsets (" + startOffsetSec + "s .. " + endOffsetSec + "s)", BeforeJson = before, AfterJson = after }
                    });
                SaveUnsafe();
                return repo;
            }
        }

        public object GetQuestions(string repoId, string branch, string setterId, string topic, string difficulty, string search, int page, int pageSize)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string br = string.IsNullOrWhiteSpace(branch) ? repo.DefaultBranch : branch;
                string key = BranchKey(repo.RepoId, br);
                var list = _state.BranchQuestions.ContainsKey(key) ? _state.BranchQuestions[key] : new List<QuestionItem>();

                IEnumerable<QuestionItem> q = list.Where(x => !x.IsRetired);
                if (!string.IsNullOrWhiteSpace(setterId)) q = q.Where(x => x.SetterId == setterId);
                if (!string.IsNullOrWhiteSpace(topic)) q = q.Where(x => x.Topic == topic);
                if (!string.IsNullOrWhiteSpace(difficulty)) q = q.Where(x => x.Difficulty == difficulty);
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string s = search.Trim().ToLowerInvariant();
                    q = q.Where(x => x.QuestionId.ToLowerInvariant().Contains(s) || x.Stem.ToLowerInvariant().Contains(s) || x.SetterId.ToLowerInvariant().Contains(s));
                }

                var filtered = q.ToList();
                int total = filtered.Count;
                int ps = Math.Max(1, Math.Min(100, pageSize <= 0 ? 25 : pageSize));
                int pg = Math.Max(1, page <= 0 ? 1 : page);
                var items = filtered.Skip((pg - 1) * ps).Take(ps).ToList();

                // Setter quota count on this branch
                int setterUsed = !string.IsNullOrWhiteSpace(setterId)
                    ? list.Count(x => !x.IsRetired && x.SetterId == setterId)
                    : 0;

                return new
                {
                    repoId = repo.RepoId,
                    branch = br,
                    total = total,
                    page = pg,
                    pageSize = ps,
                    setterUsed = setterUsed,
                    setterMax = repo.MaxQuestionsPerSetter,
                    items = items
                };
            }
        }

        public QuestionItem AddQuestion(string repoId, string branch, string setterId, string topic, string difficulty, string stem, List<string> options, int correctIdx, string explanation, string commitMsg, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string br = string.IsNullOrWhiteSpace(branch) ? "draft-bank" : branch;
                if (!repo.Branches.Contains(br)) throw new ArgumentException("Unknown branch: " + br);
                string key = BranchKey(repo.RepoId, br);
                var list = _state.BranchQuestions[key];

                string effSetter = actor.Role == "setter" ? actor.SetterId : setterId;
                if (string.IsNullOrWhiteSpace(effSetter)) throw new ArgumentException("SetterId is required.");

                int currentCount = list.Count(q => !q.IsRetired && q.SetterId == effSetter);
                if (currentCount >= repo.MaxQuestionsPerSetter)
                {
                    throw new InvalidOperationException(string.Format("Setter {0} has reached the maximum quota of {1} active questions on branch '{2}'. Edit or retire an existing question, or use the SANDBOX repository.", effSetter, repo.MaxQuestionsPerSetter, br));
                }

                if (!PaperEngine.Topics.Contains(topic)) throw new ArgumentException("Invalid topic.");
                if (!PaperEngine.Difficulties.Contains(difficulty)) throw new ArgumentException("Invalid difficulty.");
                if (string.IsNullOrWhiteSpace(stem) || stem.Trim().Length < 10) throw new ArgumentException("Question stem must be at least 10 characters.");
                if (options == null || options.Count != 4) throw new ArgumentException("Exactly 4 options are required.");

                string newId = string.Format("Q-{0}-{1:D4}", effSetter.Replace("SET-", "S"), list.Count + 1);
                while (list.Any(x => x.QuestionId == newId)) newId += "X";

                var item = new QuestionItem
                {
                    QuestionId = newId,
                    RepoId = repo.RepoId,
                    Branch = br,
                    SetterId = effSetter,
                    Topic = topic,
                    Difficulty = difficulty,
                    Marks = 1, // Enforced 1 mark per question
                    Stem = stem.Trim(),
                    Options = options.Select(o => (o ?? "").Trim()).ToList(),
                    CorrectOptionIndex = Math.Max(0, Math.Min(3, correctIdx)),
                    Explanation = (explanation ?? "").Trim(),
                    Version = 1,
                    IsRetired = false,
                    UpdatedAt = DateTime.UtcNow.ToString("o")
                };
                item.ContentHash = QuestionSeeder.ComputeQuestionHash(item);
                list.Insert(0, item);

                string afterJson = _ser.Serialize(new { item.QuestionId, item.Topic, item.Difficulty, item.Marks, item.Stem });
                AppendCommitInternal(_state.Commits, repo.RepoId, br, actor.UserId, actor.DisplayName, actor.Role,
                    string.IsNullOrWhiteSpace(commitMsg) ? ("Add question " + item.QuestionId + " (" + topic + ")") : commitMsg.Trim(),
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = item.QuestionId, Action = "ADD", Topic = item.Topic, Summary = "Added 1-mark " + item.Difficulty + " question by " + effSetter, BeforeJson = "{}", AfterJson = afterJson }
                    });

                SaveUnsafe();
                return item;
            }
        }

        public object BulkAddQuestions(string repoId, string branch, string setterId, List<Dictionary<string, object>> itemsInput, string commitMsg, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string br = string.IsNullOrWhiteSpace(branch) ? "draft-bank" : branch;
                if (!repo.Branches.Contains(br)) throw new ArgumentException("Unknown branch: " + br);
                string key = BranchKey(repo.RepoId, br);
                var list = _state.BranchQuestions[key];

                string effSetter = actor.Role == "setter" ? actor.SetterId : setterId;
                if (string.IsNullOrWhiteSpace(effSetter)) throw new ArgumentException("SetterId is required.");

                if (itemsInput == null || itemsInput.Count == 0)
                {
                    throw new ArgumentException("No questions provided in batch.");
                }

                int currentCount = list.Count(q => !q.IsRetired && q.SetterId == effSetter);
                int remaining = repo.MaxQuestionsPerSetter - currentCount;
                if (remaining <= 0)
                {
                    throw new InvalidOperationException(string.Format("Setter {0} has already reached the {1}-question limit on branch '{2}'.", effSetter, repo.MaxQuestionsPerSetter, br));
                }
                if (itemsInput.Count > remaining)
                {
                    throw new InvalidOperationException(string.Format("Batch has {0} questions, but setter {1} only has {2} slots left (limit {3}).", itemsInput.Count, effSetter, remaining, repo.MaxQuestionsPerSetter));
                }

                var added = new List<QuestionItem>();
                for (int idx = 0; idx < itemsInput.Count; idx++)
                {
                    var row = itemsInput[idx];
                    string topic = row.ContainsKey("topic") && row["topic"] != null ? Convert.ToString(row["topic"]) : PaperEngine.Topics[0];
                    string diff = row.ContainsKey("difficulty") && row["difficulty"] != null ? Convert.ToString(row["difficulty"]) : "Medium";
                    string stem = row.ContainsKey("stem") && row["stem"] != null ? Convert.ToString(row["stem"]).Trim() : "";
                    if (!PaperEngine.Topics.Contains(topic)) topic = PaperEngine.Topics[0];
                    if (!PaperEngine.Difficulties.Contains(diff)) diff = "Medium";
                    if (stem.Length < 10) throw new ArgumentException("Question #" + (idx + 1) + " text must be at least 10 characters.");

                    var opts = new List<string>();
                    if (row.ContainsKey("options") && row["options"] is System.Collections.IEnumerable)
                    {
                        foreach (var o in (System.Collections.IEnumerable)row["options"])
                        {
                            opts.Add((o == null ? "" : Convert.ToString(o)).Trim());
                        }
                    }
                    while (opts.Count < 4) opts.Add("Option " + (opts.Count + 1));
                    if (opts.Count > 4) opts = opts.Take(4).ToList();

                    int cIdx = 0;
                    if (row.ContainsKey("correctOptionIndex") && row["correctOptionIndex"] != null)
                    {
                        int parsedIdx;
                        if (int.TryParse(Convert.ToString(row["correctOptionIndex"]), out parsedIdx)) cIdx = Math.Max(0, Math.Min(3, parsedIdx));
                    }

                    string newId = string.Format("Q-{0}-{1:D4}", effSetter.Replace("SET-", "S"), list.Count + 1);
                    while (list.Any(x => x.QuestionId == newId)) newId += "X";

                    var item = new QuestionItem
                    {
                        QuestionId = newId,
                        RepoId = repo.RepoId,
                        Branch = br,
                        SetterId = effSetter,
                        Topic = topic,
                        Difficulty = diff,
                        Marks = 1,
                        Stem = stem,
                        Options = opts,
                        CorrectOptionIndex = cIdx,
                        Explanation = row.ContainsKey("explanation") && row["explanation"] != null ? Convert.ToString(row["explanation"]).Trim() : "",
                        Version = 1,
                        IsRetired = false,
                        UpdatedAt = DateTime.UtcNow.ToString("o")
                    };
                    item.ContentHash = QuestionSeeder.ComputeQuestionHash(item);
                    list.Insert(0, item);
                    added.Add(item);
                }

                string msg = string.IsNullOrWhiteSpace(commitMsg)
                    ? string.Format("Bulk imported {0} questions for {1} ({2}/{3})", added.Count, effSetter, currentCount + added.Count, repo.MaxQuestionsPerSetter)
                    : commitMsg.Trim();
                AppendCommitInternal(_state.Commits, repo.RepoId, br, actor.UserId, actor.DisplayName, actor.Role,
                    msg,
                    new List<DiffEntry> {
                        new DiffEntry {
                            QuestionId = effSetter + "-BATCH",
                            Action = "BULK_ADD",
                            Topic = "Question Bank",
                            Summary = string.Format("Added {0} 1-mark questions ({1}/{2})", added.Count, currentCount + added.Count, repo.MaxQuestionsPerSetter),
                            BeforeJson = "{}",
                            AfterJson = _ser.Serialize(new { setterId = effSetter, added = added.Count, totalForSetter = currentCount + added.Count })
                        }
                    });

                SaveUnsafe();
                return new
                {
                    addedCount = added.Count,
                    setterUsed = currentCount + added.Count,
                    setterMax = repo.MaxQuestionsPerSetter,
                    firstId = added[0].QuestionId,
                    lastId = added[added.Count - 1].QuestionId
                };
            }
        }

        public QuestionItem EditQuestion(string repoId, string branch, string questionId, string topic, string difficulty, string stem, List<string> options, int correctIdx, bool retire, string commitMsg, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string br = string.IsNullOrWhiteSpace(branch) ? "draft-bank" : branch;
                string key = BranchKey(repo.RepoId, br);
                if (!_state.BranchQuestions.ContainsKey(key)) throw new ArgumentException("Unknown branch.");
                var list = _state.BranchQuestions[key];
                var q = list.FirstOrDefault(x => x.QuestionId == questionId);
                if (q == null) throw new KeyNotFoundException("Question not found: " + questionId);

                if (actor.Role == "setter" && q.SetterId != actor.SetterId)
                {
                    throw new UnauthorizedAccessException("Setters can only edit their own questions (" + actor.SetterId + ").");
                }

                string beforeJson = _ser.Serialize(new { q.Topic, q.Difficulty, q.Stem, q.CorrectOptionIndex, q.IsRetired });

                if (!string.IsNullOrWhiteSpace(topic) && PaperEngine.Topics.Contains(topic)) q.Topic = topic;
                if (!string.IsNullOrWhiteSpace(difficulty) && PaperEngine.Difficulties.Contains(difficulty)) q.Difficulty = difficulty;
                if (!string.IsNullOrWhiteSpace(stem)) q.Stem = stem.Trim();
                if (options != null && options.Count == 4) q.Options = options.Select(o => (o ?? "").Trim()).ToList();
                if (correctIdx >= 0 && correctIdx <= 3) q.CorrectOptionIndex = correctIdx;
                q.Marks = 1; // Always enforce 1 mark
                q.IsRetired = retire;
                q.Version++;
                q.UpdatedAt = DateTime.UtcNow.ToString("o");
                q.ContentHash = QuestionSeeder.ComputeQuestionHash(q);

                string afterJson = _ser.Serialize(new { q.Topic, q.Difficulty, q.Stem, q.CorrectOptionIndex, q.IsRetired });
                string action = retire ? "RETIRE" : "EDIT";
                AppendCommitInternal(_state.Commits, repo.RepoId, br, actor.UserId, actor.DisplayName, actor.Role,
                    string.IsNullOrWhiteSpace(commitMsg) ? (action + " " + q.QuestionId + " (v" + q.Version + ")") : commitMsg.Trim(),
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = q.QuestionId, Action = action, Topic = q.Topic, Summary = action + " v" + q.Version + " on " + br, BeforeJson = beforeJson, AfterJson = afterJson }
                    });

                SaveUnsafe();
                return q;
            }
        }

        public PullRequestRecord CreatePullRequest(string repoId, string sourceBranch, string targetBranch, string title, string description, List<string> questionIds, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string src = string.IsNullOrWhiteSpace(sourceBranch) ? "draft-bank" : sourceBranch;
                string tgt = string.IsNullOrWhiteSpace(targetBranch) ? "verified-pool" : targetBranch;
                if (src == tgt) throw new ArgumentException("Source and target branches must differ.");
                string srcKey = BranchKey(repo.RepoId, src);
                string tgtKey = BranchKey(repo.RepoId, tgt);
                var srcList = _state.BranchQuestions[srcKey];
                var tgtMap = _state.BranchQuestions[tgtKey].ToDictionary(x => x.QuestionId, x => x);

                var diffs = new List<DiffEntry>();
                var changedIds = new List<string>();
                for (int i = 0; i < srcList.Count; i++)
                {
                    var sq = srcList[i];
                    if (questionIds != null && questionIds.Count > 0 && !questionIds.Contains(sq.QuestionId)) continue;
                    if (actor.Role == "setter" && questionIds == null && sq.SetterId != actor.SetterId) continue;

                    QuestionItem tq;
                    if (!tgtMap.TryGetValue(sq.QuestionId, out tq))
                    {
                        changedIds.Add(sq.QuestionId);
                        diffs.Add(new DiffEntry {
                            QuestionId = sq.QuestionId, Action = "ADD", Topic = sq.Topic,
                            Summary = "New question from " + src + " -> " + tgt,
                            BeforeJson = "{}",
                            AfterJson = _ser.Serialize(new { sq.Topic, sq.Difficulty, sq.Stem })
                        });
                    }
                    else if (sq.ContentHash != tq.ContentHash)
                    {
                        changedIds.Add(sq.QuestionId);
                        diffs.Add(new DiffEntry {
                            QuestionId = sq.QuestionId, Action = "EDIT", Topic = sq.Topic,
                            Summary = "Modified v" + tq.Version + " -> v" + sq.Version,
                            BeforeJson = _ser.Serialize(new { tq.Topic, tq.Difficulty, tq.Stem, tq.IsRetired }),
                            AfterJson = _ser.Serialize(new { sq.Topic, sq.Difficulty, sq.Stem, sq.IsRetired })
                        });
                    }
                    if (diffs.Count >= 50) break;
                }

                if (diffs.Count == 0)
                {
                    throw new InvalidOperationException("No differences found between '" + src + "' and '" + tgt + "' for the selected scope.");
                }

                var pr = new PullRequestRecord
                {
                    PrId = "PR-" + (101 + _state.PullRequests.Count),
                    RepoId = repo.RepoId,
                    SourceBranch = src,
                    TargetBranch = tgt,
                    AuthorId = actor.UserId,
                    AuthorName = actor.DisplayName,
                    Title = string.IsNullOrWhiteSpace(title) ? ("Merge " + src + " -> " + tgt) : title.Trim(),
                    Description = description ?? "",
                    Status = "OPEN",
                    CreatedAt = DateTime.UtcNow.ToString("o"),
                    QuestionIds = changedIds,
                    Diffs = diffs
                };
                _state.PullRequests.Insert(0, pr);
                SaveUnsafe();
                return pr;
            }
        }

        public PullRequestRecord MergePullRequest(string prId, string decision, SessionInfo actor)
        {
            lock (_sync)
            {
                var pr = _state.PullRequests.FirstOrDefault(p => p.PrId == prId);
                if (pr == null) throw new KeyNotFoundException("Pull Request not found: " + prId);
                if (pr.Status != "OPEN") throw new InvalidOperationException("Pull Request is already " + pr.Status);

                if (string.Equals(decision, "REJECT", StringComparison.OrdinalIgnoreCase))
                {
                    pr.Status = "REJECTED";
                    pr.ReviewedBy = actor.DisplayName;
                    pr.ReviewedAt = DateTime.UtcNow.ToString("o");
                    SaveUnsafe();
                    return pr;
                }

                string srcKey = BranchKey(pr.RepoId, pr.SourceBranch);
                string tgtKey = BranchKey(pr.RepoId, pr.TargetBranch);
                var srcMap = _state.BranchQuestions[srcKey].ToDictionary(x => x.QuestionId, x => x);
                var tgtList = _state.BranchQuestions[tgtKey];
                var tgtIdx = new Dictionary<string, int>();
                for (int i = 0; i < tgtList.Count; i++) tgtIdx[tgtList[i].QuestionId] = i;

                for (int i = 0; i < pr.QuestionIds.Count; i++)
                {
                    string qid = pr.QuestionIds[i];
                    QuestionItem sq;
                    if (!srcMap.TryGetValue(qid, out sq)) continue;
                    var cloned = sq.Clone(pr.TargetBranch);
                    int existingIdx;
                    if (tgtIdx.TryGetValue(qid, out existingIdx))
                    {
                        tgtList[existingIdx] = cloned;
                    }
                    else
                    {
                        tgtList.Insert(0, cloned);
                    }
                }

                pr.Status = "MERGED";
                pr.ReviewedBy = actor.DisplayName;
                pr.ReviewedAt = DateTime.UtcNow.ToString("o");

                AppendCommitInternal(_state.Commits, pr.RepoId, pr.TargetBranch, actor.UserId, actor.DisplayName, actor.Role,
                    "Merge " + pr.PrId + " (" + pr.SourceBranch + " -> " + pr.TargetBranch + "): " + pr.Title,
                    pr.Diffs);
                SaveUnsafe();
                return pr;
            }
        }

        public List<CommitRecord> GetCommits(string repoId, string branch, int limit)
        {
            lock (_sync)
            {
                IEnumerable<CommitRecord> q = _state.Commits;
                if (!string.IsNullOrWhiteSpace(repoId)) q = q.Where(c => c.RepoId == repoId);
                if (!string.IsNullOrWhiteSpace(branch)) q = q.Where(c => c.Branch == branch);
                return q.OrderByDescending(c => c.Seq).Take(limit > 0 ? limit : 100).ToList();
            }
        }

        public List<PullRequestRecord> GetPullRequests(string repoId)
        {
            lock (_sync)
            {
                return _state.PullRequests.Where(p => string.IsNullOrWhiteSpace(repoId) || p.RepoId == repoId).ToList();
            }
        }

        public ChainVerificationResult VerifyCommitChain()
        {
            lock (_sync) { return VerifyCommitChainUnsafe(); }
        }

        private ChainVerificationResult VerifyCommitChainUnsafe()
        {
            string expectedParent = new string('0', 64);
            int verified = 0;
            for (int i = 0; i < _state.Commits.Count; i++)
            {
                var c = _state.Commits[i];
                if (c.ParentHash != expectedParent)
                {
                    return new ChainVerificationResult {
                        Valid = false, TotalCommits = _state.Commits.Count, VerifiedCommits = verified,
                        BrokenAtCommitHash = c.CommitHash,
                        Message = "Parent hash linkage mismatch at commit #" + c.Seq
                    };
                }
                string canonicalDiff = _ser.Serialize(c.Diffs ?? new List<DiffEntry>());
                string input = c.ParentHash + "|" + c.RepoId + "|" + c.Branch + "|" + c.AuthorId + "|" + c.Timestamp + "|" + c.Message + "|" + canonicalDiff;
                string recomputed = CryptoEngine.Sha256Hex(input);
                if (!CryptoEngine.ConstantTimeEqualsHex(recomputed, c.CommitHash))
                {
                    return new ChainVerificationResult {
                        Valid = false, TotalCommits = _state.Commits.Count, VerifiedCommits = verified,
                        BrokenAtCommitHash = c.CommitHash,
                        Message = "Commit digest mismatch at commit #" + c.Seq + " (" + c.CommitHash.Substring(0, 12) + ")"
                    };
                }
                expectedParent = c.CommitHash;
                verified++;
            }
            return new ChainVerificationResult
            {
                Valid = true,
                TotalCommits = _state.Commits.Count,
                VerifiedCommits = verified,
                HeadHash = _state.Commits.Count > 0 ? _state.Commits[_state.Commits.Count - 1].CommitHash : expectedParent,
                Message = "All " + verified + " hash-chained commits verified intact."
            };
        }

        public GenerationReport TriggerPaperGeneration(string repoId, string branch, string seed, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string br = string.IsNullOrWhiteSpace(branch) ? "main" : branch;
                string key = BranchKey(repo.RepoId, br);
                if (!_state.BranchQuestions.ContainsKey(key)) throw new ArgumentException("Unknown branch: " + br);
                var pool = _state.BranchQuestions[key];
                string effSeed = string.IsNullOrWhiteSpace(seed) ? ("GHOST-SEED-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss")) : seed.Trim();

                Dictionary<string, CenterPaperAssignment> newAssigns;
                GenerationReport report;
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                PaperEngine.GenerateAllCenters(repo, br, pool, repoCenters, effSeed, out newAssigns, out report);

                if (report.Diagnostics.Status != "INFEASIBLE")
                {
                    foreach (var kv in newAssigns)
                    {
                        _state.Assignments[AssignKey(repo.RepoId, kv.Key)] = kv.Value;
                        _state.SubmittedShareTokens[AssignKey(repo.RepoId, kv.Key)] = new List<string>();
                    }
                    repo.LockState = "RELEASE_ACTIVE";
                    repo.LastGeneratedAt = report.GeneratedAt;
                    repo.LastGenerationReport = report;

                    AppendCommitInternal(_state.Commits, repo.RepoId, br, actor.UserId, actor.DisplayName, actor.Role,
                        "Triggered paper-setting engine (seed=" + effSeed + ", status=" + report.Diagnostics.Status + ")",
                        new List<DiffEntry> {
                            new DiffEntry {
                                QuestionId = "ENGINE-GEN-500", Action = "MERGE", Topic = "Paper Engine",
                                Summary = string.Format("Generated {0} center papers; max/setter={1}, overlap={2}%",
                                    report.Diagnostics.TotalCentersGenerated, report.Diagnostics.ObservedMaxPerSetter, report.Diagnostics.AvgPairwiseOverlapPct),
                                BeforeJson = "{}", AfterJson = _ser.Serialize(report.Diagnostics)
                            }
                        });
                    SaveUnsafe();
                }
                return report;
            }
        }

        public object GetCenters(string repoId, string mode, string status, string search, int page, int pageSize)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                IEnumerable<ExamCenter> q = repoCenters;
                if (!string.IsNullOrWhiteSpace(mode) && mode != "ALL") q = q.Where(c => c.ConnectivityMode == mode);
                if (!string.IsNullOrWhiteSpace(status) && status != "ALL") q = q.Where(c => c.LockStatus == status);
                if (!string.IsNullOrWhiteSpace(search))
                {
                    string s = search.Trim().ToLowerInvariant();
                    q = q.Where(c => c.CenterId.ToLowerInvariant().Contains(s) || c.Name.ToLowerInvariant().Contains(s) || c.City.ToLowerInvariant().Contains(s) || c.Region.ToLowerInvariant().Contains(s));
                }

                var filtered = q.ToList();
                int ps = Math.Max(1, Math.Min(100, pageSize <= 0 ? 25 : pageSize));
                int pg = Math.Max(1, page <= 0 ? 1 : page);
                var pageItems = filtered.Skip((pg - 1) * ps).Take(ps).Select(c => {
                    CenterPaperAssignment a = null;
                    _state.Assignments.TryGetValue(AssignKey(repo.RepoId, c.CenterId), out a);
                    return new {
                        c.CenterId,
                        c.CenterNumber,
                        c.Name,
                        c.City,
                        c.Region,
                        c.ConnectivityMode,
                        c.Capacity,
                        c.LockStatus,
                        c.SharesSubmittedCount,
                        c.ReleasedAt,
                        c.ReleasedMode,
                        offlinePayloadBytes = a != null ? a.OfflinePayloadBytes : 0,
                        offlineRawBytes = a != null ? a.OfflineRawBytes : 0,
                        paperDigestShort = a != null && a.PaperDigest != null ? a.PaperDigest.Substring(0, 16) : null,
                        maxSetterCount = a != null ? a.MaxSetterCount : 0
                    };
                }).ToList();

                return new {
                    total = filtered.Count,
                    page = pg,
                    pageSize = ps,
                    onlineTotal = repoCenters.Count(c => c.ConnectivityMode == "ONLINE"),
                    offlineTotal = repoCenters.Count(c => c.ConnectivityMode == "OFFLINE"),
                    items = pageItems
                };
            }
        }

        public object AddCenter(
            string repoId,
            string centerId,
            string name,
            string city,
            string region,
            string connectivityMode,
            int capacity,
            string centerPasscode,
            List<string> trusteeNames,
            SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                if (!_state.RepoCenters.ContainsKey(repo.RepoId))
                {
                    _state.RepoCenters[repo.RepoId] = repoCenters;
                }

                int nextNum = repoCenters.Count > 0 ? (repoCenters.Max(c => c.CenterNumber) + 1) : 1;
                string cid = string.IsNullOrWhiteSpace(centerId)
                    ? string.Format("CTR-{0:D3}", nextNum)
                    : centerId.Trim().ToUpperInvariant().Replace(" ", "-");
                if (repoCenters.Any(c => c.CenterId == cid))
                {
                    throw new InvalidOperationException("Center ID already exists: " + cid);
                }

                string mode = string.Equals(connectivityMode, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "OFFLINE" : "ONLINE";
                string pin = string.IsNullOrWhiteSpace(centerPasscode)
                    ? ("PIN-" + CryptoEngine.Sha256Hex((repo.ExamAccessCode ?? repo.RepoId) + ":" + cid).Substring(0, 6).ToUpperInvariant())
                    : centerPasscode.Trim();

                var trustees = new List<TrusteeShareRecord>(5);
                for (int t = 1; t <= 5; t++)
                {
                    string tName = (trusteeNames != null && t - 1 < trusteeNames.Count && !string.IsNullOrWhiteSpace(trusteeNames[t - 1]))
                        ? trusteeNames[t - 1].Trim()
                        : ("Key Holder " + t + " (" + cid + ")");
                    trustees.Add(new TrusteeShareRecord
                    {
                        TrusteeIndex = t,
                        TrusteeId = cid + "-T" + t,
                        TrusteeName = tName,
                        Submitted = false
                    });
                }

                var center = new ExamCenter
                {
                    CenterId = cid,
                    CenterNumber = nextNum,
                    Name = string.IsNullOrWhiteSpace(name) ? ("Exam Center " + cid) : name.Trim(),
                    City = string.IsNullOrWhiteSpace(city) ? "Central City" : city.Trim(),
                    Region = string.IsNullOrWhiteSpace(region) ? "General Zone" : region.Trim(),
                    ConnectivityMode = mode,
                    Capacity = capacity > 0 ? capacity : 150,
                    CenterPasscode = pin,
                    CenterPasscodeHash = CryptoEngine.Sha256Hex(cid + ":" + pin),
                    Trustees = trustees,
                    LockStatus = "UNGENERATED",
                    SharesSubmittedCount = 0
                };

                repoCenters.Add(center);
                repo.TotalCenters = repoCenters.Count;
                repo.OnlineCenters = repoCenters.Count(c => c.ConnectivityMode == "ONLINE");
                repo.OfflineCenters = repoCenters.Count(c => c.ConnectivityMode == "OFFLINE");

                // If exam already generated papers, try to generate & seal a paper for this new center too
                if (repo.LastGenerationReport != null)
                {
                    string br = repo.LastGenerationReport.Branch ?? repo.DefaultBranch;
                    string bKey = BranchKey(repo.RepoId, br);
                    if (_state.BranchQuestions.ContainsKey(bKey))
                    {
                        Dictionary<string, CenterPaperAssignment> singleAssign;
                        GenerationReport singleRep;
                        PaperEngine.GenerateAllCenters(
                            repo, br, _state.BranchQuestions[bKey],
                            new List<ExamCenter> { center },
                            "GHOST-ADD-" + cid + "-" + DateTime.UtcNow.Ticks,
                            out singleAssign, out singleRep);
                        if (singleRep.Diagnostics.Status != "INFEASIBLE" && singleAssign.ContainsKey(cid))
                        {
                            _state.Assignments[AssignKey(repo.RepoId, cid)] = singleAssign[cid];
                            _state.SubmittedShareTokens[AssignKey(repo.RepoId, cid)] = new List<string>();
                        }
                    }
                }

                AppendCommitInternal(_state.Commits, repo.RepoId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Added center " + cid + " (" + mode + ")",
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = cid, Action = "ADD", Topic = "Centers", Summary = "Added " + center.Name + " (" + mode + ")", BeforeJson = "{}", AfterJson = _ser.Serialize(new { center.CenterId, center.Name, center.City, center.ConnectivityMode }) }
                    });

                SaveUnsafe();
                return center;
            }
        }

        public object UpdateCenterAndKeys(
            string repoId,
            string centerId,
            string name,
            string city,
            string region,
            string connectivityMode,
            int capacity,
            string centerPasscode,
            List<string> trusteeNames,
            bool regenerateKeys,
            SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                var center = repoCenters.FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);

                string before = _ser.Serialize(new { center.Name, center.City, center.Region, center.ConnectivityMode, center.Capacity });
                if (!string.IsNullOrWhiteSpace(name)) center.Name = name.Trim();
                if (!string.IsNullOrWhiteSpace(city)) center.City = city.Trim();
                if (!string.IsNullOrWhiteSpace(region)) center.Region = region.Trim();
                if (!string.IsNullOrWhiteSpace(connectivityMode))
                {
                    center.ConnectivityMode = string.Equals(connectivityMode, "OFFLINE", StringComparison.OrdinalIgnoreCase) ? "OFFLINE" : "ONLINE";
                }
                if (capacity > 0) center.Capacity = capacity;

                bool pinChanged = false;
                if (!string.IsNullOrWhiteSpace(centerPasscode) && centerPasscode.Trim() != center.CenterPasscode)
                {
                    center.CenterPasscode = centerPasscode.Trim();
                    center.CenterPasscodeHash = CryptoEngine.Sha256Hex(center.CenterId + ":" + center.CenterPasscode);
                    pinChanged = true;
                }

                if (trusteeNames != null)
                {
                    for (int i = 0; i < center.Trustees.Count && i < trusteeNames.Count; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(trusteeNames[i]))
                        {
                            string tName = trusteeNames[i].Trim();
                            center.Trustees[i].TrusteeName = tName;
                            int tNum = i + 1;
                            var linkedUser = _state.Users.FirstOrDefault(u => u.Role == "trustee" && u.CenterId == center.CenterId && u.TrusteeIndex == tNum);
                            if (linkedUser != null) linkedUser.DisplayName = tName;
                        }
                    }
                }

                repo.OnlineCenters = repoCenters.Count(c => c.ConnectivityMode == "ONLINE");
                repo.OfflineCenters = repoCenters.Count(c => c.ConnectivityMode == "OFFLINE");

                // Re-seal keys & offline capsule if requested or if PIN changed on a sealed paper
                string aKey = AssignKey(repo.RepoId, center.CenterId);
                CenterPaperAssignment assign;
                bool keysRegenerated = false;
                if ((regenerateKeys || pinChanged) && _state.Assignments.TryGetValue(aKey, out assign) && assign != null)
                {
                    string bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                    var pool = _state.BranchQuestions.ContainsKey(bKey) ? _state.BranchQuestions[bKey] : new List<QuestionItem>();
                    var qMap = pool.ToDictionary(q => q.QuestionId, q => q);
                    var ordered = new List<QuestionItem>();
                    for (int i = 0; i < assign.OrderedQuestionIds.Count; i++)
                    {
                        QuestionItem qi;
                        if (qMap.TryGetValue(assign.OrderedQuestionIds[i], out qi)) ordered.Add(qi);
                    }

                    if (ordered.Count > 0)
                    {
                        byte[] newDek = CryptoEngine.RandomBytes(32);
                        assign.KeyHash = CryptoEngine.ToHex(CryptoEngine.Sha256Bytes(newDek));
                        var pkg = new PaperPackagePlaintext
                        {
                            RepoId = repo.RepoId,
                            CenterId = center.CenterId,
                            WatermarkTag = "WM-" + center.CenterId + "-" + assign.PaperDigest.Substring(0, 10),
                            PaperDigest = assign.PaperDigest,
                            AssignmentSignature = assign.AssignmentSignature,
                            Questions = ordered
                        };
                        string plainJson = _ser.Serialize(pkg);
                        string ivB64, cipherB64, hmacB64;
                        CryptoEngine.EncryptPaper(newDek, plainJson, out ivB64, out cipherB64, out hmacB64);
                        assign.EncryptedIvBase64 = ivB64;
                        assign.EncryptedCipherBase64 = cipherB64;
                        assign.EncryptedHmacBase64 = hmacB64;

                        var newShares = CryptoEngine.SplitSecret(newDek, 3, 5, "ROTATE-" + DateTime.UtcNow.Ticks + "-" + center.CenterId);
                        for (int tIdx = 0; tIdx < 5; tIdx++)
                        {
                            string tok = CryptoEngine.FormatShareToken(center.CenterId, newShares[tIdx]);
                            center.Trustees[tIdx].ShareToken = tok;
                            center.Trustees[tIdx].ShareHash = CryptoEngine.Sha256Hex(tok);
                            center.Trustees[tIdx].Submitted = false;
                            center.Trustees[tIdx].SubmittedAt = null;
                        }

                        string offlinePayload;
                        int rawB, encB;
                        CryptoEngine.BuildOfflinePayload(
                            repo.RepoId, center.CenterNumber, center.CenterId, center.CenterPasscode,
                            repo.ReleaseWindowStartUnix, repo.ReleaseWindowEndUnix, newDek, assign.PaperDigest,
                            out offlinePayload, out rawB, out encB);
                        assign.OfflinePayload = offlinePayload;
                        assign.OfflineRawBytes = rawB;
                        assign.OfflinePayloadBytes = encB;

                        _state.SubmittedShareTokens[aKey] = new List<string>();
                        center.SharesSubmittedCount = 0;
                        center.LockStatus = "LOCKED";
                        center.ReleasedAt = null;
                        center.ReleasedMode = null;
                        keysRegenerated = true;
                    }
                }

                string after = _ser.Serialize(new { center.Name, center.City, center.Region, center.ConnectivityMode, center.Capacity, keysRegenerated });
                AppendCommitInternal(_state.Commits, repo.RepoId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Updated center " + center.CenterId + (keysRegenerated ? " & regenerated unlock keys" : ""),
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = center.CenterId, Action = "EDIT", Topic = "Centers", Summary = "Updated center details/keys", BeforeJson = before, AfterJson = after }
                    });

                SaveUnsafe();
                return new { centerId = center.CenterId, keysRegenerated = keysRegenerated, center = center };
            }
        }

        public object DeleteCenter(string repoId, string centerId, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                if (repoCenters.Count <= 1)
                {
                    throw new InvalidOperationException("Cannot delete the last remaining center in this exam.");
                }
                var center = repoCenters.FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);

                repoCenters.Remove(center);
                string aKey = AssignKey(repo.RepoId, center.CenterId);
                _state.Assignments.Remove(aKey);
                _state.SubmittedShareTokens.Remove(aKey);

                repo.TotalCenters = repoCenters.Count;
                repo.OnlineCenters = repoCenters.Count(c => c.ConnectivityMode == "ONLINE");
                repo.OfflineCenters = repoCenters.Count(c => c.ConnectivityMode == "OFFLINE");

                AppendCommitInternal(_state.Commits, repo.RepoId, "main", actor.UserId, actor.DisplayName, actor.Role,
                    "Removed center " + center.CenterId,
                    new List<DiffEntry> {
                        new DiffEntry { QuestionId = center.CenterId, Action = "RETIRE", Topic = "Centers", Summary = "Removed exam center", BeforeJson = _ser.Serialize(new { center.CenterId, center.Name }), AfterJson = "{}" }
                    });

                SaveUnsafe();
                return new { deletedCenterId = center.CenterId, totalCenters = repo.TotalCenters };
            }
        }

        public object GetCenterDetail(string repoId, string centerId, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);

                CenterPaperAssignment a = null;
                _state.Assignments.TryGetValue(AssignKey(repo.RepoId, center.CenterId), out a);
                long nowUnix = UnixNow();
                bool withinWindow = (nowUnix >= repo.ReleaseWindowStartUnix && nowUnix <= repo.ReleaseWindowEndUnix);

                bool sigValid = false;
                if (a != null)
                {
                    string bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                    var pool = _state.BranchQuestions.ContainsKey(bKey) ? _state.BranchQuestions[bKey] : new List<QuestionItem>();
                    var lookup = pool.ToDictionary(q => q.QuestionId, q => q);
                    sigValid = PaperEngine.VerifyAssignmentSignature(a, lookup);
                }

                // Organiser sees all 5 share tokens + center PIN + provisioned credentials.
                // A Key Holder (trustee) ONLY sees their OWN share token (TrusteeIndex == actor.TrusteeIndex) and never other key holders' codes.
                bool isOrganiser = (actor.Role == "organiser");
                bool isOwnCenterTrustee = (actor.Role == "trustee" && actor.CenterId == center.CenterId);

                return new
                {
                    repoId = repo.RepoId,
                    releaseWindowStartUnix = repo.ReleaseWindowStartUnix,
                    releaseWindowEndUnix = repo.ReleaseWindowEndUnix,
                    nowUnix = nowUnix,
                    withinReleaseWindow = withinWindow,
                    viewerTrusteeIndex = actor.Role == "trustee" ? actor.TrusteeIndex : 0,
                    center = new {
                        center.CenterId,
                        center.CenterNumber,
                        center.Name,
                        center.City,
                        center.Region,
                        center.ConnectivityMode,
                        center.Capacity,
                        center.LockStatus,
                        center.SharesSubmittedCount,
                        center.ReleasedAt,
                        center.ReleasedMode,
                        centerPasscode = isOrganiser ? center.CenterPasscode : null,
                        trustees = center.Trustees.Select(t => {
                            bool canSeeShare = isOrganiser || (isOwnCenterTrustee && t.TrusteeIndex == actor.TrusteeIndex);
                            return new {
                                t.TrusteeIndex,
                                t.TrusteeId,
                                t.TrusteeName,
                                t.Submitted,
                                t.SubmittedAt,
                                isSelf = (isOwnCenterTrustee && t.TrusteeIndex == actor.TrusteeIndex),
                                loginUsername = isOrganiser ? t.LoginUsername : null,
                                issuedPassword = isOrganiser ? t.IssuedPassword : null,
                                shareHashShort = (canSeeShare && t.ShareHash != null) ? t.ShareHash.Substring(0, 16) : null,
                                shareToken = canSeeShare ? t.ShareToken : null
                            };
                        }).ToList()
                    },
                    assignment = a == null ? null : new {
                        a.PaperDigest,
                        a.AssignmentSignature,
                        assignmentSignatureValid = sigValid,
                        a.KeyHash,
                        a.TopicCounts,
                        a.DifficultyCounts,
                        a.MaxSetterCount,
                        a.TopSetterId,
                        a.OfflinePayload,
                        a.OfflinePayloadBytes,
                        a.OfflineRawBytes,
                        encryptedCipherBytes = a.EncryptedCipherBase64 != null ? a.EncryptedCipherBase64.Length : 0,
                        encryptedIvBase64 = a.EncryptedIvBase64,
                        encryptedHmacBase64 = a.EncryptedHmacBase64,
                        a.GeneratedAt
                    }
                };
            }
        }

        public object SubmitTrusteeShare(string repoId, string centerId, string centerPasscode, string shareToken, bool offlineMode, string offlinePayload, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found: " + centerId);

                CenterPaperAssignment a;
                string aKey = AssignKey(repo.RepoId, center.CenterId);
                if (!_state.Assignments.TryGetValue(aKey, out a))
                {
                    throw new InvalidOperationException("No encrypted paper generated yet for " + centerId);
                }

                long nowUnix = UnixNow();
                if (nowUnix < repo.ReleaseWindowStartUnix || nowUnix > repo.ReleaseWindowEndUnix)
                {
                    throw new InvalidOperationException("Release blocked: current server time is outside the scheduled exam release window.");
                }

                // Credential check
                string providedHash = CryptoEngine.Sha256Hex(center.CenterId + ":" + (centerPasscode ?? "").Trim());
                if (!CryptoEngine.ConstantTimeEqualsHex(providedHash, center.CenterPasscodeHash))
                {
                    throw new UnauthorizedAccessException("Invalid center credentials (passcode mismatch for " + center.CenterId + ").");
                }

                // If offline mode verification requested, validate <=200B offline capsule too!
                OfflinePayloadData offlineCheck = null;
                if (offlineMode || !string.IsNullOrWhiteSpace(offlinePayload))
                {
                    string payloadToVerify = string.IsNullOrWhiteSpace(offlinePayload) ? a.OfflinePayload : offlinePayload.Trim();
                    offlineCheck = CryptoEngine.VerifyAndDecodeOfflinePayload(payloadToVerify, repo.RepoId, center.CenterId, center.CenterNumber, centerPasscode.Trim(), nowUnix);
                    if (!offlineCheck.ValidFormat || !offlineCheck.ValidSignature || !offlineCheck.ValidCredentials || !offlineCheck.WithinWindow)
                    {
                        throw new InvalidOperationException("Offline release capsule validation failed: " + (offlineCheck.Error ?? "Unknown error"));
                    }
                }

                // Parse and verify share token
                var parsed = CryptoEngine.ParseShareToken(center.CenterId, shareToken);
                if (parsed == null)
                {
                    throw new ArgumentException("Malformed or invalid unlock share code for " + center.CenterId + ".");
                }
                if (actor.Role == "trustee" && actor.TrusteeIndex > 0 && parsed.X != actor.TrusteeIndex)
                {
                    throw new UnauthorizedAccessException("Access denied: Key Holder #" + actor.TrusteeIndex + " cannot submit Key Holder #" + parsed.X + "'s unlock code.");
                }
                var trusteeRec = center.Trustees.FirstOrDefault(t => t.TrusteeIndex == parsed.X);
                if (trusteeRec == null || !CryptoEngine.ConstantTimeEqualsHex(CryptoEngine.Sha256Hex(shareToken.Trim()), trusteeRec.ShareHash))
                {
                    throw new UnauthorizedAccessException("Share token cryptographic checksum does not match Trustee #" + parsed.X + " of " + center.CenterId + ".");
                }

                List<string> collected;
                if (!_state.SubmittedShareTokens.TryGetValue(aKey, out collected))
                {
                    collected = new List<string>();
                    _state.SubmittedShareTokens[aKey] = collected;
                }
                if (!trusteeRec.Submitted)
                {
                    trusteeRec.Submitted = true;
                    trusteeRec.SubmittedAt = DateTime.UtcNow.ToString("o");
                    collected.Add(shareToken.Trim());
                }
                center.SharesSubmittedCount = center.Trustees.Count(t => t.Submitted);

                bool unlockedNow = false;
                PaperPackagePlaintext decryptedPreview = null;

                if (center.SharesSubmittedCount >= 3)
                {
                    var sssList = collected.Select(tok => CryptoEngine.ParseShareToken(center.CenterId, tok)).Where(s => s != null).ToList();
                    byte[] reconstructedDek = CryptoEngine.ReconstructSecret(sssList);
                    string reconstructedHash = CryptoEngine.ToHex(CryptoEngine.Sha256Bytes(reconstructedDek));
                    if (!CryptoEngine.ConstantTimeEqualsHex(reconstructedHash, a.KeyHash))
                    {
                        throw new InvalidOperationException("SSS key reconstruction failed key-hash commitment verification.");
                    }

                    // If offline capsule provided, verify 16-byte key commitment inside <=200B capsule too
                    if (offlineCheck != null)
                    {
                        byte[] fullKeyHash = CryptoEngine.Sha256Bytes(reconstructedDek);
                        byte[] trunc16 = new byte[16];
                        Buffer.BlockCopy(fullKeyHash, 0, trunc16, 0, 16);
                        if (!CryptoEngine.ConstantTimeEquals(trunc16, offlineCheck.KeyHash16))
                        {
                            throw new InvalidOperationException("Reconstructed key does not match 16-byte commitment in offline capsule.");
                        }
                    }

                    string plainJson = CryptoEngine.DecryptPaper(reconstructedDek, a.EncryptedIvBase64, a.EncryptedCipherBase64, a.EncryptedHmacBase64);
                    decryptedPreview = _ser.Deserialize<PaperPackagePlaintext>(plainJson);

                    center.LockStatus = "RELEASED";
                    if (string.IsNullOrEmpty(center.ReleasedAt)) center.ReleasedAt = DateTime.UtcNow.ToString("o");
                    center.ReleasedMode = (offlineMode || center.ConnectivityMode == "OFFLINE") ? "OFFLINE_PAYLOAD_QUORUM" : "ONLINE_QUORUM";
                    unlockedNow = true;

                    AppendCommitInternal(_state.Commits, repo.RepoId, "release-candidate", actor.UserId, actor.DisplayName, actor.Role,
                        "Released paper for " + center.CenterId + " via " + center.SharesSubmittedCount + "/5 SSS quorum (" + center.ReleasedMode + ")",
                        new List<DiffEntry> {
                            new DiffEntry { QuestionId = center.CenterId, Action = "MERGE", Topic = "Release Quorum", Summary = "Unlocked AES-256 package with " + center.SharesSubmittedCount + " of 5 Shamir shares", BeforeJson = "{\"status\":\"LOCKED\"}", AfterJson = "{\"status\":\"RELEASED\",\"mode\":\"" + center.ReleasedMode + "\"}" }
                        });
                }
                else
                {
                    center.LockStatus = "QUORUM_PARTIAL";
                }

                SaveUnsafe();
                return new
                {
                    centerId = center.CenterId,
                    connectivityMode = center.ConnectivityMode,
                    sharesSubmitted = center.SharesSubmittedCount,
                    thresholdRequired = 3,
                    lockStatus = center.LockStatus,
                    unlocked = unlockedNow,
                    releasedMode = center.ReleasedMode,
                    offlinePayloadVerified = offlineCheck != null,
                    offlinePayloadBytes = offlineCheck != null ? offlineCheck.EncodedBytes : a.OfflinePayloadBytes,
                    decryptedSummary = decryptedPreview == null ? null : new {
                        decryptedPreview.WatermarkTag,
                        decryptedPreview.PaperDigest,
                        questionCount = decryptedPreview.Questions.Count
                    }
                };
            }
        }

        public object ResetCenterLock(string repoId, string centerId, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == centerId);
                if (center == null) throw new KeyNotFoundException("Center not found.");
                string aKey = AssignKey(repo.RepoId, center.CenterId);
                _state.SubmittedShareTokens[aKey] = new List<string>();
                foreach (var t in center.Trustees)
                {
                    t.Submitted = false;
                    t.SubmittedAt = null;
                }
                center.SharesSubmittedCount = 0;
                center.LockStatus = "LOCKED";
                center.ReleasedAt = null;
                center.ReleasedMode = null;
                SaveUnsafe();
                return new { centerId = center.CenterId, lockStatus = center.LockStatus, sharesSubmitted = 0 };
            }
        }

        public object GetStudentPaper(string repoId, string centerId, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string cid = string.IsNullOrWhiteSpace(centerId) ? actor.CenterId : centerId;
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == cid);
                if (center == null) throw new KeyNotFoundException("Center not found: " + cid);

                long nowUnix = UnixNow();
                bool withinWindow = (nowUnix >= repo.ReleaseWindowStartUnix && nowUnix <= repo.ReleaseWindowEndUnix);
                if (!withinWindow || center.LockStatus != "RELEASED")
                {
                    return new
                    {
                        authorized = false,
                        centerId = center.CenterId,
                        centerName = center.Name,
                        connectivityMode = center.ConnectivityMode,
                        lockStatus = center.LockStatus,
                        sharesSubmitted = center.SharesSubmittedCount,
                        thresholdRequired = 3,
                        withinReleaseWindow = withinWindow,
                        reason = !withinWindow
                            ? "Exam release window is not currently active."
                            : "Paper is cryptographically sealed. Waiting for at least 3 of 5 Release Trustees to unlock " + center.CenterId + "."
                    };
                }

                string aKey = AssignKey(repo.RepoId, center.CenterId);
                CenterPaperAssignment a;
                if (!_state.Assignments.TryGetValue(aKey, out a)) throw new InvalidOperationException("Paper not generated.");
                List<string> collected;
                if (!_state.SubmittedShareTokens.TryGetValue(aKey, out collected) || collected.Count < 3)
                {
                    throw new InvalidOperationException("Insufficient trustee shares on record.");
                }

                var sssList = collected.Select(tok => CryptoEngine.ParseShareToken(center.CenterId, tok)).Where(s => s != null).ToList();
                byte[] dek32 = CryptoEngine.ReconstructSecret(sssList);
                string plainJson = CryptoEngine.DecryptPaper(dek32, a.EncryptedIvBase64, a.EncryptedCipherBase64, a.EncryptedHmacBase64);
                var pkg = _ser.Deserialize<PaperPackagePlaintext>(plainJson);

                // Strip CorrectOptionIndex & Explanation from student delivery!
                var studentQs = pkg.Questions.Select((q, idx) => new {
                    index = idx + 1,
                    q.QuestionId,
                    q.Topic,
                    q.Difficulty,
                    q.Marks,
                    q.Stem,
                    q.Options
                }).ToList();

                var existingReceipts = _state.Submissions.Where(s => s.StudentId == actor.UserId && s.RepoId == repo.RepoId && s.CenterId == center.CenterId).ToList();

                return new
                {
                    authorized = true,
                    repoId = repo.RepoId,
                    repoName = repo.Name,
                    centerId = center.CenterId,
                    centerName = center.Name,
                    connectivityMode = center.ConnectivityMode,
                    durationMinutes = repo.DurationMinutes,
                    watermarkTag = pkg.WatermarkTag,
                    paperDigest = pkg.PaperDigest,
                    totalQuestions = studentQs.Count,
                    totalMarks = studentQs.Count,
                    questions = studentQs,
                    previousReceipts = existingReceipts
                };
            }
        }

        public StudentSubmission SubmitStudentExam(string repoId, string centerId, Dictionary<string, int> answers, SessionInfo actor)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                string cid = string.IsNullOrWhiteSpace(centerId) ? actor.CenterId : centerId;
                var center = GetRepoCentersUnsafe(repo.RepoId).FirstOrDefault(c => c.CenterId == cid);
                if (center == null || center.LockStatus != "RELEASED")
                {
                    throw new InvalidOperationException("Center paper is not released.");
                }

                string aKey = AssignKey(repo.RepoId, center.CenterId);
                var a = _state.Assignments[aKey];
                var collected = _state.SubmittedShareTokens[aKey];
                var sssList = collected.Select(tok => CryptoEngine.ParseShareToken(center.CenterId, tok)).Where(s => s != null).ToList();
                byte[] dek32 = CryptoEngine.ReconstructSecret(sssList);
                string plainJson = CryptoEngine.DecryptPaper(dek32, a.EncryptedIvBase64, a.EncryptedCipherBase64, a.EncryptedHmacBase64);
                var pkg = _ser.Deserialize<PaperPackagePlaintext>(plainJson);

                int score = 0;
                int answered = 0;
                var ansMap = answers ?? new Dictionary<string, int>();
                foreach (var q in pkg.Questions)
                {
                    int chosen;
                    if (ansMap.TryGetValue(q.QuestionId, out chosen) && chosen >= 0 && chosen <= 3)
                    {
                        answered++;
                        if (chosen == q.CorrectOptionIndex) score += q.Marks;
                    }
                }

                string submittedAt = DateTime.UtcNow.ToString("o");
                string canonicalAns = _ser.Serialize(ansMap.OrderBy(kv => kv.Key).ToDictionary(kv => kv.Key, kv => kv.Value));
                string answerDigest = CryptoEngine.Sha256Hex(actor.UserId + "|" + cid + "|" + pkg.PaperDigest + "|" + canonicalAns + "|" + submittedAt);
                string receiptId = "RCP-" + answerDigest.Substring(0, 10).ToUpperInvariant();
                string receiptSig = CryptoEngine.HmacSha256Hex(receiptId + "|" + actor.UserId + "|" + cid + "|" + score + "|" + answerDigest);

                var sub = new StudentSubmission
                {
                    ReceiptId = receiptId,
                    StudentId = actor.UserId,
                    StudentName = actor.DisplayName,
                    RepoId = repo.RepoId,
                    CenterId = cid,
                    TotalQuestions = pkg.Questions.Count,
                    AnsweredCount = answered,
                    Score = score,
                    MaxScore = pkg.Questions.Count,
                    AnswerDigest = answerDigest,
                    ReceiptSignature = receiptSig,
                    SubmittedAt = submittedAt
                };
                _state.Submissions.Insert(0, sub);
                SaveUnsafe();
                return sub;
            }
        }

        public LeakAnalysisResult RunLeakForensics(string repoId, string rawText)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                string bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                var bank = _state.BranchQuestions.ContainsKey(bKey) ? _state.BranchQuestions[bKey] : new List<QuestionItem>();
                var repoAssigns = new Dictionary<string, CenterPaperAssignment>();
                foreach (var c in repoCenters)
                {
                    CenterPaperAssignment a;
                    if (_state.Assignments.TryGetValue(AssignKey(repo.RepoId, c.CenterId), out a))
                    {
                        repoAssigns[c.CenterId] = a;
                    }
                }
                return ForensicsEngine.AnalyzeLeak(repo.RepoId, rawText, bank, repoCenters, repoAssigns);
            }
        }

        public object GetSampleLeakScenarios(string repoId)
        {
            lock (_sync)
            {
                var repo = GetRepoUnsafe(repoId);
                var repoCenters = GetRepoCentersUnsafe(repo.RepoId);
                if (repoCenters.Count < 3) return new object[0];
                string bKey = BranchKey(repo.RepoId, repo.DefaultBranch);
                var qMap = _state.BranchQuestions[bKey].ToDictionary(q => q.QuestionId, q => q);

                ExamCenter c1 = repoCenters.FirstOrDefault(c => c.CenterId == "CTR-137") ?? repoCenters[0];
                ExamCenter c2 = repoCenters.FirstOrDefault(c => c.CenterId == "CTR-412") ?? repoCenters[repoCenters.Count - 1];
                ExamCenter c3 = repoCenters.FirstOrDefault(c => c.CenterId == "CTR-088") ?? repoCenters[repoCenters.Count / 2];

                CenterPaperAssignment a1, a2, a3;
                if (!_state.Assignments.TryGetValue(AssignKey(repo.RepoId, c1.CenterId), out a1) ||
                    !_state.Assignments.TryGetValue(AssignKey(repo.RepoId, c2.CenterId), out a2) ||
                    !_state.Assignments.TryGetValue(AssignKey(repo.RepoId, c3.CenterId), out a3))
                {
                    return new object[0];
                }

                int exactN = Math.Min(25, a1.OrderedQuestionIds.Count);
                int step1 = Math.Max(1, a1.OrderedQuestionIds.Count / Math.Max(1, exactN));
                var exactLines = new List<string>();
                for (int i = 0; i < exactN; i++)
                {
                    var q = qMap[a1.OrderedQuestionIds[(i * step1) % a1.OrderedQuestionIds.Count]];
                    exactLines.Add((i + 1) + ". " + q.Stem);
                }

                int partN = Math.Min(6, a2.OrderedQuestionIds.Count);
                int step2 = Math.Max(1, a2.OrderedQuestionIds.Count / Math.Max(1, partN));
                var partialLines = new List<string>();
                for (int i = 0; i < partN; i++)
                {
                    var q = qMap[a2.OrderedQuestionIds[(i * step2) % a2.OrderedQuestionIds.Count]];
                    partialLines.Add((i + 1) + ". " + q.Stem);
                }

                int modN = Math.Min(14, a2.OrderedQuestionIds.Count);
                int step3 = Math.Max(1, a2.OrderedQuestionIds.Count / Math.Max(1, modN));
                var modLines = new List<string>();
                for (int i = 0; i < modN; i++)
                {
                    var q = qMap[a2.OrderedQuestionIds[(i * step3) % a2.OrderedQuestionIds.Count]];
                    string stem = q.Stem;
                    stem = stem.Replace("During a production audit involving", "In a security review covering");
                    stem = stem.Replace("strictly true?", "accurate?");
                    stem = stem.Replace("prevents silent state corruption?", "avoids state corruption?");
                    int paren = stem.IndexOf("(Variant");
                    if (paren > 0) stem = stem.Substring(0, paren).Trim();
                    modLines.Add((i + 1) + ". " + stem);
                }
                modLines.Add((modN + 1) + ". Which proprietary quantum-blockchain protocol guarantees zero-latency consensus over carrier pigeons?");
                modLines.Add((modN + 2) + ". What is the maximum voltage of a standard fiber-optic Ethernet packet in a vacuum?");
                modLines.Add((modN + 3) + ". In fictional HyperSQL v99, how many dimensions does a tesseract B-tree index span?");
                modLines.Add((modN + 4) + ". Calculate the exact thermodynamic entropy of a compiled JavaScript closure in Joules.");
                modLines.Add((modN + 5) + ". Why does a token-ring neural firewall convert UDP headers into XML stylesheets?");

                int colN = Math.Min(12, Math.Min(a1.OrderedQuestionIds.Count, a3.OrderedQuestionIds.Count));
                var colLines = new List<string>();
                for (int i = 0; i < colN; i++) colLines.Add((i + 1) + ". " + qMap[a1.OrderedQuestionIds[(i * 2 + 1) % a1.OrderedQuestionIds.Count]].Stem);
                for (int i = 0; i < colN; i++) colLines.Add((i + 1 + colN) + ". " + qMap[a3.OrderedQuestionIds[(i * 2 + 2) % a3.OrderedQuestionIds.Count]].Stem);

                return new[]
                {
                    new { id = "exact", title = "Case A: Exact Single-Center Leak (" + exactN + " Qs)", groundTruth = c1.CenterId + " (" + c1.ConnectivityMode + ")", text = string.Join("\n", exactLines) },
                    new { id = "partial", title = "Case B: Partial Small Leak (" + partN + " Qs)", groundTruth = c2.CenterId + " (" + c2.ConnectivityMode + ")", text = string.Join("\n", partialLines) },
                    new { id = "modified_fab", title = "Case C: Paraphrased + 5 Fabricated Decoys", groundTruth = c2.CenterId + " + 5 fabricated", text = string.Join("\n", modLines) },
                    new { id = "collusion", title = "Case D: Two-Center Collusion Leak (" + colN + " + " + colN + " Qs)", groundTruth = c1.CenterId + " + " + c3.CenterId, text = string.Join("\n", colLines) }
                };
            }
        }
    }
}
