using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace GhostPapers
{
    public class ApiResponse
    {
        public int StatusCode { get; set; }
        public string ContentType { get; set; }
        public byte[] BodyBytes { get; set; }
    }

    public class ApiRouter
    {
        private readonly DataStore _store;
        private readonly string _publicDir;
        private readonly JavaScriptSerializer _ser;

        public ApiRouter(DataStore store, string publicDir)
        {
            _store = store;
            _publicDir = publicDir;
            _ser = new JavaScriptSerializer();
            _ser.MaxJsonLength = 134217728;
        }

        private ApiResponse Json(int code, object obj)
        {
            string json = _ser.Serialize(obj);
            return new ApiResponse
            {
                StatusCode = code,
                ContentType = "application/json; charset=utf-8",
                BodyBytes = Encoding.UTF8.GetBytes(json)
            };
        }

        private ApiResponse Error(int code, string msg)
        {
            return Json(code, new { error = msg });
        }

        private Dictionary<string, string> ParseQuery(string queryString)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(queryString)) return dict;
            string q = queryString.StartsWith("?") ? queryString.Substring(1) : queryString;
            var parts = q.Split(new char[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq > 0)
                {
                    string k = Uri.UnescapeDataString(parts[i].Substring(0, eq).Replace('+', ' '));
                    string v = Uri.UnescapeDataString(parts[i].Substring(eq + 1).Replace('+', ' '));
                    dict[k] = v;
                }
            }
            return dict;
        }

        private Dictionary<string, object> ParseBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return new Dictionary<string, object>();
            try
            {
                return _ser.Deserialize<Dictionary<string, object>>(body) ?? new Dictionary<string, object>();
            }
            catch
            {
                throw new ArgumentException("Invalid JSON request body.");
            }
        }

        private static string GetStr(Dictionary<string, object> d, string key, string defVal)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return defVal;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int defVal)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                int parsed;
                if (int.TryParse(Convert.ToString(v), out parsed)) return parsed;
            }
            return defVal;
        }

        private static long GetLong(Dictionary<string, object> d, string key, long defVal)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                long parsed;
                if (long.TryParse(Convert.ToString(v), out parsed)) return parsed;
            }
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool defVal)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                bool parsed;
                if (bool.TryParse(Convert.ToString(v), out parsed)) return parsed;
            }
            return defVal;
        }

        private static List<string> GetStrList(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return null;
            var arr = v as System.Collections.IEnumerable;
            if (arr == null || v is string) return null;
            var res = new List<string>();
            foreach (var item in arr) res.Add(Convert.ToString(item));
            return res;
        }

        private SessionInfo GetSession(Dictionary<string, string> headers)
        {
            if (headers == null) return null;
            string auth;
            if (!headers.TryGetValue("Authorization", out auth)) return null;
            if (string.IsNullOrWhiteSpace(auth)) return null;
            string tok = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth.Substring(7).Trim() : auth.Trim();
            return _store.ValidateToken(tok);
        }

        private static bool HasRole(SessionInfo sess, params string[] roles)
        {
            if (sess == null) return false;
            for (int i = 0; i < roles.Length; i++)
            {
                if (sess.Role == roles[i]) return true;
            }
            return false;
        }

        public ApiResponse HandleRequest(string method, string pathWithQuery, Dictionary<string, string> headers, string body)
        {
            try
            {
                string upperMethod = (method ?? "GET").ToUpperInvariant();
                if (upperMethod == "OPTIONS")
                {
                    return new ApiResponse { StatusCode = 204, ContentType = "text/plain", BodyBytes = new byte[0] };
                }

                int qIdx = (pathWithQuery ?? "/").IndexOf('?');
                string path = qIdx >= 0 ? pathWithQuery.Substring(0, qIdx) : (pathWithQuery ?? "/");
                var query = ParseQuery(qIdx >= 0 ? pathWithQuery.Substring(qIdx) : "");

                if (!path.StartsWith("/api/"))
                {
                    return ServeStatic(path);
                }

                // Public API endpoints
                if (path == "/api/health" && upperMethod == "GET")
                {
                    return Json(200, new { status = "ok", service = "GHOST PAPERS", version = "1.0.0", utc = DateTime.UtcNow.ToString("o") });
                }

                if (path == "/api/auth/demo-options" && upperMethod == "GET")
                {
                    var setters = _store.GetSetters(null);
                    return Json(200, new {
                        topics = PaperEngine.Topics,
                        difficulties = PaperEngine.Difficulties,
                        setters = setters.Select(s => new { s.SetterId, s.Name, s.Institution, s.Specialty }).ToList(),
                        sampleCenters = new[] { "CTR-001", "CTR-088", "CTR-137", "CTR-401", "CTR-412", "CTR-500" }
                    });
                }

                if (path == "/api/auth/login" && upperMethod == "POST")
                {
                    var b = ParseBody(body);
                    string role = GetStr(b, "role", "");
                    string username = GetStr(b, "username", "");
                    string password = GetStr(b, "password", "");
                    string setterId = GetStr(b, "setterId", "");
                    string centerId = GetStr(b, "centerId", "");
                    bool demoQuick = GetBool(b, "demoQuick", false);
                    var sess = _store.Authenticate(role, username, password, setterId, centerId, demoQuick);
                    if (sess == null) return Error(401, "Invalid username or password.");
                    return Json(200, sess);
                }

                if (path == "/api/auth/register" && upperMethod == "POST")
                {
                    var b = ParseBody(body);
                    var sess = _store.RegisterAccount(
                        GetStr(b, "role", "organiser"),
                        GetStr(b, "username", ""),
                        GetStr(b, "password", ""),
                        GetStr(b, "displayName", ""),
                        GetStr(b, "centerId", "CTR-001"),
                        GetStr(b, "setterId", "SET-01"));
                    return Json(201, sess);
                }

                if (path == "/api/public/live-exams" && upperMethod == "GET")
                {
                    return Json(200, _store.GetPublicLiveExams());
                }

                if (path == "/api/auth/request-access" && upperMethod == "POST")
                {
                    var b = ParseBody(body);
                    string emailOrUser = GetStr(b, "email", "");
                    if (string.IsNullOrWhiteSpace(emailOrUser)) emailOrUser = GetStr(b, "preferredUsername", "");
                    var req = _store.SubmitAccessRequest(
                        GetStr(b, "role", "student"),
                        GetStr(b, "fullName", ""),
                        emailOrUser,
                        GetStr(b, "examId", ""),
                        GetStr(b, "centerId", "CTR-001"));
                    return Json(202, req);
                }

                // Require valid authenticated session for all remaining /api/* routes
                var session = GetSession(headers);
                if (session == null)
                {
                    return Error(401, "Authentication required. Please sign in to a portal.");
                }

                if (path == "/api/auth/me" && upperMethod == "GET")
                {
                    return Json(200, session);
                }

                if (path == "/api/profile/update" && upperMethod == "POST")
                {
                    var b = ParseBody(body);
                    var updated = _store.UpdateProfile(
                        GetStr(b, "displayName", ""),
                        GetStr(b, "newPassword", ""),
                        GetStr(b, "centerId", ""),
                        session);
                    return Json(200, updated);
                }

                if (path == "/api/overview" && upperMethod == "GET")
                {
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    return Json(200, _store.GetOverview(repoId));
                }

                // Setters & Question Bank & Git Workflow (Organiser or Setter)
                if (path == "/api/setters" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    return Json(200, _store.GetSetters(repoId));
                }

                if (path == "/api/questions" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    string branch = query.ContainsKey("branch") ? query["branch"] : null;
                    string setterId = query.ContainsKey("setterId") ? query["setterId"] : null;
                    if (session.Role == "setter" && string.IsNullOrWhiteSpace(setterId)) setterId = session.SetterId;
                    string topic = query.ContainsKey("topic") ? query["topic"] : null;
                    string diff = query.ContainsKey("difficulty") ? query["difficulty"] : null;
                    string search = query.ContainsKey("search") ? query["search"] : null;
                    int page = query.ContainsKey("page") ? int.Parse(query["page"]) : 1;
                    int pageSize = query.ContainsKey("pageSize") ? int.Parse(query["pageSize"]) : 25;
                    return Json(200, _store.GetQuestions(repoId, branch, setterId, topic, diff, search, page, pageSize));
                }

                if (path == "/api/questions" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    var b = ParseBody(body);
                    var created = _store.AddQuestion(
                        GetStr(b, "repoId", null),
                        GetStr(b, "branch", "draft-bank"),
                        GetStr(b, "setterId", session.SetterId),
                        GetStr(b, "topic", ""),
                        GetStr(b, "difficulty", ""),
                        GetStr(b, "stem", ""),
                        GetStrList(b, "options"),
                        GetInt(b, "correctOptionIndex", 0),
                        GetStr(b, "explanation", ""),
                        GetStr(b, "commitMessage", ""),
                        session);
                    return Json(201, created);
                }

                if (path == "/api/questions/bulk" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    var b = ParseBody(body);
                    var batch = new List<Dictionary<string, object>>();
                    if (b.ContainsKey("questions") && b["questions"] is System.Collections.IEnumerable)
                    {
                        foreach (var item in (System.Collections.IEnumerable)b["questions"])
                        {
                            var dict = item as Dictionary<string, object>;
                            if (dict != null) batch.Add(dict);
                        }
                    }
                    var res = _store.BulkAddQuestions(
                        GetStr(b, "repoId", null),
                        GetStr(b, "branch", "draft-bank"),
                        GetStr(b, "setterId", session.SetterId),
                        batch,
                        GetStr(b, "commitMessage", ""),
                        session);
                    return Json(201, res);
                }

                if (path == "/api/questions/edit" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    var b = ParseBody(body);
                    var edited = _store.EditQuestion(
                        GetStr(b, "repoId", null),
                        GetStr(b, "branch", "draft-bank"),
                        GetStr(b, "questionId", ""),
                        GetStr(b, "topic", null),
                        GetStr(b, "difficulty", null),
                        GetStr(b, "stem", null),
                        GetStrList(b, "options"),
                        GetInt(b, "correctOptionIndex", -1),
                        GetBool(b, "retire", false),
                        GetStr(b, "commitMessage", ""),
                        session);
                    return Json(200, edited);
                }

                if (path == "/api/commits" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    string branch = query.ContainsKey("branch") ? query["branch"] : null;
                    int limit = query.ContainsKey("limit") ? int.Parse(query["limit"]) : 60;
                    return Json(200, _store.GetCommits(repoId, branch, limit));
                }

                if (path == "/api/commits/verify" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    return Json(200, _store.VerifyCommitChain());
                }

                if (path == "/api/prs" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    return Json(200, _store.GetPullRequests(repoId));
                }

                if (path == "/api/prs" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    var b = ParseBody(body);
                    var pr = _store.CreatePullRequest(
                        GetStr(b, "repoId", null),
                        GetStr(b, "sourceBranch", "draft-bank"),
                        GetStr(b, "targetBranch", "verified-pool"),
                        GetStr(b, "title", ""),
                        GetStr(b, "description", ""),
                        GetStrList(b, "questionIds"),
                        session);
                    return Json(201, pr);
                }

                if (path == "/api/prs/decide" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "setter")) return Error(403, "Requires organiser or setter role.");
                    var b = ParseBody(body);
                    var pr = _store.MergePullRequest(GetStr(b, "prId", ""), GetStr(b, "decision", "MERGE"), session);
                    return Json(200, pr);
                }

                // Organiser-only endpoints
                if (path == "/api/repos" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    var repo = _store.CreateRepository(
                        GetStr(b, "repoId", ""),
                        GetStr(b, "name", ""),
                        GetStr(b, "description", ""),
                        GetInt(b, "durationMinutes", 120),
                        GetInt(b, "totalCenters", 500),
                        GetInt(b, "onlineCenters", 400),
                        GetInt(b, "offlineCenters", 100),
                        GetInt(b, "questionsPerPaper", 90),
                        GetInt(b, "topicCount", 10),
                        GetInt(b, "setterCount", 40),
                        GetInt(b, "maxQuestionsPerSetter", 75),
                        GetInt(b, "maxFromSameSetterInPaper", 6),
                        GetStr(b, "examAccessCode", ""),
                        GetBool(b, "seedInitialPool", true),
                        GetBool(b, "autoGeneratePapers", true),
                        session);
                    return Json(201, repo);
                }

                if (path == "/api/repos/delete" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.DeleteRepository(GetStr(b, "repoId", ""), session));
                }

                if (path == "/api/admin/db" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    return Json(200, _store.GetDatabaseSummary());
                }

                if (path == "/api/admin/db/export" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    return new ApiResponse
                    {
                        StatusCode = 200,
                        ContentType = "application/json; charset=utf-8",
                        BodyBytes = _store.ExportDatabaseJsonBytes()
                    };
                }

                if (path == "/api/admin/db/reset" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    _store.ResetToFreshSeed();
                    return Json(200, new { reset = true, message = "Database reset to clean initial state." });
                }

                if (path == "/api/admin/users" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    string roleFilter = query.ContainsKey("role") ? query["role"] : "ALL";
                    string search = query.ContainsKey("search") ? query["search"] : "";
                    return Json(200, _store.GetAdminUsers(roleFilter, search));
                }

                if (path == "/api/admin/users/create" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    var created = _store.AdminCreateUser(
                        GetStr(b, "role", "student"),
                        GetStr(b, "username", ""),
                        GetStr(b, "password", ""),
                        GetStr(b, "displayName", ""),
                        GetStr(b, "centerId", ""),
                        GetStr(b, "setterId", ""),
                        GetInt(b, "trusteeIndex", 1));
                    return Json(201, created);
                }

                if (path == "/api/admin/users/update" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    var updated = _store.AdminUpdateUser(
                        GetStr(b, "userId", ""),
                        GetStr(b, "role", ""),
                        GetStr(b, "displayName", ""),
                        GetStr(b, "newPassword", ""),
                        GetStr(b, "centerId", ""),
                        GetStr(b, "setterId", ""),
                        GetInt(b, "trusteeIndex", 0));
                    return Json(200, updated);
                }

                if (path == "/api/admin/users/delete" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.AdminDeleteUser(GetStr(b, "userId", ""), session));
                }

                if (path == "/api/admin/submissions/delete" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.DeleteSubmission(GetStr(b, "receiptId", "")));
                }

                if (path == "/api/admin/trustees/provision" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.ProvisionCenterTrusteeLogins(
                        GetStr(b, "repoId", null),
                        GetStr(b, "centerId", ""),
                        GetBool(b, "resetPasswords", false),
                        session));
                }

                if (path == "/api/admin/trustees/credential" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.SetSingleTrusteeCredential(
                        GetStr(b, "repoId", null),
                        GetStr(b, "centerId", ""),
                        GetInt(b, "trusteeIndex", 1),
                        GetStr(b, "username", ""),
                        GetStr(b, "password", ""),
                        session));
                }

                if (path == "/api/admin/requests" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    return Json(200, _store.GetAccessRequests());
                }

                if (path == "/api/admin/emails" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    return Json(200, _store.GetSentEmails());
                }

                if (path == "/api/admin/requests/decide" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.DecideAccessRequest(
                        GetStr(b, "requestId", ""),
                        GetStr(b, "decision", "APPROVE"),
                        GetStr(b, "setterId", ""),
                        GetStr(b, "centerId", ""),
                        GetStr(b, "password", ""),
                        session));
                }

                if (path == "/api/admin/setters" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    return Json(200, _store.GetAdminSettersWithCounts(repoId));
                }

                if (path == "/api/admin/setters/provision" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.ProvisionExamSetters(
                        GetStr(b, "repoId", null),
                        GetBool(b, "resetPasswords", false),
                        session));
                }

                if (path == "/api/admin/setters/credential" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.SetSingleSetterCredential(
                        GetStr(b, "repoId", null),
                        GetStr(b, "setterId", ""),
                        GetStr(b, "username", ""),
                        GetStr(b, "password", ""),
                        session));
                }

                if (path == "/api/admin/students/provision" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.ProvisionStudentsForCenter(
                        GetStr(b, "repoId", null),
                        GetStr(b, "centerId", "CTR-001"),
                        GetInt(b, "count", 5),
                        session));
                }

                if (path == "/api/repos/window" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    var repo = _store.UpdateReleaseWindow(
                        GetStr(b, "repoId", null),
                        GetLong(b, "startOffsetSec", -3600),
                        GetLong(b, "endOffsetSec", 21600),
                        GetStr(b, "lockState", null),
                        session);
                    return Json(200, repo);
                }

                if (path == "/api/generate" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    var report = _store.TriggerPaperGeneration(GetStr(b, "repoId", null), GetStr(b, "branch", "main"), GetStr(b, "seed", ""), session);
                    return Json(200, report);
                }

                if (path == "/api/centers/reset" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "trustee")) return Error(403, "Organiser or trustee role required.");
                    var b = ParseBody(body);
                    string cid = GetStr(b, "centerId", "");
                    if (session.Role == "trustee" && cid != session.CenterId) return Error(403, "Trustees may only reset their assigned center.");
                    return Json(200, _store.ResetCenterLock(GetStr(b, "repoId", null), cid, session));
                }

                if (path == "/api/centers/add" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(201, _store.AddCenter(
                        GetStr(b, "repoId", null),
                        GetStr(b, "centerId", ""),
                        GetStr(b, "name", ""),
                        GetStr(b, "city", ""),
                        GetStr(b, "region", ""),
                        GetStr(b, "connectivityMode", "ONLINE"),
                        GetInt(b, "capacity", 150),
                        GetStr(b, "centerPasscode", ""),
                        GetStrList(b, "trusteeNames"),
                        session));
                }

                if (path == "/api/centers/update" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.UpdateCenterAndKeys(
                        GetStr(b, "repoId", null),
                        GetStr(b, "centerId", ""),
                        GetStr(b, "name", null),
                        GetStr(b, "city", null),
                        GetStr(b, "region", null),
                        GetStr(b, "connectivityMode", null),
                        GetInt(b, "capacity", 0),
                        GetStr(b, "centerPasscode", null),
                        GetStrList(b, "trusteeNames"),
                        GetBool(b, "regenerateKeys", false),
                        session));
                }

                if (path == "/api/centers/delete" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.DeleteCenter(GetStr(b, "repoId", null), GetStr(b, "centerId", ""), session));
                }

                if (path == "/api/forensics/samples" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    return Json(200, _store.GetSampleLeakScenarios(repoId));
                }

                if (path == "/api/forensics/analyze" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser")) return Error(403, "Organiser role required.");
                    var b = ParseBody(body);
                    return Json(200, _store.RunLeakForensics(GetStr(b, "repoId", null), GetStr(b, "leakText", "")));
                }

                // Centers & Release Trustee endpoints
                if (path == "/api/centers" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "trustee")) return Error(403, "Organiser or trustee role required.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    string mode = query.ContainsKey("mode") ? query["mode"] : "ALL";
                    string status = query.ContainsKey("status") ? query["status"] : "ALL";
                    string search = query.ContainsKey("search") ? query["search"] : null;
                    int page = query.ContainsKey("page") ? int.Parse(query["page"]) : 1;
                    int pageSize = query.ContainsKey("pageSize") ? int.Parse(query["pageSize"]) : 25;
                    return Json(200, _store.GetCenters(repoId, mode, status, search, page, pageSize));
                }

                if (path == "/api/centers/detail" && upperMethod == "GET")
                {
                    if (!HasRole(session, "organiser", "trustee")) return Error(403, "Organiser or trustee role required.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    string centerId = query.ContainsKey("centerId") ? query["centerId"] : session.CenterId;
                    if (session.Role == "trustee" && centerId != session.CenterId) return Error(403, "Trustees can only inspect their assigned center.");
                    return Json(200, _store.GetCenterDetail(repoId, centerId, session));
                }

                if (path == "/api/trustee/submit" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "trustee")) return Error(403, "Trustee or organiser role required.");
                    var b = ParseBody(body);
                    string centerId = GetStr(b, "centerId", session.CenterId);
                    if (session.Role == "trustee" && centerId != session.CenterId) return Error(403, "Trustees may only submit shares for their assigned center.");
                    var res = _store.SubmitTrusteeShare(
                        GetStr(b, "repoId", null),
                        centerId,
                        GetStr(b, "centerPasscode", ""),
                        GetStr(b, "shareToken", ""),
                        GetBool(b, "offlineMode", false),
                        GetStr(b, "offlinePayload", ""),
                        session);
                    return Json(200, res);
                }

                if (path == "/api/trustee/verify-offline" && upperMethod == "POST")
                {
                    if (!HasRole(session, "organiser", "trustee")) return Error(403, "Trustee or organiser role required.");
                    var b = ParseBody(body);
                    string repoId = GetStr(b, "repoId", "CORE-2026-MAIN");
                    string centerId = GetStr(b, "centerId", session.CenterId);
                    int centerNum = 0;
                    int.TryParse((centerId ?? "").Replace("CTR-", ""), out centerNum);
                    long nowUnix = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
                    var check = CryptoEngine.VerifyAndDecodeOfflinePayload(
                        GetStr(b, "offlinePayload", ""),
                        repoId,
                        centerId,
                        centerNum,
                        GetStr(b, "centerPasscode", ""),
                        nowUnix);
                    return Json(200, new {
                        check.ValidFormat,
                        check.ValidSignature,
                        check.ValidCredentials,
                        check.WithinWindow,
                        check.CenterNumber,
                        check.RawBytes,
                        check.EncodedBytes,
                        within200ByteLimit = check.EncodedBytes > 0 && check.EncodedBytes <= 200,
                        keyHash16Hex = check.KeyHash16 != null ? CryptoEngine.ToHex(check.KeyHash16) : null,
                        paperDigest16Hex = check.PaperDigest16 != null ? CryptoEngine.ToHex(check.PaperDigest16) : null,
                        check.WindowStartUnix,
                        check.WindowEndUnix,
                        check.Error
                    });
                }

                // Student endpoints
                if (path == "/api/student/paper" && upperMethod == "GET")
                {
                    if (!HasRole(session, "student")) return Error(403, "Student role required.");
                    string repoId = query.ContainsKey("repoId") ? query["repoId"] : null;
                    string centerId = query.ContainsKey("centerId") ? query["centerId"] : session.CenterId;
                    return Json(200, _store.GetStudentPaper(repoId, centerId, session));
                }

                if (path == "/api/student/submit" && upperMethod == "POST")
                {
                    if (!HasRole(session, "student")) return Error(403, "Student role required.");
                    var b = ParseBody(body);
                    var ansObj = b.ContainsKey("answers") ? (b["answers"] as Dictionary<string, object>) : null;
                    var ansMap = new Dictionary<string, int>();
                    if (ansObj != null)
                    {
                        foreach (var kv in ansObj)
                        {
                            int choice;
                            if (int.TryParse(Convert.ToString(kv.Value), out choice)) ansMap[kv.Key] = choice;
                        }
                    }
                    var sub = _store.SubmitStudentExam(GetStr(b, "repoId", null), GetStr(b, "centerId", session.CenterId), ansMap, session);
                    return Json(200, sub);
                }

                return Error(404, "API route not found: " + upperMethod + " " + path);
            }
            catch (UnauthorizedAccessException ex)
            {
                return Error(403, ex.Message);
            }
            catch (KeyNotFoundException ex)
            {
                return Error(404, ex.Message);
            }
            catch (ArgumentException ex)
            {
                return Error(400, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Error(400, ex.Message);
            }
            catch (Exception ex)
            {
                return Error(500, "Server error: " + ex.Message);
            }
        }

        private ApiResponse ServeStatic(string path)
        {
            string clean = (path ?? "/").Split('?')[0];
            if (clean == "/") clean = "/index.html";
            string rel = clean.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            bool allowed =
                string.Equals(rel, "index.html", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rel, "styles.css", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rel, "logo.svg", StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith("js" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

            string rootFull = Path.GetFullPath(_publicDir);
            string fullPath = allowed ? Path.GetFullPath(Path.Combine(_publicDir, rel)) : Path.Combine(rootFull, "index.html");
            if (!fullPath.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
            {
                fullPath = Path.Combine(rootFull, "index.html");
                if (!File.Exists(fullPath)) return Error(404, "Frontend assets not found.");
            }

            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            string ct = "application/octet-stream";
            if (ext == ".html") ct = "text/html; charset=utf-8";
            else if (ext == ".css") ct = "text/css; charset=utf-8";
            else if (ext == ".js") ct = "application/javascript; charset=utf-8";
            else if (ext == ".json") ct = "application/json; charset=utf-8";
            else if (ext == ".svg") ct = "image/svg+xml";

            return new ApiResponse
            {
                StatusCode = 200,
                ContentType = ct,
                BodyBytes = File.ReadAllBytes(fullPath)
            };
        }
    }

    public class TcpHttpServer
    {
        private readonly ApiRouter _router;
        private readonly int _port;
        private TcpListener _listener;
        private volatile bool _running;

        public TcpHttpServer(ApiRouter router, int port)
        {
            _router = router;
            _port = port;
        }

        public void Start()
        {
            try
            {
                _listener = new TcpListener(IPAddress.IPv6Any, _port);
                _listener.Server.DualMode = true;
                _listener.Start();
            }
            catch
            {
                _listener = new TcpListener(IPAddress.Any, _port);
                _listener.Start();
            }
            _running = true;
            Console.WriteLine("GHOST PAPERS HTTP server listening on http://localhost:" + _port + " (all local & LAN interfaces)");
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        public void Stop()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
        }

        private void HandleClient(object state)
        {
            var client = (TcpClient)state;
            try
            {
                client.ReceiveTimeout = 15000;
                client.SendTimeout = 15000;
                using (var stream = client.GetStream())
                {
                    byte[] headerBuf = new byte[65536];
                    int totalRead = 0;
                    int headerEnd = -1;

                    while (totalRead < headerBuf.Length)
                    {
                        int n = stream.Read(headerBuf, totalRead, headerBuf.Length - totalRead);
                        if (n <= 0) break;
                        totalRead += n;
                        headerEnd = FindHeaderEnd(headerBuf, totalRead);
                        if (headerEnd >= 0) break;
                    }

                    if (headerEnd < 0) { client.Close(); return; }

                    string headerText = Encoding.ASCII.GetString(headerBuf, 0, headerEnd);
                    var lines = headerText.Replace("\r\n", "\n").Split('\n');
                    if (lines.Length == 0) { client.Close(); return; }

                    var reqParts = lines[0].Split(' ');
                    if (reqParts.Length < 2) { client.Close(); return; }
                    string method = reqParts[0].Trim();
                    string target = reqParts[1].Trim();

                    var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    int contentLength = 0;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int colon = lines[i].IndexOf(':');
                        if (colon > 0)
                        {
                            string k = lines[i].Substring(0, colon).Trim();
                            string v = lines[i].Substring(colon + 1).Trim();
                            headers[k] = v;
                            if (string.Equals(k, "Content-Length", StringComparison.OrdinalIgnoreCase))
                            {
                                int.TryParse(v, out contentLength);
                            }
                        }
                    }

                    int bodyOffset = headerEnd + 4;
                    int alreadyInBuf = Math.Max(0, totalRead - bodyOffset);
                    byte[] bodyBytes = new byte[contentLength];
                    if (contentLength > 0)
                    {
                        int copyInit = Math.Min(alreadyInBuf, contentLength);
                        if (copyInit > 0) Buffer.BlockCopy(headerBuf, bodyOffset, bodyBytes, 0, copyInit);
                        int rem = contentLength - copyInit;
                        int pos = copyInit;
                        while (rem > 0)
                        {
                            int n = stream.Read(bodyBytes, pos, rem);
                            if (n <= 0) break;
                            pos += n;
                            rem -= n;
                        }
                    }

                    string bodyStr = contentLength > 0 ? Encoding.UTF8.GetString(bodyBytes) : "";
                    ApiResponse resp = _router.HandleRequest(method, target, headers, bodyStr);

                    string statusText = GetStatusText(resp.StatusCode);
                    var sb = new StringBuilder();
                    sb.Append("HTTP/1.1 ").Append(resp.StatusCode).Append(" ").Append(statusText).Append("\r\n");
                    sb.Append("Content-Type: ").Append(resp.ContentType).Append("\r\n");
                    sb.Append("Content-Length: ").Append(resp.BodyBytes.Length).Append("\r\n");
                    sb.Append("Cache-Control: no-store\r\n");
                    sb.Append("Access-Control-Allow-Origin: *\r\n");
                    sb.Append("Access-Control-Allow-Headers: Content-Type, Authorization\r\n");
                    sb.Append("Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n");
                    sb.Append("Connection: close\r\n\r\n");

                    byte[] headOut = Encoding.ASCII.GetBytes(sb.ToString());
                    stream.Write(headOut, 0, headOut.Length);
                    if (resp.BodyBytes.Length > 0) stream.Write(resp.BodyBytes, 0, resp.BodyBytes.Length);
                    stream.Flush();
                }
            }
            catch { }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static int FindHeaderEnd(byte[] buf, int len)
        {
            for (int i = 0; i <= len - 4; i++)
            {
                if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10) return i;
            }
            return -1;
        }

        private static string GetStatusText(int code)
        {
            switch (code)
            {
                case 200: return "OK";
                case 201: return "Created";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                default: return "Internal Server Error";
            }
        }
    }
}
