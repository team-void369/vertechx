using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace GhostPapers
{
    public class PaperPackagePlaintext
    {
        public string RepoId { get; set; }
        public string CenterId { get; set; }
        public string WatermarkTag { get; set; }
        public string PaperDigest { get; set; }
        public string AssignmentSignature { get; set; }
        public List<QuestionItem> Questions { get; set; }
    }

    public static class PaperEngine
    {
        public static readonly string[] Topics = new string[]
        {
            "Cryptography & Network Security",
            "Distributed Systems & Consensus",
            "Algorithms & Complexity",
            "Database Internals & SQL",
            "Operating Systems & Concurrency",
            "Computer Networks & Protocols",
            "Software Engineering & Testing",
            "Machine Learning & Statistics",
            "Cloud Architecture & DevOps",
            "Discrete Mathematics & Logic"
        };

        public static readonly string[] Difficulties = new string[] { "Easy", "Medium", "Hard" };

        private static uint DeterministicHash(string seed, string key)
        {
            byte[] h = CryptoEngine.Sha256Bytes(seed + "|" + key);
            return ((uint)h[0] << 24) | ((uint)h[1] << 16) | ((uint)h[2] << 8) | (uint)h[3];
        }

        private static string ComputePaperDigest(string repoId, string centerId, List<QuestionItem> ordered)
        {
            var sb = new StringBuilder();
            sb.Append(repoId).Append("|").Append(centerId);
            for (int i = 0; i < ordered.Count; i++)
            {
                sb.Append("|").Append(ordered[i].QuestionId).Append(":").Append(ordered[i].ContentHash);
            }
            return CryptoEngine.Sha256Hex(sb.ToString());
        }

        public static void GenerateAllCenters(
            ExamRepository repo,
            string branch,
            List<QuestionItem> branchQuestions,
            List<ExamCenter> centers,
            string seed,
            out Dictionary<string, CenterPaperAssignment> assignments,
            out GenerationReport report)
        {
            var sw = Stopwatch.StartNew();
            assignments = new Dictionary<string, CenterPaperAssignment>();
            var warnings = new List<string>();
            var activePool = branchQuestions.Where(q => !q.IsRetired).ToList();

            int topicCount = repo.TopicCount > 0 ? Math.Min(Topics.Length, repo.TopicCount) : Topics.Length;
            int totalQPerPaper = repo.QuestionsPerPaper > 0 ? repo.QuestionsPerPaper : 90;
            int maxSetterCap = repo.MaxFromSameSetterInPaper > 0 ? repo.MaxFromSameSetterInPaper : 6;
            int basePerTopic = totalQPerPaper / topicCount;
            int remPerTopic = totalQPerPaper % topicCount;
            int minSettersNeeded = (int)Math.Ceiling((double)totalQPerPaper / maxSetterCap);
            double targetEasyTotal = totalQPerPaper / 3.0;
            double targetMedTotal = totalQPerPaper / 3.0;
            int targetThird = (int)Math.Round(totalQPerPaper / 3.0);

            var activeTopics = new List<string>(topicCount);
            for (int t = 0; t < topicCount; t++) activeTopics.Add(Topics[t]);

            // Group pool by topic and difficulty
            var byTopic = new Dictionary<string, List<QuestionItem>>();
            for (int t = 0; t < topicCount; t++)
            {
                byTopic[activeTopics[t]] = new List<QuestionItem>();
            }
            foreach (var q in activePool)
            {
                if (byTopic.ContainsKey(q.Topic))
                {
                    byTopic[q.Topic].Add(q);
                }
            }

            // Pre-check feasibility per topic
            bool feasible = true;
            for (int t = 0; t < topicCount; t++)
            {
                string topic = activeTopics[t];
                int reqCount = basePerTopic + (t < remPerTopic ? 1 : 0);
                int count = byTopic[topic].Count;
                if (count < reqCount)
                {
                    feasible = false;
                    warnings.Add("Topic '" + topic + "' has only " + count + " active questions (minimum " + reqCount + " required).");
                }
                else if (count < reqCount * 3)
                {
                    warnings.Add("Topic '" + topic + "' has tight pool (" + count + " questions); cross-center overlap will increase.");
                }
            }

            int distinctSetters = activePool.Select(q => q.SetterId).Distinct().Count();
            if (distinctSetters < minSettersNeeded)
            {
                feasible = false;
                warnings.Add("Only " + distinctSetters + " distinct setters in pool; minimum " + minSettersNeeded + " needed to satisfy <=" + maxSetterCap + " questions/setter across " + totalQPerPaper + " questions.");
            }

            int totalEasy = activePool.Count(q => q.Difficulty == "Easy");
            int totalMed = activePool.Count(q => q.Difficulty == "Medium");
            int totalHard = activePool.Count(q => q.Difficulty == "Hard");
            if (totalEasy < targetThird || totalMed < targetThird || totalHard < targetThird)
            {
                warnings.Add(string.Format("Difficulty pool imbalance (Easy={0}, Medium={1}, Hard={2}); exact balanced mix per paper may relax.", totalEasy, totalMed, totalHard));
            }

            if (!feasible)
            {
                sw.Stop();
                report = new GenerationReport
                {
                    RepoId = repo.RepoId,
                    Branch = branch,
                    Seed = seed,
                    GeneratedAt = DateTime.UtcNow.ToString("o"),
                    Diagnostics = new GenerationDiagnostics
                    {
                        Status = "INFEASIBLE",
                        TotalCentersGenerated = 0,
                        TotalQuestionsPool = activePool.Count,
                        ExpectedTopicCount = topicCount,
                        ExpectedPerTopic = basePerTopic,
                        MaxAllowedPerSetter = maxSetterCap,
                        ObservedMaxPerSetter = 0,
                        Warnings = warnings,
                        GenerationDurationMs = sw.ElapsedMilliseconds
                    }
                };
                return;
            }

            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 67108864;

            int globalMaxSetter = 0;
            double sumEasy = 0, sumMed = 0, sumHard = 0;
            int maxDiffDev = 0;
            int maxOfflineBytes = 0;
            int relaxedDifficultyCount = 0;
            int setterCapRelaxedCount = 0;

            var sampleSets = new List<HashSet<string>>();
            string generatedAt = DateTime.UtcNow.ToString("o");

            for (int cIdx = 0; cIdx < centers.Count; cIdx++)
            {
                ExamCenter center = centers[cIdx];
                string centerSeed = seed + ":" + repo.RepoId + ":" + center.CenterId;

                var setterCounts = new Dictionary<string, int>();
                var selected = new List<QuestionItem>(totalQPerPaper);
                var selectedIds = new HashSet<string>();

                var topicOrder = activeTopics
                    .Select((t, idx) => new { Topic = t, Quota = basePerTopic + (idx < remPerTopic ? 1 : 0), Key = DeterministicHash(centerSeed, "topic:" + t) })
                    .OrderBy(x => x.Key)
                    .ToList();

                int curEasy = 0, curMed = 0, curHard = 0;

                for (int ti = 0; ti < topicOrder.Count; ti++)
                {
                    string topic = topicOrder[ti].Topic;
                    int topicQuota = topicOrder[ti].Quota;
                    var candidates = byTopic[topic];

                    int remTopics = topicOrder.Count - ti;
                    int needEasy = Math.Max(0, Math.Min(topicQuota, (int)Math.Round((targetEasyTotal - curEasy) / remTopics)));
                    int needMed = Math.Max(0, Math.Min(topicQuota - needEasy, (int)Math.Round((targetMedTotal - curMed) / remTopics)));
                    int needHard = topicQuota - needEasy - needMed;

                    var slotTargets = new List<string>(topicQuota);
                    for (int k = 0; k < needEasy; k++) slotTargets.Add("Easy");
                    for (int k = 0; k < needMed; k++) slotTargets.Add("Medium");
                    for (int k = 0; k < needHard; k++) slotTargets.Add("Hard");

                    for (int s = 0; s < slotTargets.Count; s++)
                    {
                        string desiredDiff = slotTargets[s];
                        QuestionItem chosen = PickCandidate(candidates, selectedIds, setterCounts, desiredDiff, maxSetterCap, centerSeed + ":" + ti + ":" + s);

                        if (chosen == null)
                        {
                            chosen = PickCandidate(candidates, selectedIds, setterCounts, null, maxSetterCap, centerSeed + ":fb:" + ti + ":" + s);
                            if (chosen != null) relaxedDifficultyCount++;
                        }
                        if (chosen == null)
                        {
                            chosen = PickCandidate(candidates, selectedIds, setterCounts, null, totalQPerPaper, centerSeed + ":em:" + ti + ":" + s);
                            if (chosen != null) setterCapRelaxedCount++;
                        }

                        if (chosen != null)
                        {
                            selected.Add(chosen);
                            selectedIds.Add(chosen.QuestionId);
                            int prev = 0;
                            setterCounts.TryGetValue(chosen.SetterId, out prev);
                            setterCounts[chosen.SetterId] = prev + 1;
                            if (chosen.Difficulty == "Easy") curEasy++;
                            else if (chosen.Difficulty == "Medium") curMed++;
                            else curHard++;
                        }
                    }
                }

                var orderedQuestions = selected
                    .Select(q => new { Q = q, OrderKey = DeterministicHash(centerSeed + ":order", q.QuestionId) })
                    .OrderBy(x => x.OrderKey)
                    .Select(x => x.Q)
                    .ToList();

                var topicCounts = new Dictionary<string, int>();
                for (int t = 0; t < topicCount; t++) topicCounts[activeTopics[t]] = 0;
                var diffCounts = new Dictionary<string, int> { { "Easy", 0 }, { "Medium", 0 }, { "Hard", 0 } };
                int centerMaxSetter = 0;
                string topSetter = "";
                foreach (var kv in setterCounts)
                {
                    if (kv.Value > centerMaxSetter)
                    {
                        centerMaxSetter = kv.Value;
                        topSetter = kv.Key;
                    }
                }
                if (centerMaxSetter > globalMaxSetter) globalMaxSetter = centerMaxSetter;

                for (int i = 0; i < orderedQuestions.Count; i++)
                {
                    var q = orderedQuestions[i];
                    if (topicCounts.ContainsKey(q.Topic)) topicCounts[q.Topic]++;
                    if (diffCounts.ContainsKey(q.Difficulty)) diffCounts[q.Difficulty]++;
                }

                sumEasy += diffCounts["Easy"];
                sumMed += diffCounts["Medium"];
                sumHard += diffCounts["Hard"];
                int dev = Math.Max(Math.Abs(diffCounts["Easy"] - targetThird), Math.Max(Math.Abs(diffCounts["Medium"] - targetThird), Math.Abs(diffCounts["Hard"] - targetThird)));
                if (dev > maxDiffDev) maxDiffDev = dev;

                if (sampleSets.Count < 30) sampleSets.Add(selectedIds);

                // Compute cryptographic digest & signature
                string paperDigest = ComputePaperDigest(repo.RepoId, center.CenterId, orderedQuestions);
                string assignmentSig = CryptoEngine.HmacSha256Hex(repo.RepoId + "|" + center.CenterId + "|" + paperDigest + "|" + generatedAt);

                // Per-center 256-bit DEK derived cleanly + split via SSS (k=3, n=5)
                byte[] dek32 = CryptoEngine.Sha256Bytes(seed + ":dek:" + repo.RepoId + ":" + center.CenterId + ":" + paperDigest);
                string keyHash = CryptoEngine.ToHex(CryptoEngine.Sha256Bytes(dek32));

                var pkg = new PaperPackagePlaintext
                {
                    RepoId = repo.RepoId,
                    CenterId = center.CenterId,
                    WatermarkTag = "WM-" + center.CenterId + "-" + paperDigest.Substring(0, 10),
                    PaperDigest = paperDigest,
                    AssignmentSignature = assignmentSig,
                    Questions = orderedQuestions
                };
                string plainJson = serializer.Serialize(pkg);

                string ivB64, cipherB64, hmacB64;
                CryptoEngine.EncryptPaper(dek32, plainJson, out ivB64, out cipherB64, out hmacB64);

                // Generate 5 Shamir shares (threshold 3)
                var shares = CryptoEngine.SplitSecret(dek32, 3, 5, seed + ":" + center.CenterId + ":" + repo.RepoId);
                for (int tIdx = 0; tIdx < 5; tIdx++)
                {
                    string shareToken = CryptoEngine.FormatShareToken(center.CenterId, shares[tIdx]);
                    center.Trustees[tIdx].ShareToken = shareToken;
                    center.Trustees[tIdx].ShareHash = CryptoEngine.Sha256Hex(shareToken);
                    center.Trustees[tIdx].Submitted = false;
                    center.Trustees[tIdx].SubmittedAt = null;
                }

                // Compact Offline Release Payload <= 200 bytes
                string offlinePayload;
                int rawBytes, encBytes;
                CryptoEngine.BuildOfflinePayload(
                    repo.RepoId,
                    center.CenterNumber,
                    center.CenterId,
                    center.CenterPasscode,
                    repo.ReleaseWindowStartUnix,
                    repo.ReleaseWindowEndUnix,
                    dek32,
                    paperDigest,
                    out offlinePayload,
                    out rawBytes,
                    out encBytes);

                if (encBytes > maxOfflineBytes) maxOfflineBytes = encBytes;

                center.LockStatus = "LOCKED";
                center.SharesSubmittedCount = 0;
                center.ReleasedAt = null;
                center.ReleasedMode = null;

                assignments[center.CenterId] = new CenterPaperAssignment
                {
                    RepoId = repo.RepoId,
                    CenterId = center.CenterId,
                    CenterNumber = center.CenterNumber,
                    OrderedQuestionIds = orderedQuestions.Select(q => q.QuestionId).ToList(),
                    TopicCounts = topicCounts,
                    DifficultyCounts = diffCounts,
                    MaxSetterCount = centerMaxSetter,
                    TopSetterId = topSetter,
                    PaperDigest = paperDigest,
                    AssignmentSignature = assignmentSig,
                    KeyHash = keyHash,
                    EncryptedIvBase64 = ivB64,
                    EncryptedCipherBase64 = cipherB64,
                    EncryptedHmacBase64 = hmacB64,
                    OfflinePayload = offlinePayload,
                    OfflinePayloadBytes = encBytes,
                    OfflineRawBytes = rawBytes,
                    GeneratedAt = generatedAt,
                    TamperVerified = true
                };
            }

            // Compute average pairwise overlap across sampled papers
            double overlapSum = 0;
            int pairCount = 0;
            for (int i = 0; i < sampleSets.Count; i++)
            {
                for (int j = i + 1; j < sampleSets.Count; j++)
                {
                    int inter = 0;
                    foreach (var qid in sampleSets[i])
                    {
                        if (sampleSets[j].Contains(qid)) inter++;
                    }
                    overlapSum += (inter / (double)Math.Max(1, totalQPerPaper)) * 100.0;
                    pairCount++;
                }
            }
            double avgOverlapPct = pairCount > 0 ? Math.Round(overlapSum / pairCount, 2) : 0.0;

            if (relaxedDifficultyCount > 0)
            {
                warnings.Add(relaxedDifficultyCount + " question slots across centers used alternate difficulty due to tight topic difficulty counts.");
            }
            if (setterCapRelaxedCount > 0)
            {
                warnings.Add("Setter cap (<=" + maxSetterCap + ") had to be relaxed " + setterCapRelaxedCount + " times due to extreme pool concentration.");
            }
            if (maxOfflineBytes > 200)
            {
                warnings.Add("Offline payload exceeded 200 bytes (" + maxOfflineBytes + " bytes).");
            }

            string diagStatus = (setterCapRelaxedCount == 0 && relaxedDifficultyCount == 0 && maxDiffDev <= 2)
                ? "OPTIMAL"
                : "WARNING_TIGHT_CONSTRAINTS";

            sw.Stop();
            report = new GenerationReport
            {
                RepoId = repo.RepoId,
                Branch = branch,
                Seed = seed,
                GeneratedAt = generatedAt,
                Diagnostics = new GenerationDiagnostics
                {
                    Status = diagStatus,
                    TotalCentersGenerated = centers.Count,
                    TotalQuestionsPool = activePool.Count,
                    ExpectedTopicCount = topicCount,
                    ExpectedPerTopic = basePerTopic,
                    MaxAllowedPerSetter = maxSetterCap,
                    ObservedMaxPerSetter = globalMaxSetter,
                    AvgEasyPerPaper = Math.Round(sumEasy / centers.Count, 2),
                    AvgMediumPerPaper = Math.Round(sumMed / centers.Count, 2),
                    AvgHardPerPaper = Math.Round(sumHard / centers.Count, 2),
                    MaxDifficultyDeviation = maxDiffDev,
                    AvgPairwiseOverlapPct = avgOverlapPct,
                    OfflineCentersCount = centers.Count(c => c.ConnectivityMode == "OFFLINE"),
                    OnlineCentersCount = centers.Count(c => c.ConnectivityMode == "ONLINE"),
                    MaxOfflinePayloadBytes = maxOfflineBytes,
                    GenerationDurationMs = sw.ElapsedMilliseconds,
                    Warnings = warnings
                }
            };
        }

        private static QuestionItem PickCandidate(
            List<QuestionItem> pool,
            HashSet<string> selectedIds,
            Dictionary<string, int> setterCounts,
            string desiredDifficulty,
            int maxSetterCap,
            string tieSeed)
        {
            QuestionItem best = null;
            int bestSetterCount = int.MaxValue;
            uint bestHash = uint.MaxValue;

            for (int i = 0; i < pool.Count; i++)
            {
                var q = pool[i];
                if (selectedIds.Contains(q.QuestionId)) continue;
                if (desiredDifficulty != null && q.Difficulty != desiredDifficulty) continue;

                int sc = 0;
                setterCounts.TryGetValue(q.SetterId, out sc);
                if (sc >= maxSetterCap) continue;

                uint h = DeterministicHash(tieSeed, q.QuestionId);
                if (sc < bestSetterCount || (sc == bestSetterCount && h < bestHash))
                {
                    best = q;
                    bestSetterCount = sc;
                    bestHash = h;
                }
            }
            return best;
        }

        public static bool VerifyAssignmentSignature(CenterPaperAssignment a, Dictionary<string, QuestionItem> questionLookup)
        {
            if (a == null || a.OrderedQuestionIds == null) return false;
            var sb = new StringBuilder();
            sb.Append(a.RepoId).Append("|").Append(a.CenterId);
            for (int i = 0; i < a.OrderedQuestionIds.Count; i++)
            {
                QuestionItem q;
                if (!questionLookup.TryGetValue(a.OrderedQuestionIds[i], out q)) return false;
                sb.Append("|").Append(q.QuestionId).Append(":").Append(q.ContentHash);
            }
            string recomputedDigest = CryptoEngine.Sha256Hex(sb.ToString());
            if (!CryptoEngine.ConstantTimeEqualsHex(recomputedDigest, a.PaperDigest)) return false;
            string recomputedSig = CryptoEngine.HmacSha256Hex(a.RepoId + "|" + a.CenterId + "|" + a.PaperDigest + "|" + a.GeneratedAt);
            return CryptoEngine.ConstantTimeEqualsHex(recomputedSig, a.AssignmentSignature);
        }
    }
}
